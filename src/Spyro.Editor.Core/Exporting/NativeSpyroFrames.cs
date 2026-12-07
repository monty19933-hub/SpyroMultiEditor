using System.Buffers.Binary;

namespace Spyro.Editor.Core.Exporting;

/// <summary>One frame of Spyro the Dragon's own Spyro (the player model): his three parts' vertices in the model's own units and
/// axes (x forward, y to his side, z down; about one world unit each), the head's and the tail's origins on the body, and the
/// eight bytes of his shadow. <see cref="Head"/> counts from <see cref="Neck"/> and <see cref="Tail"/> from <see cref="TailRoot"/>
/// (the game turns his head about it).</summary>
public sealed record NativeSpyroFrame((int X, int Y, int Z)[] Body, (int X, int Y, int Z)[] Head, (int X, int Y, int Z)[] Tail,
    (int X, int Y, int Z) Neck, (int X, int Y, int Z) TailRoot, byte[] Shadow)
{
    /// <summary>All <see cref="NativeSpyroFrames.Vertices"/> vertices where they are drawn: the body, the head at its neck, the tail at
    /// its root.</summary>
    public (int X, int Y, int Z)[] Whole() =>
        [.. Body, .. Head.Select(p => (p.X + Neck.X, p.Y + Neck.Y, p.Z + Neck.Z)), .. Tail.Select(p => (p.X + TailRoot.X, p.Y + TailRoot.Y, p.Z + TailRoot.Z))];
}

/// <summary>Spyro the Dragon's (USA) player animations, read and written as the game draws them (his drawing, 0x80023AC4, and its
/// vertex decoding, 0x80024404; the level stream's loader, 0x80013230).
/// <list type="bullet">
/// <item>A record (the level's player stream: id, length, then this): frames (int16) at 0, 0x7B at 2, 1 at 4, the three parts' ends
/// at 8, 9 and 10 (100 body, 222 with the head, 238 with the tail's end), a distance shift at 11; +0x10 the base table (a word a
/// vertex), +0x14 the faces and +0x18 the colours (in the shared player geometry); a frame word each from +0x24. The loader makes
/// +0x10 and the frame words count from the end of the frame words, +0x14/+0x18 from the shared geometry.</item>
/// <item>A frame word: bits 0-20 its frame's offset (even), bits 21, 22 and 23 whether the body's, head's and tail's first vertex
/// is a halfword, bits 24-31 the sound it plays (0xFF none).</item>
/// <item>A frame (word aligned): eight shadow bytes; +8 the body's step bytes (bits 20-31), the head's (10-19) and the tail's (0-9);
/// +0xC the head's halfwords (bits 16-31) and the tail's (0-15), all from +0x18; +0x10 the neck, +0x14 the tail's root (x bits 21-31,
/// y -(bits 10-20), z -2*(bits 0-9)); from +0x18 the body's halfwords.</item>
/// <item>Each part's vertices run from (0, 0, 0), one after the other: a step byte adds the step table's entry (0x8006D614, a 5x5x5
/// grid of -12..12 and three more) to the vertex's base word and steps by that (x bits 21-31, y -(10-20), z -2*(0-9)); its bit 0
/// says the next is a halfword. A halfword with bit 15 clear steps by its own fields (x bits 7-13, y -(2-8), z -8*(0-3), the
/// fields overlap) plus the base word's; with bit 15 set it and the next halfword put the vertex at a place of its own (x bits
/// 3-13, y -(its bits 0-3 over the next's 9-15), z -2*(the next's 0-9)); bit 14 says the next is a halfword.</item>
/// </list></summary>
public static class NativeSpyroFrames
{
    public const int BodyVertices = 100, HeadEnd = 222, Vertices = 238, HeadVertices = HeadEnd - BodyVertices, TailVertices = Vertices - HeadEnd;
    public const int HeaderBytes = 0x24, FrameHeaderBytes = 0x18;
    /// <summary>The step table's place in the executable (USA) and its length.</summary>
    public const uint StepTableAddress = 0x8006D614;
    public const int StepEntries = 128;
    /// <summary>A frame word's sound byte for no sound (his swims are silent, as the charge's run he swam with).</summary>
    public const byte NoSound = 0xFF;

