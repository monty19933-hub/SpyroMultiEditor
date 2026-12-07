using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Powers;

/// <summary>The power-ups' and shrines' program in a Year of the Dragon level's overlay ("PWR1": <see cref="YotdPowers"/>).
/// <list type="bullet">
/// <item><b>UpdateGate</b> (a power-up's class): its settings found by its place in the level's table (x, y, z, power,
/// ticks, enemies); lit once the creatures defeated since the area loaded (records at state 253 of the level's creature
/// classes, less those standing at 253 at its first update: a level keeps some waiting there) reach its number: it turns and sparkles; Spyro in its box gets the power's timer (never over a power held for good, and not again
/// while it is nearly full), with the gem's burst and sound.</item>
/// <item><b>UpdateShrine</b>: its saved bit in its record's +0x50; held: it turns; else lit once the game's counts reach
/// its set (dragons and orbs: the objectives' bits; gems: the 37 levels' found; eggs: the 37 levels' egg bits), and Spyro in
/// its box sets the bit (burst and sound).</item>
/// <item><b>Keeper</b> (class 0x078's entry, every frame): each shrine whose bit is set keeps its power (invincibility:
/// 0x8006FC70; superflame: 0x8006FC73 where the level's code has superflame and the area loaded the fireball's model,
/// cleared elsewhere), then class 0x078's own code.</item>
/// <item><b>UpdateLock</b> (the metal chest's class): a flame hit kept (as a charge's) only with superflame, a charge's hit
/// only while invincible, then the gem holder's own code.</item>
/// </list></summary>
internal static class YotdPowerCode
{
    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(uint at,
        IReadOnlyList<(int X, int Y, int Z, int Code, int Ticks, int Enemies)> gates, IReadOnlyList<int> creatures,
        IReadOnlyList<(int Level, int Bit, int Code, int Set)> shrines, IReadOnlyList<PowerNeeds> sets, IReadOnlyList<YotdObjectivePlaced> objectives,
        uint keeperNext, bool superflameHere, uint lockNext = 0)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Program");
        c.Word(YotdPowers.Magic);
        void Prologue() => c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp").Sw("s3", 16, "sp").Move("s0", "a0");
        void Epilogue() => c.Lw("ra", 32, "sp").Lw("s0", 28, "sp").Lw("s1", 24, "sp").Lw("s2", 20, "sp").Lw("s3", 16, "sp").Jr("ra").Addiu("sp", "sp", 40);

