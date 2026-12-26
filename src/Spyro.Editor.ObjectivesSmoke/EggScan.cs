using Spyro.Editor.Core.Universal;

/// <summary>The dragonfly eggs' update on a test CPU (2026-12-21). It walks the game's list of the objects near Spyro and stops at an
/// entry that isn't one (a rescue can leave its scene's data there). 1.0.3 took everything past the PlayStation's 2 MB for such an
/// entry, but an "Emulator (8 MB RAM)" build loads its levels there: no egg turned or could be picked up.</summary>
static class EggScan
{
    const uint List = 0x800700F4, Code = 0x800A0000, Spyro = 0x80078A58, SpawnPointer = 0x800758E4, Spawn = 0x80050000;
    const uint MarkCollected = 0x8003B854, FreeMoby = 0x80052568, Marked = 0x80060000, Freed = 0x80060004;
    static int _checks;
    static void Check(bool ok, string what) { _checks++; if (!ok) throw new InvalidOperationException("FAILED: " + what); }

    static ColumnCpu Scene(uint rows, int egg)
    {
        var cpu = new ColumnCpu();
        cpu.Put(Code, ColumnCpu.Words(UniversalSpecialBehaviors.DragonflyEggUpdateCode([.. UniversalDragonflyEggs.Variants.Select(v => v.Class)], Code)));
        cpu.Put(MarkCollected, [0x3C088006, 0x03E00008, 0xAD050000]);  // the row marked and the row freed, kept for the checks
        cpu.Put(FreeMoby, [0x3C088006, 0x03E00008, 0xAD040004]);
        cpu.Put(Spawn, [0x03E00008, 0]);
        cpu.Put(SpawnPointer, Spawn);
        cpu.Put(0x80075828, rows); cpu.Put(0x80075890, rows + 4 * 0x58); cpu.Put(0x80075964, 5);
        cpu.Put(Spyro, [90000, 60000, 5000]);
        for (uint k = 0; k < 4; k++)
        {
            cpu.Put(rows + k * 0x58 + 0x0C, [90000 + 20000 * k, 60000, 5000]);
            cpu.Put(rows + k * 0x58 + 0x34, (uint)(k == 1 ? 77 : egg) << 16);  // row 1 is another object
        }
        return cpu;
    }

    public static int Run()
    {
        _checks = 0;
        int egg = UniversalDragonflyEggs.Variants[0].Class;
        foreach (var mode in new[] { GameMemoryMode.PlayStation2MB, GameMemoryMode.Emulator8MB })
        {
            using var scope = GameRam.Use(mode);
            bool extended = mode == GameMemoryMode.Emulator8MB;
            // (An 8 MB build played on a console keeps its levels low, NativeExtendedRam.)
            foreach (uint rows in extended ? new[] { 0x80130000u, GameRam.ExtendedSceneBase + 0x8000, GameRam.ExtendedSceneTop - 0x1000 } : [0x80130000u])
            {
                string what = $"{mode}, objects at 0x{rows:X8}";
                uint Row(uint k) => rows + k * 0x58;
                int Turn(ColumnCpu cpu, uint k) => (int)(cpu.Get(Row(k) + 0x44) >> 16 & 0xFF);
                var cpu = Scene(rows, egg);
                cpu.Put(List, [Row(1), Row(2), Row(3), 0, Row(0)]);
                cpu.Call(Code);
                Check(Turn(cpu, 2) == 3 && Turn(cpu, 3) == 3, $"{what}: the eggs near Spyro turn");
                Check(Turn(cpu, 1) == 0 && Turn(cpu, 0) == 0 && cpu.Get(Marked) == 0, $"{what}: another object, and what is after the list's end, is left alone");
                cpu.Put(List, [Row(1), Row(0), 0]);
                cpu.Call(Code);
                Check(cpu.Get(Marked) == Row(0) && cpu.Get(Freed) == Row(0), $"{what}: Spyro picks up the egg he touches");
                foreach (uint bad in new uint[] { 0x01000100, Row(2) + 2, extended ? 0x80400000 - 0x40 : 0x80200000 - 0x40, 0xFFFFFFFC })
                {
                    var scene = Scene(rows, egg);
                    scene.Put(List, [Row(2), bad, Row(3)]);
                    scene.Call(Code);
                    Check(Turn(scene, 2) == 3 && Turn(scene, 3) == 0, $"{what}: the pass ends at 0x{bad:X8}, which is no object");
                }
            }
        }
        return _checks;
    }
}