    private static int Fx(uint w) => (int)w >> 21;
    private static int Fy(uint w) => -((int)(w << 11) >> 21);
    private static int Fz(uint w) => -((int)(w << 22) >> 21);
    /// <summary>A base word (or an origin) for a step: x 11 bits, y and z as the decoding reads them (z in twos).</summary>
    internal static uint Word(int x, int y, int z) =>
        ((uint)(x & 0x7FF) << 21) | ((uint)(-y & 0x7FF) << 10) | (uint)((-z >> 1) & 0x3FF);
    private static (int, int, int) Fields(uint w) => (Fx(w), Fy(w), Fz(w));

    /// <summary>The step table from the executable (its file bytes, loaded at 0x80010000 from offset 0x800).</summary>
    public static uint[] StepTable(ReadOnlySpan<byte> exe)
    {
        int at = checked((int)(StepTableAddress - 0x80010000 + 0x800));
        var table = new uint[StepEntries];
        for (int i = 0; i < table.Length; i++) table[i] = BinaryPrimitives.ReadUInt32LittleEndian(exe[(at + 4 * i)..]);
        return table;
    }

    /// <summary>Frame <paramref name="frame"/> of the record at <paramref name="record"/> in <paramref name="buffer"/> (its frames
    /// word first). <paramref name="local"/>: where its frame words and base table count from (a level stream's record: the end of
    /// its frame words; the resident package's: the shared geometry).</summary>
    public static NativeSpyroFrame Decode(ReadOnlySpan<byte> buffer, int record, int frame, uint[] steps, int? local = null)
    {
        int frames = BinaryPrimitives.ReadInt16LittleEndian(buffer[record..]);
        if (frame < 0 || frame >= frames) throw new ArgumentOutOfRangeException(nameof(frame));
        int b = local ?? record + HeaderBytes + 4 * frames;
        int ends0 = buffer[record + 8], ends1 = buffer[record + 9], ends2 = buffer[record + 10];
        if (ends0 != BodyVertices || ends1 != HeadEnd || ends2 != Vertices) throw new InvalidDataException("Spyro's animation is not laid out as his others.");
        int baseTable = b + (int)BinaryPrimitives.ReadUInt32LittleEndian(buffer[(record + 0x10)..]);
        uint word = BinaryPrimitives.ReadUInt32LittleEndian(buffer[(record + HeaderBytes + 4 * frame)..]);
        int f = b + (int)(word & 0x1FFFFF), d = f + FrameHeaderBytes;
        uint w8 = BinaryPrimitives.ReadUInt32LittleEndian(buffer[(f + 8)..]), wC = BinaryPrimitives.ReadUInt32LittleEndian(buffer[(f + 0xC)..]);
        var body = Part(buffer, baseTable, d + (int)(w8 >> 20), d, ((word >> 21) & 1) != 0, BodyVertices, steps);
        var head = Part(buffer, baseTable + 4 * BodyVertices, d + (int)((w8 >> 10) & 0x3FF), d + (int)(wC >> 16), ((word >> 22) & 1) != 0, HeadVertices, steps);
        var tail = Part(buffer, baseTable + 4 * HeadEnd, d + (int)(w8 & 0x3FF), d + (int)(wC & 0xFFFF), ((word >> 23) & 1) != 0, TailVertices, steps);
        return new(body, head, tail, Fields(BinaryPrimitives.ReadUInt32LittleEndian(buffer[(f + 0x10)..])),
            Fields(BinaryPrimitives.ReadUInt32LittleEndian(buffer[(f + 0x14)..])), buffer.Slice(f, 8).ToArray());
    }

