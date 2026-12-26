using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>Spyro2DrawList without the disc: list sizes, where the guards go, and the guards themselves run on a small
/// R3000 (the frame's list nearly full, full, past its end).</summary>
internal static class DrawListChecks
{
    private const uint Start = 0x80067030, End = 0x80067034, Pad = 0x1F800000;

    public static void Run(Action<bool, string> check)
    {
        int margin = Spyro2LevelWriter.MemoryMargin;
        check(Spyro2DrawList.Size(112, -5) == 112 && Spyro2DrawList.Size(112, margin + 2047) == 112 && Spyro2DrawList.Size(112, margin + 2048) == 113
            && Spyro2DrawList.Size(112, 1 << 20) == 144 && Spyro2DrawList.Size(160, 1 << 20) == 160, "drawing lists: larger where the memory has room, never smaller than the release's");

        byte[] exe = Release();
        check(ReferenceEquals(Spyro2DrawList.Write(exe, new Dictionary<int, int>()), exe), "drawing lists: nothing edited keeps the executable");
        byte[] made = Spyro2DrawList.Write(exe, new Dictionary<int, int> { [5] = 144, [30] = 120 });
        check(made[Spyro2Memory.BufferTableOffset + 5] == 144 && made[Spyro2Memory.BufferTableOffset + 30] == 120 && made[Spyro2Memory.BufferTableOffset + 6] == 112
            && exe[Spyro2Memory.BufferTableOffset + 5] == 112, "drawing lists: each level's size in the game's table, the given bytes left alone");
        byte[] other = (byte[])exe.Clone(); other[At(Spyro2DrawList.StarLists)] ^= 1;
        bool refused = false;
        try { Spyro2DrawList.Write(other, new Dictionary<int, int> { [5] = 144 }); } catch (InvalidDataException) { refused = true; }
        check(refused, "drawing lists: an executable that is not the release's is refused");
        check(Word(made, Spyro2DrawList.Need) == Spyro2DrawList.FirstNeed && Spyro2DrawList.ObjectsEnd + 4 <= Spyro2DrawList.Cave + 4 * Spyro2DrawList.CaveWords, "drawing lists: the first frame's need stands in the guards' place");

        const uint end = 0x801BE444, table = end - 0x3000;
        // An object: begun with the room it needs left (what the last frame needed after its objects), else the objects end.
        foreach (int need in new[] { Spyro2DrawList.FirstNeed, 0xC123 })
            foreach (var (left, next) in new[] { (need, Spyro2DrawList.ObjectNext), (need - 1, Spyro2DrawList.ObjectEnd), (-400, Spyro2DrawList.ObjectEnd) })
            {
                var cpu = new Cpu(made) { Hi = 0x80190000 };
                cpu.Memory[Start] = (uint)(end - left); cpu.Memory[End] = end; cpu.Memory[Spyro2DrawList.Need] = (uint)need;
                check(cpu.Run(Spyro2DrawList.ObjectLoop, Spyro2DrawList.ObjectNext, Spyro2DrawList.ObjectEnd) == next && (next == Spyro2DrawList.ObjectEnd || cpu.R[19] == 0x80190044)
                    && cpu.Memory[Spyro2DrawList.ObjectsEnd] == (uint)(end - left), $"drawing lists: an object with {left:N0} bytes left, {need:N0} needed");
            }
        // A gem: what the last frame needed after its objects still before the work table.
        const int gem = 0x3000 - Spyro2DrawList.AfterObjects + Spyro2DrawList.AfterGems;
        foreach (int need in new[] { Spyro2DrawList.FirstNeed, 0xC123 })
            foreach (var (left, next) in new[] { (need + gem, Spyro2DrawList.GemNext), (need + gem - 1, Spyro2DrawList.GemEnd), (-400, Spyro2DrawList.GemEnd) })
            {
                var cpu = new Cpu(made);
                cpu.R[28] = Pad; cpu.R[31] = 0x801BD044; cpu.Memory[0x801BD044] = 7; cpu.Memory[0x801BD048] = 9; cpu.Memory[Spyro2DrawList.Need] = (uint)need;
                cpu.Memory[Pad + 0x3D8] = (uint)(end - left); cpu.Memory[Pad + 0x3E4] = table;
                check(cpu.Run(Spyro2DrawList.GemLoop, Spyro2DrawList.GemNext, Spyro2DrawList.GemEnd) == next && cpu.R[30] == 7 && cpu.R[2] == 9, $"drawing lists: a gem with {left:N0} bytes left, {need:N0} needed");
            }
        Ground(made, table, check);
        uint after = Spyro2DrawList.StarLists + 40;
        foreach (var (left, next) in new[] { (Spyro2DrawList.AfterStars, after), (Spyro2DrawList.AfterStars - 4, Spyro2DrawList.StarLoop), (-400, Spyro2DrawList.StarLoop) })
        {
            var cpu = new Cpu(made);
            cpu.Memory[Start] = (uint)(end - left); cpu.Memory[End] = end; cpu.Memory[0x80066FFC] = 11; cpu.Memory[0x80066FDC] = 12; cpu.Memory[0x80066FE0] = 13;
            check(cpu.Run(Spyro2DrawList.StarLists, after, Spyro2DrawList.StarLoop) == next && (next != after || cpu.R[15] == 11 && cpu.R[14] == (uint)(end - left) && cpu.R[8] == 12 && cpu.R[9] == 13),
                $"drawing lists: a star with {left:N0} bytes left");
        }
        // The place the guards take must be one nothing reaches, however it is reached.
        const uint place = 0x80030000; const int words = 8;
        byte[] quiet = new byte[0x57800];
        void Put(uint address, uint word) => BinaryPrimitives.WriteUInt32LittleEndian(quiet.AsSpan(At(address)), word);
        Put(place - 8, 0x03E00008);
        Put(place + 4, 0x10000001); Put(place + 12, 0x08000000 | ((place & 0x0FFFFFFF) >> 2)); // (its own branch and jump)
        check(FreePlace.WaysIn(quiet, [new byte[64]], place, words).Count == 0, "a free place: its own branches and jumps are not ways in");
        foreach (var (what, at, word, second) in new[] { ("a branch", place - 40, 0x0541000Bu, 0u), ("a jump", 0x80011000u, 0x08000000u | ((place + 8 & 0x0FFFFFFF) >> 2), 0u),
            ("a call", 0x80011000u, 0x0C000000u | ((place & 0x0FFFFFFF) >> 2), 0u), ("an address", 0x80060000u, place + 4, 0u), ("an address made in two steps", 0x80011000u, 0x3C048003u, 0x24840010u) })
        {
            byte[] before = (byte[])quiet.Clone();
            Put(at, word); if (second != 0) Put(at + 8, second);
            check(FreePlace.WaysIn(quiet, [], place, words).Count == 1, $"a free place: {what} into it is seen");
            quiet = before;
        }
        byte[] level = new byte[64]; BinaryPrimitives.WriteUInt32LittleEndian(level.AsSpan(20), 0x0C000000 | ((place & 0x0FFFFFFF) >> 2));
        check(FreePlace.WaysIn(quiet, [level], place, words).Count == 1, "a free place: a level's call into it is seen");
        Put(place - 8, 0);
        check(FreePlace.WaysIn(quiet, [], place, words).Count == 1, "a free place: code that runs on into it is seen");

        check((short)Word(made, Spyro2DrawList.ParticlesA) == -Spyro2DrawList.AfterParticles && (short)Word(made, Spyro2DrawList.ParticlesB) == -Spyro2DrawList.AfterParticles
            && Spyro2DrawList.AfterStars > Spyro2DrawList.AfterParticles, "drawing lists: the particles leave the counters room");
    }

