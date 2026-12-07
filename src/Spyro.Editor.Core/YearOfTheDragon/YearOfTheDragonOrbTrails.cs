using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Uses the host's glints and particles for Spyro 2's orb effects.</summary>
internal static class YearOfTheDragonOrbTrails
{
    private const uint Magic = 0x4C52544F; // OTRL
    private const uint Allocate = 0x80050868;
    private const uint AllocateGlint = 0x8002F064, GlintPool = 0x8006DFD8, FrameIndex = 0x8006C720;
    private const int FrameHook = YearOfTheDragonFlyIn.FrameHookOffset;
    internal const int Sector = YearOfTheDragonObjectiveCode.Sector;
    private const int TrailMode = 3, TrailColour = 0x68, FadeUpdates = 4;
    private const int Burst = Objectives.Spyro2OrbLook.PickupFlashSparks, Life = Objectives.Spyro2OrbLook.PickupTrailLife,
        TrailLength = Objectives.Spyro2OrbLook.PickupTrailSamples, Gold = Objectives.Spyro2OrbLook.PickupGold;
    // Native trail owner points at the three position words. Speed components and age share the next word.
    private const int SlotBytes = 20, Velocity = 12, Age = 15, Handle = 16;
    private const int Slots = Objectives.Spyro2OrbLook.PickupTrailSlots, Directions = Objectives.Spyro2OrbLook.PickupDirections;
    private const int GlintSlots = 16, GlintSlotBytes = 16, GlintLife = 0x0C, GlintOwnerBytes = 8, GlintPeriod = 32;

    internal static bool Supports(byte[] executable) =>
        // The native allocator, release, post-frame trail update, and level-load reset in USA Rev 1.
        Matches(executable, Allocate, 0x27BDFFB8) && Matches(executable, Allocate + 4, 0xAFB50034)
        && Matches(executable, AllocateGlint, 0x3C0E8007) && Matches(executable, AllocateGlint + 4, 0x25CEDFD8)
        && Matches(executable, 0x80050A0C, 0x03E00008) && Matches(executable, 0x80050A10, 0xAC800000)
        && Matches(executable, 0x800553B4, 0x0040F809) && Matches(executable, 0x800553BC, 0x0C014285)
        && Matches(executable, 0x8002B800, 0x248406F0) && Matches(executable, 0x8002B80C, 0x24060D80);

    private static bool Matches(byte[] executable, uint address, uint word)
    {
        int offset = 0x800 + (int)(address - 0x80010000);
        return executable.Length >= offset + 4 && U32(executable, offset) == word;
    }

    internal static (byte[] Overlay, uint Flash, uint AfterBounce, uint Landing, uint ResumeUpdate) AddToOverlay(byte[] overlay)
    {
        uint at = YearOfTheDragonObjectiveCode.OverlayBase + (uint)overlay.Length;
        var (words, labels) = Program(at, U32(overlay, FrameHook));
        byte[] result = new byte[overlay.Length + Sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(FrameHook), labels["Frame"]);
        return (result, labels["Flash"], labels["AfterBounce"], labels["Landing"], labels["ResumeUpdate"]);
    }

