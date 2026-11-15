using System.Buffers.Binary;

/// <summary>A tiny MIPS I assembler for synthetic overlays: instructions in order from a base address, labels, and
/// branch/jump/hi-lo fix-ups resolved by <see cref="Build"/>.</summary>
internal sealed class Asm(uint baseAddress)
{
    private readonly List<uint> _words = [];
    private readonly Dictionary<string, uint> _labels = [];
    private readonly List<(int Index, string Label, char Kind)> _fixups = [];
    public uint Base => baseAddress;
    public uint Here => baseAddress + 4 * (uint)_words.Count;
    public uint this[string label] => _labels[label];

    public Asm L(string label) { _labels[label] = Here; return this; }
    public Asm W(uint w) { _words.Add(w); return this; }
    public Asm Words(int n, uint value = 0) { for (int i = 0; i < n; i++) _words.Add(value); return this; }
    /// <summary>A word holding a label's address (jump table entry).</summary>
    public Asm Addr(string label) { _fixups.Add((_words.Count, label, 'a')); _words.Add(0); return this; }

    private static uint I(int op, int rs, int rt, int imm) => (uint)op << 26 | (uint)rs << 21 | (uint)rt << 16 | (uint)imm & 0xFFFF;
    private static uint R(int rs, int rt, int rd, int sh, int fn) => (uint)rs << 21 | (uint)rt << 16 | (uint)rd << 11 | (uint)sh << 6 | (uint)fn;

    public Asm Nop() => W(0);
    public Asm Addiu(int rt, int rs, int imm) => W(I(9, rs, rt, imm));
    public Asm Slti(int rt, int rs, int imm) => W(I(10, rs, rt, imm));
    public Asm Sltiu(int rt, int rs, int imm) => W(I(11, rs, rt, imm));
    public Asm Andi(int rt, int rs, int imm) => W(I(12, rs, rt, imm));
    public Asm Ori(int rt, int rs, int imm) => W(I(13, rs, rt, imm));
    public Asm Lui(int rt, int imm) => W(I(15, 0, rt, imm));
    public Asm Lw(int rt, int off, int rs) => W(I(35, rs, rt, off));
    public Asm Lh(int rt, int off, int rs) => W(I(33, rs, rt, off));
    public Asm Lbu(int rt, int off, int rs) => W(I(36, rs, rt, off));
    public Asm Sw(int rt, int off, int rs) => W(I(43, rs, rt, off));
    public Asm Sh(int rt, int off, int rs) => W(I(41, rs, rt, off));
    public Asm Sb(int rt, int off, int rs) => W(I(40, rs, rt, off));
    public Asm Addu(int rd, int rs, int rt) => W(R(rs, rt, rd, 0, 0x21));
    public Asm Sll(int rd, int rt, int sh) => W(R(0, rt, rd, sh, 0));
    public Asm Jr(int rs) => W(R(rs, 0, 0, 0, 8));
    public Asm Jalr(int rs) => W(R(rs, 0, 31, 0, 9));
    public Asm Jal(uint target) => W(3u << 26 | (target >> 2 & 0x3FFFFFF));
    public Asm J(string label) { _fixups.Add((_words.Count, label, 'j')); return W(2u << 26); }
    public Asm Beq(int rs, int rt, string label) { _fixups.Add((_words.Count, label, 'b')); return W(I(4, rs, rt, 0)); }
    public Asm Bne(int rs, int rt, string label) { _fixups.Add((_words.Count, label, 'b')); return W(I(5, rs, rt, 0)); }
    /// <summary>lui rt, hi(label) (the matching low half goes in the next instruction given with <see cref="Lo"/>).</summary>
    public Asm Hi(int rt, string label) { _fixups.Add((_words.Count, label, 'h')); return W(I(15, 0, rt, 0)); }
    /// <summary>An I-type instruction whose immediate is lo(label).</summary>
    public Asm Lo(int op, int rt, int rs, string label) { _fixups.Add((_words.Count, label, 'l')); return W(I(op, rs, rt, 0)); }
    /// <summary>lui + lw of an absolute address.</summary>
    public Asm LoadGlobal(int rt, uint address) => Lui(rt, (int)((address + 0x8000) >> 16)).Lw(rt, (short)(address & 0xFFFF), rt);