    /// <summary>The ground's passes: each piece and each close face is drawn while the list has room for it, and the pass ends
    /// where it has none or its own list does.</summary>
    private static void Ground(byte[] made, uint table, Action<bool, string> check)
    {
        const uint list = 0x801BD444, piece = 0x80091444;
        Cpu Ready(uint place)
        {
            var cpu = new Cpu(made);
            cpu.Two[2] = table; cpu.R[30] = place; cpu.R[31] = list; cpu.R[25] = 0xFFFF1234; cpu.R[19] = 0x8008D26C;
            return cpu;
        }
        foreach (var (loop, end) in Spyro2DrawList.PieceLoops)
            foreach (var (room, word, next) in new[] { (64 * 51 + 1, piece | 2, loop + 20), (64 * 51, piece | 2, end), (-9000, piece | 1, end), (40000, 0u, end) })
            {
                var cpu = Ready((uint)(table - room));
                cpu.Memory[list] = word; cpu.Memory[piece + 0x14] = 0x00332211; cpu.Memory[0x14] = 0;
                check(cpu.Run(loop, loop + 20, end) == next && (next == end ? cpu.R[25] == 0 : cpu.R[25] == piece && cpu.R[17] == 2 && cpu.R[31] == list + 4),
                    $"drawing lists: a piece of ground of 51 faces with {room:N0} bytes before the work table (0x{loop:X8})");
            }
        uint close = table + Spyro2DrawList.CloseFaces;
        foreach (var (loop, end, face) in Spyro2DrawList.FaceLoops)
            foreach (var (place, word, next) in new[] { (close - 4, piece >> 2, loop + 28), (close - 4, 0x80091500u, face), (close - 4, 0u, end), (close, piece >> 2, end), (close + 5000, 0x80091500u, end) })
            {
                var cpu = Ready(place);
                cpu.Memory[list] = word; cpu.Memory[((piece >> 2) << 2) + 8] = 77; cpu.Memory[8] = 0;
                check(cpu.Run(loop, loop + 28, face, end) == next && cpu.R[15] == Pad && (next == end || cpu.R[31] == list + 4 && cpu.R[19] == word && cpu.R[25] == 0xFFFF1234)
                    && (next != loop + 28 || cpu.R[1] == (piece >> 2) << 2 && cpu.R[2] == 77), $"drawing lists: a close face at {(int)(place - table):N0} of the work table (0x{loop:X8}, 0x{word:X8})");
            }
        foreach (uint jump in Spyro2DrawList.SplitJumps)
            foreach (var (place, stops) in new[] { (close - 4, list + 40), (close, list) })
            {
                var cpu = Ready(place);
                cpu.R[29] = list + 40;
                check(cpu.Run(jump, Spyro2DrawList.SplitLoop) == Spyro2DrawList.SplitLoop && cpu.R[31] == list && cpu.R[29] == stops && cpu.R[15] == Pad, $"drawing lists: a face to split again at {(int)(place - table):N0} of the work table (0x{jump:X8})");
            }
        // The way out: what the frame needed after its objects, for the next one.
        var done = Ready(table - 5000);
        for (uint k = 0; k < 12; k++) done.Memory[0x8006A9EC + 4 * k] = 0x80010000 + 16 * k;
        done.Memory[Spyro2DrawList.ObjectsEnd] = table - 5000 - 21000;
        check(done.Run(Spyro2DrawList.GroundDone, 0x800100B0) == 0x800100B0 && done.Memory[Spyro2DrawList.Need] == 21000 + Spyro2DrawList.AfterObjects && done.Memory[Start] == table - 5000
            && done.Memory[0x80067168] == 0x8008D26C && done.R[16] == 0x80010000 && done.R[23] == 0x80010070 && done.R[29] == 0x80010090, "drawing lists: the ground's end keeps what the frame needed");
    }

