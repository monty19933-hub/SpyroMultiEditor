using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Spyro2ScatterSmoke;

/// <summary>A made-up Spyro 2 level entry (no disc): one textured sector, a collision block built from given triangles
/// (as the game packs them: the lowest corner first, the others within 255 units), and an object file with given
/// objects, their own data (block 9) and a fix-up list (every record's own data, and the pointers inside it).</summary>
internal static class Synthetic
{
    internal sealed class W
    {
        private readonly MemoryStream _s = new();
        public W I(params int[] words) { foreach (int x in words) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, x); _s.Write(b); } return this; }
        public W U(params uint[] words) { foreach (uint x in words) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, x); _s.Write(b); } return this; }
        public W H(params int[] halves) { foreach (int x in halves) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)x); _s.Write(b); } return this; }
        public W B(params byte[] bytes) { _s.Write(bytes); return this; }
        public W Pad(int n) { _s.Write(new byte[n]); return this; }
        public byte[] Bytes => _s.ToArray();
        public int Length => (int)_s.Length;
    }

    private static byte[] Block(byte[] body) => new W().I(4 + body.Length).B(body).Bytes;

    /// <summary>An object: class, place (editor units), gem value (255: none), and its own data as words (null: none),
    /// with the indices of the words that point inside its own data (to the word given by the pointer's value, an index).</summary>
    internal sealed record Obj(int Class, Vector3f At, int Value = 255, int[]? Own = null, (int Word, int Target)[]? Pointers = null);

    /// <summary>A collision triangle (editor units) and whether it is water.</summary>
    internal readonly record struct Tri(Vector3f A, Vector3f B, Vector3f C, bool Water = false);

    /// <summary>A flat floor of squares (each two triangles of at most 250 units a side).</summary>
    internal static IEnumerable<Tri> Floor(float x0, float y0, float x1, float y1, float z, bool water = false)
    {
        for (float x = x0; x < x1; x += 250)
            for (float y = y0; y < y1; y += 250)
            {
                float xa = Math.Min(x + 250, x1), ya = Math.Min(y + 250, y1);
                yield return new(new(x, y, z), new(xa, ya, z), new(xa, y, z), water);
                yield return new(new(x, y, z), new(x, ya, z), new(xa, ya, z), water);
            }
    }

    /// <summary>An upright wall from (x0, y0) to (x1, y1), from <paramref name="lo"/> to <paramref name="hi"/> (pieces of
    /// at most 250 units across, at most 250 high).</summary>
    internal static IEnumerable<Tri> Wall(float x0, float y0, float x1, float y1, float lo, float hi)
    {
        float length = MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        int n = Math.Max(1, (int)MathF.Ceiling(length / 250));
        for (int k = 0; k < n; k++)
        {
            float ax = x0 + (x1 - x0) * k / n, ay = y0 + (y1 - y0) * k / n, bx = x0 + (x1 - x0) * (k + 1) / n, by = y0 + (y1 - y0) * (k + 1) / n;
            yield return new(new(ax, ay, lo), new(bx, by, lo), new(bx, by, hi));
            yield return new(new(ax, ay, lo), new(bx, by, hi), new(ax, ay, hi));
        }
    }

    internal static byte[] Entry(IReadOnlyList<Tri> triangles, IReadOnlyList<Obj> objects, Vector3f start)
    {
        // Two textures; one sector (a floor square and an upright face), as the compiler smoke's level.
        var textures = new W().I(2);
        textures.B(0, 0, 0, 0, 31, 31, 0x08, 0).B(0, 0, 0, 0, 31, 31, 0x08, 0).B(0, 0, 0, 0, 15, 15, 0x08, 0).B(16, 0, 0, 0, 31, 15, 0x08, 0).B(0, 16, 0, 0, 15, 31, 0x08, 0).B(16, 16, 0, 0, 31, 31, 0x08, 0);
        textures.B(32, 0, 0, 0, 63, 31, 0x08, 0).B(32, 0, 0, 0, 63, 31, 0x08, 0).B(32, 0, 0, 0, 47, 15, 0x08, 0).B(48, 0, 0, 0, 63, 15, 0x08, 0).B(32, 16, 0, 0, 47, 31, 0x08, 0).B(48, 16, 0, 0, 63, 31, 0x08, 0);
        var s = new W();
        s.H(1100, 1100, 300, 500, 1000, 1000, 1, 500);
        s.B(3, 1, 1, 0, 6, 1, 2, 3 + 1 + 2).U(0xFFFFFFFF);
        s.U(0, (uint)(200 << 21), (uint)(200 << 10)).B(90, 90, 90, 0).U((uint)(0 << 10 | 1 << 17 | 2 << 24 | 0 << 3), 0);
        s.U(0, (uint)(200 << 21), (uint)(200 << 21 | 200 << 10), (uint)(200 << 10), 50, (uint)(200 << 21 | 50));
        s.B(128, 128, 128, 0).B(100, 100, 100, 0);
        s.B(0, 1, 2, 3).B(0, 0, 0, 0).U(0).B(0, 0).H(0);
        s.B(1, 0, 4, 5).B(0, 0, 0, 0).U(0).B(1, 0).H(0);
        var sectors = new W().I(4).I(1).I(12).B(s.Bytes);
        var kinds = new W().I(1).I(8).I(8);
        // Collision triangles: the lowest corner first (heights of the others are unsigned offsets above it).
        var tris = new W();
        foreach (var t0 in triangles)
        {
            var pts = new[] { t0.A, t0.B, t0.C };
            int low = Array.IndexOf(pts, pts.MinBy(p => p.Z));
            var (a, b, c) = (pts[low], pts[(low + 1) % 3], pts[(low + 2) % 3]);
            int x0 = (int)a.X, y0 = (int)a.Y, z0 = (int)a.Z;
            tris.U((uint)x0 | ((uint)((int)b.X - x0) & 511) << 14 | ((uint)((int)c.X - x0) & 511) << 23,
                (uint)y0 | ((uint)((int)b.Y - y0) & 511) << 14 | ((uint)((int)c.Y - y0) & 511) << 23,
                (uint)z0 | (t0.Water ? 0x4000u : 0) | (uint)((int)b.Z - z0) << 16 | (uint)((int)c.Z - z0) << 24);
        }
        // A lookup with one empty segment (the reader does not walk it; the game is never given this level).
        var tw = new W().H(1, 0xFFFF, 0);
        byte[] tree = tw.Bytes, blocks = new W().H(0x8000, 0).Bytes;
        int treeAt = 0x24, cellsAt = treeAt + tree.Length, trisAt = cellsAt + blocks.Length, kindsAt = trisAt + 12 * triangles.Count;
        var col = new W().I(triangles.Count, 0, triangles.Count, treeAt, cellsAt, trisAt, kindsAt, kindsAt, 0).B(tree).B(blocks).B(tris.Bytes);
        var sky = new W().U(0x00302010).I(1).I(12).Pad(12).B(1, 1).Pad(2).B(0, 0, 0, 0).U(0).U(0);
        var terrain = new W().B(Block(textures.Bytes)).B(Block(sectors.Bytes)).I(8).U(0xFFFFFFFF).I(4).B(Block(kinds.Bytes))
            .B(Block(new W().I(0x10, 0x14, 0, 0x0080C0C0, 0, 0).Bytes)).I(0x100, 0x100, 0x500).B(Block(col.Bytes)).B(Block(sky.Bytes)).I(0x0A0B0C0D);

        // Sub-file 3: the start, blocks 0-7 empty, block 8 the objects (and room for 4 more), block 9 their own data.
        var logic = new W().I((int)(start.X * 16), (int)(start.Y * 16), (int)(start.Z * 16)).B(0, 0, 64, 0).Pad(0x2C - 16);
        for (int b = 0; b < 8; b++) logic.I(8, 0);
        int block8At = logic.Length, recordsAt = block8At + 8, block8Length = 8 + Spyro2Object.RecordBytes * (objects.Count + 4);
        int block9At = block8At + block8Length, ownAt = block9At + 4;
        var own = new W();
        var ownStart = new int[objects.Count];
        List<int> fixups = [];
        for (int i = 0; i < objects.Count; i++)
        {
            ownStart[i] = objects[i].Own is null ? 0 : ownAt + own.Length;
            if (objects[i].Own is { } words)
            {
                int[] copy = (int[])words.Clone();
                foreach (var (word, target) in objects[i].Pointers ?? []) { copy[word] = ownStart[i] + 4 * target; fixups.Add(ownStart[i] + 4 * word); }
                own.I(copy);
            }
        }
        if (own.Length == 0) own.I(0);
        var objectsBlock = new W().I(block8Length, objects.Count);
        for (int i = 0; i < objects.Count; i++)
        {
            var o = objects[i];
            byte[] r = new byte[Spyro2Object.RecordBytes];
            BinaryPrimitives.WriteInt32LittleEndian(r, ownStart[i]);
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), (int)MathF.Round(o.At.X * 16)); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), (int)MathF.Round(o.At.Y * 16)); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), (int)MathF.Round(o.At.Z * 16));
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)o.Class); r[0x50] = (byte)o.Value;
            r[0x3B] = (byte)(Spyro2Classes.IsGemHolder(o.Class) ? 125 : 127);
            if (ownStart[i] != 0) fixups.Add(recordsAt + i * Spyro2Object.RecordBytes);
            objectsBlock.B(r);
        }
        objectsBlock.Pad(Spyro2Object.RecordBytes * 4);
        logic.B(objectsBlock.Bytes).I(4 + own.Length).B(own.Bytes).I(8, 0);
        fixups.Sort();
        logic.I(fixups.Count).I([.. fixups]).I(0);
        var models = new W().I(0).I(1).Pad(0x3C).I(-1);
        byte[] vram = new byte[0x80000];
        byte[][] subs = [vram, terrain.Bytes, models.Bytes, logic.Bytes];
        var entry = new W();
        int at = 0x800;
        for (int k = 0; k < subs.Length; k++)
        {
            // The object file is the last part and keeps its own size (the writer wants it to end the entry).
            int size = k == 3 ? subs[k].Length : (subs[k].Length + 0x7FF) & ~0x7FF;
            entry.I(at, size); at += size;
        }
        entry.Pad(0x40 - entry.Length);
        int modelsAt = 0x800 + ((subs[0].Length + 0x7FF) & ~0x7FF) + ((subs[1].Length + 0x7FF) & ~0x7FF);
        entry.I(modelsAt, modelsAt + 4, modelsAt + models.Length - 4).Pad(0x140 - 0x40 - 12).H(0, 201, 0);
        entry.Pad(0x800 - entry.Length);
        for (int k = 0; k < subs.Length; k++) { entry.B(subs[k]); if (k < 3) entry.Pad(((subs[k].Length + 0x7FF) & ~0x7FF) - subs[k].Length); }
        return entry.Bytes;
    }
}
