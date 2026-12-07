using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Universal;

public static partial class UniversalSpecialBehaviors
{
    private static void PlayOrbPickup(Asm a, string done)
    {
        const int rewardVolume = 0x3CCC, rewardMode = 0x10;
        const int savedFlags = 0x28, savedVolume = 0x2C;

        // Use the host's centred reward voice for the pickup. The positional bounce cue
        // continues to follow the orb. Pass the donor sample at its own pitch.
        a.La(T0, ModelTable + 4 * ObjectiveCollectibles.OrbClass);
        a.I(35, T0, T0, 0); a.I(9, Zero, T1, 0xFF);
        a.I(36, T0, A0, 4); a.I(15, Zero, T0, UniversalMips.Hi(NativeSwimming.SoundOverride));
        a.Br(4, A0, T1, done); a.I(35, T0, T1, UniversalMips.Lo(NativeSwimming.SoundOverride));
        a.I(35, T0, T2, UniversalMips.Lo(NativeSwimming.SoundVolume));
        a.I(15, Zero, T3, rewardVolume);
        a.I(43, Sp, T1, savedFlags); a.I(43, Sp, T2, savedVolume);
        a.I(13, T3, T3, rewardVolume);
        a.I(43, T0, T3, UniversalMips.Lo(NativeSwimming.SoundVolume));
        a.I(13, T1, T1, 1); a.I(43, T0, T1, UniversalMips.Lo(NativeSwimming.SoundOverride));
        a.I(9, Zero, A1, 0); a.I(9, Zero, A2, rewardMode);
        a.Jal(NativeSwimming.PlaySound); a.I(9, Zero, A3, 0);
        // A rejected voice may leave the override armed. Restore the previous settings either way.
        a.I(35, Sp, T1, savedFlags); a.I(35, Sp, T2, savedVolume);
        a.I(15, Zero, T0, UniversalMips.Hi(NativeSwimming.SoundOverride));
        a.I(43, T0, T1, UniversalMips.Lo(NativeSwimming.SoundOverride));
        a.I(43, T0, T2, UniversalMips.Lo(NativeSwimming.SoundVolume));
        a.L(done);
    }

    private static void SubmitOrbPickup(Asm a, string tag)
    {
        // A pickup restarts the counter. Keep turning the existing icon only within the same level.
        a.I(15, Zero, T0, UniversalMips.Hi(LevelIndexGlobal));
        a.I(35, T0, T1, UniversalMips.Lo(LevelIndexGlobal));
        a.I(15, Zero, T0, UniversalMips.Hi(OrbPickupHud.State));
        a.I(35, T0, T2, UniversalMips.Lo(OrbPickupHud.State));
        a.I(36, T0, T3, UniversalMips.Lo(OrbPickupHud.Level));
        a.Br(4, T2, Zero, tag + "_orb_spin_reset");
        a.I(9, Zero, V0, Spyro2OrbLook.HudOpeningYaw);
        a.Br(4, T1, T3, tag + "_orb_counter_restart"); a.Nop();
        a.L(tag + "_orb_spin_reset");
        a.I(40, T0, V0, UniversalMips.Lo(OrbPickupHud.Yaw));
        a.L(tag + "_orb_counter_restart");
        a.I(9, Zero, V0, 1);
        a.I(40, T0, T1, UniversalMips.Lo(OrbPickupHud.Level));
        a.I(43, T0, V0, UniversalMips.Lo(OrbPickupHud.State));
    }

    internal static class OrbPickupHud
    {
        internal const uint Frame = 0x8003BED8, FrameEnd = 0x8003BFC0;
        internal const uint Draw = 0x8005C62C, DrawEnd = 0x8005C6C8;
        // Use the spaces between the inventory header and completion routine, and between its
        // model and row code. PatchExeCave checks both neighbours before installing the display.
        internal const uint Commit = 0x800674F0, Table = 0x8005F100, TableEnd = 0x8005F120;
        internal const uint State = DrawEnd - 8;
        // The level index and yaw fit in separate bytes of the second word.
        internal const uint Level = State + 4, Yaw = State + 5;
        private const uint PoolCursor = 0x80075710, PoolStart = 0x800756FC;
        /// <summary>Laid out as Spyro 2's own counter (its HUD code at 0x8005304C, USA; measured on screen): the orb's middle
        /// at x 240, y 202 when settled, about 48 x 32 pixels with its cage; the count ending at x 206 and "ORB"/"ORBS" from
        /// x 272, letters about 10 pixels high, 11 apart. Spyro the Dragon draws the count in the same letters as the word
        /// (Spyro 2's digits are twice as high). The icon's place is its model's foot (the orb's middle is about 25 lines
        /// above it at this depth); it leans back only a little (Spyro 2 leans its orb 12, but this model turns about its foot,
        /// so a bigger lean would swing the orb from side to side as it turns).</summary>
        internal const int IconX = 240, IconY = 31, IconDepth = 0x390, IconTilt = 3, TextX = 167, TextDepth = 0x1400, TextStep = 11;
        /// <summary>The orb's place holder, the count right-aligned in three places, six spaces (the orb's room) and the
        /// word.</summary>
        internal static ReadOnlySpan<byte> Format => "A%3d      ORB%s\0"u8;