        // ---- UpdateGate(a0)
        c.Label("UpdateGate"); Prologue();
        c.La("t0", "Gates").Lw("t1", 0, "t0").Addiu("t0", "t0", 4);
        c.Lw("t2", 0x0C, "s0").Lw("t3", 0x10, "s0").Lw("t4", 0x14, "s0");
        c.Label("GFind").Beqz("t1", "GOut").Nop();
        c.Lw("t5", 0, "t0").Lw("t6", 4, "t0").Lw("t7", 8, "t0").Nop();
        c.Bne("t5", "t2", "GNext").Nop().Bne("t6", "t3", "GNext").Nop().Beq("t7", "t4", "GFound").Nop();
        c.Label("GNext").Addiu("t1", "t1", -1).B("GFind").Addiu("t0", "t0", 24);
        c.Label("GFound").Move("s1", "t0").Lw("s3", 20, "s1").Nop();
        c.YBlez("s3", "GLit").Nop();
        // Defeated now, less those the area held already at its first update (some of a level's creatures stand at 253 from
        // the start: waiting, or a task's; the count taken then is kept in the record's +0x50, 0xFF until then).
        c.Jal("Defeated").Nop();
        c.Lbu("t0", 0x50, "s0").Li("t1", 0xFF).Bne("t0", "t1", "GBase").Nop();
        c.Sltiu("t2", "v0", 0xFF).Bnez("t2", "GKeep").Move("t0", "v0").Li("t0", 0xFE);
        c.Label("GKeep").Sb("t0", 0x50, "s0");
        c.Label("GBase").Subu("t2", "v0", "t0").YSlt("t3", "t2", "s3").Bnez("t3", "GOut").Nop();
        c.Label("GLit").Jal("Spin").Nop().Jal("Touch").Nop().Beqz("v0", "GOut").Nop();
        c.Lw("t0", 12, "s1").Lw("t1", 16, "s1").Nop().Addiu("t2", "t1", -60);
        c.Li("t3", 1).Beq("t0", "t3", "GInv").Nop().Li("t3", 2).Beq("t0", "t3", "GFly").Nop();
        c.LuiHi("t4", YotdPowers.SuperflameFlag).LoLoad(0x24, "t4", "t4", YotdPowers.SuperflameFlag).Nop().Bnez("t4", "GOut").Nop();
        c.LuiHi("t5", YotdPowers.SuperflameTime).LoLoad(0x23, "t6", "t5", YotdPowers.SuperflameTime).Nop();
        c.YSlt("t7", "t6", "t2").Beqz("t7", "GOut").Nop().LoLoad(0x2B, "t1", "t5", YotdPowers.SuperflameTime).B("GGiven").Nop();
        c.Label("GInv");
        c.LuiHi("t4", YotdPowers.InvincibleFlag).LoLoad(0x24, "t4", "t4", YotdPowers.InvincibleFlag).Nop().Bnez("t4", "GOut").Nop();
        c.LuiHi("t5", YotdPowers.InvincibleTime).LoLoad(0x23, "t6", "t5", YotdPowers.InvincibleTime).Nop();
        c.YSlt("t7", "t6", "t2").Beqz("t7", "GOut").Nop().LoLoad(0x2B, "t1", "t5", YotdPowers.InvincibleTime).B("GGiven").Nop();
        c.Label("GFly");
        c.LuiHi("t5", YotdPowers.SuperflyTime).LoLoad(0x23, "t6", "t5", YotdPowers.SuperflyTime).Nop();
        c.YSlt("t7", "t6", "t2").Beqz("t7", "GOut").Nop().LoLoad(0x2B, "t1", "t5", YotdPowers.SuperflyTime);
        c.Li("t3", 1).LuiHi("t5", YotdPowers.SuperflyOn).LoLoad(0x2B, "t3", "t5", YotdPowers.SuperflyOn);
        c.Label("GGiven").Jal("Burst").Nop();
        c.Label("GOut"); Epilogue();

        // ---- UpdateShrine(a0)
        c.Label("UpdateShrine"); Prologue();
        c.Lbu("t0", 0x50, "s0").LuiHi("t1", YotdPowers.LevelIndex).LoLoad(0x23, "t1", "t1", YotdPowers.LevelIndex).La("s1", YotdPowers.Bits);
        c.Sll("t1", "t1", 5).Addu("s1", "s1", "t1").YSrl("t2", "t0", 5).Sll("t2", "t2", 2).Addu("s1", "s1", "t2");
        c.Lw("t4", 0, "s1").Andi("t3", "t0", 31).Li("s2", 1).YSllv("s2", "s2", "t3");
        c.YAnd("t5", "t4", "s2").Bnez("t5", "SHeld").Nop();
        c.LuiHi("t1", YotdPowers.LevelIndex).LoLoad(0x23, "t1", "t1", YotdPowers.LevelIndex).La("t2", "Shrines");
        c.Label("SFind").Lbu("t3", 0, "t2").Li("t9", 0xFF).Beq("t3", "t9", "SOut").Lbu("t4", 1, "t2");
        c.Bne("t3", "t1", "SNext").Nop().Beq("t4", "t0", "SFound").Nop();
        c.Label("SNext").B("SFind").Addiu("t2", "t2", 4);
        c.Label("SFound").Lbu("a0", 3, "t2").Jal("Met").Nop().Beqz("v0", "SOut").Nop();
        c.Jal("Spin").Nop().Jal("Touch").Nop().Beqz("v0", "SOut").Nop();
        c.Lw("t4", 0, "s1").Nop().YOr("t4", "t4", "s2").Sw("t4", 0, "s1");
        c.Jal("Burst").Nop().B("SOut").Nop();
        c.Label("SHeld").Jal("Spin").Nop();
        c.Label("SOut"); Epilogue();

