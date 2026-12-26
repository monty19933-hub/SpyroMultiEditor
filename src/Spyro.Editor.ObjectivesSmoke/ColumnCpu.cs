using System.Buffers.Binary;

/// <summary>A tiny R3000 subset (the instructions the column's routines, the pictures' code and the save map's gateway and
/// leaf use), with branch and load delay slots, over word memory. A test interpreter, not an emulator.</summary>
sealed class ColumnCpu
{
    private readonly Dictionary<uint, uint> _memory = [];
    public uint[] Regs { get; } = new uint[32];
    private uint _hi, _lo;
    public uint Get(uint address) => _memory.TryGetValue(address & ~3u, out uint w) ? w : 0;
    public void Put(uint address, uint word) => _memory[address] = word;
    public void Put(uint address, IEnumerable<uint> words) { foreach (uint w in words) { Put(address, w); address += 4; } }

    /// <summary>The game's own routines: what each does instead of running (the registers a call may change are spoilt after).</summary>
    public Dictionary<uint, Action<ColumnCpu>> Handlers { get; } = [];
    private static readonly int[] Scratch = [1, 3, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 24, 25];

    /// <summary>Calls the routine at <paramref name="pc"/> until it returns (jr ra to <see cref="Return"/>).</summary>
    public void Call(uint pc, int limit = 20000)
    {
        Regs[31] = Return;
        uint? jump = null; (int Reg, uint Value)? load = null; int steps = 0;
        while (pc != Return || jump != null)
        {
            if (++steps > limit) throw new InvalidOperationException("The routine did not return.");
            if (jump == null && Handlers.TryGetValue(pc, out var own))
            {
                if (load is { } early && early.Reg != 0) Regs[early.Reg] = early.Value;
                load = null; own(this);
                foreach (int r in Scratch) Regs[r] = 0xDEAD0000u + (uint)r;
                pc = Regs[31]; continue;
            }
            uint w = Get(pc), next = pc + 4;
            int op = (int)(w >> 26), rs = (int)(w >> 21) & 31, rt = (int)(w >> 16) & 31, rd = (int)(w >> 11) & 31, sh = (int)(w >> 6) & 31;
            short imm = (short)w; uint a = Regs[rs], b = Regs[rt];
            var pendingLoad = load; load = null; var pendingJump = jump; jump = null;
            (int Reg, uint Value)? write = null;
            uint Branch() => pc + 4 + (uint)(imm << 2);
            switch (op)
            {
                case 0:
                    switch (w & 63)
                    {
                        case 0: write = (rd, b << sh); break;
                        case 2: write = (rd, b >> sh); break;
                        case 6: write = (rd, b >> (int)(a & 31)); break;
                        case 8: jump = a; break;
                        case 9: jump = a; write = (rd, pc + 8); break;
                        case 0x10: write = (rd, _hi); break;
                        case 0x12: write = (rd, _lo); break;
                        case 0x1B: _lo = a / b; _hi = a % b; break;
                        case 0x21: write = (rd, a + b); break;
                        case 0x23: write = (rd, a - b); break;
                        case 0x25: write = (rd, a | b); break;
                        case 0x2B: write = (rd, a < b ? 1u : 0u); break;
                        default: throw new InvalidOperationException($"Unexpected instruction {w:X8} at {pc:X8}.");
                    }
                    break;
                case 1: if (rt == 1 ? (int)a >= 0 : (int)a < 0) jump = Branch(); break;
                case 2: jump = (pc & 0xF0000000) | ((w & 0x3FFFFFF) << 2); break;
                case 3: jump = (pc & 0xF0000000) | ((w & 0x3FFFFFF) << 2); write = (31, pc + 8); break;
                case 4: if (a == b) jump = Branch(); break;
                case 5: if (a != b) jump = Branch(); break;
                case 9: write = (rt, a + (uint)imm); break;
                case 11: write = (rt, a < (uint)(int)imm ? 1u : 0u); break;
                case 12: write = (rt, a & (ushort)imm); break;
                case 13: write = (rt, a | (ushort)imm); break;
                case 15: write = (rt, (uint)(ushort)imm << 16); break;
                case 33: { uint at = a + (uint)imm; load = (rt, (uint)(int)(short)(Get(at) >> (int)(8 * (at & 2)))); break; }
                case 35: load = (rt, Get(a + (uint)imm)); break;
                case 36: { uint at = a + (uint)imm; load = (rt, Get(at) >> (int)(8 * (at & 3)) & 0xFF); break; }
                case 37: { uint at = a + (uint)imm; load = (rt, Get(at) >> (int)(8 * (at & 2)) & 0xFFFF); break; }
                case 40: { uint at = a + (uint)imm; int s = (int)(8 * (at & 3)); Put(at & ~3u, Get(at) & ~(0xFFu << s) | (b & 0xFF) << s); break; }
                case 43: Put(a + (uint)imm, b); break;
                default: throw new InvalidOperationException($"Unexpected instruction {w:X8} at {pc:X8}.");
            }
            if (pendingLoad is { } pl && pl.Reg != 0) Regs[pl.Reg] = pl.Value;
            if (write is { } wr && wr.Reg != 0) Regs[wr.Reg] = wr.Value;
            pc = pendingJump ?? next;
        }
        if (load is { } last && last.Reg != 0) Regs[last.Reg] = last.Value;
    }

    public const uint Return = 0x80010000;

    public static uint[] Words(byte[] b) => [.. Enumerable.Range(0, b.Length / 4).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(4 * i)))];
}