        internal static void Install(byte[] executable)
        {
            var blocks = new[]
            {
                (BuildFrame(), FrameEnd, "4c5e9a91b7a01c617936dc57422494ccee1ce71632cb8b3c62e8d0a6d5d47687"),
                (BuildDraw(), DrawEnd, "b7570381b25076118c477731df7030f71de689f35b3d0e5f6438cb248f3fec0f"),
                (BuildCommit(), UniversalEggProgress.BonusAddress, "c6955fc0e013466180295a6067bfd5726f86f2732fd2b247e885f4f407548ebc"),
                (BuildTable(), TableEnd, "a3cd60adb5fcafd9ea253100d9e35a6b14bd8da305e57b843bd6114c5d199590")
            };
            var labels = blocks.SelectMany(x => x.Item1.Labels.Select(p => (p.Key, x.Item1.Address + 4u * (uint)p.Value)))
                .ToDictionary(p => p.Key, p => p.Item2);
            foreach (var (block, end, hash) in blocks)
            {
                if (block.Address + block.Length > end)
                    throw new InvalidOperationException($"The orb pickup display's {block.Name} exceeds its executable area by {block.Address + block.Length - end} bytes.");
                var region = executable.AsSpan((int)(block.Address - UniversalExeBindings.ExeBase), (int)(end - block.Address));
                if (Convert.ToHexStringLower(SHA256.HashData(region)) != hash)
                    throw new InvalidDataException("The game executable's orb counter area differs from the verified USA version.");
                var words = block.Encode(labels);
                for (int i = 0; i < words.Length; i++)
                    BinaryPrimitives.WriteUInt32LittleEndian(region[(4 * i)..], words[i]);
            }
        }

        private static NativeCaveAssembler.Block BuildFrame()
        {
            var c = new NativeCaveAssembler.Block("timing and text", false) { Address = Frame };
            c.La("t0", State).Lw("t1", 0, "t0").LuiHi("t2", LevelIndexGlobal);
            c.Beqz("t1", "Idle").Lbu("t3", 4, "t0");
            c.LoLoad(0x23, "t2", "t2", LevelIndexGlobal).Sltiu("t4", "t1", Spyro2OrbLook.HudDuration);
            c.Bne("t2", "t3", "Hide").Addiu("t2", "t1", 1);
            c.Beqz("t4", "Hide").Sw("t2", 0, "t0");
            c.Addiu("sp", "sp", -56).Sw("ra", 52, "sp");

            // The number stays one behind the saved count during the first part of the pickup.
            c.Sltiu("t0", "t1", Spyro2OrbLook.HudIncrementAt).Sw("t0", 44, "sp");
            c.Li("t0", 198).Sltiu("t2", "t1", Spyro2OrbLook.HudSlideIn.Length);
            c.Bnez("t2", "Slide").Addiu("t3", "t1", Spyro2OrbLook.HudSlideIn.Length - Spyro2OrbLook.HudSlideOutAt);
            c.Sltiu("t2", "t1", Spyro2OrbLook.HudSlideOutAt).Bnez("t2", "Position").Move("t1", "t3");
            c.Label("Slide").La("t0", "Slides").Addu("t0", "t0", "t1").Lbu("t1", 0, "t0").Li("t0", 238).Subu("t0", "t0", "t1");
            c.Label("Position").Sw("t0", 24, "sp").Li("t0", TextX).Sw("t0", 20, "sp").Li("t0", TextDepth).Sw("t0", 28, "sp");
            c.Li("a0", -1).Jal(ObjectiveCountKindAddress).Li("a1", ObjectiveCollectibles.OrbColumnColour);
            c.Lw("t0", 44, "sp").Li("t1", 1).Subu("a2", "v0", "t0").La("a3", "Suffix");
            c.LuiHi("a1", "FormatText").Bne("a2", "t1", "Format").Addiu("a0", "sp", 32);
            c.Addiu("a3", "a3", 1);
            c.Label("Format").Jal(Sprintf).LoLoad(0x09, "a1", "a1", "FormatText");
            c.Addiu("a0", "sp", 32).Jal(Draw).Addiu("a1", "sp", 20);
            c.Lw("ra", 52, "sp").Nop().Jr("ra").Addiu("sp", "sp", 56);
            c.Label("Hide").Sw("zero", 0, "t0");
            c.Label("Idle").Jr("ra").Nop();
            return c;
        }