    public byte[] Build(int padTo = 0)
    {
        foreach (var (index, label, kind) in _fixups)
        {
            uint t = _labels[label], pc = baseAddress + 4 * (uint)index, w = _words[index];
            _words[index] = kind switch
            {
                'b' => (w & 0xFFFF0000) | ((uint)((int)(t - pc - 4) >> 2) & 0xFFFF),
                'j' => (w & 0xFC000000) | (t >> 2 & 0x3FFFFFF),
                'h' => (w & 0xFFFF0000) | ((t + 0x8000) >> 16 & 0xFFFF),
                'l' => (w & 0xFFFF0000) | (t & 0xFFFF),
                _ => t,
            };
        }
        int n = Math.Max(_words.Count * 4, padTo);
        byte[] bytes = new byte[n];
        for (int i = 0; i < _words.Count; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 * i), _words[i]);
        return bytes;
    }
}

/// <summary>Runs MIPS I code (delay slots and load delays as the console has them) over a sparse memory with images
/// mapped at their addresses. A call into the executable (below <see cref="ExeEnd"/>) returns at once with
/// <see cref="ExeResult"/>'s value and is counted in <see cref="Calls"/>.</summary>
internal sealed class Cpu
{
    public const uint ExeEnd = 0x8006D264;
    public uint[] Reg = new uint[32];
    public Dictionary<uint, byte> Mem = [];
    public List<(uint Base, byte[] Bytes)> Images = [];
    public Dictionary<uint, int> Calls = [];
    public Func<uint, Cpu, uint>? ExeResult;
    private uint _hi, _lo;

    public byte R8(uint a)
    {
        if (Mem.TryGetValue(a, out byte b)) return b;
        foreach (var (start, bytes) in Images) if (a >= start && a < start + (uint)bytes.Length) return bytes[a - start];
        return 0;
    }
    public uint R32(uint a) => (uint)(R8(a) | R8(a + 1) << 8 | R8(a + 2) << 16 | R8(a + 3) << 24);
    public void W8(uint a, byte v) => Mem[a] = v;
    public void W32(uint a, uint v) { for (int i = 0; i < 4; i++) Mem[a + (uint)i] = (byte)(v >> (8 * i)); }

    /// <summary>Calls <paramref name="function"/> and runs until it returns (ra = a stop address).</summary>
    public void Call(uint function, uint sp = 0x801F0000)
    {
        const uint Stop = 0x80000004;
        Reg[29] = sp; Reg[31] = Stop;
        Run(function, Stop);
    }