        // ---- Met(a0 set) -> v0 1 when the game's counts reach the set's dragons, orbs, gems and eggs. Leaf.
        c.Label("Met").La("t0", "Sets").Sll("t1", "a0", 4).Addu("t8", "t0", "t1");
        c.La("t0", "Objectives").Move("t9", "zero").Move("v1", "zero");
        c.Label("MObj").Lbu("t1", 0, "t0").Lbu("t2", 1, "t0").Li("t3", 0xFF).Beq("t1", "t3", "MObjDone").Andi("t4", "t1", 0x3F);
        c.Sll("t4", "t4", 5).La("t5", YotdPowers.Bits).Addu("t4", "t4", "t5").YSrl("t5", "t2", 5).Sll("t5", "t5", 2).Addu("t4", "t4", "t5");
        c.Lw("t4", 0, "t4").Andi("t5", "t2", 31).Nop().Srlv("t4", "t4", "t5").Andi("t4", "t4", 1).Beqz("t4", "MObjNext").YSrl("t1", "t1", 6);
        c.Bnez("t1", "MOrb").Nop().B("MObjNext").Addiu("t9", "t9", 1);
        c.Label("MOrb").Addiu("v1", "v1", 1);
        c.Label("MObjNext").B("MObj").Addiu("t0", "t0", 2);
        c.Label("MObjDone");
        c.Lw("t2", 0, "t8").Nop().YSlt("t3", "t9", "t2").Bnez("t3", "MNo").Nop();
        c.Lw("t2", 4, "t8").Nop().YSlt("t3", "v1", "t2").Bnez("t3", "MNo").Nop();
        c.La("t0", YotdPowers.GemsFound).Move("t1", "zero").Li("t2", YearOfTheDragonLevels.Count);
        c.Label("MGems").Lw("t3", 0, "t0").Addiu("t2", "t2", -1).Addu("t1", "t1", "t3").Bnez("t2", "MGems").Addiu("t0", "t0", 4);
        c.Lw("t2", 8, "t8").Nop().YSlt("t3", "t1", "t2").Bnez("t3", "MNo").Nop();
        c.La("t0", YotdPowers.EggBits).Move("t1", "zero").Li("t2", YearOfTheDragonLevels.Count);
        c.Label("MEggs").Lbu("t3", 0, "t0").Addiu("t0", "t0", 1);
        c.Label("MBits").Beqz("t3", "MEggNext").Andi("t4", "t3", 1).Addu("t1", "t1", "t4").B("MBits").YSrl("t3", "t3", 1);
        c.Label("MEggNext").Addiu("t2", "t2", -1).Bnez("t2", "MEggs").Nop();
        c.Lw("t2", 12, "t8").Nop().YSlt("t3", "t1", "t2").Bnez("t3", "MNo").Nop();
        c.Jr("ra").Li("v0", 1);
        c.Label("MNo").Jr("ra").Move("v0", "zero");

        // ---- Defeated -> v0: the area's records at state 253 of the creature classes. Leaf.
        c.Label("Defeated").LuiHi("t0", YotdPowers.LogicFile).LoLoad(0x23, "t0", "t0", YotdPowers.LogicFile).Nop().Addiu("t0", "t0", 0x30).Li("t1", 12);
        c.Label("DWalk").Lw("t2", 0, "t0").Addiu("t1", "t1", -1).Addu("t0", "t0", "t2").Bnez("t1", "DWalk").Nop();
        c.Lw("t3", 4, "t0").Addiu("t0", "t0", 8).Move("v0", "zero");
        c.Label("DRec").Beqz("t3", "DDone").Nop();
        c.Lbu("t4", 0x48, "t0").Li("t5", 253).Bne("t4", "t5", "DNext").Lhu("t6", 0x36, "t0");
        c.La("t7", "Creatures");
        c.Label("DCls").Lhu("t8", 0, "t7").Nop().Beqz("t8", "DNext").Nop().Bne("t8", "t6", "DCls").Addiu("t7", "t7", 2);
        c.Addiu("v0", "v0", 1);
        c.Label("DNext").Addiu("t3", "t3", -1).B("DRec").Addiu("t0", "t0", 0x58);
        c.Label("DDone").Jr("ra").Nop();

        // ---- Spin: s0 turns; a few sparkles each time round.
        c.Label("Spin").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        c.Lbu("t0", 0x46, "s0").Nop().Addiu("t0", "t0", 6).Sb("t0", 0x46, "s0").Andi("t0", "t0", 0xFF).Sltiu("t1", "t0", 6).Beqz("t1", "SpinOut").Nop();
        c.LuiHi("t0", YotdPowers.ParticleHook).LoLoad(0x23, "t9", "t0", YotdPowers.ParticleHook).Li("a1", 4);
        c.Beqz("t9", "SpinOut").Li("a0", 4).Li("a3", 2).YJalr("t9").Move("a2", "s0");
        c.Label("SpinOut").Lw("ra", 16, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);