    internal static byte[] Strip(byte[] overlay, out bool carried)
    {
        int start = overlay.Length - Sector;
        carried = start >= Sector && U32(overlay, start) == Magic
            && U32(overlay, FrameHook) == YearOfTheDragonObjectiveCode.OverlayBase + (uint)start + 8;
        if (!carried) return overlay;
        byte[] original = overlay.AsSpan(0, start).ToArray();
        overlay.AsSpan(start + 4, 4).CopyTo(original.AsSpan(FrameHook));
        return original;
    }

    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(uint at, uint previousFrame)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("OrbTrails");
        var data = asm.Data("OrbTrailStorage");
        c.Word(Magic).Word(previousFrame);
        EmitFrame(c, previousFrame);
        EmitFlash(c);
        EmitIdle(c);
        data.Label("Area").Word(0);
        data.Label("Records").Bytes(new byte[SlotBytes * Slots]).Label("End");
        data.Label("Directions").Bytes(Objectives.Spyro2OrbLook.PickupVelocities());
        data.Label("GlintOwners").Bytes(new byte[GlintSlots * GlintOwnerBytes]);
        data.Label("ResumeUpdate").Word(0);
        c.Address = at;
        data.Address = at + (uint)c.Length;
        var labels = asm.Blocks.SelectMany(block => block.Labels.Select(pair =>
            (pair.Key, Address: block.Address + 4 * (uint)pair.Value))).ToDictionary(pair => pair.Key, pair => pair.Address);
        if (c.Length + data.Length > Sector) throw new InvalidOperationException("The orb's gold trails exceed the reserved overlay space.");
        return ([.. c.Encode(labels), .. data.Encode(labels)], labels);
    }

    private static void EmitIdle(NativeCaveAssembler.Block c)
    {
        c.Label("AfterBounce").Jal("Idle").Move("a0", "s0");
        c.La("t0", "ResumeUpdate").Lw("t9", 0, "t0").Nop().Jr("t9").Nop();

        // The original orb keeps a native type-one glint at its moving centre. Remember
        // each slot's lifetime and visual settings so a slot reused by the game is left alone.
        c.Label("Idle").B("GlintCheck").Move("a1", "zero");
        c.Label("RetireGlint").Li("a1", 1);
        c.Label("GlintCheck").La("t0", YearOfTheDragonFlyIn.LoadPhase).Lw("t2", 0, "t0").Li("t3", -1);
        c.Bne("t2", "t3", "GlintOut").La("t0", YearOfTheDragonFlyIn.Paused);
        c.Lw("t2", 0, "t0").La("t0", "GlintOwners");
        c.Bnez("t2", "GlintOut").La("t1", GlintPool).Addiu("t4", "t0", GlintSlots * GlintOwnerBytes);
        c.Label("GlintFind").Lw("t2", 0, "t0").Lw("t3", GlintLife, "t1");
        c.Bne("a0", "t2", "GlintNext").Lw("t5", 4, "t0");
        c.Andi("t6", "t3", 0xFF).Andi("t2", "t5", 0xFF).Sltu("t2", "t2", "t6");
        c.Xor("t5", "t5", "t3").YSrl("t5", "t5", 8).Sltiu("t6", "t6", 5);
        c.Or("t2", "t2", "t5").Or("t2", "t2", "t6");
        c.Bnez("t2", "GlintSchedule").Sw("zero", 0, "t0");
        c.Bnez("a1", "GlintRetireSlot").Sw("t3", 4, "t0");
        c.B("GlintCopy").Sw("a0", 0, "t0");
        c.Label("GlintNext").Addiu("t0", "t0", GlintOwnerBytes).Bne("t0", "t4", "GlintFind")
            .Addiu("t1", "t1", GlintSlotBytes);

        // Stagger placed orbs at the donor's average cadence without changing their authored heading.
        c.Label("GlintSchedule").Bnez("a1", "GlintOut").La("t2", FrameIndex);
        c.Lw("t3", 0, "t2").Lbu("t0", 0x50, "a0");
        c.Nop().Addu("t3", "t3", "t0").Andi("t3", "t3", GlintPeriod - 1).Bnez("t3", "GlintOut").Nop();
        c.Addiu("sp", "sp", -24).Sw("ra", 20, "sp").Sw("a0", 16, "sp");
        c.La("a1", YearOfTheDragonObjectiveCode.Spyro).Jal(YearOfTheDragonObjectiveCode.PlanarDistance).Addiu("a0", "a0", 0x0C);
        c.Sltiu("v0", "v0", 4096).Beqz("v0", "GlintReturn").Nop();
        c.Jal(AllocateGlint).Li("a0", 1);
        c.Beqz("v0", "GlintReturn").Move("t1", "v0");
        c.La("t2", GlintPool).Subu("t2", "v0", "t2").YSrl("t2", "t2", 1).La("t0", "GlintOwners");
        c.Addu("t0", "t0", "t2").Lw("a0", 16, "sp").Lw("t3", GlintLife, "v0");
        c.Sw("a0", 0, "t0").Sw("t3", 4, "t0");
        c.Lw("ra", 20, "sp").B("GlintCopy").Addiu("sp", "sp", 24);
        c.Label("GlintReturn").Lw("ra", 20, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);
        c.Label("GlintCopy").Lw("t0", 0x0C, "a0").Lw("t2", 0x10, "a0").Lw("t3", 0x14, "a0");
        c.Sw("t0", 0, "t1").Sw("t2", 4, "t1").Addiu("t3", "t3", Objectives.Spyro2OrbLook.Centre).Sw("t3", 8, "t1");
        c.Label("GlintOut").Jr("ra").Nop();
        c.Label("GlintRetireSlot").Jr("ra").Sb("zero", GlintLife, "t1");

        // The donor's origin is already at the ball's centre. Here the orb's base is on the floor.
        c.Label("Landing").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("a2", 24, "sp").Lw("t0", 0x14, "a2").Nop();
        c.Sw("t0", 20, "sp").Addiu("t0", "t0", Objectives.Spyro2OrbLook.Centre);
        c.YJalr("t9").Sw("t0", 0x14, "a2");
        c.Lw("t0", 20, "sp").Lw("a2", 24, "sp").Lw("ra", 28, "sp").Sw("t0", 0x14, "a2");
        c.Jr("ra").Addiu("sp", "sp", 32);
    }

    private static void EmitFrame(NativeCaveAssembler.Block c, uint previousFrame)
    {
        c.Label("Frame").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        if (previousFrame != 0) c.Jal(previousFrame).Nop();
        c.La("t3", YearOfTheDragonFlyIn.SubAreaWord).Lw("t4", 0, "t3");
        c.La("t3", "Area").Lw("t5", 0, "t3").Sw("t4", 0, "t3");
        c.Bne("t4", "t5", "Flush").La("t3", YearOfTheDragonFlyIn.LoadPhase);
        c.Lw("t4", 0, "t3").Li("t5", -1).Bne("t4", "t5", "Flush").La("t3", YearOfTheDragonFlyIn.Paused);
        c.Lw("t4", 0, "t3").Li("t5", 1).Bnez("t4", "FrameOut").Nop();
        c.B("Scan").Nop();
        c.Label("Flush").Move("t5", "zero");
        c.Label("Scan").La("t0", "Records").La("t1", "End");
        c.Label("Tick").Lw("t2", Handle, "t0").Lbu("t4", Age, "t0").Beqz("t2", "Next").Nop();
        // The game can clear or reuse a native slot when it loads an area. Only touch slots we still own.
        c.Lw("t3", 0, "t2").Nop().Bne("t3", "t0", "Forget").Nop();
        c.Beqz("t5", "Release").Nop().Beqz("t4", "Release").Li("t6", Life);
        // This callback runs after the pickup update. Keep the newborn trail at its centre for that frame.
        c.Addiu("t4", "t4", -1).Beq("t4", "t6", "Next").Sb("t4", Age, "t0");
        // Fade the owned trail's RGB components. The command byte above them stays intact.
        c.Sltiu("t6", "t4", FadeUpdates).Beqz("t6", "TrailMove").Sll("t6", "t4", 3);
        c.Subu("t6", "t6", "t4").Sll("t6", "t6", 3);
        c.Sb("t6", TrailColour, "t2").Sb("t6", TrailColour + 1, "t2");
        c.Sll("t6", "t4", 4).Sb("t6", TrailColour + 2, "t2");
        c.Label("TrailMove");
        for (int axis = 0; axis < 3; axis++)
            c.Lw("t6", 4 * axis, "t0").Lb("t7", Velocity + axis, "t0").Nop().Addu("t6", "t6", "t7").Sw("t6", 4 * axis, "t0");
        c.B("Next").Nop();
        c.Label("Release").Sw("zero", 0, "t2");
        c.Label("Forget").Sw("zero", Handle, "t0");
        c.Label("Next").Addiu("t0", "t0", SlotBytes).Bne("t0", "t1", "Tick").Nop();
        c.Label("FrameOut").Lw("ra", 16, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);
    }

    private static void EmitFlash(NativeCaveAssembler.Block c)
    {
        // a0-a3 are the usual sparkle arguments. t0 is nonzero for an orb. The other objectives keep their own effects.
        c.Label("Flash").Beqz("t0", "Sparkles").Nop();
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp").Sw("s3", 16, "sp");
        // On pickup the gold trails replace the idle star. Check ownership before touching the native slot.
        c.Move("s0", "a2").Jal("RetireGlint").Move("a0", "a2");
        c.La("s1", "Records").Li("s2", Burst);
        // Mix the orb record with its position and flash tick so even stacked orbs scatter independently.
        c.Lw("t0", 0xC, "s0").Lw("t1", 0x10, "s0").Lbu("s3", Objectives.Spyro2OrbLook.StateOffset, "s0");
        c.Xor("t0", "t0", "t1").YSrl("t0", "t0", 5).Sll("s3", "s3", 2).Addu("s3", "s3", "t0");
        c.Srl("t1", "s0", 3).Addu("s3", "s3", "t1");
        c.Label("FindSlot").Lw("t0", Handle, "s1").La("t1", "End").Bnez("t0", "TryNext").Nop();
        c.Andi("t0", "s3", Directions - 1).Sll("t0", "t0", 2).La("t1", "Directions").Addu("t1", "t1", "t0");
        c.Lw("t2", 0x0C, "s0").Lw("t3", 0x10, "s0").Lw("t4", 0x14, "s0");
        c.Sw("t2", 0, "s1").Sw("t3", 4, "s1").Sw("t4", 8, "s1");
        c.Lw("t2", 0, "t1").Move("a0", "s1").Sw("t2", Velocity, "s1");
        c.Li("a1", TrailMode).Li("a2", TrailLength).Lui("a3", Gold >> 16);
        // The native allocator leaves existing trails alone and returns zero when its pool is full.
        c.Jal(Allocate).Ori("a3", "a3", Gold & 0xFFFF);
        c.Beqz("v0", "FlashOut").Li("t0", Life + 1);
        c.Sw("v0", Handle, "s1").Sb("t0", Age, "s1");
        c.Addiu("s2", "s2", -1).Beqz("s2", "FlashOut").Addiu("s3", "s3", 1);
        c.La("t1", "End");
        c.Label("TryNext").Addiu("s1", "s1", SlotBytes).Bne("s1", "t1", "FindSlot").Nop();
        c.Label("FlashOut").Lw("ra", 32, "sp").Lw("s0", 28, "sp").Lw("s1", 24, "sp").Lw("s2", 20, "sp").Lw("s3", 16, "sp");
        c.Jr("ra").Addiu("sp", "sp", 40);
        c.Label("Sparkles").LuiHi("t0", YearOfTheDragonObjectiveCode.ParticleHook)
            .LoLoad(0x23, "t9", "t0", YearOfTheDragonObjectiveCode.ParticleHook).Nop().Beqz("t9", "NoSparkles").Nop();
        c.Jr("t9").Nop();
        c.Label("NoSparkles").Jr("ra").Nop();
    }

    private static uint U32(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
}