    /// <summary>The code before the ground's passes, written shorter, against the release's: the same registers, the GTE's too,
    /// and the same memory.</summary>
    private static void SameStart(byte[] exe, Action<bool, string> check)
    {
        byte[] made = Spyro2DrawList.Write(exe, new Dictionary<int, int> { [5] = 144 });
        foreach (uint count in new uint[] { 1, 16, 46, 63 })
        {
            Cpu Play(byte[] code)
            {
                var cpu = new Cpu(code) { Limit = 400 };
                for (int r = 1; r < 32; r++) cpu.R[r] = 0x01010101 * (uint)r;
                cpu.R[31] = cpu.R[30] = Pad + count; cpu.R[17] = 0x801BC000; cpu.R[16] = 0x801BC100; cpu.R[15] = 0x801BC200; cpu.Two[2] = 0x801BB444;
                for (uint a = 0; a < 80; a += 4) cpu.Memory[Pad + a] = 0x03020100 + 0x04040404 * (a / 4);
                for (uint a = 0x80067E84; a < 0x80067ED0; a += 4) cpu.Memory[a] = a * 7;
                cpu.Memory[Start] = 0x801A0000; cpu.Memory[0x80066FFC] = 0x801DA44C; cpu.Memory[0x800673F4] = 0x8008D26C;
                cpu.Run(Spyro2DrawList.GroundStartBranch, Spyro2DrawList.PieceLoops[0].Loop);
                return cpu;
            }
            var (was, now) = (Play(exe), Play(made));
            var copied = Enumerable.Range(0, (int)(count + 3) / 4).Select(k => 0x8006B300 + 4 * (uint)k);
            check(new[] { 1, 2, 3, 10, 11, 12, 13, 14, 15, 19, 20, 28, 29, 30, 31 }.All(r => was.R[r] == now.R[r]) && was.Control.SequenceEqual(now.Control) && was.Control.Count(c => c != 0) == 9
                && copied.Concat([0x801BC000u, 0x801BC100u, 0x801BC200u]).All(a => was.Memory[a] == now.Memory[a]), $"drawing lists: before its passes the ground is as the release has it ({count} pieces)");
        }
    }

