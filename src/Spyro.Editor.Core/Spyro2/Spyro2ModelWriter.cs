using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A texture on a face of a model being written: the page and flags bytes as Spyro 2 stores them (page x/64
/// in bits 0-3 of the level's texture memory, y/256 in bit 4, 8-bit texels in bit 7; flags bit 0 = 15-bit texels), the
/// palette word (GPU clut) and each corner's place on the page.</summary>
public sealed record Spyro2FaceTexture(byte Page, byte Flags, ushort Clut, (byte U, byte V)[] Uv);

/// <summary>A triangle of a model being written: three vertices in the order Spyro 2's renderer keeps as the front
/// (the order <see cref="Spyro2Models"/> reads back: counter-clockwise seen from outside, model axes), their colours,
/// whether both sides are drawn, and its texture.</summary>
public sealed record Spyro2ModelFace(int[] Vertices, (byte R, byte G, byte B)[] Colours, bool TwoSided, Spyro2FaceTexture? Texture)
{
    public bool SkipFar { get; init; }
    /// <summary>How much nearer than it is it counts when the faces are put in order (-4 to 3).</summary>
    public int Nearer { get; init; }
}

/// <summary>One animation of a model being written: per frame every vertex (model units: world units, x forward, y, z
/// down), how many ticks the frame lasts (1-15: the game's frame-length nibble, the second word's bits 9-12) and the
/// model's sound slot the frame plays (-1 none).</summary>
public sealed record Spyro2ModelAnimation(IReadOnlyList<(int X, int Y, int Z)[]> Frames, IReadOnlyList<int> Durations, IReadOnlyList<int> Sounds)
{
    /// <summary>When set, the animation draws the faces in other colours (its own colour tables): each colour of the
    /// faces is passed through this (a gem's five colours are five animations of one shape).</summary>
    public Func<(byte R, byte G, byte B), (byte R, byte G, byte B)>? Recolour { get; init; }
}

/// <summary>A model to write: its animations (all with the same vertices), the faces every animation draws, the 16
/// sound-slot bytes and a collision capsule (radius, low and high centres, world units up from the origin; null: none).</summary>
public sealed record Spyro2ModelSpec(IReadOnlyList<Spyro2ModelAnimation> Animations, IReadOnlyList<Spyro2ModelFace> Faces, byte[] SoundSlots,
    (int Radius, int Low, int High)? Capsule)
{
    /// <summary>The far copies' corner colours (three per face, in order; null: the faces' own).</summary>
    public IReadOnlyList<(byte R, byte G, byte B)>? FarColours { get; init; }
    /// <summary>Point both drawing modes at the same faces and colour tables. Spyro 2 also draws textured far faces
    /// in stock models such as Shady Oasis's wizard. Used for compact objective scenes where a second list costs RAM.</summary>
    internal bool ShareNearFaces { get; init; }
    internal bool PackQuads { get; init; }
    /// <summary>Pack vertices for the renderer alone, where no game logic reads packed world points.</summary>
    internal bool CompactVertices { get; init; }
    /// <summary>The finest allowed vertex grid, as a power of two in world units.</summary>
    internal int MinimumVertexShift { get; init; }
    /// <summary>The collision block's last word, as the kind whose code the object runs has it (vases, baskets and jars 0;
    /// creatures 2 or 4).</summary>
    public int CollisionFlags { get; init; } = 2;
}

/// <summary>Writes Spyro 2: Ripto's Rage! (USA) animated object models — the layout the game's own creatures, Sparx and
/// Zoe use, read back exactly by <see cref="Spyro2Models"/>:
/// <list type="bullet">
/// <item>header: animation count, 16 sound slots, +0x14 the collision block (+0x18…+0x30: further blocks a frame may
/// switch to, none here), +0x34 the end of the model's data, +0x38 the data block, +0x3C one header per animation;</item>
/// <item>animation header: frame count, colour count, the scale shift (vertices x 2^n), 2, vertex count, the far count
/// (<see cref="FarVertices"/>), 2, the view radius (about the furthest point / 48), then (from
/// the data block) the per-vertex base steps, the near faces, their colours, the far faces and theirs, and the vertex
/// stream (one base table and one stream for the whole model: a frame shown by several animations is stored once); then
/// two words per frame: where its vertices start in the stream (halfwords; bits 16-24: where its step bytes start; bit
/// 25: the first vertex is coded in full), and its timing (bits 0-8 a running count, 9-12 its length, 13-15 the
/// collision block, 16-23 the sound slot, 24-31 its furthest point / 16);</item>
/// <item>faces: a byte length, then per face the corner bytes (a triangle repeats its first), a word with three 7-bit
/// colour numbers (bits 10, 17, 24), bit 3 for both sides and bit 31 for a texture, then 12 texture bytes (u v of the
/// three corners, palette, page, flags);</item>
/// <item>vertices: each one relative to the one before: a base step per vertex (x 11 bits, y 11, z/2 10, packed as the
/// game adds them) and per frame either a step byte (one of the executable's 128 steps added to the base), a 16-bit
/// delta added to it, or the position in full (two halfwords), whichever is the smallest that lands within a few units of
/// the wanted point (<see cref="LookTolerance"/>, <see cref="DeltaTolerance"/>);</item>
/// <item>collision: the capsule the game's own creatures carry (count 1, kind 3, radius, low and high centres twice,
/// radius, flags as <see cref="Spyro2ModelSpec.CollisionFlags"/>), its first word the top / 32 + 1.</item>
/// </list>
/// By default the far faces repeat the near ones without textures (each coloured with its texture's average).</summary>
public static class Spyro2ModelWriter
{
    /// <summary>Stored coordinates stay within this many units (the model is stored at a larger scale step otherwise).</summary>
    public const int StoredLimit = 1000;
    public const int MaxColours = 128, MaxVertices = 255;

    private static int S32(uint v) => unchecked((int)v);
    private static (int X, int Y, int Z) Unpack(uint t) => (S32(t) >> 21, -(S32(t << 11) >> 21), -(S32(t << 22) >> 21));

    /// <summary>The executable's 128 vertex steps (see <see cref="Spyro2Models.ShiftTable"/>). <paramref name="frameRadiusUnit"/>:
    /// the units of each frame's furthest point (16 for Spyro 2; Year of the Dragon's flame test reads it as 8, measured: a
    /// creature written with 16 is never hit).</summary>
    public static byte[] Write(Spyro2ModelSpec spec, uint[] steps, int frameRadiusUnit = 16)
    {
        byte[] original = WriteOrdered(spec, steps, frameRadiusUnit);
        if (!spec.CompactVertices) return original;
        byte[] compact = WriteOrdered(OrderByMotion(spec), steps, frameRadiusUnit);
        return compact.Length < original.Length ? compact : original;
    }

    private static Spyro2ModelSpec OrderByMotion(Spyro2ModelSpec spec)
    {
        var poses = spec.Animations.SelectMany(a => a.Frames).Distinct().ToArray();
        var used = spec.Faces.SelectMany(f => f.Vertices).Distinct().Order().ToList();
        var order = new List<int>(used.Count);
        int previous = used[0];
        while (used.Count > 0)
        {
            // The encoder predicts a vertex from its neighbour. Keep vertices that move together close.
            int next = used.MinBy(index =>
            {
                var a = poses[0][previous];
                var b = poses[0][index];
                int dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
                return poses.Sum(p => (long)Math.Abs((p[index].X - p[previous].X) - dx)
                    + Math.Abs((p[index].Y - p[previous].Y) - dy) + Math.Abs((p[index].Z - p[previous].Z) - dz));
            });
            order.Add(next);
            used.Remove(next);
            previous = next;
        }
        var remap = order.Select((old, index) => (old, index)).ToDictionary(pair => pair.old, pair => pair.index);
        var frames = poses.ToDictionary(f => f, f => order.Select(i => f[i]).ToArray());
        return spec with
        {
            Faces = spec.Faces.Select(f => f with { Vertices = f.Vertices.Select(i => remap[i]).ToArray() }).ToArray(),
            Animations = spec.Animations.Select(a => a with { Frames = a.Frames.Select(f => frames[f]).ToArray() }).ToArray(),
        };
    }

    private static byte[] WriteOrdered(Spyro2ModelSpec spec, uint[] steps, int frameRadiusUnit)
    {
        var farColours = spec.FarColours;
        if (steps.Length != 128) throw new ArgumentException("The step table has 128 entries.", nameof(steps));
        var anims = spec.Animations;
        if (anims.Count is < 1 or > 64) throw new InvalidDataException("A Spyro 2 model has 1 to 64 animations.");
        int vertexCount = anims[0].Frames[0].Length;
        if (vertexCount is < 1 or > MaxVertices) throw new InvalidDataException($"The model has {vertexCount} vertices; Spyro 2 objects allow {MaxVertices}.");
        if (anims.Any(a => a.Frames.Count is < 1 or > 255 || a.Frames.Any(f => f.Length != vertexCount) || a.Durations.Count != a.Frames.Count || a.Sounds.Count != a.Frames.Count))
            throw new InvalidDataException("The model's animations disagree on their vertices or frames.");
        if (spec.Faces.Count == 0 || spec.Faces.Any(f => f.Vertices.Length != 3 || f.Vertices.Any(v => v < 0 || v >= vertexCount) || f.Colours.Length != 3))
            throw new InvalidDataException("The model has a face outside its vertices.");

        // Colours.
        List<(byte, byte, byte)> near = [], far = [];
        int Index(List<(byte, byte, byte)> list, (byte, byte, byte) c)
        {
            int i = list.IndexOf(c);
            if (i >= 0) return i;
            if (list.Count >= MaxColours) throw new InvalidDataException($"The model uses more than {MaxColours} colours (reduce them first).");
            list.Add(c); return list.Count - 1;
        }
        using var nearFaces = new MemoryStream();
        using var farFaces = new MemoryStream();
        static void Word(Stream s, uint w) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, w); s.Write(b); }
        for (int k = 0; k < spec.Faces.Count; k++)
        {
            var f = spec.Faces[k];
            // Read back as A = i1 (colour c0, texture slot 2), B = i2 (c1, slot 1), C = i3 (c2, slot 0); i0 = i1 marks a triangle.
            var (a, b, c) = (f.Vertices[0], f.Vertices[1], f.Vertices[2]);
            uint idx = (uint)(a | a << 8 | b << 16 | c << 24);
            int ca = Index(near, f.Colours[0]), cb = Index(near, f.Colours[1]), cc = Index(near, f.Colours[2]);
            uint e = (uint)(ca << 10 | cb << 17 | cc << 24) | (f.TwoSided ? 8u : 0u) | (uint)f.Nearer & 7;
            if (f.Texture is { } t)
            {
                Word(nearFaces, idx); Word(nearFaces, e | 0x80000000u);
                byte[] field = new byte[12];
                field[0] = t.Uv[2].U; field[1] = t.Uv[2].V;
                BinaryPrimitives.WriteUInt16LittleEndian(field.AsSpan(2), t.Clut);
                field[4] = t.Uv[1].U; field[5] = t.Uv[1].V;
                field[6] = t.Page; field[7] = t.Flags;
                field[8] = t.Uv[0].U; field[9] = t.Uv[0].V;
                field[10] = t.Uv[0].U; field[11] = t.Uv[0].V;
                nearFaces.Write(field);
            }
            else { Word(nearFaces, idx); Word(nearFaces, e); }
            if (spec.ShareNearFaces) continue;
            // The additive effect has no meaningful opaque counterpart in the far face list.
            if (f.SkipFar) continue;
            var fc = farColours is null ? f.Colours : [farColours[3 * k], farColours[3 * k + 1], farColours[3 * k + 2]];
            int fa = Index(far, fc[0]), fb = Index(far, fc[1]), fd = Index(far, fc[2]);
            Word(farFaces, idx); Word(farFaces, (uint)(fa << 10 | fb << 17 | fd << 24) | (f.TwoSided ? 8u : 0u) | (uint)f.Nearer & 7);
        }
        int colourCount = Math.Max(near.Count, far.Count);
        byte[] nearCommands = nearFaces.ToArray(), farCommands = farFaces.ToArray();
        if (spec.PackQuads)
        {
            nearCommands = Spyro2QuadPacking.Pack(nearCommands, anims);
            farCommands = Spyro2QuadPacking.Pack(farCommands, anims);
        }
        if (nearCommands.Length > 0xFFFF || farCommands.Length > 0xFFFF)
            throw new InvalidDataException("The model has more faces than a Spyro 2 face list holds.");

        // Scale: every stored coordinate within the limit.
        var all = anims.SelectMany(a => a.Frames).SelectMany(f => f).ToList();
        int extent = all.Max(v => Math.Max(Math.Abs(v.X), Math.Max(Math.Abs(v.Y), Math.Abs(v.Z))));
        int minimumShift = spec.MinimumVertexShift;
        if (minimumShift is < 0 or > 3) throw new InvalidDataException("The model's vertex grid is outside the game's scale shifts.");
        int shift = Enumerable.Range(minimumShift, 4 - minimumShift).FirstOrDefault(n => extent >> n <= StoredLimit, -1);
        if (shift < 0) throw new InvalidDataException("The model is too large for a Spyro 2 object.");

        // Data block.
        var data = new List<byte>();
        void Align4() { while (data.Count % 4 != 0) data.Add(0); }
        void Put32(uint w) { data.Add((byte)w); data.Add((byte)(w >> 8)); data.Add((byte)(w >> 16)); data.Add((byte)(w >> 24)); }
        // The loader treats a zero far-face offset as absent. Give a shared list a nonzero offset for both render paths.
        if (spec.ShareNearFaces) Put32(0);
        int nearAt = data.Count; Put32((uint)nearCommands.Length); data.AddRange(nearCommands);
        int farAt = nearAt;
        if (!spec.ShareNearFaces)
        {
            farAt = data.Count;
            Put32((uint)farCommands.Length);
            data.AddRange(farCommands);
        }
        int nearColoursAt = data.Count;
        for (int i = 0; i < colourCount; i++) { var c = i < near.Count ? near[i] : near[^1]; data.AddRange([c.Item1, c.Item2, c.Item3, 0]); }
        int farColoursAt = nearColoursAt;
        if (!spec.ShareNearFaces)
        {
            farColoursAt = data.Count;
            for (int i = 0; i < colourCount; i++) { var c = i < far.Count ? far[i] : far.LastOrDefault(); data.AddRange([c.Item1, c.Item2, c.Item3, 0]); }
        }
        var animColours = new List<(int Near, int Far)>();
        var tinted = new Dictionary<object, (int, int)>(ReferenceEqualityComparer.Instance);
        foreach (var anim in anims)
        {
            if (anim.Recolour is not { } recolour) { animColours.Add((nearColoursAt, farColoursAt)); continue; }
            // (Poses that share a tint share its colours.)
            if (tinted.TryGetValue(recolour, out var had)) { animColours.Add(had); continue; }
            int n0 = data.Count;
            for (int i = 0; i < colourCount; i++) { var c = recolour(i < near.Count ? near[i] : near[^1]); data.AddRange([c.R, c.G, c.B, 0]); }
            int f0 = n0;
            if (!spec.ShareNearFaces)
            {
                f0 = data.Count;
                for (int i = 0; i < colourCount; i++) { var c = recolour(i < far.Count ? far[i] : far.LastOrDefault()); data.AddRange([c.R, c.G, c.B, 0]); }
            }
            animColours.Add(tinted[recolour] = (n0, f0));
        }
        // Vertices: one base-step table and one stream for the whole model; each distinct frame (the same frame array
        // shown by several animations, a pose held for several frames) is stored once and every animation names it.
        var distinct = new List<(int X, int Y, int Z)[]>();
        var seen = new Dictionary<(int, int, int)[], int>(ReferenceEqualityComparer.Instance);
        foreach (var f in anims.SelectMany(a => a.Frames)) if (!seen.ContainsKey(f)) { seen[f] = distinct.Count; distinct.Add(f); }
        var stored = distinct.Select(f => f.Select(v => (X: Round(v.X, shift), Y: Round(v.Y, shift), Z: Round(v.Z, shift))).ToArray()).ToList();
        // Base steps: each vertex's typical step from the one before over the frames (the median on each axis), so most
        // frames need only a step byte or a short delta on top.
        uint[] bases = new uint[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            int Median(Func<(int X, int Y, int Z)[], int> axis)
            {
                var v = stored.Select(axis).Order().ToList();
                return v[v.Count / 2];
            }
            int ii = i;
            int dx = Math.Clamp(Median(f => f[ii].X - (ii == 0 ? 0 : f[ii - 1].X)), -1024, 1023);
            int dy = Math.Clamp(Median(f => f[ii].Y - (ii == 0 ? 0 : f[ii - 1].Y)), -1023, 1024);
            int dz = Math.Clamp(Median(f => f[ii].Z - (ii == 0 ? 0 : f[ii - 1].Z)), -1022, 1024);
            bases[i] = (uint)((dx & 0x7FF) << 21 | ((-dy) & 0x7FF) << 10 | ((-dz) >> 1 & 0x3FF));
        }
        Align4();
        int baseAt = data.Count;
        foreach (uint w in bases) Put32(w);
        int streamAt = data.Count;
        var stream = new List<byte>();
        var frameWord = new uint[stored.Count];
        for (int f = 0; f < stored.Count; f++)
        {
            var (halfwords, looks, firstExplicit) = EncodeFrame(stored[f], bases, steps, spec.CompactVertices ? 0 : PointVertices);
            // Each frame starts on a whole word (PointVertices).
            while (stream.Count % 4 != 0) stream.Add(0);
            int offset = stream.Count / 2;
            if (offset > 0xFFFF || halfwords.Count > 511) throw new InvalidDataException("The model's animations are too long for a Spyro 2 vertex stream.");
            foreach (ushort h in halfwords) { stream.Add((byte)h); stream.Add((byte)(h >> 8)); }
            stream.AddRange(looks);
            frameWord[f] = (uint)offset | (uint)halfwords.Count << 16 | (firstExplicit ? 1u << 25 : 0) | 0xFC000000u;
        }
        data.AddRange(stream);
        var animInfo = new List<(int Base, int Stream, List<(uint W0, uint W1)> Frames, double Reach)>();
        foreach (var anim in anims)
        {
            List<(uint, uint)> frames = [];
            int running = 0;
            double reach = 0;
            for (int f = 0; f < anim.Frames.Count; f++)
            {
                int duration = Math.Clamp(anim.Durations[f], 1, 15);
                double frameReach = anim.Frames[f].Max(v => Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z));
                int frameRadius = Math.Clamp((int)Math.Ceiling(frameReach / frameRadiusUnit), 1, 255);
                reach = Math.Max(reach, frameReach);
                int sound = anim.Sounds[f] is >= 0 and < 16 ? anim.Sounds[f] : 0xFF;
                uint w1 = (uint)(running & 0x1FF) | (uint)duration << 9 | (uint)sound << 16 | (uint)frameRadius << 24;
                running += (duration + 1) / 2;
                frames.Add((frameWord[seen[anim.Frames[f]]], w1));
            }
            animInfo.Add((baseAt, streamAt, frames, reach));
        }
        Align4();

        // Header and animation headers.
        int headerBytes = 0x3C + 4 * anims.Count;
        int cursor = headerBytes;
        int[] animAt = new int[anims.Count];
        for (int a = 0; a < anims.Count; a++) { animAt[a] = cursor; cursor += 0x24 + 8 * anims[a].Frames.Count; }
        int dataAt = (cursor + 3) & ~3;
        int collisionAt = dataAt + data.Count;
        byte[] collision = spec.Capsule is { } cap ? Capsule(cap, spec.CollisionFlags) : [];
        byte[] model = new byte[collisionAt + collision.Length];
        BinaryPrimitives.WriteInt32LittleEndian(model, anims.Count);
        if (spec.SoundSlots.Length != 16) throw new ArgumentException("16 sound slots.", nameof(spec));
        spec.SoundSlots.CopyTo(model, 4);
        if (collision.Length > 0) BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(0x14), collisionAt);
        BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(0x34), collisionAt);
        BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(0x38), dataAt);
        for (int a = 0; a < anims.Count; a++)
        {
            int h = animAt[a];
            var info = animInfo[a];
            BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(0x3C + 4 * a), h);
            model[h] = (byte)anims[a].Frames.Count;
            model[h + 1] = (byte)colourCount;
            model[h + 2] = (byte)shift;
            model[h + 3] = 2;
            model[h + 4] = (byte)vertexCount;
            model[h + 5] = (byte)FarVertices(spec.Faces);
            model[h + 6] = 2;
            // The game's own models carry about their furthest point / 64 here (the view test's radius); a little more is kept.
            model[h + 7] = (byte)Math.Clamp((int)Math.Ceiling(info.Reach / 48) + 1, 1, 255);
            BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(h + 0x0C), info.Base);
            BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(h + 0x10), nearAt);
            BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(h + 0x14), animColours[a].Near);
            BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(h + 0x18), farAt);
            BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(h + 0x1C), animColours[a].Far);
            BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(h + 0x20), info.Stream);
            for (int f = 0; f < info.Frames.Count; f++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(model.AsSpan(h + 0x24 + 8 * f), info.Frames[f].W0);
                BinaryPrimitives.WriteUInt32LittleEndian(model.AsSpan(h + 0x28 + 8 * f), info.Frames[f].W1);
            }
        }
        data.ToArray().CopyTo(model, dataAt);
        collision.CopyTo(model, collisionAt);
        return model;
    }

    /// <summary>Combines two single-animation, collision-free models. Each animation keeps its own geometry,
    /// colour tables, vertex stream and frame count.</summary>
    internal static byte[] AddAnimation(byte[] first, byte[] second)
    {
        static int Read(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
        static void Write(byte[] b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);
        foreach (byte[] model in new[] { first, second })
            if (Read(model, 0) != 1 || Read(model, 0x14) != 0 || Read(model, 0x34) != model.Length)
                throw new InvalidDataException("An objective animation requires a single model without a collision block.");

        int oldHeader1 = Read(first, 0x3C), oldHeader2 = Read(second, 0x3C);
        int oldData1 = Read(first, 0x38), oldData2 = Read(second, 0x38);
        int head1 = 0x44, head2 = head1 + oldData1 - oldHeader1, data = head2 + oldData2 - oldHeader2;
        int firstDataLength = first.Length - oldData1;
        byte[] both = new byte[data + firstDataLength + second.Length - oldData2];
        first.AsSpan(0, 0x3C).CopyTo(both);
        Write(both, 0, 2);
        Write(both, 0x34, both.Length);
        Write(both, 0x38, data);
        Write(both, 0x3C, head1);
        Write(both, 0x40, head2);
        first.AsSpan(oldHeader1, oldData1 - oldHeader1).CopyTo(both.AsSpan(head1));
        second.AsSpan(oldHeader2, oldData2 - oldHeader2).CopyTo(both.AsSpan(head2));
        first.AsSpan(oldData1).CopyTo(both.AsSpan(data));
        second.AsSpan(oldData2).CopyTo(both.AsSpan(data + firstDataLength));
        for (int field = 0x0C; field <= 0x20; field += 4)
            Write(both, head2 + field, Read(both, head2 + field) + firstDataLength);
        return both;
    }

    /// <summary>The far count (an animation header's sixth byte): a model seen from far off is drawn from its first this-many
    /// vertices only (Year of the Dragon USA Rev 1 0x80031220 picks it over the vertex count; Spyro 2 the same), so its far
    /// faces must use no vertex past them. Measured on every animated model of both games' own levels (7,682 animations): no
    /// far face uses a vertex at or past the far count, and 154 animations count past 128 (Sunny Villa's 129, Cloud Spires'
    /// 176, Spyro 2's Dragon Shores 152). The far faces written here repeat the near ones, so the count covers every vertex
    /// they use. (It was capped at 128: a model of more vertices, as Spyro the Dragon's small gnorc with 147, then drew its
    /// far faces from vertices the game had not placed that frame; their stale depths put a face past the end of the game's
    /// depth-sorting table, the game stored a link through a depth value taken for an address, and Year of the Dragon froze
    /// as Sunny Villa loaded, seen in the emulator 2026-11-29.)</summary>
    public static int FarVertices(IReadOnlyList<Spyro2ModelFace> faces) => faces.Count == 0 ? 0 : faces.Max(f => f.Vertices.Max()) + 1;

    /// <summary>The highest vertex the far faces of each animation of a written model use and its far count, by animation
    /// (for checks: the game needs Highest &lt; FarCount).</summary>
    public static IReadOnlyList<(int Highest, int FarCount)> FarFaceUse(byte[] model)
    {
        int count = BinaryPrimitives.ReadInt32LittleEndian(model), data = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(0x38));
        List<(int, int)> result = [];
        for (int a = 0; a < count; a++)
        {
            int h = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(0x3C + 4 * a));
            int p = data + BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(h + 0x18));
            int end = p + 4 + BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(p)), highest = -1;
            for (p += 4; p < end;)
            {
                uint idx = BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(p)), e = BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(p + 4));
                highest = Math.Max(highest, (int)Math.Max(Math.Max(idx & 0xFF, idx >> 8 & 0xFF), Math.Max(idx >> 16 & 0xFF, idx >> 24)));
                p += (e >> 31) != 0 ? 20 : 8;
            }
            result.Add((highest, model[h + 5]));
        }
        return result;
    }

    private static int Round(int v, int shift) => shift == 0 ? v : (int)Math.Round(v / (double)(1 << shift), MidpointRounding.AwayFromZero);

    /// <summary>The capsule block (see the class summary).</summary>
    public static byte[] Capsule((int Radius, int Low, int High) c, int flags = 2)
    {
        byte[] b = new byte[24];
        int r = Math.Clamp(c.Radius, 16, 0x7FFF), lo = Math.Clamp(Math.Min(c.Low, c.High), -0x7FFF, 0x7FFF), hi = Math.Clamp(Math.Max(c.Low, c.High), -0x7FFF, 0x7FFF);
        BinaryPrimitives.WriteInt32LittleEndian(b, Math.Max(1, (hi + r) / 32 + 1));
        b[4] = 1; b[5] = 3;
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(6), (ushort)r);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(8), (short)lo);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(10), (short)hi);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(12), (short)lo);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(14), (short)hi);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(16), r);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(20), flags);
        return b;
    }

    // 16-bit deltas (bit 1 clear) by what they add: x = d >> 9, y = -(d << 21 >> 25), z = -((d << 26 >> 27) << 2).
    private static readonly Lazy<Dictionary<(int, int, int), ushort>> Deltas = new(() =>
    {
        Dictionary<(int, int, int), ushort> map = [];
        for (int u = 0; u < 0x10000; u += 4)
        {
            int d = (short)u;
            var key = (d >> 9, -((d << 21) >> 25), -(((d << 26) >> 27) << 2));
            map.TryAdd(key, (ushort)u);
        }
        return map;
    });

    /// <summary>One frame's vertices (stored units) as the game decodes them (<see cref="Spyro2Models"/>): the explicit
    /// halfwords in order, then the step bytes, and whether the first vertex is explicit.</summary>
    /// <summary>The vertices every frame keeps in full at its start, one word each, the frame starting on a whole word: the
    /// games' creatures read points of their own models there (USA Rev 1 0x80055FA4(object, k, out): the k-th word of the
    /// frame's vertex stream, as a packed position, blended with the next frame's; 371 of the 560 calls in the levels' code
    /// read the first, 91 the second, 32 the third, 10 the fourth, a few up to the twentieth). A creature of another game doing
    /// such a creature's job read them from a frame that started half a word in: the load faulted on the odd address and the
    /// game stopped (seen in the emulator, 2026-11-29: Charmed Ridge with Spyro the Dragon's dockworkers doing its cat
    /// witches' job froze as it loaded). The first four are its own vertices; a farther one reads whatever follows, as a whole word.</summary>
    public const int PointVertices = 4;

    internal static (List<ushort> Halfwords, List<byte> Looks, bool FirstExplicit) EncodeFrame((int X, int Y, int Z)[] target, uint[] bases, uint[] steps,
        int pointVertices = PointVertices)
    {
        int n = target.Length;
        var kind = new int[n];          // 0 look byte, 1 delta, 2 absolute
        var values = new int[n];        // look index, or the delta, or (d | e << 16)
        int x = 0, y = 0, z = 0;
        var deltas = Deltas.Value;
        for (int i = 0; i < n; i++)
        {
            var (tx, ty, tz) = target[i];
            uint p = bases[i];
            // A step byte: the base plus one of the table's steps (not for the first vertices: in full, PointVertices).
            int best = -1, bestErr = int.MaxValue;
            for (int k = 0; k < 128 && i >= pointVertices; k++)
            {
                var (dx, dy, dz) = Unpack(unchecked(steps[k] + p));
                int err = Math.Max(Math.Abs(x + dx - tx), Math.Max(Math.Abs(y + dy - ty), Math.Abs(z + dz - tz)));
                if (err < bestErr) { bestErr = err; best = k; }
            }
            if (bestErr <= LookTolerance)
            {
                var (dx, dy, dz) = Unpack(unchecked(steps[best] + p));
                kind[i] = 0; values[i] = best; x += dx; y += dy; z += dz; continue;
            }
            // A delta from the base.
            var (bx, by, bz) = Unpack(p);
            int rx = tx - x - bx, ry = ty - y - by, rz = tz - z - bz;
            ushort? found = null; (int, int, int) got = default;
            foreach (var (ox, oy, oz) in i < pointVertices ? Array.Empty<(int, int, int)>() : Neighbours)
            {
                if (deltas.TryGetValue((rx + ox, ry + oy, rz + oz), out ushort d)) { found = d; got = (rx + ox, ry + oy, rz + oz); break; }
            }
            if (found is { } dd)
            {
                kind[i] = 1; values[i] = dd; x += got.Item1 + bx; y += got.Item2 + by; z += got.Item3 + bz; continue;
            }
            // In full: z = (d & 0xFFC) << 20 >> 20; y = (e << 26 >> 21) | ((d & 0xF000) >> 11); x = e >> 5.
            int ax = Math.Clamp(tx, -1024, 1023), ay = Math.Clamp(ty, -1024, 1022), az = Math.Clamp(tz, -2048, 2044);
            int d0 = (az & 0xFFC) | (ay >> 1 & 0xF) << 12 | 2;
            int e0 = (ax & 0x7FF) << 5 | (ay >> 5 & 0x3F);
            // x's low bit is y's sign bit (bit 5 of e): keep y right, move x by one unit when they disagree.
            int ySign = ay < 0 ? 1 : 0;
            e0 = (e0 & ~0x20) | ySign << 5;
            var (fx, fy, fz) = DecodeAbsolute((short)d0, (short)e0);
            kind[i] = 2; values[i] = (d0 & 0xFFFF) | (e0 & 0xFFFF) << 16; x = fx; y = fy; z = fz;
        }
        List<ushort> half = []; List<byte> looks = [];
        for (int i = 0; i < n; i++)
        {
            bool nextExplicit = i + 1 < n && kind[i + 1] != 0;
            switch (kind[i])
            {
                case 0: looks.Add((byte)(values[i] << 1 | (nextExplicit ? 1 : 0))); break;
                case 1: half.Add((ushort)(values[i] | (nextExplicit ? 1 : 0))); break;
                default: half.Add((ushort)((values[i] & 0xFFFF) | (nextExplicit ? 1 : 0))); half.Add((ushort)(values[i] >> 16)); break;
            }
        }
        return (half, looks, kind[0] != 0);
    }

    /// <summary>How far (stored units, each axis) a step byte or a 16-bit delta may land from the wanted point: the
    /// steps are 6 units apart and a delta's height moves in 8s, so a few units are allowed (a quarter of an editor unit
    /// at the smallest scale) before a vertex is stored in full.</summary>
    public const int LookTolerance = 3, DeltaTolerance = 4;

    private static readonly (int, int, int)[] Neighbours = [.. Enumerable.Range(-DeltaTolerance, 2 * DeltaTolerance + 1).SelectMany(a => Enumerable.Range(-DeltaTolerance, 2 * DeltaTolerance + 1).SelectMany(b => Enumerable.Range(-DeltaTolerance, 2 * DeltaTolerance + 1).Select(c => (a, b, c))))
        .OrderBy(t => Math.Abs(t.a) + Math.Abs(t.b) + Math.Abs(t.c))];

    private static (int X, int Y, int Z) DecodeAbsolute(short d, short e)
    {
        int z = (d & 0xFFC) << 20 >> 20;
        int y = (e << 26 >> 21) | ((d & 0xF000) >> 11);
        int x = e >> 5;
        return (x, y, z);
    }
}
