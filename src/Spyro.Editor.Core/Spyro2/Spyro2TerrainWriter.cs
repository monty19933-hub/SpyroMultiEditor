using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A cell of the collision lookup (x, y, z in 256-unit steps).</summary>
public readonly record struct Spyro2Cell(int X, int Y, int Z);

/// <summary>What writing a level's ground edits came to.</summary>
public sealed record Spyro2TerrainWriteResult(byte[] Entry, int MemoryGrowth, int MovedVertices, int MovedFarVertices, int ResizedSectors,
    int PaintedFaces, int GroundFaces, int MovedTriangles, int AddedTriangles, int GroundTriangles, bool CellsRebuilt);

/// <summary>Writes a Spyro 2 level's ground edits (<see cref="Spyro2TerrainEdits"/>) into its data entry: sub-file 1
/// (<see cref="Spyro2TerrainFile"/>) is rewritten and sub-files 2 and 3 follow it (when sub-file 1 outgrows its stored
/// size they move by whole sectors, and the entry's table and its model registrations, entry offsets into sub-file 2,
/// move with them).
/// <list type="bullet">
/// <item>Moved near vertices are stored in their sector's packing (x and y whole units from the sector's origin, 0-2047;
/// z in the sector's height steps, 0-1023 steps). When a vertex leaves that range the sector's origin moves (by whole
/// steps, so every other vertex keeps its exact place) as long as the sector still spans no more than the packing
/// holds.</item>
/// <item>The sector's distant mesh follows: each far vertex lying on the near ground (within <see cref="OnFace"/> units)
/// moves as the near ground under it does (interpolated between the near face's corners).</item>
/// <item>The sector's bounding sphere (centre and 12-bit radius, which the game culls sectors with) grows to hold the
/// moved vertices.</item>
/// <item>Collision triangles follow the ground: each corner lying on a near face moves as that face's corners do (a
/// corner on a vertex exactly with it). A moved triangle is stored again lowest corner first (its winding, which tells
/// the game its solid side, kept); one that no longer fits the collision's packing (corners at most 255 units apart
/// across and in height) is cut into pieces, the extra pieces numbered after the level's triangles. The lookup cells
/// (256 units) are rebuilt for moved and added triangles; the others keep theirs.</item>
/// <item>A painted face gets the new texture number (its depth-bias bit kept).</item>
/// <item>A face's ground: the collision triangles lying on it get the water bit (<see cref="Spyro2Ground.Water"/>) or a
/// ground kind of the level's own. Kinds are bytes kept for the first triangles only (the game reads 0xFF, none, past
/// them; 0x8003DB6C), so the kind bytes are lengthened up to the last triangle given a kind, the triangles in between
/// getting 0xFF as before: no triangle is renumbered (the level's code and moving collision name triangles by number).
/// Water, sinking, burning and icy ground only in levels that have them (<see cref="Grounds"/>).</item>
/// </list>
/// Refused in plain words (<see cref="InvalidDataException"/>): edits naming sectors, vertices, faces, textures or kinds
/// the level does not have; a vertex outside the game's collision space (0-16,383 units) or a sector spread wider than its
/// packing holds; a sector grown past the game's 4,095-unit culling radius; more collision triangles than the lookup holds
/// (32,767); a ground change on a face Spyro never touches, or to a ground the level is not made with; growth past the
/// memory the level leaves free.</summary>
public static class Spyro2TerrainWriter
{
    /// <summary>How far (editor units) a collision corner or far vertex may lie from a near face and still count as on
    /// it: collision corners are whole units, near heights are steps of 2 (Shady Oasis's and Mystic Marsh's collision lies
    /// one unit above its drawn ground).</summary>
    public const float OnFace = 2.5f;
    public const int MaxTriangles = 0x7FFF, MaxRadius = 0xFFF, WorldMax = 16383, MaxKinds = 63;
    /// <summary>A collision triangle whose normal (twice its area, per axis, editor units) reaches this gets z bit 15.</summary>
    public const long HalveNormal = 16384;
    /// <summary>Bytes kept free below the drawing buffers after growth (as the object writer keeps).</summary>
    public const int MemoryMargin = Spyro2LevelWriter.MemoryMargin;

