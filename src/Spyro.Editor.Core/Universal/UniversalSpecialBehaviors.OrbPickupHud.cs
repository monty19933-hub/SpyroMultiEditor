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

    /// <summary>The code that shows the other games' own pictures (<see cref="PickupPictures"/>): Spyro 2's orb counter when
    /// an orb is picked up, the inventory column's icons, and the step in every level load that brings the pictures into
    /// texture memory. It lies after the column's routines (<see cref="ObjectiveColumnArea"/>).</summary>
    internal static class OrbPickupHud
    {
        // Both screens' ordering list takes a packet through AddPrim; packets are taken from this pointer on.
        private const uint PacketPointer = 0x800757B0, AddPrim = 0x800168DC;
        private const uint ChestSpin = 0x80077FE4, PageLeft = 0x800757CC;
        // The level load (0x80015000): this call waits for the sounds, and once they are in, the buffer at Buffer is free
        // until the next read. The call is asked again and again until it returns 1, never while a read is under way.
        internal const uint LoadSite = 0x80015868, LoadPreimage = 0x0C0172EC;
        private const uint SoundsIn = 0x8005CBB0, ReadDisc = 0x80016698, LoadImage = 0x8005FA28, DrawSync = 0x8005F764;
        private const uint WadSector = 0x80076B90, Buffer = 0x800785DC, WadDirectory = 0x8007A6D0;
        private const int ReadTimeout = 600;

        /// <summary>The inventory's icons, from the column's middle: the big one stands on the column as the treasure chest
        /// does on its own, the small one before the whole game's count.</summary>
        private const int IconMiddleY = 97, SmallMiddleX = 374, SmallMiddleY = 77;

        private static readonly Lazy<(uint Start, uint[] Words, IReadOnlyDictionary<string, uint> Labels)> Built = new(Assemble);
        internal static uint Start => Built.Value.Start;
        internal static uint[] Words => Built.Value.Words;
        internal static uint Frame => Built.Value.Labels["Frame"];
        /// <summary>The counter's age in updates (0: not shown); after it, a byte each: the level it is for, the orb's turn,
        /// whether the pictures are being read.</summary>
        internal static uint State => Built.Value.Labels["State"];
        internal static uint Level => State + 4;
        internal static uint Yaw => State + 5;
        internal static uint Icons => Built.Value.Labels["Icons"];
        internal static uint Load => Built.Value.Labels["Load"];
        private const int LevelByte = 4, YawByte = 5, ReadingByte = 6;

        private static (uint, uint[], IReadOnlyDictionary<string, uint>) Assemble()
        {
            uint start = OrbTotalAddress + 4 * (uint)OrbTotalRoutine().Length, at = start;
            NativeCaveAssembler.Block[] blocks = [BuildData(), BuildFrame(), BuildSprites(), BuildIcons(), BuildLoad()];
            Dictionary<string, uint> labels = [];
            foreach (var block in blocks)
            {
                block.Address = at;
                foreach (var (name, index) in block.Labels) labels.Add(name, at + 4 * (uint)index);
                at += (uint)block.Length;
            }
            return (start, [.. blocks.SelectMany(b => b.Encode(labels))], labels);
        }

        private static uint Pair(int high, int low) => PickupSprites.Pair(high, low);
        private static NativeCaveAssembler.Block Const(NativeCaveAssembler.Block c, string register, uint value) => PickupSprites.Const(c, register, value);

        private static NativeCaveAssembler.Block BuildData()
        {
            var c = new NativeCaveAssembler.Block("counter state and slide", true);
            c.Label("State").Word(0).Word(0);
            c.Label("Slides").Bytes([.. Spyro2OrbLook.HudSlideIn, .. Spyro2OrbLook.HudSlideOut]);
            return c;
        }

        /// <summary>Spyro 2's counter (its code at 0x80052F80): it slides in, shows the count, slides out.</summary>
        private static NativeCaveAssembler.Block BuildFrame()
        {
            var c = new NativeCaveAssembler.Block("orb counter", false);
            c.Label("Frame").La("t0", "State").Lw("t1", 0, "t0").LuiHi("t2", LevelIndexGlobal);
            c.Beqz("t1", "Idle").Lbu("t3", LevelByte, "t0");
            c.LoLoad(0x23, "t2", "t2", LevelIndexGlobal).Sltiu("t4", "t1", Spyro2OrbLook.HudDuration);
            c.Bne("t2", "t3", "Hide").Addiu("t2", "t1", 1);
            c.Beqz("t4", "Hide").Sw("t2", 0, "t0");
            c.Addiu("sp", "sp", -40).Sw("ra", 36, "sp").Sw("s0", 32, "sp").Sw("s1", 28, "sp").Sw("s2", 24, "sp");
            // s0: the orb's middle, the row in the high half and the column in the low one, as the packets have them.
            c.Sltiu("t2", "t1", Spyro2OrbLook.HudSlideIn.Length).Li("s0", Spyro2OrbPictures.MiddleY);
            c.Bnez("t2", "Slide").Addiu("t3", "t1", Spyro2OrbLook.HudSlideIn.Length - Spyro2OrbLook.HudSlideOutAt);
            c.Sltiu("t2", "t1", Spyro2OrbLook.HudSlideOutAt).Bnez("t2", "Count").Move("t1", "t3");
            c.Label("Slide").La("t0", "Slides").Addu("t0", "t0", "t1").Lbu("t1", 0, "t0").Li("s0", Spyro2OrbLook.HudHiddenY).Subu("s0", "s0", "t1");
            // As in Spyro 2 the count is still one behind when the counter comes in, and turns over a moment later. This
            // game sets the orb's bit when it is touched, so the one just taken is counted already.
            c.Label("Count").Li("a0", -1).Jal(ObjectiveCountKindAddress).Li("a1", ObjectiveCollectibles.OrbColumnColour);
            c.LuiHi("t0", "State").LoLoad(0x23, "t1", "t0", "State").Sll("s0", "s0", 16).Sltiu("t1", "t1", Spyro2OrbLook.HudIncrementAt + 1);
            c.Subu("s1", "v0", "t1").Addiu("s0", "s0", Spyro2OrbPictures.MiddleX);
            PickupSprites.EmitCounter(c, "State", YawByte);
            c.Lw("ra", 36, "sp").Lw("s0", 32, "sp").Lw("s1", 28, "sp").Lw("s2", 24, "sp").Jr("ra").Addiu("sp", "sp", 40);
            c.Label("Hide").Sw("zero", 0, "t0");
            c.Label("Idle").Jr("ra").Nop();
            return c;
        }

        private static NativeCaveAssembler.Block BuildSprites()
        {
            var c = new NativeCaveAssembler.Block("pictures", false);
            PickupSprites.EmitSprites(c, PacketPointer, AddPrim);
            return c;
        }

        /// <summary>The inventory's two icons of the kind the column shows now: the orb turning with the treasure chest, the
        /// egg rocking.</summary>
        private static NativeCaveAssembler.Block BuildIcons()
        {
            if (PickupPictures.SmallOrbWidth != 22 || PickupPictures.EggWidth != 34 || PickupPictures.SmallEggHeight != 14 || PickupPictures.EggSteps != 4)
                throw new InvalidOperationException("The inventory's pictures changed.");
            var c = new NativeCaveAssembler.Block("inventory icons", false);
            uint Middle(int width, int height) => Pair(SmallMiddleY - height / 2, SmallMiddleX - width / 2);
            c.Label("Icons").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("s0", 24, "sp").Jal(ObjectiveSelectAddress).Nop();
            c.LuiHi("t0", ChestSpin).LoLoad(0x23, "s0", "t0", ChestSpin).LuiHi("t0", PageLeft).LoLoad(0x23, "t1", "t0", PageLeft);
            c.Li("t0", ObjectiveCollectibles.OrbColumnColour).Bne("v0", "t0", "Egg").Addiu("t1", "t1", EggColumnSlash + 2);
            Const(c, "a0", Pair(IconMiddleY - Spyro2OrbPictures.OrbHeight / 2, -Spyro2OrbPictures.OrbWidth / 2)).Addu("a0", "a0", "t1").Jal("Orb").Andi("a1", "s0", 0xFF);
            c.Srl("t0", "s0", 5).Andi("t0", "t0", PickupPictures.SmallOrbTurns - 1);
            Const(c, "a2", PickupPictures.SmallOrb(0).Corner);
            c.Sll("t1", "t0", 4).Addu("a2", "a2", "t1").Sll("t1", "t0", 2).Addu("a2", "a2", "t1").Sll("t1", "t0", 1).Addu("a2", "a2", "t1");
            Const(c, "a1", Pair(PickupPictures.SmallOrbHeight, PickupPictures.SmallOrbWidth));
            Const(c, "a0", Middle(PickupPictures.SmallOrbWidth, PickupPictures.SmallOrbHeight));
            c.B("Small").Li("a3", PickupPictures.SmallOrb(0).Page);
            // The steps there and back: 0 1 2 3 3 2 1 0.
            c.Label("Egg").Srl("s0", "s0", 4).Andi("s0", "s0", 7).Sltiu("t0", "s0", PickupPictures.EggSteps).Bnez("t0", "Step").Li("t2", 7);
            c.Subu("s0", "t2", "s0");
            c.Label("Step");
            Const(c, "a2", PickupPictures.Egg(0).Corner).Sll("t0", "s0", 5).Addu("a2", "a2", "t0").Sll("t0", "s0", 1).Addu("a2", "a2", "t0");
            Const(c, "a1", Pair(PickupPictures.EggHeight, PickupPictures.EggWidth));
            Const(c, "a0", Pair(IconMiddleY - PickupPictures.EggHeight / 2, -PickupPictures.EggWidth / 2)).Addu("a0", "a0", "t1").Jal("Sprite").Li("a3", PickupPictures.Egg(0).Page);
            Const(c, "a2", PickupPictures.SmallEgg(0).Corner).Srl("s0", "s0", 1).Sll("t0", "s0", 12).Addu("a2", "a2", "t0").Sll("t0", "s0", 9).Subu("a2", "a2", "t0");
            Const(c, "a1", Pair(PickupPictures.SmallEggHeight, PickupPictures.SmallEggWidth));
            Const(c, "a0", Middle(PickupPictures.SmallEggWidth, PickupPictures.SmallEggHeight)).Li("a3", PickupPictures.SmallEgg(0).Page);
            c.Label("Small").Jal("Sprite").Nop();
            c.Lw("ra", 28, "sp").Lw("s0", 24, "sp").Jr("ra").Addiu("sp", "sp", 32);
            return c;
        }

        /// <summary>In a level load, once the sounds are in: reads the pictures from the end of their WAD entry, then puts them
        /// into texture memory. Returns 1 when the load may go on.</summary>
        private static NativeCaveAssembler.Block BuildLoad()
        {
            const uint row = WadDirectory + 8 * PickupPictures.WadEntry;
            var c = new NativeCaveAssembler.Block("pictures into texture memory", false);
            c.Label("Load").Addiu("sp", "sp", -40).Sw("ra", 36, "sp").LuiHi("t0", "State", ReadingByte).LoLoad(0x24, "t1", "t0", "State", ReadingByte);
            c.Nop().Bnez("t1", "Arrived").Nop();
            c.Jal(SoundsIn).Move("a0", "zero");
            c.Beqz("v0", "Done").Li("t0", ReadTimeout).Sw("t0", 16, "sp");
            c.LuiHi("a0", WadSector).LoLoad(0x23, "a0", "a0", WadSector).LuiHi("a1", Buffer).LoLoad(0x23, "a1", "a1", Buffer);
            c.LuiHi("t1", row).LoLoad(0x23, "t2", "t1", row).LoLoad(0x23, "t3", "t1", row + 4).Li("a2", PickupPictures.Bytes);
            c.Addu("a3", "t2", "t3").Jal(ReadDisc).Subu("a3", "a3", "a2");
            c.Li("t1", 1).Move("v0", "zero").LuiHi("t0", "State", ReadingByte).B("Done").LoLoad(0x28, "t1", "t0", "State", ReadingByte);
            c.Label("Arrived").LoLoad(0x28, "zero", "t0", "State", ReadingByte);
            Const(c, "t1", Pair(PickupPictures.StripY, PickupPictures.StripX)).Sw("t1", 24, "sp");
            Const(c, "t1", Pair(HudPictureSheet.Height, HudPictureSheet.WordsPerRow)).Sw("t1", 28, "sp");
            c.LuiHi("a1", Buffer).LoLoad(0x23, "a1", "a1", Buffer).Jal(LoadImage).Addiu("a0", "sp", 24);
            c.Jal(DrawSync).Move("a0", "zero").Li("v0", 1);
            c.Label("Done").Lw("ra", 36, "sp").Nop().Jr("ra").Addiu("sp", "sp", 40);
            return c;
        }
    }
}
