using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Source-free checks: synthetic overlays (a source level whose update handles classes 100, 200, 300 and 301
/// and whose spawn function sets up 301; a destination that handles only 100), the switch reader, the code analysis, the
/// bundle run on a test CPU, model faces, texture room, the sound table, the edits file and a whole bring on synthetic
/// level entries, loaded as the game's loader would.</summary>
internal static partial class SourceFree
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    private static void CreatureLinks()
    {
        // Crystal Glacier, green bug 67. A guest using this behaviour in seed 777
        // tried to read object 84358 when the link at +0x30 moved with its home.
        var from = (X: 32696, Y: 23552, Z: 11049);
        var to = (X: 116992, Y: 119552, Z: 12900);
        byte[] data = new byte[0x48];
        void Set(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(offset), value);
        int Get(int offset) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset));
        Set(12, from.X); Set(16, from.Y); Set(20, from.Z);
        Set(0x30, 62); Set(0x34, 63); Set(0x38, 2);
        Set(0x3C, from.X); Set(0x40, from.Y); Set(0x44, from.Z);
        int moved = Spyro2ObjectImport.MoveCoordinates(data, [(0x40, 0)], from, to);
        Check(moved == 1 && (Get(12), Get(16), Get(20)) == to, "move the guest's home");
        Check((Get(0x30), Get(0x34), Get(0x38)) == (62, 63, 2), "preserve both object links and their count");
        Check((Get(0x3C), Get(0x40), Get(0x44)) == from, "a pointer blocks movement of the whole triple");
        bool Detached(int destination) => Spyro2ObjectImport.DetachBugLinks(data, 0, 80, 11, destination, 233);
        Check(!Detached(11) && Get(0x38) == 2, "valid local neighbours stay connected");
        bool Rejected()
        {
            try { Detached(11); return false; }
            catch (InvalidDataException) { return true; }
        }
        Set(0x30, 84358);
        Check(Rejected(), "reject an out-of-range neighbour before export");
        Set(0x30, 62); Set(0x38, 3);
        Check(Rejected(), "reject a count that overruns the two neighbour slots");
        Set(0x38, 2);
        Check(!Spyro2ObjectImport.DetachBugLinks(data, 0, 372, 11, 1, 233) && Get(0x38) == 2,
            "Robotica Farms' bug uses different settings");
        Check(Detached(1) && !Detached(1) && (Get(0x30), Get(0x34), Get(0x38)) == (0, 0, 0) && Get(0x3C) == from.X,
            "cross-level copies clear only the two links and count, even when both numbers exist in the destination");
    }

    public static int Run()
    {
        try
        {
            CreatureLinks();
            Overlays();
            Bundle();
            Refusals();
            Needs();
            Faces();
            Space();
            Sounds();
            EditsFile();
            Whole();
            Console.WriteLine($"SPYRO2_OBJECTS_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine($"FAILED after {_checks} checks: {e.Message}");
            Console.WriteLine(e.StackTrace);
            return 1;
        }
    }

    internal const uint Base = Spyro2Overlay.Base, Marker = 0x801E0000;
    private const int Zero = 0, At = 1, V0 = 2, V1 = 3, A0 = 4, A1 = 5, T0 = 8, T6 = 14, S0 = 16, S1 = 17, S4 = 20, Sp = 29, Ra = 31;

    /// <summary>An overlay: data (jump tables), update, spawn, particle update, particle spawn.</summary>
    internal static (byte[] Bytes, Asm Asm) Overlay(bool source)
    {
        var a = new Asm(Base);
        a.L("tbl200").Addr("t200_0").Addr("t200_1");
        a.L("ptable");
        for (int k = 0; k < 83; k++) a.Addr(k == 5 ? "p5" : "pdef");
        a.Words(4);
        // Update.
        a.L("update").Addiu(Sp, Sp, -64).Sw(Ra, 60, Sp).Sw(S4, 56, Sp).Sw(S1, 52, Sp)
            .Lui(T6, 0x8007).Addiu(T6, T6, -31248)
            .Jal(Spyro2Overlay.BuildActiveList).Sw(T6, 32, Sp)
            .Lw(A0, 32, Sp).Jal(Spyro2Overlay.StepAnimations).Addiu(A1, Zero, 2)
            .L("loop").Lw(T6, 32, Sp).Nop().Lw(S4, 0, T6).Addiu(T6, T6, 4).Beq(S4, Zero, "end").Sw(T6, 32, Sp)
            .L("head").Lbu(V0, 72, S4).Nop().Sltiu(V0, V0, 128).Beq(V0, Zero, "next").Nop()
            .Lbu(V0, 66, S4).Lh(V1, 54, S4).Andi(V0, V0, 1);
        if (source)
        {
            a.Addiu(V0, Zero, 200).Beq(V1, V0, "case200").Slti(V0, V1, 200).Bne(V0, Zero, "lower").Addiu(V0, Zero, 300)
                .Beq(V1, V0, "case300").Addiu(V0, Zero, 301).Beq(V1, V0, "case301").Nop().J("next").Nop()
                .L("lower").Addiu(V0, Zero, 100).Beq(V1, V0, "case100").Addiu(S1, S4, 12).J("next").Nop()
                .L("case100").Addiu(T0, Zero, 0xA1).Sb(T0, 0x49, S4).J("next").Nop()
                .L("case200").Lbu(V0, 72, S4).Nop().Sltiu(At, V0, 2).Beq(At, Zero, "next").Sll(V0, V0, 2)
                .Hi(At, "tbl200").Addu(At, At, V0).Lo(35, V0, At, "tbl200").Nop().Jr(V0).Nop()
                .L("t200_0").Addiu(T0, Zero, 0x20).Sb(T0, 0x49, S4).J("next").Nop()
                .L("t200_1").Addiu(T0, Zero, 0x21).Sb(T0, 0x49, S4).J("next").Nop()
                .L("case300").LoadGlobal(V0, Spyro2Overlay.SpawnGlobal).Addiu(A0, Zero, 301).Jalr(V0).Addu(A1, S4, Zero)
                .Sw(V0, 0x4C, S4).Addiu(T0, Zero, 0x30).Sb(T0, 0x49, S4)
                .LoadGlobal(V0, Spyro2Overlay.ParticleSpawnGlobal).Addiu(A0, Zero, 1).Jalr(V0).Addiu(A1, Zero, 5)
                .J("next").Nop()
                .L("case301").Addiu(T0, Zero, 0x31).Sb(T0, 0x49, S4).J("next").Nop();
        }
        else
        {
            a.Addiu(V0, Zero, 100).Beq(V1, V0, "case100").Nop().J("next").Nop()
                .L("case100").Addiu(T0, Zero, 0xB1).Sb(T0, 0x49, S4).J("next").Nop()
                .L("t200_0").L("t200_1");
        }
        a.L("next").Lw(T6, 32, Sp).Nop().Lw(S4, 0, T6).Addiu(T6, T6, 4).Bne(S4, Zero, "head").Sw(T6, 32, Sp)
            .L("end").Lw(Ra, 60, Sp).Lw(S4, 56, Sp).Lw(S1, 52, Sp).Addiu(Sp, Sp, 64).Jr(Ra).Nop();
        // Spawn (class in a0, parent in a1).
        a.L("spawn").Addiu(Sp, Sp, -32).Sw(Ra, 28, Sp).Sw(S1, 24, Sp).Sw(S0, 20, Sp).Addu(S1, A0, Zero)
            .Jal(Spyro2Overlay.TakeDynamicSlot).Nop().Addu(S0, V0, Zero).Sh(S1, 54, S0)
            .Addiu(V0, Zero, source ? 301 : 999).Beq(S1, V0, "init").Nop().J("sdone").Nop()
            .L("init").Addiu(T0, Zero, source ? 0x77 : 0x99).Sb(T0, 0x49, S0)
            .L("sdone").Addu(V0, S0, Zero).Lw(Ra, 28, Sp).Lw(S1, 24, Sp).Lw(S0, 20, Sp).Jr(Ra).Addiu(Sp, Sp, 32);
        // Particle update and spawn.
        a.L("pupdate").Addiu(Sp, Sp, -8).Addiu(Sp, Sp, 8).Jr(Ra).Nop();
        a.L("pspawn").Addiu(Sp, Sp, -8).Jal(Spyro2Overlay.TakeParticle).Nop().Sltiu(V0, A1, 83).Beq(V0, Zero, "pdef").Sll(V0, A1, 2)
            .Hi(At, "ptable").Addu(At, At, V0).Lo(35, V0, At, "ptable").Nop().Jr(V0).Nop()
            .L("p5").Addiu(T0, Zero, source ? 0x5A : 0x5B).Lui(At, (int)(Marker >> 16)).Sb(T0, 0, At)
            .L("pdef").Addiu(Sp, Sp, 8).Jr(Ra).Nop();
        return (a.Build(4096), a);
    }

    private static void Overlays()
    {
        var level = Spyro2Levels.All[3];
        var (bytes, asm) = Overlay(source: true);
        var o = Spyro2Overlay.Parse(level, bytes);
        Check(o.Update.Function == asm["update"] && o.UpdateReturn == asm["end"] + 16, "overlay: the update function and its one return");
        Check(o.Update.Cases.Count == 4 && o.Update.Cases[100] == asm["case100"] && o.Update.Cases[200] == asm["case200"] && o.Update.Cases[300] == asm["case300"] && o.Update.Cases[301] == asm["case301"], "overlay: the update switch's cases");
        Check(o.Update.Default == asm["next"] && !o.Update.Handles(201), "overlay: classes without a case go to the next object");
        Check(o.Update.Traces[100].Contains(0x26910000u | 12) && o.Update.Traces[100][0] == 0x30420001, "overlay: a case's trace keeps the tree's delay slots and the loop head's own work");
        Check(o.Spawn.Function == asm["spawn"] && o.Spawn.Cases.Count == 1 && o.Spawn.Cases[301] == asm["init"] && o.Spawn.Default == asm["sdone"], "overlay: the spawn function's switch");
        Check(o.ParticleSpawner == asm["pspawn"] && o.ParticleKinds.SetEquals([5]) && o.ParticleKindCount == 83, "overlay: the particle kinds the spawner implements");
        Check(o.CodeStart == asm["update"], "overlay: its data lies before its first function");
        var c300 = Spyro2CodeReach.Analyse(o, 300, withSpawn: false);
        Check(c300.Problems.Count == 0 && c300.Spawns.SetEquals([301]) && c300.ParticleKinds.SetEquals([5]), "code: class 300 makes a 301 and uses particle kind 5");
        var c200 = Spyro2CodeReach.Analyse(o, 200, withSpawn: false);
        Check(c200.JumpTables.Count == 1 && c200.JumpTables[0].Table == asm["tbl200"] && c200.JumpTables[0].Count == 2, "code: class 200's jump table is found");
        Check(c200.Code.Contains(asm["t200_1"]) && !c200.Code.Contains(asm["case300"]), "code: class 200 reaches its table's targets and no other case");
        var c301 = Spyro2CodeReach.Analyse(o, 301, withSpawn: true);
        Check(c301.SpawnEntry == asm["init"] && c301.Code.Contains(asm["sdone"]), "code: a spawn set-up runs to the spawn function's end");
        var bad = (byte[])bytes.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(bad.AsSpan((int)(asm["end"] + 16 - Base)), 0);
        bool refused = false;
        try { _ = Spyro2Overlay.Parse(level, bad); } catch (InvalidDataException) { refused = true; }
        Check(refused, "overlay: an update without its return is refused");
    }

    /// <summary>The destination's update runs, then the copy: each class goes to its own code once.</summary>
    private static void Bundle()
    {
        var (src, _) = Overlay(source: true);
        var (dst, dasm) = Overlay(source: false);
        var a = Spyro2Overlay.Parse(Spyro2Levels.All[3], src);
        var b = Spyro2Overlay.Parse(Spyro2Levels.All[1], dst);
        var result = Spyro2CodeBundle.Build(b, dst, [new Spyro2CodeSource(a, new HashSet<int> { 200, 300, 301 }, new HashSet<int> { 301 })]);
        Check(result.BundleAddress == Base + (uint)dst.Length && result.Overlay.Length % 2048 == 0 && result.Overlay.Length > dst.Length, "bundle: appended after the destination's whole overlay, whole sectors");
        Check(result.Overlay.AsSpan(0, dst.Length).ToArray().Where((x, i) => x != dst[i]).Count() <= 4, "bundle: the destination's own code changes in one word only");
        uint ret = b.UpdateReturn, patched = BinaryPrimitives.ReadUInt32LittleEndian(result.Overlay.AsSpan((int)(ret - Base)));
        Check(patched >> 26 == 2, "bundle: the destination's update returns into the copy");

        var cpu = new Cpu();
        cpu.Images.Add((Base, result.Overlay));
        uint list = 0x800685F0, objects = 0x80100000, slot = 0x80110000;
        int[] classes = [100, 200, 200, 300, 300, 555];
        byte[] states = [0, 0, 1, 0, 0xFD, 0];
        for (int k = 0; k < classes.Length; k++)
        {
            uint o = objects + 0x58 * (uint)k;
            cpu.W32(list + 4 * (uint)k, o);
            cpu.Mem[o + 0x36] = (byte)classes[k]; cpu.Mem[o + 0x37] = (byte)(classes[k] >> 8);
            cpu.Mem[o + 0x48] = states[k];
        }
        cpu.W32(list + 4 * (uint)classes.Length, 0);
        cpu.W32(Spyro2Overlay.SpawnGlobal, b.Spawn.Function);
        cpu.W32(Spyro2Overlay.ParticleSpawnGlobal, b.ParticleSpawner);
        cpu.ExeResult = (t, c) => t == Spyro2Overlay.TakeDynamicSlot ? slot : 0;
        cpu.Call(b.Update.Function);
        byte Mark(int k) => cpu.R8(objects + 0x58 * (uint)k + 0x49);
        Check(Mark(0) == 0xB1, "run: class 100 runs the destination's own code, and only that");
        Check(Mark(1) == 0x20 && Mark(2) == 0x21, "run: class 200 runs the copied code through its copied jump table (both states)");
        Check(Mark(3) == 0x30 && cpu.R32(objects + 0x58 * 3 + 0x4C) == slot, "run: class 300 runs the copied code and makes an object");
        Check(cpu.R8(slot + 0x36) == 301 % 256 && cpu.R8(slot + 0x37) == 1 && cpu.R8(slot + 0x49) == 0x77, "run: the made class 301 is set up by the source's copied spawn set-up (through the wrapper)");
        Check(cpu.R8(Marker) == 0x5B, "run: the copied code's particle goes to the destination's particle spawner");
        Check(Mark(4) == 0 && Mark(5) == 0, "run: a dead object and a class nobody handles are left alone");
        Check(cpu.Calls.GetValueOrDefault(Spyro2Overlay.BuildActiveList) == 1 && cpu.Calls.GetValueOrDefault(Spyro2Overlay.StepAnimations) == 1, "run: the active list is built and animations step once a frame (not again in the copy)");
        Check(cpu.Calls.GetValueOrDefault(Spyro2Overlay.TakeDynamicSlot) == 1 && cpu.Reg[29] == 0x801F0000, "run: one slot taken; the stack is back where it was");
        // The destination's own spawn function still sets up its own classes.
        cpu.Reg[4] = 999; cpu.Reg[5] = 0;
        cpu.Call(b.Spawn.Function);
        Check(cpu.R8(slot + 0x49) == 0x99, "run: the destination's spawn function is unchanged");
        // Two sources chain: a second copy runs after the first.
        var (src2, _) = Overlay(source: true);
        var a2 = Spyro2Overlay.Parse(Spyro2Levels.All[10], src2);
        var two = Spyro2CodeBundle.Build(b, dst, [new Spyro2CodeSource(a, new HashSet<int> { 200 }, new HashSet<int>()), new Spyro2CodeSource(a2, new HashSet<int> { 301 }, new HashSet<int>())]);
        var cpu2 = new Cpu();
        cpu2.Images.Add((Base, two.Overlay));
        int[] classes2 = [200, 301, 100];
        for (int k = 0; k < classes2.Length; k++)
        {
            uint o = objects + 0x58 * (uint)k;
            cpu2.W32(list + 4 * (uint)k, o);
            cpu2.Mem[o + 0x36] = (byte)classes2[k]; cpu2.Mem[o + 0x37] = (byte)(classes2[k] >> 8);
        }
        cpu2.W32(list + 12, 0);
        cpu2.Call(b.Update.Function);
        Check(cpu2.R8(objects + 0x49) == 0x20 && cpu2.R8(objects + 0x58 + 0x49) == 0x31 && cpu2.R8(objects + 0xB0 + 0x49) == 0xB1, "run: two source levels' copies run one after the other, each on its own classes");
        Check(two.Sources.Count == 2 && cpu2.Reg[29] == 0x801F0000, "run: the chain returns to the game with the stack as it was");
    }

    private static void Refusals()
    {
        var (src, _) = Overlay(source: true);
        var (dst, _) = Overlay(source: false);
        var a = Spyro2Overlay.Parse(Spyro2Levels.All[3], src);
        var b = Spyro2Overlay.Parse(Spyro2Levels.All[1], dst);
        bool refused = false;
        try { _ = Spyro2CodeBundle.Build(b, dst, [new Spyro2CodeSource(a, new HashSet<int> { 777 }, new HashSet<int>())]); }
        catch (InvalidDataException e) { refused = e.Message.Contains("Colossus") && e.Message.Contains("Glimmer"); }
        Check(refused, "bundle: a class the source has no code for is refused, naming both levels");
        var none = Spyro2CodeBundle.Build(b, dst, []);
        Check(none.Overlay.SequenceEqual(dst) && none.BundleBytes == 0, "bundle: nothing to bring leaves the overlay as it was");
    }

    /// <summary>What a kind needs of its own level and does not bring along: a move of Spyro's, a numbered object list.</summary>
    private static void Needs()
    {
        static Spyro2ObjectNeeds.Place Lists(int n, int lists, int words) => n < lists ? Spyro2ObjectNeeds.Place.List : n < words ? Spyro2ObjectNeeds.Place.OtherData : Spyro2ObjectNeeds.Place.Nothing;
        string? Orb(int[] moves, int lists, int level = 4) => Spyro2ObjectNeeds.Missing(level, 52, () => moves, n => Lists(n, lists, 6));
        string? Warrior(int words) => Spyro2ObjectNeeds.Missing(11, 198, () => [], n => Lists(n, 2, words));
        Check(Orb([9, 18, 19], 2)?.Contains("move") == true, "needs: Hurricos' orb is refused where Spyro's move for it is missing");
        Check(Orb([18, 53], 2)?.Contains("list") == true, "needs: the orb is refused where the level has no third object list");
        Check(Orb([18, 53], 3) is null, "needs: the orb is allowed where the level has both");
        Check(Orb([], 0, level: 3) is null, "needs: the same class number of another level is not meant");
        Check(Warrior(14)?.Contains("list") == true && Warrior(6) is null, "needs: Crystal Glacier's warrior is refused where other data lies in his list's place, and allowed where nothing does");
        string? Skelos(int lists, int words) => Spyro2ObjectNeeds.Missing(10, 98, () => [], n => Lists(n, lists, words));
        Check(Skelos(0, 0)?.Contains("list") == true && Skelos(2, 14)?.Contains("list") == true && Skelos(6, 14) is null, "needs: Skelos Badlands' warrior is refused where there is no sixth list, also where nothing lies in its place");
        Check(Spyro2ObjectNeeds.Missing(12, 371, () => [18, 53], _ => Spyro2ObjectNeeds.Place.Nothing)?.Contains("move") == true && Spyro2ObjectNeeds.Missing(12, 371, () => [18, 29], _ => Spyro2ObjectNeeds.Place.Nothing) is null, "needs: Breeze Harbor's class 371 is refused where Spyro's move for it is missing, and allowed where the level has it");
        // Fix It For Me on a random game: what was added by hand and can't be in the level comes out; the game's own things stay.
        var level = new Spyro2ImportEdits();
        var skelos = Spyro2Levels.All[10];
        level.Add(skelos, 52, default, 0); level.Add(skelos, 3, default, 0); level.Add(skelos, 52, default, 0);
        level.Add(skelos, 52, default, 0).OwnWords = new() { [4] = 1 };
        level.Add(Spyro2Levels.All[Spyro.Editor.Core.Powers.Spyro2Powers.MetalBoxLevel], Spyro.Editor.Core.Powers.Spyro2Powers.MetalBoxIndex, default, 0);
        int asked = 0;
        string? Why(Spyro2ImportedObject o) { asked++; return o.SourceIndex == 3 ? null : "The warrior can't be here."; }
        var refused = level.Refused(["Glimmer: The warrior can't be here."], Why);
        Check(refused.Select(r => r.Object.Id).SequenceEqual([1, 3]) && asked == 2, "needs: Fix It For Me takes out both hand-added warriors, asks once for each kind, and leaves the power-up, its box and what may stay");
        Check(level.Refused(["Glimmer has no memory left."], Why).Count == 0, "needs: Fix It For Me takes out nothing Create BIN did not name");
        Check(new[] { 271, 275, 279 }.All(cls => Spyro2ObjectNeeds.Missing(3, cls, () => [], _ => Spyro2ObjectNeeds.Place.OtherData) is null), "needs: Colossus' monks and players, which need a partner for it, stay allowed");
    }
}