    public void Run(uint pc, uint stop)
    {
        uint next = pc + 4;
        (int Reg, uint Value)? pending = null;
        uint? deferred = null, deferNow = null;
        for (int steps = 0; pc != stop; steps++)
        {
            deferNow = deferred; deferred = null;
            if (steps > 200000) throw new InvalidOperationException($"The code did not reach 0x{stop:X8} (at 0x{pc:X8}).");
            if (pc < ExeEnd) throw new InvalidOperationException($"The code jumped into the executable at 0x{pc:X8}.");
            uint w = R32(pc), after = next + 4;
            int op = (int)(w >> 26), rs = (int)(w >> 21 & 31), rt = (int)(w >> 16 & 31), rd = (int)(w >> 11 & 31), sh = (int)(w >> 6 & 31), fn = (int)(w & 63);
            uint imm = w & 0xFFFF, simm = (uint)(short)imm, a = Reg[rs], b = Reg[rt];
            (int Reg, uint Value)? load = null;
            void Set(int r, uint v) { if (r != 0) Reg[r] = v; if (pending is { } p && p.Reg == r) pending = null; }
            uint Target() => pc + 4 + (simm << 2);
            switch (op)
            {
                case 0:
                    switch (fn)
                    {
                        case 0x00: Set(rd, b << sh); break;
                        case 0x02: Set(rd, b >> sh); break;
                        case 0x03: Set(rd, (uint)((int)b >> sh)); break;
                        case 0x08: after = a; break;
                        case 0x09:
                            if (a < ExeEnd) deferred = a;
                            else { Set(rd, pc + 8); after = a; }
                            break;
                        case 0x10: Set(rd, _hi); break;
                        case 0x12: Set(rd, _lo); break;
                        case 0x18: { long m = (long)(int)a * (int)b; _hi = (uint)(m >> 32); _lo = (uint)m; break; }
                        case 0x20: case 0x21: Set(rd, a + b); break;
                        case 0x22: case 0x23: Set(rd, a - b); break;
                        case 0x24: Set(rd, a & b); break;
                        case 0x25: Set(rd, a | b); break;
                        case 0x2A: Set(rd, (int)a < (int)b ? 1u : 0); break;
                        case 0x2B: Set(rd, a < b ? 1u : 0); break;
                        default: throw new InvalidOperationException($"Unknown instruction 0x{w:X8} at 0x{pc:X8}.");
                    }
                    break;
                case 2: after = (pc + 4 & 0xF0000000) | (w & 0x03FFFFFF) << 2; break;
                case 3:
                    {
                        uint t = (pc + 4 & 0xF0000000) | (w & 0x03FFFFFF) << 2;
                        if (t < ExeEnd) deferred = t;
                        else { Set(31, pc + 8); after = t; }
                        break;
                    }
                case 4: if (a == b) after = Target(); break;
                case 5: if (a != b) after = Target(); break;
                case 6: if ((int)a <= 0) after = Target(); break;
                case 7: if ((int)a > 0) after = Target(); break;
                case 9: Set(rt, a + simm); break;
                case 0x0A: Set(rt, (int)a < (int)simm ? 1u : 0); break;
                case 0x0B: Set(rt, a < simm ? 1u : 0); break;
                case 0x0C: Set(rt, a & imm); break;
                case 0x0D: Set(rt, a | imm); break;
                case 0x0F: Set(rt, imm << 16); break;
                case 0x20: load = (rt, (uint)(sbyte)R8(a + simm)); break;
                case 0x21: load = (rt, (uint)(short)(R8(a + simm) | R8(a + simm + 1) << 8)); break;
                case 0x23: load = (rt, R32(a + simm)); break;
                case 0x24: load = (rt, R8(a + simm)); break;
                case 0x25: load = (rt, (uint)(R8(a + simm) | R8(a + simm + 1) << 8)); break;
                case 0x28: Mem[a + simm] = (byte)b; break;
                case 0x29: Mem[a + simm] = (byte)b; Mem[a + simm + 1] = (byte)(b >> 8); break;
                case 0x2B: W32(a + simm, b); break;
                default: throw new InvalidOperationException($"Unknown instruction 0x{w:X8} at 0x{pc:X8}.");
            }
            if (pending is { } done && done.Reg != 0) Reg[done.Reg] = done.Value;
            pending = load;
            // A call into the executable happens once its delay slot has run (the slot sets its arguments).
            if (deferNow is uint call)
            {
                if (pending is { } p2 && p2.Reg != 0) { Reg[p2.Reg] = p2.Value; pending = null; }
                Calls[call] = Calls.GetValueOrDefault(call) + 1;
                Reg[2] = ExeResult?.Invoke(call, this) ?? 0;
            }
            pc = next; next = after;
        }
        if (pending is { } last && last.Reg != 0) Reg[last.Reg] = last.Value;
    }
}