        // ---- Touch -> v0: Spyro in s0's box. Leaf.
        c.Label("Touch").La("t0", YotdPowers.Spyro).Lw("v0", 0, "t0").Lw("v1", 4, "t0").Lw("t8", 8, "t0");
        c.Lw("t5", 0x0C, "s0").Lw("t6", 0x10, "s0").Lw("t7", 0x14, "s0");
        c.Subu("v0", "v0", "t5").Addiu("v0", "v0", YotdPowers.TouchHalf).Sltiu("v0", "v0", 2 * YotdPowers.TouchHalf).Beqz("v0", "TNo").Subu("v1", "v1", "t6");
        c.Addiu("v1", "v1", YotdPowers.TouchHalf).Sltiu("v1", "v1", 2 * YotdPowers.TouchHalf).Beqz("v1", "TNo").Subu("t8", "t8", "t7");
        c.Addiu("t8", "t8", YotdPowers.TouchBelow).Sltiu("t8", "t8", YotdPowers.TouchBelow + YotdPowers.TouchAbove).Beqz("t8", "TNo").Nop();
        c.Jr("ra").Li("v0", 1);
        c.Label("TNo").Jr("ra").Move("v0", "zero");

        // ---- Burst: a gem's sparkles and sound at s0.
        c.Label("Burst").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        c.LuiHi("t0", YotdPowers.ParticleHook).LoLoad(0x23, "t9", "t0", YotdPowers.ParticleHook).Li("a1", 12);
        c.Beqz("t9", "BSound").Li("a0", 4).Li("a3", 2).YJalr("t9").Move("a2", "s0");
        c.Label("BSound").LuiHi("t0", YotdPowers.ModelTable + 4).LoLoad(0x23, "t0", "t0", YotdPowers.ModelTable + 4).Li("t1", 0xFF);
        c.Beqz("t0", "BOut").Move("a1", "s0").Lbu("a0", 4, "t0").Nop().Beq("a0", "t1", "BOut").Nop();
        c.Jal(YotdPowers.PlaySound).Nop();
        c.Label("BOut").Lw("ra", 16, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);

        // ---- Keeper(a0: an object of class 0x078): the shrines' powers kept, then the class's own code.
        c.Label("Keeper").Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Sw("a0", 20, "sp");
        c.La("t0", "Shrines");
        c.Label("KLoop").Lbu("t1", 0, "t0").Li("t9", 0xFF).Beq("t1", "t9", "KDone").Lbu("t2", 1, "t0");
        c.Lbu("t3", 2, "t0");
        c.Sll("t4", "t1", 5).La("t5", YotdPowers.Bits).Addu("t4", "t4", "t5").YSrl("t5", "t2", 5).Sll("t5", "t5", 2).Addu("t4", "t4", "t5");
        c.Lw("t4", 0, "t4").Andi("t5", "t2", 31).Nop().Srlv("t4", "t4", "t5").Andi("t4", "t4", 1).Beqz("t4", "KNext").Li("t6", 1);
        c.Bnez("t3", "KInv").Nop();
        if (superflameHere) c.LuiHi("t7", YotdPowers.SuperflameFlag).LoLoad(0x28, "t6", "t7", YotdPowers.SuperflameFlag);
        c.B("KNext").Nop();
        c.Label("KInv").LuiHi("t7", YotdPowers.InvincibleFlag).LoLoad(0x28, "t6", "t7", YotdPowers.InvincibleFlag);
        c.Label("KNext").B("KLoop").Addiu("t0", "t0", 4);
        c.Label("KDone");
        // Superflame for good (the game's or a shrine's) only where the level has the fireball's code and the area loaded its
        // model (the model table's entry; Bamboo Terrace's main area has the code, not the model): else the flag is cleared.
        if (superflameHere)
        {
            uint model = YotdPowers.ModelTable + 4 * YotdPowers.FireballClass;
            c.LuiHi("t7", model).LoLoad(0x23, "t8", "t7", model).Nop().Bnez("t8", "KKeep").Nop();
        }
        c.LuiHi("t7", YotdPowers.SuperflameFlag).LoLoad(0x28, "zero", "t7", YotdPowers.SuperflameFlag);
        c.Label("KKeep");
        c.Lw("a0", 20, "sp").Lw("ra", 16, "sp").La("t9", keeperNext).Jr("t9").Addiu("sp", "sp", 24);