    /// <summary>From the disc: nothing in the executable or anywhere in WAD.WAD reaches the guards' place, nothing in the
    /// executable, the loading code or the levels' code the extra homeworld's; and the bounce routine's second half, once
    /// taken for free, is seen to be in use.</summary>
    public static void Disc(Spyro2Disc disc, Action<bool, string> check)
    {
        byte[] exe = disc.Executable();
        var all = Enumerable.Range(0, Spyro2Disc.WadEntries).Where(i => disc.WadEntrySize(i) > 0).Select(disc.WadEntry).ToList();
        List<byte[]> code = [disc.WadEntry(1), .. Spyro2Levels.All.Select(l => disc.WadEntry(l.OverlayEntry))];
        var ways = FreePlace.WaysIn(exe, all, Spyro2DrawList.Cave, Spyro2DrawList.CaveWords);
        check(ways.Count == 0, $"drawing lists: nothing reaches the guards' place ({string.Join(", ", ways.Take(4))})");
        ways = FreePlace.WaysIn(exe, all, Spyro2DrawList.SmallCave, Spyro2DrawList.SmallCaveWords);
        check(ways.Count == 0, $"drawing lists: nothing reaches the guards' second place ({string.Join(", ", ways.Take(4))})");
        SameStart(exe, check);
        ways = FreePlace.WaysIn(exe, code, Spyro2NewWorld.Cave, (int)(Spyro2NewWorld.CaveEnd - Spyro2NewWorld.Cave) / 4);
        check(ways.Count == 0, $"extra homeworld: nothing reaches its program's place ({string.Join(", ", ways.Take(4))})");
        check(FreePlace.WaysIn(exe, code, 0x8001BC40, 33) is ["branch at 0x8001BC18"], "the bounce routine's second half is in use");
    }