        private static NativeCaveAssembler.Block BuildTable()
        {
            var c = new NativeCaveAssembler.Block("slide positions and text", true) { Address = Table };
            c.Label("Slides").Bytes([.. Spyro2OrbLook.HudSlideIn, .. Spyro2OrbLook.HudSlideOut]);
            c.Label("Suffix").Bytes("S\0"u8);
            return c;
        }

        private static NativeCaveAssembler.Block BuildDraw()
        {
            var c = new NativeCaveAssembler.Block("native HUD letters and orb", false) { Address = Draw };
            c.La("t0", VisibleList).Li("t2", VisibleListLimit);
            c.Label("Space").Lw("t1", 0, "t0").Addiu("t2", "t2", -1);
            c.Beqz("t1", "Spawn").Addiu("t0", "t0", 4);
            c.Bnez("t2", "Space").Nop().Jr("ra").Nop();

            c.Label("Spawn").Addiu("sp", "sp", -24).Sw("ra", 20, "sp");
            c.LuiHi("t0", PoolCursor).LoLoad(0x23, "t1", "t0", PoolCursor).Li("a2", TextStep);
            c.LoLoad(0x2B, "t1", "t0", PoolStart).Jal(DrawStatText).Li("a3", 0xB);
            // DrawStatText allocates one native HUD moby for each non-space character, in reverse memory order.
            // Its first character is the orb placeholder, so the player sees the native font beside a spinning model.
            c.LuiHi("t0", PoolCursor).LoLoad(0x23, "a0", "t0", PoolStart).Li("t1", IconX);
            c.Addiu("a0", "a0", -0x58).Sw("t1", 0x0C, "a0");
            c.Lw("t1", 0x10, "a0").Li("t2", IconDepth).Sw("t2", 0x14, "a0");
            c.Addiu("t1", "t1", IconY).Sw("t1", 0x10, "a0");
            c.Li("t2", IconTilt).Sb("t2", 0x45, "a0");
            c.Jal(Commit).Li("a1", EggHeaderClass);
            c.Lw("ra", 20, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);
            if (c.Address + c.Length > State)
                throw new InvalidOperationException("The orb pickup draw overlaps its state.");
            while (c.Address + c.Length < State) c.Nop();
            c.Word(0).Word(0);
            return c;
        }

        private static NativeCaveAssembler.Block BuildCommit()
        {
            var c = new NativeCaveAssembler.Block("orb model and list", false) { Address = Commit };
            c.La("t1", OrbHudModelPointer).LuiHi("t0", ModelTable);
            c.LoLoad(0x2B, "t1", "t0", ModelTable + 4 * EggHeaderClass).Sh("a1", 0x36, "a0");
            c.LuiHi("t2", Yaw).LoLoad(0x24, "t1", "t2", Yaw).Addiu("sp", "sp", -24).Sw("ra", 20, "sp");
            c.Addiu("t1", "t1", Spyro2OrbLook.HudYawPerUpdate).LoLoad(0x28, "t1", "t2", Yaw).Sb("t1", 0x46, "a0");
            // Only append these newly allocated rows. Reserve them for the rest of this frame so that
            // sign and hatch captions can allocate their own letters below them.
            c.LoLoad(0x23, "t1", "t0", PoolCursor).Jal(FlushHudText).Sw("t1", 16, "sp");
            c.Lw("t1", 16, "sp").LuiHi("t0", PoolCursor).LoLoad(0x2B, "t1", "t0", PoolStart);
            c.Lw("ra", 20, "sp").LoLoad(0x2B, "t1", "t0", PoolCursor).Jr("ra").Addiu("sp", "sp", 24);
            c.Label("FormatText").Bytes(Format);
            return c;
        }
    }
}
