using System.Buffers.Binary;

/// <summary>A small R3000 subset with branch and load delay slots over byte memory, enough to run the objectives' code
/// (YearOfTheDragonObjectiveCode) in a test. Calls to addresses in <see cref="Stubs"/> are recorded and return at once (the game's
/// functions the code calls). A test interpreter, not an emulator.</summary>
sealed class ObjectivesCpu
{
    private readonly Dictionary<uint, byte> _memory = [];
    public uint[] Regs { get; } = new uint[32];
    private uint _hi, _lo;
    /// <summary>The console's geometry registers (data, control): moves, and the one projection the code asks for.</summary>
    public uint[] Geometry { get; } = new uint[32];
    public uint[] GeometryControl { get; } = new uint[32];
    private void Project(uint word, uint pc)
    {
        if (word != 0x4A180001) throw new InvalidOperationException($"Unexpected geometry command {word:X8} at {pc:X8}.");
        static short Half(uint v, int high) => (short)(v >> 16 * high);
        int Turned(int row)
        {
            int[] m = [.. Enumerable.Range(3 * row, 3).Select(k => (int)Half(GeometryControl[k / 2], k & 1))];
            return (int)GeometryControl[5 + row] + (m[0] * Half(Geometry[0], 0) + m[1] * Half(Geometry[0], 1) + m[2] * Half(Geometry[1], 0) >> 12);
        }
        int far = Math.Clamp(Turned(2), 0, 0xFFFF);
        long scale = far * 2 <= (int)GeometryControl[26] ? 0x1FFFF : (GeometryControl[26] * 0x20000L / far + 1) / 2;
        int On(int row, int middle) => Math.Clamp((int)((int)GeometryControl[middle] + scale * Math.Clamp(Turned(row), short.MinValue, short.MaxValue) >> 16), -1024, 1023);
        Geometry[14] = (uint)(On(1, 25) << 16 | On(0, 24) & 0xFFFF);
        Geometry[19] = (uint)far;
    }
    /// <summary>Game functions: address -> what they return in v0 (null: leave v0).</summary>
    public Dictionary<uint, uint?> Stubs { get; } = [];
    /// <summary>Game functions worked out in C# (what they return in v0).</summary>
    public Dictionary<uint, Func<ObjectivesCpu, uint>> Handlers { get; } = [];
    /// <summary>Every stub call: (address, a0, a1, a2, a3, the word at sp+16).</summary>
    public List<(uint At, uint A0, uint A1, uint A2, uint A3, uint Arg5)> Calls { get; } = [];
    /// <summary>The text a0 named at each call (as it was then).</summary>
    public List<string> CallTexts { get; } = [];

    public byte Byte(uint a) => _memory.TryGetValue(a, out byte b) ? b : (byte)0;
    public void SetByte(uint a, byte v) => _memory[a] = v;
    public uint Word(uint a) => (uint)(Byte(a) | Byte(a + 1) << 8 | Byte(a + 2) << 16 | Byte(a + 3) << 24);
    public void SetWord(uint a, uint v) { for (int i = 0; i < 4; i++) SetByte(a + (uint)i, (byte)(v >> (8 * i))); }
    public void Put(uint a, ReadOnlySpan<byte> bytes) { for (int i = 0; i < bytes.Length; i++) SetByte(a + (uint)i, bytes[i]); }
    public void Put(uint a, IEnumerable<uint> words) { foreach (uint w in words) { SetWord(a, w); a += 4; } }
    public string Text(uint a) { var s = new System.Text.StringBuilder(); while (Byte(a) != 0) s.Append((char)Byte(a++)); return s.ToString(); }

    public const uint Return = 0x80010000, Stack = 0x801FF000;