    /// <summary>An executable with the words Write looks for, 112 KB lists and nothing else.</summary>
    private static byte[] Release()
    {
        byte[] exe = new byte[0x57800];
        exe.AsSpan(Spyro2Memory.BufferTableOffset, 32).Fill(112);
        foreach (var (address, word) in Spyro2DrawList.Expected) BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(At(address)), word);
        return exe;
    }

    private static int At(uint address) => (int)(address - Spyro2ObjectiveExe.ExeBase) + Spyro2ObjectiveExe.Header;
    private static uint Word(byte[] exe, uint address) => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(At(address)));

    /// <summary>The few instructions the guards and the code around them use, with delay slots and load delays (a load used by the very next
    /// instruction is an error).</summary>
    private sealed class Cpu(byte[] exe)
    {
        public readonly uint[] R = new uint[32];
        public readonly uint[] Two = new uint[32], Control = new uint[32];
        public readonly Dictionary<uint, uint> Memory = [];
        public uint Hi;
        public int Limit = 200;

        public uint Run(uint pc, params uint[] stops)
        {
            uint next = pc + 4; int loading = -1; uint loaded = 0;
            for (int step = 0; step < Limit; step++)
            {
                if (stops.Contains(pc)) { if (loading > 0) R[loading] = loaded; return pc; }
                uint w = Word(exe, pc), target = next + 4;
                int op = (int)(w >> 26), rs = (int)(w >> 21) & 31, rt = (int)(w >> 16) & 31, rd = (int)(w >> 11) & 31, imm = (short)w;
                int wasLoading = loading; uint wasLoaded = loaded; loading = -1;
                uint s = R[rs], t = R[rt];
                switch (op)
                {
                    case 0 when w == 0: break;
                    case 0 when (w & 63) == 0x10: Set(rd, Hi); break;
                    case 0 when (w & 63) == 0x03: Bad(wasLoading, rt); Set(rd, (uint)((int)t >> ((int)(w >> 6) & 31))); break;
                    case 0 when (w & 63) == 0x00: Bad(wasLoading, rt); Set(rd, t << ((int)(w >> 6) & 31)); break;
                    case 0 when (w & 63) == 0x02: Bad(wasLoading, rt); Set(rd, t >> ((int)(w >> 6) & 31)); break;
                    case 0 when (w & 63) == 0x08: Bad(wasLoading, rs); target = s; break;
                    case 0 when (w & 63) == 0x21: Bad(wasLoading, rs); Bad(wasLoading, rt); Set(rd, s + t); break;
                    case 0 when (w & 63) == 0x24: Bad(wasLoading, rs); Bad(wasLoading, rt); Set(rd, s & t); break;
                    case 0 when (w & 63) == 0x26: Bad(wasLoading, rs); Bad(wasLoading, rt); Set(rd, s ^ t); break;
                    case 0 when (w & 63) == 0x2B: Bad(wasLoading, rs); Bad(wasLoading, rt); Set(rd, s < t ? 1u : 0u); break;
                    case 0 when (w & 63) == 0x23: Bad(wasLoading, rs); Bad(wasLoading, rt); Set(rd, s - t); break;
                    case 1 when rt == 0: Bad(wasLoading, rs); if ((int)s < 0) target = (uint)(pc + 4 + 4 * imm); break;
                    case 3: Set(31, pc + 8); goto case 2;
                    case 4: Bad(wasLoading, rs); Bad(wasLoading, rt); if (s == t) target = (uint)(pc + 4 + 4 * imm); break;
                    case 5: Bad(wasLoading, rs); Bad(wasLoading, rt); if (s != t) target = (uint)(pc + 4 + 4 * imm); break;
                    case 2: target = (pc & 0xF0000000) | ((w & 0x03FFFFFF) << 2); break;
                    case 12: Bad(wasLoading, rs); Set(rt, s & (ushort)imm); break;
                    case 18 when rs == 0: loading = rt; loaded = Two[rd]; break;
                    case 18 when rs == 6: Bad(wasLoading, rt); Control[rd] = t; break;
                    case 36: Bad(wasLoading, rs); loading = rt; { uint a = (uint)((int)s + imm); loaded = Memory[a & ~3u] >> (int)(8 * (a & 3)) & 0xFF; } break;
                    case 43: Bad(wasLoading, rs); Bad(wasLoading, rt); Memory[(uint)((int)s + imm)] = t; break;
                    case 8 or 9: Bad(wasLoading, rs); Set(rt, (uint)((int)s + imm)); break;
                    case 15: Set(rt, w << 16); break;
                    case 35: Bad(wasLoading, rs); loading = rt; loaded = Memory[(uint)((int)s + imm)]; break;
                    default: throw new InvalidOperationException($"0x{pc:X8}: 0x{w:X8}");
                }
                if (wasLoading > 0) R[wasLoading] = wasLoaded;
                pc = next; next = target;
            }
            throw new InvalidOperationException("The guard does not end.");
            void Set(int r, uint v) { if (r > 0) R[r] = v; }
            static void Bad(int l, int r) { if (l > 0 && l == r) throw new InvalidOperationException("A load is used too soon."); }
        }
    }
}
