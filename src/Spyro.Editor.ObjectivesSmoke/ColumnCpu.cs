using System.Buffers.Binary;

/// <summary>A tiny R3000 subset (the instructions the column's select and kind-counter routines and the save map's gateway
/// and leaf use), with branch and load delay slots, over word memory. A test interpreter, not an emulator.</summary>
sealed class ColumnCpu
{
    private readonly Dictionary<uint, uint> _memory = [];
    public uint[] Regs { get; } = new uint[32];
    private uint _hi, _lo;
    public uint Get(uint address) => _memory.TryGetValue(address & ~3u, out uint w) ? w : 0;
    public void Put(uint address, uint word) => _memory[address] = word;
    public void Put(uint address, IEnumerable<uint> words) { foreach (uint w in words) { Put(address, w); address += 4; } }

    /// <summary>Calls the routine at <paramref name="pc"/> until it returns (jr ra to <see cref="Return"/>).</summary>
    public void Call(uint pc, int limit = 20000)
    {
        Regs[31] = Return;
        uint? jump = null; (int Reg, uint Value)? load = null; int steps = 0;
        while (pc != Return || jump != null)
        {
            if (++steps > limit) throw new InvalidOperationException("The routine did not return.");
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
                        case 0x10: write = (rd, _hi); break;
                        case 0x1B: _lo = a / b; _hi = a % b; break;
                        case 0x21: write = (rd, a + b); break;
                        default: throw new InvalidOperationException($"Unexpected instruction {w:X8} at {pc:X8}.");
                    }
                    break;
                case 1: if (rt == 1 ? (int)a >= 0 : (int)a < 0) jump = Branch(); break;
                case 2: jump = (pc & 0xF0000000) | ((w & 0x3FFFFFF) << 2); break;
                case 4: if (a == b) jump = Branch(); break;
                case 5: if (a != b) jump = Branch(); break;
                case 9: write = (rt, a + (uint)imm); break;
                case 11: write = (rt, a < (uint)(int)imm ? 1u : 0u); break;
                case 12: write = (rt, a & (ushort)imm); break;
                case 13: write = (rt, a | (ushort)imm); break;
                case 15: write = (rt, (uint)(ushort)imm << 16); break;
                case 33: { uint at = a + (uint)imm; load = (rt, (uint)(int)(short)(Get(at) >> (int)(8 * (at & 2)))); break; }
                case 35: load = (rt, Get(a + (uint)imm)); break;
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