    private static (int X, int Y, int Z)[] Part(ReadOnlySpan<byte> buf, int baseTable, int look, int stream, bool explicitNext, int count, uint[] steps)
    {
        int x = 0, y = 0, z = 0;
        var result = new (int, int, int)[count];
        for (int i = 0; i < count; i++)
        {
            uint b = BinaryPrimitives.ReadUInt32LittleEndian(buf[(baseTable + 4 * i)..]);
            if (!explicitNext)
            {
                byte l = buf[look++];
                explicitNext = (l & 1) != 0;
                uint t = unchecked(steps[(l >> 1) & 0x7F] + b);
                x += Fx(t); y += Fy(t); z += Fz(t);
            }
            else
            {
                int s = BinaryPrimitives.ReadInt16LittleEndian(buf[stream..]); stream += 2;
                explicitNext = (s & 0x4000) != 0;
                if (s >= 0)
                {
                    x += (s << 18) >> 25; y -= (s << 23) >> 25; z -= (s << 28) >> 25;
                    x += Fx(b); y += Fy(b); z += Fz(b);
                }
                else
                {
                    int e = BinaryPrimitives.ReadUInt16LittleEndian(buf[stream..]); stream += 2;
                    x = (s << 18) >> 21;
                    y = -((int)(((uint)e << 12) | ((uint)s << 28)) >> 21);
                    z = -((e << 22) >> 21);
                }
            }
            result[i] = (x, y, z);
        }
        return result;
    }

    /// <summary>How each vertex of a part is written: a step byte (step table entry), a halfword step, or a place of its own.</summary>
    private enum Unit { Step, Half, Place }

    /// <summary>A record of the level's player stream (id, length and the record) holding <paramref name="frames"/>, made the way
    /// the game reads them (<see cref="Decode"/> gives each frame back within <see cref="Tolerance"/> units a vertex: each vertex is
    /// written from where the one before it was decoded, so no error carries on along a part). <paramref name="template"/>: a record
    /// of his (its header's faces, colours and distance shift are kept).</summary>
    public static byte[] Encode(int id, IReadOnlyList<NativeSpyroFrame> frames, ReadOnlySpan<byte> template, uint[] steps, byte sound = NoSound)
        => Encode(id, frames, template, steps, sound, fitBases: false);

    internal static byte[] EncodeCompact(int id, IReadOnlyList<NativeSpyroFrame> frames, ReadOnlySpan<byte> template, uint[] steps)
        => Encode(id, frames, template, steps, NoSound, fitBases: true);

    private static byte[] Encode(int id, IReadOnlyList<NativeSpyroFrame> frames, ReadOnlySpan<byte> template, uint[] steps, byte sound, bool fitBases)
    {
        if (frames.Count is < 1 or > 255) throw new ArgumentException("A record holds 1 to 255 frames.", nameof(frames));
        int n = frames.Count;
        // The base table: each vertex's step from the one before it, on average over the frames (most then fit a step byte).
        var baseWords = new uint[Vertices];
        foreach (var (start, count, pick) in Parts)
            for (int i = 0; i < count; i++)
            {
                double sx = 0, sy = 0, sz = 0;
                foreach (var fr in frames)
                {
                    var p = pick(fr); var (px, py, pz) = i == 0 ? (0, 0, 0) : p[i - 1];
                    sx += p[i].X - px; sy += p[i].Y - py; sz += p[i].Z - pz;
                }
                baseWords[start + i] = Word(Clamp((int)Math.Round(sx / n), 1023), Clamp((int)Math.Round(sy / n), 1023), Clamp((int)Math.Round(sz / n), 1022));
            }
        var blocks = frames.Select(frame => EncodeFrame(frame, baseWords, steps)).ToArray();
        if (fitBases)
        {
            uint[] fitted = FitBases(frames, steps, baseWords);
            var packed = frames.Select(frame => EncodeFrame(frame, fitted, steps)).ToArray();
            if (packed.Sum(frame => frame.Block.Length) < blocks.Sum(frame => frame.Block.Length))
                (baseWords, blocks) = (fitted, packed);
        }
        int local = 0;
        var offsets = new int[n];
        for (int i = 0; i < n; i++) { offsets[i] = local; local += blocks[i].Block.Length; }
        int baseAt = local;
        int recordBytes = HeaderBytes + 4 * n + local + 4 * Vertices;
        byte[] rec = new byte[8 + recordBytes];
        BinaryPrimitives.WriteInt32LittleEndian(rec, id);
        BinaryPrimitives.WriteInt32LittleEndian(rec.AsSpan(4), recordBytes);
        var r = rec.AsSpan(8);
        template[..HeaderBytes].CopyTo(r);
        BinaryPrimitives.WriteInt16LittleEndian(r, (short)n);
        BinaryPrimitives.WriteUInt32LittleEndian(r[0x10..], (uint)baseAt);
        for (int i = 0; i < n; i++)
        {
            if (offsets[i] > 0x1FFFFF || (offsets[i] & 3) != 0) throw new InvalidDataException("Spyro's frame lies out of a frame word's reach.");
            uint word = blocks[i].Flags | ((uint)sound << 24) | (uint)offsets[i];
            BinaryPrimitives.WriteUInt32LittleEndian(r[(HeaderBytes + 4 * i)..], word);
            blocks[i].Block.CopyTo(r[(HeaderBytes + 4 * n + offsets[i])..]);
        }
        for (int v = 0; v < Vertices; v++) BinaryPrimitives.WriteUInt32LittleEndian(r[(HeaderBytes + 4 * n + baseAt + 4 * v)..], baseWords[v]);
        return rec;
    }