    /// <summary>Calls the routine at <paramref name="pc"/> until it returns to <see cref="Return"/>.</summary>
    public void Call(uint pc, int limit = 200000)
    {
        Regs[31] = Return; Regs[29] = Stack;
        uint? jump = null; (int Reg, uint Value)? load = null; int steps = 0;
        while (pc != Return || jump != null)
        {
            if (++steps > limit) throw new InvalidOperationException($"The routine did not return (at {pc:X8}, ra {Regs[31]:X8}).");
            if (jump == null && (Stubs.TryGetValue(pc, out var ret) || Handlers.ContainsKey(pc)))
            {
                if (Handlers.TryGetValue(pc, out var handler)) ret = handler(this);
                if (load is { } l0 && l0.Reg != 0) Regs[l0.Reg] = l0.Value;
                load = null;
                Calls.Add((pc, Regs[4], Regs[5], Regs[6], Regs[7], Word(Regs[29] + 16)));
                CallTexts.Add(Regs[4] >= 0x80000000 && Regs[4] < 0x80200000 ? Text(Regs[4]) : "");
                if (ret is { } v) Regs[2] = v;
                pc = Regs[31];
                continue;
            }
            uint w = Word(pc), next = pc + 4;
            int op = (int)(w >> 26), rs = (int)(w >> 21) & 31, rt = (int)(w >> 16) & 31, rd = (int)(w >> 11) & 31, sh = (int)(w >> 6) & 31;
            short imm = (short)w; uint a = Regs[rs], b = Regs[rt];
            var pendingLoad = load; load = null; var pendingJump = jump; jump = null;
            (int Reg, uint Value)? write = null;
            uint Branch() => pc + 4 + (uint)(imm << 2);
            uint Ea() => a + (uint)imm;
            switch (op)
            {
                case 0:
                    switch (w & 63)
                    {
                        case 0x00: write = (rd, b << sh); break;
                        case 0x02: write = (rd, b >> sh); break;
                        case 0x03: write = (rd, (uint)((int)b >> sh)); break;
                        case 0x04: write = (rd, b << (int)(a & 31)); break;
                        case 0x06: write = (rd, b >> (int)(a & 31)); break;
                        case 0x08: jump = a; break;
                        case 0x09: jump = a; write = (rd, pc + 8); break;
                        case 0x10: write = (rd, _hi); break;
                        case 0x12: write = (rd, _lo); break;
                        case 0x18: { long p = (long)(int)a * (int)b; _lo = (uint)p; _hi = (uint)(p >> 32); break; }
                        case 0x19: { ulong p = (ulong)a * b; _lo = (uint)p; _hi = (uint)(p >> 32); break; }
                        case 0x1A: _lo = (uint)((int)a / (int)b); _hi = (uint)((int)a % (int)b); break;
                        case 0x1B: _lo = a / b; _hi = a % b; break;
                        case 0x21: write = (rd, a + b); break;
                        case 0x23: write = (rd, a - b); break;
                        case 0x24: write = (rd, a & b); break;
                        case 0x25: write = (rd, a | b); break;
                        case 0x26: write = (rd, a ^ b); break;
                        case 0x27: write = (rd, ~(a | b)); break;
                        case 0x2A: write = (rd, (int)a < (int)b ? 1u : 0u); break;
                        case 0x2B: write = (rd, a < b ? 1u : 0u); break;
                        default: throw new InvalidOperationException($"Unexpected instruction {w:X8} at {pc:X8}.");
                    }
                    break;
                case 1: if (rt == 1 ? (int)a >= 0 : rt == 0 ? (int)a < 0 : throw new InvalidOperationException($"Unexpected instruction {w:X8} at {pc:X8}.")) jump = Branch(); break;
                case 2: jump = (pc & 0xF0000000) | ((w & 0x3FFFFFF) << 2); break;
                case 3: jump = (pc & 0xF0000000) | ((w & 0x3FFFFFF) << 2); write = (31, pc + 8); break;
                case 4: if (a == b) jump = Branch(); break;
                case 5: if (a != b) jump = Branch(); break;
                case 6: if ((int)a <= 0) jump = Branch(); break;
                case 7: if ((int)a > 0) jump = Branch(); break;
                case 9: write = (rt, a + (uint)imm); break;
                case 10: write = (rt, (int)a < imm ? 1u : 0u); break;
                case 11: write = (rt, a < (uint)(int)imm ? 1u : 0u); break;
                case 12: write = (rt, a & (ushort)imm); break;
                case 13: write = (rt, a | (ushort)imm); break;
                case 14: write = (rt, a ^ (ushort)imm); break;
                case 15: write = (rt, (uint)(ushort)imm << 16); break;
                case 18 when rs >= 16: Project(w, pc); break;
                case 18 when rs == 0: load = (rt, Geometry[rd]); break;
                case 18 when rs == 4: Geometry[rd] = b; break;
                case 18 when rs == 6: GeometryControl[rd] = b; break;
                case 32: load = (rt, (uint)(int)(sbyte)Byte(Ea())); break;
                case 33: load = (rt, (uint)(int)(short)(Byte(Ea()) | Byte(Ea() + 1) << 8)); break;
                case 36: load = (rt, Byte(Ea())); break;
                case 37: load = (rt, (uint)(Byte(Ea()) | Byte(Ea() + 1) << 8)); break;
                case 35: load = (rt, Word(Ea())); break;
                case 40: SetByte(Ea(), (byte)b); break;
                case 41: SetByte(Ea(), (byte)b); SetByte(Ea() + 1, (byte)(b >> 8)); break;
                case 43: SetWord(Ea(), b); break;
                default: throw new InvalidOperationException($"Unexpected instruction {w:X8} at {pc:X8}.");
            }
            if (pendingLoad is { } pl && pl.Reg != 0) Regs[pl.Reg] = pl.Value;
            if (write is { } wr && wr.Reg != 0) Regs[wr.Reg] = wr.Value;
            pc = pendingJump ?? next;
        }
        if (load is { } last && last.Reg != 0) Regs[last.Reg] = last.Value;
    }
}