        // ---- UpdateLock(a0: the metal chest): a flame hit breaks it only with superflame (a timer, or for good), and then as a
        // charge's hit (the gem holder's own flame path plays a burning the chest's model does not have: the game stopped
        // drawing it); a charge's hit only while invincible (a timer, or for good); every other hit cleared. Then the gem
        // holder's own code (which breaks it on a charge's hit, gems out).
        if (lockNext != 0)
        {
            c.Label("UpdateLock").LuiHi("t0", YotdPowers.InvincibleFlag).LoLoad(0x24, "t3", "t0", YotdPowers.InvincibleFlag);
            c.LuiHi("t0", YotdPowers.SuperflameFlag).LoLoad(0x24, "t5", "t0", YotdPowers.SuperflameFlag);
            c.LuiHi("t0", YotdPowers.SuperflameTime).LoLoad(0x23, "t1", "t0", YotdPowers.SuperflameTime);
            c.LuiHi("t0", YotdPowers.InvincibleTime).LoLoad(0x23, "t4", "t0", YotdPowers.InvincibleTime).Nop();
            c.YSlt("t6", "zero", "t1").YSlt("t5", "zero", "t5").YOr("t5", "t5", "t6");
            c.YSlt("t6", "zero", "t4").YSlt("t3", "zero", "t3").YOr("t3", "t3", "t6");
            c.Lw("t4", 0x18, "a0").Lui("t7", 1).Nop();
            c.YAnd("t8", "t4", "t7").YSlt("t8", "zero", "t8").YAnd("t8", "t8", "t5");
            c.Lui("t7", 2).YAnd("t9", "t4", "t7").YSlt("t9", "zero", "t9").YAnd("t9", "t9", "t3").YOr("t8", "t8", "t9");
            c.Lui("t7", 0xFFFC).Ori("t7", "t7", 0xFFFF).YAnd("t4", "t4", "t7");
            c.Beqz("t8", "LStore").Lui("t7", 2).YOr("t4", "t4", "t7");
            c.Label("LStore").Sw("t4", 0x18, "a0").La("t9", lockNext).Jr("t9").Nop();
        }

        // ---- Tables.
        c.Label("Gates").Word((uint)gates.Count);
        foreach (var g in gates) c.Word((uint)g.X).Word((uint)g.Y).Word((uint)g.Z).Word((uint)g.Code).Word((uint)g.Ticks).Word((uint)g.Enemies);
        c.Label("Creatures");
        List<byte> cls = [];
        foreach (int k in creatures.Take(YotdPowers.MaxCreatures)) { cls.Add((byte)k); cls.Add((byte)(k >> 8)); }
        cls.Add(0); cls.Add(0);
        while (cls.Count % 4 != 0) cls.Add(0);
        c.Bytes([.. cls]);
        c.Label("Shrines");
        List<byte> sh = [];
        foreach (var s in shrines) { sh.Add((byte)s.Level); sh.Add((byte)s.Bit); sh.Add((byte)s.Code); sh.Add((byte)s.Set); }
        sh.AddRange(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF });
        c.Bytes([.. sh]);
        c.Label("Sets");
        foreach (var set in sets.Count == 0 ? [new PowerNeeds()] : sets)
            c.Word((uint)set.Of(PowerRequirementKinds.Dragon.Id)).Word((uint)set.Of(PowerRequirementKinds.Orb.Id))
             .Word((uint)set.Of(PowerRequirementKinds.Gem.Id)).Word((uint)set.Of(PowerRequirementKinds.YotdEgg.Id));
        c.Label("Objectives");
        List<byte> ob = [];
        foreach (var p in objectives) { ob.Add((byte)((p.Level & 0x3F) | (p.Kind == YotdObjectiveKind.Orb ? 0x40 : 0))); ob.Add((byte)p.Bit); }
        ob.Add(0xFF); ob.Add(0xFF);
        while (ob.Count % 4 != 0) ob.Add(0);
        c.Bytes([.. ob]);
        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (name, index) in c.Labels) labels[name] = at + 4 * (uint)index;
        return (c.Encode(labels), labels);
    }
}