    /// <summary>The most a vertex lies from where it was asked to (units, along each axis).</summary>
    public const int Tolerance = 3;
    private static int Clamp(int v, int most) => Math.Clamp(v, -most - 1, most);

    private static readonly (int Start, int Count, Func<NativeSpyroFrame, (int X, int Y, int Z)[]> Pick)[] Parts =
        [(0, BodyVertices, f => f.Body), (BodyVertices, HeadVertices, f => f.Head), (HeadEnd, TailVertices, f => f.Tail)];

    private static (byte[] Block, uint Flags) EncodeFrame(NativeSpyroFrame fr, uint[] baseWords, uint[] steps)
    {
        var looks = new List<byte>[3];
        var halves = new List<ushort>[3];
        uint flags = 0;
        for (int part = 0; part < 3; part++)
        {
            var (start, count, pick) = Parts[part];
            var target = pick(fr);
            if (target.Length != count) throw new ArgumentException($"A frame's part {part} has {target.Length} vertices, not {count}.");
            List<byte> look = []; List<ushort> half = [];
            // Where the last unit was written, to set its "the next is a halfword" bit.
            int lastKind = -1, lastIndex = -1;
            int x = 0, y = 0, z = 0;
            for (int i = 0; i < count; i++)
            {
                var previous = (X: x, Y: y, Z: z);
                var (kind, first, second, position) = SelectVertex(target[i], previous, baseWords[start + i], steps);
                // The unit before says what this one is.
                bool isHalf = kind != Unit.Step;
                if (lastKind < 0) { if (isHalf) flags |= 1u << (21 + part); }
                else if (isHalf)
                {
                    if (lastKind == 0) look[lastIndex] |= 1;
                    else half[lastIndex] |= 0x4000;
                }
                if (kind == Unit.Step) { look.Add((byte)(first << 1)); lastKind = 0; lastIndex = look.Count - 1; }
                else { half.Add(first); lastKind = 1; lastIndex = half.Count - 1; if (kind == Unit.Place) half.Add(second); }
                (x, y, z) = position;
            }
            looks[part] = look; halves[part] = half;
        }
        // Layout from +0x18: the body's halfwords, the head's and tail's step bytes (within 1,023), the body's step bytes, then the
        // head's and tail's halfwords (halfword aligned).
        List<byte> data = [];
        foreach (ushort h in halves[0]) { data.Add((byte)h); data.Add((byte)(h >> 8)); }
        int headLook = data.Count; data.AddRange(looks[1]);
        int tailLook = data.Count; data.AddRange(looks[2]);
        int bodyLook = data.Count; data.AddRange(looks[0]);
        if (data.Count % 2 != 0) data.Add(0);
        int headHalf = data.Count; foreach (ushort h in halves[1]) { data.Add((byte)h); data.Add((byte)(h >> 8)); }
        int tailHalf = data.Count; foreach (ushort h in halves[2]) { data.Add((byte)h); data.Add((byte)(h >> 8)); }
        while (data.Count % 4 != 0) data.Add(0);
        if (headLook > 0x3FF || tailLook > 0x3FF || bodyLook > 0xFFF || headHalf > 0xFFFF || tailHalf > 0xFFFF)
            throw new InvalidDataException("Spyro's frame is too big for the game's frame offsets.");
        byte[] block = new byte[FrameHeaderBytes + data.Count];
        fr.Shadow.AsSpan(0, 8).CopyTo(block);
        BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(8), ((uint)bodyLook << 20) | ((uint)headLook << 10) | (uint)tailLook);
        BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(0xC), ((uint)headHalf << 16) | (uint)tailHalf);
        BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(0x10), Word(Clamp(fr.Neck.X, 1023), Clamp(fr.Neck.Y, 1023), Clamp(fr.Neck.Z, 1022)));
        BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(0x14), Word(Clamp(fr.TailRoot.X, 1023), Clamp(fr.TailRoot.Y, 1023), Clamp(fr.TailRoot.Z, 1022)));
        data.CopyTo(block, FrameHeaderBytes);
        return (block, flags);
    }

    private static (Unit Kind, ushort First, ushort Second, (int X, int Y, int Z) Position) SelectVertex(
        (int X, int Y, int Z) target, (int X, int Y, int Z) previous, uint basis, uint[] steps)
    {
        int dx = target.X - previous.X, dy = target.Y - previous.Y, dz = target.Z - previous.Z;
        int best = 0, error = int.MaxValue;
        (int X, int Y, int Z) step = default;
        for (int k = 0; k < StepEntries; k++)
        {
            var (x, y, z) = Fields(unchecked(steps[k] + basis));
            int distance = Math.Max(Math.Abs(x - dx), Math.Max(Math.Abs(y - dy), Math.Abs(z - dz)));
            if (distance >= error) continue;
            (best, error, step) = (k, distance, (x, y, z));
            if (error == 0) break;
        }
        if (error <= Tolerance) return (Unit.Step, (ushort)best, 0, Add(previous, step));
        if (HalfStep(dx, dy, dz, basis) is { } half && half.Err <= Tolerance)
            return (Unit.Half, half.Half, 0, Add(previous, half.Step));
        var (first, second, position) = Place(target);
        return (Unit.Place, first, second, position);

        static (int, int, int) Add((int X, int Y, int Z) a, (int X, int Y, int Z) b) =>
            (a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    }

    // Each vertex shares a base word across all poses. Choose a word that lets
    // the most poses use short deltas from their actual decoded predecessors.
    private static uint[] FitBases(IReadOnlyList<NativeSpyroFrame> frames, uint[] steps, uint[] original)
    {
        var bases = new uint[original.Length];
        var visited = new HashSet<uint>();
        foreach (var (start, count, pick) in Parts)
        {
            var poses = frames.Select(pick).ToArray();
            var previous = new (int X, int Y, int Z)[poses.Length];
            for (int vertex = 0; vertex < count; vertex++)
            {
                visited.Clear();
                uint best = original[start + vertex];
                var center = Fields(best);
                int bestCost = int.MaxValue;
                Consider(best);
                for (int i = 0; i < poses.Length; i++)
                {
                    var v = poses[i][vertex];
                    var p = previous[i];
                    Consider(Pack(v.X - p.X, v.Y - p.Y, v.Z - p.Z));
                }
                SearchNear(center, 6);
                SearchNear(Fields(best), 2);
                bases[start + vertex] = best;
                for (int i = 0; i < poses.Length; i++)
                    previous[i] = SelectVertex(poses[i][vertex], previous[i], best, steps).Position;

                void SearchNear((int X, int Y, int Z) origin, int step)
                {
                    for (int x = -2; x <= 2; x++)
                        for (int y = -2; y <= 2; y++)
                            for (int z = -2; z <= 2; z++)
                                Consider(Pack(origin.X + x * step, origin.Y + y * step, origin.Z + z * step));
                }

                void Consider(uint basis)
                {
                    if (bestCost == poses.Length || !visited.Add(basis)) return;
                    int bytes = 0;
                    for (int i = 0; i < poses.Length; i++)
                    {
                        var unit = SelectVertex(poses[i][vertex], previous[i], basis, steps).Kind;
                        bytes += unit switch { Unit.Step => 1, Unit.Half => 2, _ => 4 };
                        if (bytes + poses.Length - i - 1 >= bestCost) return;
                    }
                    (best, bestCost) = (basis, bytes);
                }
            }
        }
        return bases;

        static uint Pack(int x, int y, int z) => Word(Clamp(x, 1023), Clamp(y, 1023), Clamp(z, 1022));
    }

    /// <summary>A halfword step (bit 15 clear): its own fields (x bits 7-13, y bits 2-8, z bits 0-3 in eights; they overlap) plus the
    /// base word's; the nearest it comes to (dx, dy, dz), or null when none lies within reach.</summary>
    private static (ushort Half, (int, int, int) Step, int Err)? HalfStep(int dx, int dy, int dz, uint b)
    {
        var (bx, by, bz) = Fields(b);
        int wantX = dx - bx, wantY = -(dy - by), wantZ8 = -(dz - bz);
        if (Math.Abs(wantY) > 70 || Math.Abs(wantX) > 70 || wantZ8 is < -70 or > 62) return null;
        // x's two lowest bits are y's two highest, and z's two highest are y's two lowest.
        static int Nearest(int want, int low)
        {
            int v = want - (((want - low) % 4) + 4) % 4;
            if (want - v > 2) v += 4;
            while (v > 63) v -= 4;
            while (v < -64) v += 4;
            return v;
        }
        (ushort, (int, int, int), int)? best = null;
        for (int yy = Math.Max(-64, wantY - Tolerance); yy <= Math.Min(63, wantY + Tolerance); yy++)
        {
            int yf = yy & 0x7F;
            int xx = Nearest(wantX, (yf >> 5) & 3);
            for (int zl = 0; zl < 4; zl++)
            {
                int s = ((xx & 0x7F) << 7) | (yf << 2) | zl;
                // decode as the game does
                int sx = (s << 18) >> 25, sy = (s << 23) >> 25, sz = (s << 28) >> 25;
                var step = (sx + bx, -sy + by, -sz + bz);
                int err = Math.Max(Math.Abs(step.Item1 - dx), Math.Max(Math.Abs(step.Item2 - dy), Math.Abs(step.Item3 - dz)));
                if (best == null || err < best.Value.Item3) best = ((ushort)s, step, err);
            }
        }
        return best;
    }

    /// <summary>A place of its own (bit 15 set and a second halfword): x bits 3-13, y -(bits 0-3 over the second's 9-15), z
    /// -2*(the second's bits 0-9); x's lowest bit is y's sign bit and y's lowest bit z's sign bit, so y and x may move by one.</summary>
    private static (ushort A, ushort B, (int X, int Y, int Z) At) Place((int X, int Y, int Z) p)
    {
        int y11 = Clamp(-p.Y, 1023), z10 = Clamp((int)Math.Round(-p.Z / 2.0, MidpointRounding.AwayFromZero), 511);
        int x11 = Clamp(p.X, 1023);
        // The second halfword's bit 9 is both y's lowest bit and z's sign: y moves by one to match.
        if ((y11 & 1) != (z10 < 0 ? 1 : 0)) y11 += y11 >= 1023 ? -1 : 1;
        int sign = (y11 >> 10) & 1;
        if ((x11 & 1) != sign) x11 += x11 >= 1023 ? -1 : 1;
        int a = 0x8000 | ((x11 & 0x7FF) << 3) | ((y11 >> 7) & 0xF);
        int bb = ((y11 & 0x7F) << 9) | (z10 & 0x3FF);
        short sa = unchecked((short)a);
        int x = (sa << 18) >> 21, y = -((int)(((uint)bb << 12) | ((uint)sa << 28)) >> 21), z = -((bb << 22) >> 21);
        return ((ushort)a, (ushort)bb, (x, y, z));
    }

    /// <summary>His shadow's eight bytes for a frame (Spyro the Dragon draws his shadow from them, 0x80059BD0): how far the frame
    /// reaches across the ground in eight ways, forward first and then turning toward -y, about a fifth (as his own frames).</summary>
    public static byte[] Shadow(IReadOnlyList<(int X, int Y, int Z)> whole)
    {
        byte[] s = new byte[8];
        for (int j = 0; j < 8; j++)
        {
            double a = -j * Math.PI / 4, c = Math.Cos(a), sn = Math.Sin(a);
            double reach = whole.Max(v => v.X * c + v.Y * sn);
            s[j] = (byte)Math.Clamp((int)Math.Round(reach / 4.9), 1, 255);
        }
        return s;
    }
}