    /// <summary>The level's data entry with the ground edits written (the entry itself when there are none).
    /// <paramref name="memoryRoom"/>: the bytes the level may grow by in memory (null: not checked).</summary>
    public static Spyro2TerrainWriteResult Apply(Spyro2Level level, byte[] entry, Spyro2TerrainEdits? edits, int? memoryRoom)
    {
        if (edits is null || edits.IsEmpty) return new(entry, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);
        string name = level.Name;
        var subs = Spyro2LevelData.Subfile(entry, name);
        if (subs[1].Size == 0 || subs[2].Size == 0 || subs[3].Size == 0 || subs.Skip(4).Any(s => s.Size != 0) ||
            subs[2].Offset != subs[1].Offset + subs[1].Size || subs[3].Offset != subs[2].Offset + subs[2].Size || subs[3].Offset + subs[3].Size != entry.Length)
            throw new InvalidDataException($"{name}'s level file is not laid out as the game's.");
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        var file = Spyro2TerrainFile.Parse(terrain, name);
        var work = new Work(name, file);
        work.Edit(edits);
        byte[] rebuilt = file.Build();

        int growth = Spyro2Memory.Kept(rebuilt) - Spyro2Memory.Kept(terrain);
        if (memoryRoom is { } room && growth > room - MemoryMargin)
            throw new InvalidDataException($"{name} has no memory left for these ground changes: they need {growth:N0} more bytes and the level leaves {Math.Max(0, room - MemoryMargin):N0} free. " +
                "Giving ground kinds to fewer tiles, or to tiles near ones that already have a kind, needs less.");

        // Sub-file 1 keeps its stored size when the new data fits, else grows by whole sectors; 2 and 3 follow.
        // (The file keeps the release's zero padding after its last block; only the data up to its last non-zero byte
        // needs room.)
        int kept = Spyro2Memory.Kept(rebuilt);
        int size1 = Math.Max(subs[1].Size, (kept + 0x7FF) / 0x800 * 0x800);
        int shift = size1 - subs[1].Size;
        byte[] result = new byte[entry.Length + shift];
        entry.AsSpan(0, subs[1].Offset).CopyTo(result);
        rebuilt.AsSpan(0, Math.Min(rebuilt.Length, size1)).CopyTo(result.AsSpan(subs[1].Offset));
        entry.AsSpan(subs[2].Offset).CopyTo(result.AsSpan(subs[2].Offset + shift));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * 1 + 4), size1);
        for (int k = 2; k <= 3; k++) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * k), subs[k].Offset + shift);
        // The model registrations (64 words at 0x40) are offsets from the entry's start into sub-file 2: they move with it.
        for (int k = 0; k < Spyro2Models.Registrations && shift != 0; k++)
        {
            int at = Spyro2Models.RegistrationOffsets + 4 * k, offset = BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(at));
            if (offset == 0) break;
            if (offset >= subs[2].Offset) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), offset + shift);
        }
        return new(result, growth, work.MovedVertices, work.MovedFar, work.ResizedSectors, work.Painted, edits.Grounds.Count,
            work.MovedTriangles, work.AddedTriangles, work.GroundTriangles, work.CellsRebuilt);
    }

    /// <summary>The grounds a level can be given: its own kinds and solid ground always; water, sinking, burning and
    /// icy ground only where the release already has them. The game gives Spyro the matching moves (swimming, sinking,
    /// ...) only in levels made with that ground (their pieces of Spyro come with the level): in Glimmer, which has none,
    /// the game stops the moment Spyro enters water or sinking ground (seen in the emulator).</summary>
    public static IReadOnlyList<Spyro2Ground> Grounds(Spyro2TerrainFile file) =>
        [.. Enum.GetValues<Spyro2Ground>().Where(g => Unavailable("", file, g) is null)];

    /// <summary>Levels of the release with each ground, for the refusal (from the release's own collision and kinds).</summary>
    private static readonly Dictionary<Spyro2Ground, string> LevelsWith = new()
    {
        [Spyro2Ground.Water] = "Summer Forest, Idol Springs, Aquaria Towers, Sunny Beach, Autumn Plains, Winter Tundra, Mystic Marsh, Dragon Shores and the Ocean, Metro and Icy Speedways",
        [Spyro2Ground.Sink] = "Crystal Glacier, Scorch, Shady Oasis and Mystic Marsh",
        [Spyro2Ground.DeadlySink] = "Mystic Marsh",
        [Spyro2Ground.Hot] = "Crush's Dungeon, Skelos Badlands, Breeze Harbor, Magma Cone, Fracture Hills, Gulp's Overlook, Canyon Speedway and Ripto's Arena",
        [Spyro2Ground.Ice] = "Colossus, Winter Tundra and Metropolis",
    };

    /// <summary>Why a level cannot be given a ground (null: it can).</summary>
    internal static string? Unavailable(string name, Spyro2TerrainFile file, Spyro2Ground ground)
    {
        bool has = ground switch
        {
            Spyro2Ground.Solid => true,
            Spyro2Ground.LevelKind => file.Kinds.Count > 0,
            Spyro2Ground.Water => SwimmableWater(file.Collision) >= MinWaterArea,
            Spyro2Ground.Sink => file.Kinds.Any(k => k.Type == 0 && (k.Parameters.Count == 0 || k.Parameters[0] == 0)),
            Spyro2Ground.DeadlySink => file.Kinds.Any(k => k.Type == 0 && k.Parameters.Count > 0 && k.Parameters[0] != 0),
            Spyro2Ground.Hot => file.Kinds.Any(k => k.Type == 1),
            Spyro2Ground.Ice => file.Kinds.Any(k => k.Type == 4),
            _ => false,
        };
        if (has) return null;
        return ground switch
        {
            Spyro2Ground.Water => $"{name} has no water for Spyro to swim in. The game lets him swim only in levels made with water ({LevelsWith[ground]}); in other levels it stops the moment he enters water. Choose another ground for this tile.",
            Spyro2Ground.Sink => $"{name} has no sinking ground. The game sinks Spyro only in levels made with it ({LevelsWith[ground]}); in other levels it stops the moment he steps on it. Choose another ground for this tile.",
            Spyro2Ground.DeadlySink => $"{name} has no deadly sinking ground; only {LevelsWith[ground]} has it. Choose another ground for this tile.",
            Spyro2Ground.Hot => $"{name} has no burning ground. The game burns Spyro only in levels made with it ({LevelsWith[ground]}). Choose another ground for this tile.",
            Spyro2Ground.LevelKind => $"{name} has no ground kinds of its own.",
            _ => $"{name} has no ice. The game lets Spyro slide only in levels made with ice ({LevelsWith[ground]}); in other levels it stops the moment he steps on it. Choose another ground for this tile.",
        };
    }

    /// <summary>Flat collision with the water bit a level has (square editor units): Spyro's swimming water.</summary>
    internal const float MinWaterArea = 100_000;
    internal static float SwimmableWater(Spyro2Collision col)
    {
        float area = 0;
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, water) = col.Triangle(i);
            if (!water) continue;
            var n = Cross(Sub(b, a), Sub(c, a));
            float length = MathF.Sqrt(Dot(n, n));
            if (length > 0 && MathF.Abs(n.Z) / length > 0.99f) area += length / 2;
        }
        return area;
    }

    /// <summary>The near faces Spyro touches (sector, face): those a collision triangle's middle lies on, found in one
    /// pass over the level's collision (the view's quick way to tell ground from scenery).</summary>
    public static HashSet<(int Sector, int Face)> FacesWithGround(Spyro2TerrainFile file)
    {
        var geometry = new Geometry(file);
        var col = file.Collision;
        HashSet<(int, int)> result = [];
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, _) = col.Triangle(i);
            var m = new Vector3f((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
            if (geometry.Nearest(m) is { } n) result.Add((n.Facet.Sector, n.Facet.Face));
        }
        return result;
    }

    /// <summary>The collision triangles lying on near face <paramref name="face"/> of <paramref name="sector"/> (a face
    /// with none is scenery Spyro never touches).</summary>
    public static IReadOnlyList<int> TrianglesOn(Spyro2TerrainFile file, int sector, int face) => new Geometry(file).TrianglesOn(sector, face);

    // ------------------------------------------------------------------------------------------------------------------

    /// <summary>One sub-triangle of a near face (vertex numbers in its sector).</summary>
    private readonly record struct Facet(int Sector, int Face, int A, int B, int C);

    /// <summary>The release's near faces as triangles, indexed by place, to find the face a point lies on.</summary>
    private sealed class Geometry
    {
        public const int Cell = 128;
        public readonly Spyro2TerrainFile File;
        public readonly Vector3f[][] Near;
        public readonly List<Facet> Facets = [];
        public readonly Dictionary<(int, int), List<int>> Grid = [];
        public readonly Dictionary<(int, int), List<int>> ByFace = [];

        public Geometry(Spyro2TerrainFile file)
        {
            File = file;
            Near = [.. file.Sectors.Select(s => s.NearVertices.Select((_, v) => s.Near(v)).ToArray())];
            for (int s = 0; s < file.Sectors.Count; s++)
            {
                var sector = file.Sectors[s];
                for (int f = 0; f < sector.NearFaces.Length; f++)
                {
                    int[] v = sector.FaceVertices(f);
                    if (v.Any(k => k >= Near[s].Length)) continue;
                    // A triangle repeats its first corner; a quad is covered by both of its diagonals' triangles, so a point
                    // finds the face whichever way the game and the collision split it.
                    (int, int, int)[] tris = v[0] == v[1] ? [(v[1], v[2], v[3])] : [(v[0], v[1], v[2]), (v[0], v[2], v[3]), (v[0], v[1], v[3]), (v[1], v[2], v[3])];
                    foreach (var (a, b, c) in tris)
                    {
                        if (a == b || b == c || a == c || Area2(Near[s][a], Near[s][b], Near[s][c]) <= 1e-6f) continue;
                        int id = Facets.Count;
                        Facets.Add(new(s, f, a, b, c));
                        if (!ByFace.TryGetValue((s, f), out var list)) ByFace[(s, f)] = list = [];
                        list.Add(id);
                        var (lo, hi) = Box(Near[s][a], Near[s][b], Near[s][c]);
                        for (int gx = (int)MathF.Floor((lo.X - OnFace) / Cell); gx <= (int)MathF.Floor((hi.X + OnFace) / Cell); gx++)
                            for (int gy = (int)MathF.Floor((lo.Y - OnFace) / Cell); gy <= (int)MathF.Floor((hi.Y + OnFace) / Cell); gy++)
                            {
                                if (!Grid.TryGetValue((gx, gy), out var cell)) Grid[(gx, gy)] = cell = [];
                                cell.Add(id);
                            }
                    }
                }
            }
        }

        public (Vector3f A, Vector3f B, Vector3f C) Corners(Facet f) => (Near[f.Sector][f.A], Near[f.Sector][f.B], Near[f.Sector][f.C]);

        /// <summary>The facet nearest to <paramref name="p"/> within <see cref="OnFace"/> and the point's weights on its
        /// corners; null when the point lies on no near face.</summary>
        public (Facet Facet, float U, float V, float W)? Nearest(Vector3f p)
        {
            if (!Grid.TryGetValue(((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell)), out var cell)) return null;
            (Facet, float, float, float)? best = null;
            float bestDistance = OnFace * OnFace;
            foreach (int id in cell)
            {
                var f = Facets[id];
                var (a, b, c) = Corners(f);
                var (q, u, v, w) = ClosestOnTriangle(p, a, b, c);
                float d = Distance2(p, q);
                if (d <= bestDistance) { bestDistance = d; best = (f, u, v, w); }
            }
            return best;
        }

        public IReadOnlyList<int> TrianglesOn(int sector, int face)
        {
            if (!ByFace.TryGetValue((sector, face), out var facets)) return [];
            var col = File.Collision;
            var (lo, hi) = (new Vector3f(float.MaxValue, float.MaxValue, float.MaxValue), new Vector3f(float.MinValue, float.MinValue, float.MinValue));
            foreach (int id in facets) { var (a, b, c) = Corners(Facets[id]); var (l, h) = Box(a, b, c); lo = Min(lo, l); hi = Max(hi, h); }
            List<int> result = [];
            for (int i = 0; i < col.Count; i++)
            {
                var (a, b, c, _) = col.Triangle(i);
                var (l, h) = Box(a, b, c);
                if (h.X < lo.X - OnFace || l.X > hi.X + OnFace || h.Y < lo.Y - OnFace || l.Y > hi.Y + OnFace || h.Z < lo.Z - OnFace || l.Z > hi.Z + OnFace) continue;
                if (OnFaceOf(facets, a) && OnFaceOf(facets, b) && OnFaceOf(facets, c)) { result.Add(i); continue; }
                // A triangle spanning this face and a neighbour in the same plane: its middle on this face, its corners on
                // the face's plane.
                var m = new Vector3f((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
                if (OnFaceOf(facets, m) && OnPlane(facets[0], a) && OnPlane(facets[0], b) && OnPlane(facets[0], c) && Nearest(m) is { } n && n.Facet.Sector == sector && n.Facet.Face == face)
                    result.Add(i);
            }
            return result;
        }

        private bool OnFaceOf(List<int> facets, Vector3f p) => facets.Any(id => { var (a, b, c) = Corners(Facets[id]); return Distance2(p, ClosestOnTriangle(p, a, b, c).Q) <= OnFace * OnFace; });

        private bool OnPlane(int facet, Vector3f p)
        {
            var (a, b, c) = Corners(Facets[facet]);
            var n = Cross(Sub(b, a), Sub(c, a));
            float length = MathF.Sqrt(Dot(n, n));
            return length > 0 && MathF.Abs(Dot(n, Sub(p, a))) / length <= OnFace;
        }
    }

    /// <summary>One edit pass over a parsed terrain file.</summary>
    private sealed class Work(string name, Spyro2TerrainFile file)
    {
        public int MovedVertices, MovedFar, ResizedSectors, Painted, MovedTriangles, AddedTriangles, GroundTriangles;
        public bool CellsRebuilt;

        public void Edit(Spyro2TerrainEdits edits)
        {
            var sectors = file.Sectors;
            int textures = BinaryPrimitives.ReadInt32LittleEndian(file.TextureBlock.AsSpan(4));
            string Where(int s) => $"{name}'s ground (sector {s})";

            // Check every edit names something the level has.
            foreach (var m in edits.Vertices)
            {
                if (m.Sector < 0 || m.Sector >= sectors.Count) throw new InvalidDataException($"{name} has no ground sector {m.Sector} (it has {sectors.Count}).");
                if (m.Vertex < 0 || m.Vertex >= sectors[m.Sector].NearVertices.Length) throw new InvalidDataException($"{Where(m.Sector)} has no corner {m.Vertex}.");
                var p = m.Position;
                if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) throw new InvalidDataException($"A ground corner in {name} has no place.");
                if (p.X < 0 || p.Y < 0 || p.Z < 0 || p.X > WorldMax || p.Y > WorldMax || p.Z > WorldMax)
                    throw new InvalidDataException($"A ground corner of {name} would be outside the level: the game keeps ground from 0 to {WorldMax:N0} units across and in height (it would be at {p.X:0}, {p.Y:0}, {p.Z:0}).");
            }
            foreach (var p in edits.Paints)
            {
                CheckFace(p.Sector, p.Face);
                if (p.Texture < 0 || p.Texture >= textures) throw new InvalidDataException($"{name} has {textures} textures (0-{textures - 1}); texture {p.Texture} is not one of them.");
            }
            foreach (var g in edits.Grounds)
            {
                CheckFace(g.Sector, g.Face);
                if (g.Ground == Spyro2Ground.LevelKind && (g.LevelKind is not int k || k < 0 || k >= file.Kinds.Count))
                    throw new InvalidDataException($"{name} has {file.Kinds.Count} ground kinds of its own; kind {g.LevelKind} is not one of them.");
                if (Spyro2TerrainWriter.Unavailable(name, file, g.Ground) is { } why) throw new InvalidDataException(why);
            }

            var geometry = new Geometry(file);
            // The triangles each ground edit names, found on the release's geometry before anything moves.
            var groundSets = edits.Grounds.Select(g => geometry.TrianglesOn(g.Sector, g.Face).ToList()).ToList();

            // 1. Near vertices: new places in the sectors' steps.
            var moved = new Dictionary<(int, int), Vector3f>();
            foreach (var m in edits.Vertices)
            {
                var sector = sectors[m.Sector];
                var old = geometry.Near[m.Sector][m.Vertex];
                float step = sector.HeightStep;
                var to = new Vector3f(Rnd(m.Position.X), Rnd(m.Position.Y), sector.OriginZ + step * Rnd((m.Position.Z - sector.OriginZ) / step));
                if (to != old) moved[(m.Sector, m.Vertex)] = to;
            }
            MovedVertices = moved.Count;
            Vector3f Delta(int s, int v) => moved.TryGetValue((s, v), out var to) ? Sub(to, geometry.Near[s][v]) : default;

            // The region where anything moves: the faces touching a moved vertex.
            var movedFacets = geometry.Facets.Where(f => moved.ContainsKey((f.Sector, f.A)) || moved.ContainsKey((f.Sector, f.B)) || moved.ContainsKey((f.Sector, f.C))).ToList();
            var lo = new Vector3f(float.MaxValue, float.MaxValue, float.MaxValue); var hi = new Vector3f(float.MinValue, float.MinValue, float.MinValue);
            foreach (var f in movedFacets) { var (a, b, c) = geometry.Corners(f); var (l, h) = Box(a, b, c); lo = Min(lo, l); hi = Max(hi, h); }
            bool InRegion(Vector3f p) => movedFacets.Count > 0 && p.X >= lo.X - OnFace && p.X <= hi.X + OnFace && p.Y >= lo.Y - OnFace && p.Y <= hi.Y + OnFace && p.Z >= lo.Z - OnFace && p.Z <= hi.Z + OnFace;
            // How a point on the near ground moves.
            Vector3f? Follow(Vector3f p)
            {
                if (!InRegion(p) || geometry.Nearest(p) is not { } n) return null;
                var f = n.Facet;
                var d = Add(Add(Scale(Delta(f.Sector, f.A), n.U), Scale(Delta(f.Sector, f.B), n.V)), Scale(Delta(f.Sector, f.C), n.W));
                return d == default ? null : Add(p, d);
            }

            // 2. Sectors: near and far vertices re-packed, the bounding sphere grown.
            for (int s = 0; s < sectors.Count; s++)
            {
                var sector = sectors[s];
                var near = geometry.Near[s].Select((p, v) => moved.TryGetValue((s, v), out var to) ? to : p).ToArray();
                bool nearChanged = near.Where((p, v) => moved.ContainsKey((s, v))).Any();
                var far = sector.FarVertices.Select((_, v) => sector.Far(v)).ToArray();
                bool farChanged = false;
                for (int v = 0; v < far.Length; v++)
                    if (Follow(far[v]) is { } to)
                    {
                        float step = sector.HeightStep;
                        var q = new Vector3f(Rnd(to.X), Rnd(to.Y), sector.OriginZ + step * Rnd((to.Z - sector.OriginZ) / step));
                        if (q != far[v]) { far[v] = q; farChanged = true; MovedFar++; }
                    }
                if (!nearChanged && !farChanged) continue;
                Repack(sector, near, far, s);
            }

            // 3. Paints.
            foreach (var p in edits.Paints)
            {
                byte[] face = sectors[p.Sector].NearFaces[p.Face];
                byte texture = (byte)((face[12] & 0x80) | p.Texture);
                if (face[12] != texture) { face[12] = texture; Painted++; }
            }

            // 4. Collision: triangles on moved ground follow it.
            var col = file.Collision;
            int count = col.Count;
            var changed = new HashSet<int>();
            List<uint> extra = [];
            List<int> extraSource = [];
            for (int i = 0; i < count && movedFacets.Count > 0; i++)
            {
                var (a, b, c, _) = col.Triangle(i);
                if (!InRegion(a) && !InRegion(b) && !InRegion(c)) continue;
                var na = Follow(a); var nb = Follow(b); var nc = Follow(c);
                if (na is null && nb is null && nc is null) continue;
                Vector3f R(Vector3f p) => new(Rnd(p.X), Rnd(p.Y), Rnd(p.Z));
                var (pa, pb, pc) = (R(na ?? a), R(nb ?? b), R(nc ?? c));
                if (pa == a && pb == b && pc == c) continue;
                foreach (var p in new[] { pa, pb, pc })
                    if (p.X < 0 || p.Y < 0 || p.Z < 0 || p.X > WorldMax || p.Y > WorldMax || p.Z > WorldMax)
                        throw new InvalidDataException($"{name}'s moved ground would take its collision outside the game's space (0-{WorldMax:N0} units).");
                uint flags = col.Triangles[3 * i + 2] & 0xC000;
                var pieces = Pieces(pa, pb, pc, 0);
                if (Encode(pieces[0].A, pieces[0].B, pieces[0].C, flags) is not { } first) throw new InvalidOperationException("A collision piece does not fit.");
                (col.Triangles[3 * i], col.Triangles[3 * i + 1], col.Triangles[3 * i + 2]) = first;
                changed.Add(i);
                MovedTriangles++;
                foreach (var piece in pieces.Skip(1))
                {
                    var (x, y, z) = Encode(piece.A, piece.B, piece.C, flags) ?? throw new InvalidOperationException("A collision piece does not fit.");
                    extra.AddRange([x, y, z]); extraSource.Add(i);
                }
            }
            if (extra.Count > 0)
            {
                if (count + extraSource.Count > MaxTriangles)
                    throw new InvalidDataException($"{name}'s moved ground needs {count + extraSource.Count:N0} collision triangles; the game's lookup holds {MaxTriangles:N0}. Make the slopes gentler (a collision triangle's corners can be at most 255 units apart).");
                col.Triangles = [.. col.Triangles, .. extra];
                AddedTriangles = extraSource.Count;
                // Pieces of a triangle with a kind byte or a sector byte get the same.
                for (int k = 0; k < extraSource.Count; k++)
                {
                    int src = extraSource[k], index = count + k;
                    if (src < col.Kinds.Length && col.Kinds[src] != Spyro2Collision.NoKind) SetKindByte(col, index, col.Kinds[src]);
                    if (src < col.SectorBytes.Length)
                    {
                        if (index >= col.SectorBytes.Length) { var sb = col.SectorBytes; Array.Resize(ref sb, index + 1); for (int j = col.SectorBytes.Length; j < index; j++) sb[j] = Spyro2Collision.NoSector; col.SectorBytes = sb; }
                        col.SectorBytes[index] = col.SectorBytes[src];
                    }
                }
            }

            // 5. Ground of faces (decided on the release's geometry, so a face keeps its triangles however it moved).
            for (int e = 0; e < edits.Grounds.Count; e++)
            {
                var g = edits.Grounds[e];
                var on = groundSets[e];
                // Pieces cut from a triangle on the face are on it too.
                for (int k = 0; k < extraSource.Count; k++) if (on.Contains(extraSource[k])) on.Add(count + k);
                if (on.Count == 0)
                    throw new InvalidDataException($"The tile in {name} (sector {g.Sector}, face {g.Face}) is scenery Spyro never stands on or touches, so its ground cannot be changed; only its look can.");
                int? kind = g.Ground switch
                {
                    Spyro2Ground.Solid or Spyro2Ground.Water => null,
                    Spyro2Ground.LevelKind => g.LevelKind,
                    _ => KindFor(g.Ground),
                };
                foreach (int i in on)
                {
                    ref uint z = ref col.Triangles[3 * i + 2];
                    z = g.Ground == Spyro2Ground.Water ? z | 0x4000u : z & ~0x4000u;
                    if (kind is int k) SetKindByte(col, i, (byte)((i < col.Kinds.Length ? col.Kinds[i] & 0xC0 : 0xC0) | k));
                    else if (i < col.Kinds.Length) col.Kinds[i] = (byte)(col.Kinds[i] | 0x3F);
                    GroundTriangles++;
                }
            }

            // 6. The lookup cells, for moved and added triangles.
            if (changed.Count > 0 || extra.Count > 0)
            {
                RebuildCells(col, changed, count);
                CellsRebuilt = true;
            }
        }

        private void CheckFace(int sector, int face)
        {
            if (sector < 0 || sector >= file.Sectors.Count) throw new InvalidDataException($"{name} has no ground sector {sector} (it has {file.Sectors.Count}).");
            if (face < 0 || face >= file.Sectors[sector].NearFaces.Length) throw new InvalidDataException($"{name}'s ground (sector {sector}) has no face {face}.");
        }

        /// <summary>The level's own kind record for a standard ground (sink: type 0 with a first parameter of 0; deadly
        /// sink: type 0 with another; hot: type 1; ice: type 4). <see cref="Unavailable"/> has refused grounds the level
        /// lacks, so a kind is never added to the list (adding one made the game stop in the emulator).</summary>
        private int KindFor(Spyro2Ground ground)
        {
            int found = file.Kinds.FindIndex(k => ground switch
            {
                Spyro2Ground.Sink => k.Type == 0 && (k.Parameters.Count == 0 || k.Parameters[0] == 0),
                Spyro2Ground.DeadlySink => k.Type == 0 && k.Parameters.Count > 0 && k.Parameters[0] != 0,
                Spyro2Ground.Hot => k.Type == 1,
                Spyro2Ground.Ice => k.Type == 4,
                _ => false,
            });
            return found >= 0 ? found : throw new InvalidDataException(Unavailable(name, file, ground) ?? $"{name} has no such ground.");
        }

        private static void SetKindByte(Spyro2Collision col, int index, byte value)
        {
            if (index >= col.Kinds.Length)
            {
                var kinds = col.Kinds; int old = kinds.Length;
                Array.Resize(ref kinds, index + 1);
                for (int j = old; j < index; j++) kinds[j] = Spyro2Collision.NoKind;
                col.Kinds = kinds;
            }
            col.Kinds[index] = value;
        }

        /// <summary>Packs a sector's near and far vertices again (moving its origin by whole steps when needed) and grows
        /// its bounding sphere to hold them.</summary>
        private void Repack(Spyro2Sector sector, Vector3f[] near, Vector3f[] far, int s)
        {
            float step = sector.HeightStep;
            int unit = step >= 1 ? (int)step : 1;
            var all = near.Concat(far).ToList();
            float minX = all.Min(p => p.X), minY = all.Min(p => p.Y), minZ = all.Min(p => p.Z), maxX = all.Max(p => p.X), maxY = all.Max(p => p.Y), maxZ = all.Max(p => p.Z);
            int ox = Math.Min(sector.OriginX, (int)minX), oy = Math.Min(sector.OriginY, (int)minY), oz = sector.OriginZ;
            if (minZ < oz) oz -= (int)Math.Ceiling((oz - minZ) / unit) * unit;
            string where = $"{name}'s ground (sector {s})";
            if (ox < 0 || oy < 0 || oz < 0) throw new InvalidDataException($"{where} would reach below the level's edge.");
            if (maxX - ox > 2047 || maxY - oy > 2047)
                throw new InvalidDataException($"{where} would spread over {Math.Max(maxX - ox, maxY - oy):N0} units; the game stores a piece of ground within 2,047 units across. Move the corners less far.");
            if ((maxZ - oz) / step > 1023)
                throw new InvalidDataException(step < 1
                    ? $"{where} would rise {maxZ - minZ:0.##} units from its lowest corner to its highest; this piece of ground stores its heights in quarter units, within {1023 * step:0.##} units. Raise or lower it less."
                    : $"{where} would rise {maxZ - minZ:N0} units from its lowest corner to its highest; the game stores a piece of ground within {1023 * step:N0} units of height. Raise or lower it less.");
            if (ox != sector.OriginX || oy != sector.OriginY || oz != sector.OriginZ) ResizedSectors++;
            uint Pack(Vector3f p)
            {
                int dx = (int)(p.X - ox), dy = (int)(p.Y - oy), dz = (int)Rnd((p.Z - oz) / step);
                return (uint)((dx << 21) | (dy << 10) | dz);
            }
            sector.OriginX = ox; sector.OriginY = oy; sector.OriginZ = oz;
            sector.NearVertices = [.. near.Select(Pack)];
            sector.FarVertices = [.. far.Select(Pack)];

            // The bounding sphere: kept when it still holds every vertex, else grown (each vertex outside moves the
            // centre towards it just enough, Ritter's way).
            var centre = new Vector3f(sector.CentreX, sector.CentreY, sector.CentreZ);
            float radius = sector.Radius;
            bool grew = false;
            foreach (var p in all)
            {
                float d = MathF.Sqrt(Distance2(p, centre));
                if (d <= radius) continue;
                float r = (radius + d) / 2;
                centre = Add(centre, Scale(Sub(p, centre), (r - radius) / d));
                radius = r; grew = true;
            }
            if (!grew) return;
            var c = new Vector3f(Rnd(centre.X), Rnd(centre.Y), Rnd(centre.Z));
            int rr = (int)MathF.Ceiling(all.Max(p => MathF.Sqrt(Distance2(p, c))));
            if (rr > MaxRadius) throw new InvalidDataException($"{name}'s ground (sector {s}) would reach {rr:N0} units from its middle; the game draws a piece of ground only up to {MaxRadius:N0}. Move the corners less far.");
            sector.CentreX = (int)c.X; sector.CentreY = (int)c.Y; sector.CentreZ = (int)c.Z; sector.Radius = rr;
        }

        /// <summary>Rebuilds the lookup: unchanged triangles keep their cells, moved and added ones are filed in every
        /// 256-unit cell their box (one unit wider each way) touches.</summary>
        private static void RebuildCells(Spyro2Collision col, HashSet<int> changed, int releaseCount)
        {
            var cells = new Dictionary<NativeCollisionCell, SortedSet<int>>();
            foreach (var (cell, list) in DecodeCells(col.Tree, col.Cells, releaseCount))
                foreach (int t in list)
                    if (!changed.Contains(t)) Add(cell, t);
            for (int i = 0; i < col.Count; i++)
            {
                if (i < releaseCount && !changed.Contains(i)) continue;
                var (a, b, c, _) = col.Triangle(i);
                var (lo, hi) = Box(a, b, c);
                for (int z = Cell(lo.Z - 1); z <= Cell(hi.Z + 1); z++)
                    for (int y = Cell(lo.Y - 1); y <= Cell(hi.Y + 1); y++)
                        for (int x = Cell(lo.X - 1); x <= Cell(hi.X + 1); x++) Add(new(x, y, z), i);
            }
            var index = NativeCollisionIndexCodec.Create(cells.Select(p => new KeyValuePair<NativeCollisionCell, IReadOnlyList<int>>(p.Key, [.. p.Value.Reverse()])), col.Count);
            col.Tree = index.CopyTree();
            col.Cells = index.CopyBlocks();
            if (col.Tree.Length > 0xFFFF || col.Cells.Length / 2 >= 0xFFFF) throw new InvalidDataException("The level's collision lookup would be larger than the game can address.");
            void Add(NativeCollisionCell cell, int t) { if (!cells.TryGetValue(cell, out var set)) cells[cell] = set = []; set.Add(t); }
            static int Cell(float v) => Math.Max(0, (int)MathF.Floor(v) / Spyro2Collision.CellUnits);
        }
    }

    /// <summary>The collision lookup's cells (256-unit x, y, z cell numbers) and the triangles filed in each.</summary>
    public static IReadOnlyList<(Spyro2Cell Cell, List<int> Triangles)> CellLists(Spyro2Collision collision) =>
        [.. DecodeCells(collision.Tree, collision.Cells, collision.Count).Select(c => (new Spyro2Cell(c.Cell.X, c.Cell.Y, c.Cell.Z), c.Triangles))];

    /// <summary>The cells of a stored lookup and the triangles filed in each (in stored order, repeats dropped).</summary>
    internal static List<(NativeCollisionCell Cell, List<int> Triangles)> DecodeCells(byte[] tree, byte[] blocks, int triangles)
    {
        int W(byte[] b, int at) => at >= 0 && at + 2 <= b.Length ? BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at)) : throw new InvalidDataException("The level's collision lookup is damaged.");
        List<(NativeCollisionCell, List<int>)> result = [];
        int zLength = W(tree, 0);
        for (int z = 0; z < zLength; z++)
        {
            int yAt = W(tree, 2 * (z + 1));
            if (yAt == 0xFFFF) continue;
            int yLength = W(tree, yAt);
            for (int y = 0; y < yLength; y++)
            {
                int xAt = W(tree, yAt + 2 * (y + 1));
                if (xAt == 0xFFFF) continue;
                int xLength = W(tree, xAt);
                for (int x = 0; x < xLength; x++)
                {
                    int g = W(tree, xAt + 2 * (x + 1));
                    if (g == 0xFFFF) continue;
                    List<int> list = [];
                    for (int k = g; ; k++)
                    {
                        int word = W(blocks, 2 * k);
                        if (k > g && (word & 0x8000) != 0) break;
                        int t = word & 0x7FFF;
                        if (t >= triangles) throw new InvalidDataException("The level's collision lookup names a triangle it does not have.");
                        if (!list.Contains(t)) list.Add(t);
                    }
                    result.Add((new(x, y, z), list));
                }
            }
        }
        return result;
    }

    /// <summary>A triangle in the collision's packing: the lowest corner first (turned round, never mirrored, so its
    /// solid side stays), x and y within -256..255 of it, z within 0..255 above it; null when it does not fit.</summary>
    internal static (uint X, uint Y, uint Z)? Encode(Vector3f a, Vector3f b, Vector3f c, uint flags)
    {
        if (b.Z < a.Z && b.Z <= c.Z) (a, b, c) = (b, c, a);
        else if (c.Z < a.Z && c.Z < b.Z) (a, b, c) = (c, a, b);
        int x0 = (int)a.X, y0 = (int)a.Y, z0 = (int)a.Z;
        int bx = (int)b.X - x0, by = (int)b.Y - y0, bz = (int)b.Z - z0, cx = (int)c.X - x0, cy = (int)c.Y - y0, cz = (int)c.Z - z0;
        if (x0 is < 0 or > WorldMax || y0 is < 0 or > WorldMax || z0 is < 0 or > WorldMax) return null;
        if (bx is < -256 or > 255 || by is < -256 or > 255 || cx is < -256 or > 255 || cy is < -256 or > 255 || bz is < 0 or > 255 || cz is < 0 or > 255) return null;
        // z bit 15: the collision code halves the triangle's sides before working out its normal (0x8003E614); the
        // release sets it on its large triangles. Without it a large steep one overflows the code's arithmetic and the
        // game stops (seen in the emulator), so it is set wherever a normal component reaches 16,384.
        long nx = (long)by * cz - (long)bz * cy, ny = (long)bz * cx - (long)bx * cz, nz = (long)bx * cy - (long)by * cx;
        if (Math.Max(Math.Abs(nx), Math.Max(Math.Abs(ny), Math.Abs(nz))) >= HalveNormal) flags |= 0x8000;
        return ((uint)x0 | ((uint)bx & 511) << 14 | ((uint)cx & 511) << 23, (uint)y0 | ((uint)by & 511) << 14 | ((uint)cy & 511) << 23,
            (uint)z0 | (flags & 0xC000) | (uint)bz << 16 | (uint)cz << 24);
    }

    /// <summary>A triangle cut into pieces (halving its sides) until each fits the collision's packing; the first piece
    /// keeps the corner order's sense.</summary>
    internal static List<(Vector3f A, Vector3f B, Vector3f C)> Pieces(Vector3f a, Vector3f b, Vector3f c, int depth)
    {
        if (Encode(a, b, c, 0) is not null) return [(a, b, c)];
        if (depth >= 5) throw new InvalidDataException("A moved piece of ground is too steep or too large for the game's collision.");
        Vector3f M(Vector3f p, Vector3f q) => new(Rnd((p.X + q.X) / 2), Rnd((p.Y + q.Y) / 2), Rnd((p.Z + q.Z) / 2));
        var (ab, bc, ca) = (M(a, b), M(b, c), M(c, a));
        List<(Vector3f, Vector3f, Vector3f)> result = [];
        foreach (var (p, q, r) in new[] { (a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca) })
            if (Area2(p, q, r) > 0) result.AddRange(Pieces(p, q, r, depth + 1));
        return result;
    }

    // ---- small vector helpers ----
    /// <summary>Rounding to the nearest whole number, halves away from zero (a corner dragged 21 units up from a step of 2
    /// lands on 22).</summary>
    private static float Rnd(float v) => MathF.Round(v, MidpointRounding.AwayFromZero);
    internal static Vector3f Add(Vector3f a, Vector3f b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vector3f Sub(Vector3f a, Vector3f b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    internal static Vector3f Scale(Vector3f a, float k) => new(a.X * k, a.Y * k, a.Z * k);
    public static float Dot(Vector3f a, Vector3f b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static Vector3f Cross(Vector3f a, Vector3f b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    internal static float Distance2(Vector3f a, Vector3f b) { var d = Sub(a, b); return Dot(d, d); }
    private static float Area2(Vector3f a, Vector3f b, Vector3f c) { var n = Cross(Sub(b, a), Sub(c, a)); return Dot(n, n); }
    private static Vector3f Min(Vector3f a, Vector3f b) => new(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y), MathF.Min(a.Z, b.Z));
    private static Vector3f Max(Vector3f a, Vector3f b) => new(MathF.Max(a.X, b.X), MathF.Max(a.Y, b.Y), MathF.Max(a.Z, b.Z));
    private static (Vector3f Lo, Vector3f Hi) Box(Vector3f a, Vector3f b, Vector3f c) => (Min(Min(a, b), c), Max(Max(a, b), c));

    /// <summary>The point of triangle abc nearest to p and its weights on a, b and c (Ericson, Real-Time Collision
    /// Detection, 5.1.5).</summary>
    internal static (Vector3f Q, float U, float V, float W) ClosestOnTriangle(Vector3f p, Vector3f a, Vector3f b, Vector3f c)
    {
        var ab = Sub(b, a); var ac = Sub(c, a); var ap = Sub(p, a);
        float d1 = Dot(ab, ap), d2 = Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return (a, 1, 0, 0);
        var bp = Sub(p, b);
        float d3 = Dot(ab, bp), d4 = Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return (b, 0, 1, 0);
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) { float v = d1 / (d1 - d3); return (Add(a, Scale(ab, v)), 1 - v, v, 0); }
        var cp = Sub(p, c);
        float d5 = Dot(ab, cp), d6 = Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return (c, 0, 0, 1);
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) { float w = d2 / (d2 - d6); return (Add(a, Scale(ac, w)), 1 - w, 0, w); }
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { float w = (d4 - d3) / (d4 - d3 + (d5 - d6)); return (Add(b, Scale(Sub(c, b), w)), 0, 1 - w, w); }
        float denom = 1 / (va + vb + vc);
        float vv = vb * denom, ww = vc * denom;
        return (Add(Add(a, Scale(ab, vv)), Scale(ac, ww)), 1 - vv - ww, vv, ww);
    }
}
