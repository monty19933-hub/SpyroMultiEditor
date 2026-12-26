using System.Buffers.Binary;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Which face lies across each edge of a near face (2026-12-21, read from the game's face passes, USA 0x80027BD0,
/// 0x80028240, 0x80028E48 and 0x80029A78, and measured on its levels). Up close the game cuts a textured face into 4 or 16
/// pieces; the new corners along an edge land a fraction of a pixel off a neighbour that is drawn whole, and the background
/// shows through in a dotted line. So each face names its neighbours: the last two words of a near face hold up to four
/// signed 12-bit numbers, how many faces on or back in the game's per-face table the one across the edge is, and where that
/// one is drawn coarser the game lays a thin triangle over the gap. Made levels had 0 (the face itself, so never a triangle):
/// 45 to 75 such pixels a view, the games' own levels 3 to 9.
/// <para>A quad's corners are the bytes of its first word from the top; its edges 0-1, 1-2, 2-3 and 3-0 are word 2 bits 20-31,
/// word 2 bits 8-19, word 3 bits 20-31 and word 3 bits 8-19. A triangle (its last two bytes alike) has 0-1 in word 2 bits
/// 20-31, 1-2 in word 3 bits 8-19 and 2-0 in word 3 bits 20-31 (word 2 bits 8-9 turn its picture).</para>
/// <para>Spyro 2 and Year of the Dragon (the same code in both, read at Spyro 2's 0x800262B4, 0x80026960, 0x800275CC and
/// 0x800280CC, and measured on their levels) keep the table's own 13-bit numbers instead, 0 for none: 0-1 in word 2 bits
/// 19-31, 1-2 in word 2 bits 6-18, 2-3 with its low six bits in word 2 bits 0-5 and the rest in word 3 bits 12-18, 3-0 in
/// word 3 bits 19-31. A triangle's 2-0 has the rest in the byte of its first corner's spare colour (word 1 bits 1-7), as word
/// 3 bits 12-13 turn its picture.</para></summary>
internal static class NativeFaceNeighbours
{
    /// <summary>Faces keep no neighbours, as before 2026-12-21 (a check's failing case).</summary>
    internal static bool Off { get; set; }

    private readonly record struct Edge(int Face, int Slot, (int X, int Y, int Z) A, (int X, int Y, int Z) B);

    /// <summary>Writes every near face's neighbours into the sectors of one level (each as the compiler makes them).
    /// <paramref name="later"/>: in Spyro 2's and Year of the Dragon's way.</summary>
    public static void Write(IReadOnlyList<byte[]> sectors, bool later = false)
    {
        if (Off) return;
        var (edges, places) = Read(sectors, later);
        var across = Across(edges, places.Count, later);
        for (int f = 0; f < places.Count; f++)
        {
            var (sector, at, number, triangle) = places[f];
            for (int slot = 0; slot < (triangle ? 3 : 4); slot++)
            {
                int to = across[4 * f + slot]; if (to < 0) continue;
                int value = later ? places[to].Number : places[to].Number - number;
                if (value == 0 || (later ? value > 0x1FFF : value is < -2048 or > 2047)) continue;
                foreach (var (word, shift, bits, from) in Parts(later, triangle, slot))
                {
                    var b = sectors[sector].AsSpan(at + word); uint mask = (1u << bits) - 1;
                    BinaryPrimitives.WriteUInt32LittleEndian(b, BinaryPrimitives.ReadUInt32LittleEndian(b) & ~(mask << shift) | ((uint)value >> from & mask) << shift);
                }
            }
        }
    }

    /// <summary>How many edges two faces share in a level's sectors, and how many of them name the face across.</summary>
    public static (int Shared, int Named) Count(IReadOnlyList<byte[]> sectors, bool later = false)
    {
        var (edges, places) = Read(sectors, later); int shared = 0, named = 0;
        foreach (var group in edges.GroupBy(e => Key(e.A, e.B)).Where(g => g.Select(e => e.Face).Distinct().Count() > 1))
            foreach (var e in group)
            {
                int to = Beside(sectors, places[e.Face], e.Slot, later);
                shared++; if (to != 0 && group.Any(o => o.Face != e.Face && places[o.Face].Number == to)) named++;
            }
        return (shared, named);
    }

    /// <summary>How many edges name a face that is not there, or that has no edge along that one (0 in a sound level).</summary>
    public static int Strays(IReadOnlyList<byte[]> sectors, bool later = false)
    {
        var (edges, places) = Read(sectors, later); double close = later ? 4.8 : 1.2;
        var of = edges.ToLookup(e => places[e.Face].Number);
        bool Along(Edge e, Edge o)
        {
            double dx = e.B.X - e.A.X, dy = e.B.Y - e.A.Y, dz = e.B.Z - e.A.Z, length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            double At((int X, int Y, int Z) p) => ((p.X - e.A.X) * dx + (p.Y - e.A.Y) * dy + (p.Z - e.A.Z) * dz) / length;
            bool On((int X, int Y, int Z) p) => Math.Sqrt(Math.Max(0, Math.Pow(p.X - e.A.X, 2) + Math.Pow(p.Y - e.A.Y, 2) + Math.Pow(p.Z - e.A.Z, 2) - At(p) * At(p))) <= close;
            return On(o.A) && On(o.B) && Math.Min(length, Math.Max(At(o.A), At(o.B))) > Math.Max(0, Math.Min(At(o.A), At(o.B)));
        }
        return edges.Count(e => Beside(sectors, places[e.Face], e.Slot, later) is not 0 and int to && !of[to].Any(o => o.Face != e.Face && Along(e, o)));
    }

    /// <summary>The number in the game's per-face table of the face an edge names (0: none).</summary>
    private static int Beside(IReadOnlyList<byte[]> sectors, (int Sector, int At, int Number, bool Triangle) face, int slot, bool later)
    {
        uint value = 0;
        foreach (var (word, shift, bits, from) in Parts(later, face.Triangle, slot))
            value |= (BinaryPrimitives.ReadUInt32LittleEndian(sectors[face.Sector].AsSpan(face.At + word)) >> shift & (1u << bits) - 1) << from;
        return later ? (int)value : value == 0 ? 0 : face.Number + ((int)(value << 20) >> 20);
    }

    /// <summary>A made ground's sector block (Spyro 2's and Year of the Dragon's: [length][header][count][offsets][sectors]) with
    /// its faces' neighbours, for ground kept in a project from before they were written (1.0.4 and older): the block itself
    /// when any face names one already.</summary>
    internal static byte[] Numbered(byte[] block)
    {
        if (Off || Split(block) is not { } sectors || Named(sectors)) return block;
        Write(sectors, later: true);
        var r = (byte[])block.Clone(); int at = r.Length - sectors.Sum(s => s.Length);
        foreach (var s in sectors) { s.CopyTo(r, at); at += s.Length; }
        return r;
    }

    /// <summary>The sectors of a made ground's block (copies), null when it is not laid out as one.</summary>
    internal static List<byte[]>? Split(byte[] block)
    {
        int I(int at) => at >= 0 && at + 4 <= block.Length ? BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(at)) : -1;
        int header = I(4), count = I(4 + header);
        if (I(0) != block.Length || header < 4 || header % 4 != 0 || count is < 1 or > 255) return null;
        var at = new List<int>();
        for (int k = 0; k < count; k++) at.Add(I(8 + header + 4 * k) + 4);
        at.Add(block.Length);
        if (at[0] != 8 + header + 4 * count) return null;
        for (int k = 0; k < count; k++)
        {
            int size = at[k + 1] - at[k]; if (size < 28 || at[k] < 0 || at[k + 1] > block.Length) return null;
            var b = block.AsSpan(at[k], size);
            if (28 + 4 * (b[16] + b[17]) + 8 * b[18] + 4 * b[20] + 8 * b[21] + 16 * b[22] > size) return null;
        }
        return [.. Enumerable.Range(0, count).Select(k => block[at[k]..at[k + 1]])];
    }

    private static bool Named(IReadOnlyList<byte[]> sectors)
    {
        foreach (var (sector, at, _, triangle) in Read(sectors, later: true).Places)
            for (int slot = 0; slot < (triangle ? 3 : 4); slot++)
                foreach (var (word, shift, bits, _) in Parts(true, triangle, slot))
                    if ((BinaryPrimitives.ReadUInt32LittleEndian(sectors[sector].AsSpan(at + word)) >> shift & (1u << bits) - 1) != 0) return true;
        return false;
    }

    /// <summary>Where an edge's number is kept: (the word, its lowest bit there, how many bits, which bit of the number they start at).</summary>
    private static (int Word, int Shift, int Bits, int From)[] Parts(bool later, bool triangle, int slot) => (later, triangle, slot) switch
    {
        (false, _, 0) => [(8, 20, 12, 0)],
        (false, true, 1) or (false, false, 3) => [(12, 8, 12, 0)],
        (false, true, _) or (false, false, 2) => [(12, 20, 12, 0)],
        (false, false, _) => [(8, 8, 12, 0)],
        (true, _, 0) => [(8, 19, 13, 0)],
        (true, _, 1) => [(8, 6, 13, 0)],
        (true, true, _) => [(8, 0, 6, 0), (4, 1, 7, 6)],
        (true, false, 2) => [(8, 0, 6, 0), (12, 12, 7, 6)],
        _ => [(12, 19, 13, 0)],
    };

    private static ((int, int, int), (int, int, int)) Key((int, int, int) a, (int, int, int) b) => a.CompareTo(b) <= 0 ? (a, b) : (b, a);

    private static (List<Edge> Edges, List<(int Sector, int At, int Number, bool Triangle)> Places) Read(IReadOnlyList<byte[]> sectors, bool later)
    {
        var edges = new List<Edge>(); var places = new List<(int, int, int, bool)>();
        for (int s = 0; s < sectors.Count; s++)
        {
            var b = sectors[s]; uint U(int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
            int farVertices = b[16], farColours = b[17], farFaces = b[18], vertices = b[20], colours = b[21], faces = b[22];
            int x = (int)(U(8) >> 16), y = (int)(U(8) & 0xFFFF), z = (int)(U(12) >> 16), first = (int)(U(12) & 0xFFFF);
            int across = 1, up = 1; // (Spyro 2's heights go in steps of 2, or of a quarter with a flag: all counted in quarters there)
            if (later) { across = 4; up = (U(4) & Spyro2.Spyro2Sector.FineHeights) != 0 ? 1 : 8; x *= 4; y *= 4; z *= 4; }
            int corners = 28 + 4 * farVertices + 4 * farColours + 8 * farFaces, table = corners + 4 * vertices + 8 * colours;
            (int, int, int) Corner(uint k) { uint p = U(corners + 4 * (int)k); return (x + across * (int)(p >> 21), y + across * (int)(p >> 10 & 0x7FF), z + up * (int)(p & 0x3FF)); }
            for (int i = 0; i < faces; i++)
            {
                uint of = U(table + 16 * i); bool triangle = (of & 0xFF) == (of >> 8 & 0xFF);
                (int, int, int)[] c = triangle ? [Corner(of >> 24), Corner(of >> 16 & 0xFF), Corner(of & 0xFF)] : [Corner(of >> 24), Corner(of >> 16 & 0xFF), Corner(of >> 8 & 0xFF), Corner(of & 0xFF)];
                for (int k = 0; k < c.Length; k++) if (c[k] != c[(k + 1) % c.Length]) edges.Add(new(places.Count, k, c[k], c[(k + 1) % c.Length]));
                places.Add((s, table + 16 * i, first + i, triangle));
            }
        }
        return (edges, places);
    }

    /// <summary>For each face's edges, the face across (-1: none): the one with the same edge, on a shared edge of three or more
    /// the one that lies most like it; where no face has the whole edge, the one whose own edge runs along most of it.</summary>
    private static int[] Across(List<Edge> edges, int faces, bool later)
    {
        var across = new int[4 * faces]; Array.Fill(across, -1);
        var lies = new (double X, double Y, double Z)[faces];
        foreach (var e in edges)
        {
            var n = lies[e.Face]; // (the sum of its corners' cross products: its normal)
            lies[e.Face] = (n.X + (double)e.A.Y * e.B.Z - (double)e.A.Z * e.B.Y, n.Y + (double)e.A.Z * e.B.X - (double)e.A.X * e.B.Z, n.Z + (double)e.A.X * e.B.Y - (double)e.A.Y * e.B.X);
        }
        double Alike(int a, int b)
        {
            var (p, q) = (lies[a], lies[b]); double l = Math.Sqrt((p.X * p.X + p.Y * p.Y + p.Z * p.Z) * (q.X * q.X + q.Y * q.Y + q.Z * q.Z));
            return l <= 0 ? 0 : (p.X * q.X + p.Y * q.Y + p.Z * q.Z) / l;
        }
        var alone = new List<Edge>();
        foreach (var group in edges.GroupBy(e => Key(e.A, e.B)))
        {
            var list = group.ToList();
            foreach (var e in list)
            {
                int best = -1; double most = double.MinValue;
                foreach (var o in list) if (o.Face != e.Face && Alike(e.Face, o.Face) is var alike && alike > most) { most = alike; best = o.Face; }
                if (best >= 0) across[4 * e.Face + e.Slot] = best; else alone.Add(e);
            }
        }
        // A corner in the middle of a longer edge: the faces either side have different edges on one line.
        int Cell = later ? 1024 : 256; double close = later ? 4.8 : 1.2;
        var near = new Dictionary<(int, int), List<int>>();
        IEnumerable<(int, int)> Cells(Edge e)
        {
            for (int i = Math.Min(e.A.X, e.B.X) / Cell; i <= Math.Max(e.A.X, e.B.X) / Cell; i++)
                for (int j = Math.Min(e.A.Y, e.B.Y) / Cell; j <= Math.Max(e.A.Y, e.B.Y) / Cell; j++) yield return (i, j);
        }
        for (int k = 0; k < alone.Count; k++) foreach (var cell in Cells(alone[k])) (near.TryGetValue(cell, out var l) ? l : near[cell] = []).Add(k);
        for (int k = 0; k < alone.Count; k++)
        {
            var e = alone[k]; double dx = e.B.X - e.A.X, dy = e.B.Y - e.A.Y, dz = e.B.Z - e.A.Z, length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            double most = 0.1 * length; int best = -1;
            (double Along, double Off) On((int X, int Y, int Z) p)
            {
                double px = p.X - e.A.X, py = p.Y - e.A.Y, pz = p.Z - e.A.Z, t = (px * dx + py * dy + pz * dz) / length;
                return (t, Math.Sqrt(Math.Max(0, px * px + py * py + pz * pz - t * t)));
            }
            foreach (int m in Cells(e).SelectMany(c => near[c]).Distinct())
            {
                var o = alone[m]; if (o.Face == e.Face) continue;
                var (t, a) = On(o.A); if (a > close) continue;
                var (u, b) = On(o.B); if (b > close) continue;
                double both = Math.Min(length, Math.Max(t, u)) - Math.Max(0, Math.Min(t, u));
                if (both > most) { most = both; best = o.Face; }
            }
            if (best >= 0) across[4 * e.Face + e.Slot] = best;
        }
        return across;
    }
}
