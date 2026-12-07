using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Universal;

public static partial class UniversalSpecialBehaviors
{
    // Objective collectibles (Spyro 2 orbs, Year of the Dragon eggs): ObjectiveCollectibles.
    /// <summary>The orb's turn per update in its yaw byte (+0x46), independent of its bounce.</summary>
    public const int OrbSpin = Objectives.Spyro2OrbLook.Turn;
    /// <summary>Sparkles: as many on collecting, a few now and then while Spyro is near (at most so many objects an
    /// update, each every so many updates), this high above the object's origin (its middle).</summary>
    public const int ObjectiveBurst = 0x10, ObjectiveIdleSparkles = 2, ObjectiveIdleFrames = 40, ObjectiveIdleLimit = 6,
        ObjectiveIdleRadius = 0x1000, ObjectiveSparkleLift = 0xE0;
    /// <summary>The orb hides on the pickup update, plays its own cue and emits a burst from its centre.
    /// Its flash state remains active for <see cref="OrbGlowFrames"/> more updates before it is removed.</summary>
    public const int OrbGlowFrames = Objectives.Spyro2OrbLook.PickupFlashTicks - 1, OrbGlowSparkles = Spyro2OrbLook.PickupFlashSparks, HideByte = 0x4A;
    /// <summary>The bright pickup burst used when the native line particle routines cannot be verified.</summary>
    public const int OrbGlowParticle = 70, OrbGlowExtra = 0x20;
    /// <summary>Where the game keeps the eggs it has counted: the level's (an array of words by level index) and the
    /// whole game's.</summary>
    private const uint EggsPerLevel = 0x80076FE8, EggsTotal = 0x80075810;
    private const uint LevelIndexGlobal = 0x80075964, ObjectArray = 0x80075828, ObjectArrayEnd = 0x80075890;
    private const uint EggVoices = 0x80075F30, NextSoundOptions = 0x800761DC;
    private const int EggVoiceCount = 24, EggVoiceSlot = 0x0D, EggVoiceFlags = 0x0E,
        EggVoiceLeftGain = 0x10, EggVoiceRightGain = 0x12, EggSoundHandle = 0x54;
    private const int NativePositionalGain = 0x3CCC, HumSoundByte = 4 + ObjectiveCollectibles.EggHumSlot;

    /// <summary>Per-frame update of the placed orbs and eggs of a level: an object whose collected bit is set goes; the
    /// others turn and sparkle while Spyro is near; touching one collects it: the collected bit
    /// (0x8003B854 with no treasure: saved with the game), an egg also counted as one of the game's eggs, and it goes.
    /// <para>The egg counts itself with the game's own six words (level index, the level's count) so that
    /// <see cref="Exporting.NativeEggTotals.Redirect"/> moves the count of a level without a place of its own to the
    /// spare place, exactly as for an egg thief's egg.</para></summary>
    internal static UniversalAsmPart ObjectiveUpdate(IReadOnlyCollection<int> classes, string tag, bool remapSaveRows = false,
        bool hatchView = false, bool orbGlints = false, bool goldOrbLandings = false, bool orbStreaks = false,
        bool goldEggStars = false)
    {
        if (classes.Count == 0 || classes.Distinct().Count() != classes.Count || classes.Any(c => !ObjectiveCollectibles.IsClass(c)))
            throw new InvalidDataException("Objective behaviour needs the orb's or the egg's class.");
        const int S2 = 18, S3 = 19, T8 = 24;
        bool orbs = classes.Contains(ObjectiveCollectibles.OrbClass), eggs = classes.Contains(ObjectiveCollectibles.EggClass);
        orbGlints &= orbs;
        orbStreaks &= orbs;
        bool looseSparkles = eggs || !orbGlints;
        var a = new Asm(); a.L(tag);
        a.I(9, Sp, Sp, -0x40); a.I(43, Sp, Ra, 0x20); a.I(43, Sp, S0, 0x10);
        a.I(43, Sp, S1, 0x14); a.I(43, Sp, S2, 0x18); a.I(43, Sp, S3, 0x1C);
        if (orbStreaks)
        {
            a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: OrbStreakTick(tag)));
            a.Nop();
        }
        a.I(43, Sp, Zero, 0x24);                                            // idle sparkles this update
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, S0, 0x5828); a.I(35, T0, S2, 0x5890); a.Nop();
        a.L(tag + "_loop");
        a.R(S0, S2, V0, 0, 0x2B); a.Br(4, V0, Zero, tag + "_done"); a.R(S0, Zero, S1, 0, 0x21);
        a.I(9, S0, S0, 0x58);
        a.I(37, S1, T0, 0x36);
        if (looseSparkles)
        {
            a.Nop();
            foreach (int cls in classes.Order()) { a.I(9, Zero, T1, cls); a.Br(4, T0, T1, tag + "_obj"); a.Nop(); }
            a.J(tag + "_loop"); a.Nop();
            a.L(tag + "_obj");
            a.I(35, S1, S3, 0);
        }
        else
        {
            a.I(9, Zero, T1, ObjectiveCollectibles.OrbClass);
            a.Br(5, T0, T1, tag + "_loop"); a.I(35, S1, S3, 0);
        }
        a.Nop(); a.Br(4, S3, Zero, tag + "_loop"); a.Nop();
        a.I(36, S1, V0, 0x48); a.Nop(); a.I(11, V0, V0, 0x80); a.Br(4, V0, Zero, tag + "_loop"); a.Nop();
        // Its save row: (object - first object) / 0x58, through the save map when the level reuses physical rows.
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, T1, 0x5828); a.Nop();
        a.R(S1, T1, T3, 0, 0x23); a.I(9, Zero, T4, 0x58); a.R(T3, T4, Zero, 0, 0x1B);
        a.R(Zero, Zero, T3, 0, 0x12); a.R(Zero, Zero, T4, 0, 0x10);
        a.Br(5, T4, Zero, tag + "_loop"); a.Nop();
        if (remapSaveRows)
        {
            a.R(T3, Zero, A2, 0, 0x21);
            a.Jal(Spyro.Editor.Core.Exporting.NativeMobySaveMap.MapRowAddress); a.Nop();
            a.R(A2, Zero, T3, 0, 0x21);
        }
        a.I(11, T3, T4, 256); a.Br(4, T4, Zero, tag + "_loop"); a.Nop();
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, T1, 0x5964); a.Nop();
        a.I(11, T1, T2, 36); a.Br(4, T2, Zero, tag + "_loop"); a.R(Zero, T1, T1, 5, 0);
        a.R(Zero, T3, T2, 5, 2); a.R(Zero, T2, T2, 2, 0); a.R(T1, T2, T1, 0, 0x21);
        a.La(T0, CollectedMasks); a.R(T0, T1, T0, 0, 0x21); a.I(35, T0, T1, 0);
        a.I(12, T3, T3, 31); a.R(T3, T1, T1, 0, 6); a.I(12, T1, T1, 1);
        a.Br(4, T1, Zero, tag + "_here"); a.Nop();
        if (orbs)
        {
            // Only a live pickup has a flash state. Reloading an already saved orb goes straight to removal.
            if (looseSparkles)
            {
                a.I(37, S1, T0, 0x36); a.I(9, Zero, T1, ObjectiveCollectibles.OrbClass);
                a.Br(5, T0, T1, tag + "_gone"); a.Nop();
            }
            a.I(36, S1, V0, 0x48); a.Nop(); a.I(9, V0, T2, -Objectives.Spyro2OrbLook.FlashState - 1); a.I(11, T2, T2, OrbGlowFrames);
            a.Br(4, T2, Zero, tag + "_gone"); a.I(9, V0, V0, -1);
            a.J(tag + "_glow"); a.I(40, S1, V0, 0x48);
            a.L(tag + "_gone");
        }
        if (eggs)
        {
            a.I(37, S1, T0, 0x36); a.I(9, Zero, T1, ObjectiveCollectibles.EggClass);
            a.Br(5, T0, T1, tag + "_remove"); a.Nop();
            // Spyro turns to the hatching egg once he stands still (SceneFacing), whether or not the side view fits.
            a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: tag + "_spyro_faces"));
            a.R(S1, Zero, A0, 0, 0x21);
            if (EggHatchAppearance.UsesLongClock)
            {
                a.I(36, S1, T0, 0x48); a.I(36, S1, T3, 0x3C); a.I(9, Zero, T1, EggHatchAppearance.State);
                a.Br(5, T0, T1, tag + "_remove"); a.I(35, S3, V0, EggHatchAppearance.Spyro1AgeProperty);
                a.Nop(); a.I(11, V0, T1, EggHatchAppearance.MaxPhaseTicks);
                a.Br(4, T1, Zero, tag + "_remove"); a.I(9, V0, V0, 1);
                a.Br(5, T3, Zero, tag + "_hatch_age"); a.I(43, S3, V0, EggHatchAppearance.Spyro1AgeProperty);
            }
            else
            {
                a.I(36, S1, V0, 0x48); a.I(36, S1, T3, 0x3C); a.I(9, V0, V0, 1 - EggHatchAppearance.State);
                a.I(9, V0, T1, -1); a.I(11, T1, T1, EggHatchAppearance.MaxPhaseTicks);
                a.Br(4, T1, Zero, tag + "_remove"); a.I(9, V0, T1, EggHatchAppearance.State);
                a.Br(5, T3, Zero, tag + "_hatch_age"); a.I(40, S1, T1, 0x48);
            }
            EmitEggShellStar(a, tag, goldEggStars);
            a.I(9, Zero, T1, EggHatchAppearance.AppearAt);
            a.Br(4, V0, T1, tag + "_hatched"); a.Nop();
            a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: tag + "_egg_hum_gain"));
            a.Nop();
            a.Part.Emit(UniversalMips.EncodeI(15, Zero, T0, 0), new(UniversalFixKind.LabelAddrHi, Label: tag + "_shell_tilts"));
            a.Part.Emit(UniversalMips.EncodeI(9, T0, T0, 0), new(UniversalFixKind.LabelAddrLo, Label: tag + "_shell_tilts"));
            a.R(T0, V0, T0, 0, 0x21); a.I(36, T0, T2, 0); a.Nop();
            a.R(Zero, T2, T1, 28, 0); a.R(Zero, T1, T1, 28, 3); a.I(40, S1, T1, 0x44);
            a.R(Zero, T2, T1, 24, 0); a.R(Zero, T1, T1, 28, 3);
            a.J(tag + "_loop"); a.I(40, S1, T1, 0x45);
            a.L(tag + "_hatched");
            a.R(S1, Zero, A0, 0, 0x21); a.I(9, Zero, A1, 0); a.Jal(PlayModelSound); a.I(9, Zero, A2, 0);
            a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: tag + "_hatch_yaw"));
            a.R(S1, Zero, A0, 0, 0x21);
            a.R(Zero, V0, T2, 4, 3); a.I(9, Zero, T1, EggHatchAppearance.State);
            a.I(40, S1, T2, 0x46);
            if (EggHatchAppearance.UsesLongClock)
                a.I(43, S3, Zero, EggHatchAppearance.Spyro1AgeProperty);
            else
                a.I(40, S1, T1, 0x48);
            a.J(tag + "_hatch_pose"); a.I(9, Zero, V0, 0);
            a.L(tag + "_hatch_age");
            a.I(9, Zero, T1, EggHatchAppearance.VisibleTicks);
            a.Br(4, V0, T1, tag + "_remove"); a.I(9, Zero, T1, EggHatchAppearance.DepartureAt);
            a.Br(5, V0, T1, tag + "_hatch_pose"); a.Nop();
            a.R(S1, Zero, A0, 0, 0x21); a.I(9, Zero, A1, 1); a.Jal(PlayModelSound); a.I(9, Zero, A2, 0);
            a.I(9, Zero, V0, EggHatchAppearance.DepartureAt);
            a.L(tag + "_hatch_pose");
            a.I(11, V0, T1, EggHatchDeparture.StartsAt);
            a.Br(5, T1, Zero, tag + "_hatch_motion"); a.I(35, S3, T5, 4);
            a.I(9, V0, V0, -EggHatchDeparture.StartsAt); a.J(tag + "_hatch_draw"); a.I(9, Zero, T4, 2);
            a.L(tag + "_hatch_motion");
            a.I(9, Zero, T4, DragonRescueAppearance.Animation);
            // Full models follow the hatchling's body stride. The compact model has eight-update body keys.
            if (EggHatchAppearance.FrameShift == 0)
            {
                a.I(11, T5, T1, 2); a.I(9, T1, T5, -1); a.I(12, T5, T5, 3);
                if (EggHatchAppearance.UsesLongClock)
                {
                    // The smallest package keeps half as many body keys. Read its animation header
                    // so the player still sees the whole scene at the original world-update pace.
                    a.Br(4, T5, Zero, tag + "_hatch_body_stride"); a.Nop();
                    a.La(T0, ModelTable + 4u * ObjectiveCollectibles.EggClass);
                    a.I(35, T0, T0, 0); a.Nop();
                    a.I(35, T0, T1, 0x3C); a.Nop();
                    a.Br(1, T1, Zero, tag + "_hatch_body_header"); a.Nop(); // bltz
                    a.R(T0, T1, T1, 0, 0x21);
                    a.L(tag + "_hatch_body_header"); a.I(37, T1, T1, 0); a.Nop();
                    a.I(11, T1, T1, EggHatchAppearance.BodyKeyCount(EggHatchAppearance.CompactTicks));
                    a.R(T5, T1, T5, 0, 0x21);
                    a.L(tag + "_hatch_body_stride");
                }
            }
            else
            {
                a.I(11, T5, T1, 1); a.R(T5, T1, T5, 0, 0x25);
                a.R(Zero, T5, T5, 1, 0); a.I(9, T5, T5, -1);
            }
            a.I(9, V0, V0, EggHatchAppearance.Lead);
            a.L(tag + "_hatch_draw");
            a.R(T5, V0, T6, 0, 6); a.R(T5, T6, T2, 0, 4); // frame and age at its start
            a.R(V0, T2, T2, 0, 0x23); a.I(9, Zero, T1, 6); a.R(T1, T5, T1, 0, 0x23);
            a.R(T1, T2, T2, 0, 4); a.I(9, T6, T3, 1);     // 0..63 interpolation
            // A blended section shares its final pose with the next section. A one-tick section
            // owns each pose outright so the renderer reads that pose and its matching face data.
            a.I(9, Zero, T0, 2); a.Br(5, T4, T0, tag + "_hatch_draw_frame"); a.Nop();
            a.La(T7, ModelTable + 4u * ObjectiveCollectibles.EggClass);
            a.I(35, T7, T7, 0); a.R(Zero, T5, At, 0, 0x2B);
            a.I(9, T7, T0, 0x40);
            a.L(tag + "_hatch_section");
            a.I(35, T0, T1, 0); a.Nop(); a.Br(1, T1, Zero, tag + "_hatch_section_header"); a.Nop(); // bltz
            a.R(T7, T1, T1, 0, 0x21);
            a.L(tag + "_hatch_section_header"); a.I(37, T1, T1, 0); a.Nop(); a.R(T1, At, T1, 0, 0x23);
            a.R(T6, T1, T3, 0, 0x2B); a.Br(5, T3, Zero, tag + "_hatch_draw_frame"); a.R(T6, At, T3, 0, 0x21);
            a.R(T6, T1, T6, 0, 0x23); a.I(35, T7, T1, 0);
            a.I(9, T4, T4, 1); a.R(T4, T1, T1, 0, 0x2B);
            a.Br(4, T1, Zero, tag + "_remove"); a.I(9, T0, T0, 4);
            a.J(tag + "_hatch_section"); a.Nop();
            a.L(tag + "_hatch_draw_frame");
            a.I(40, S1, T4, 0x3C); a.I(40, S1, T4, 0x3D); a.I(40, S1, T6, 0x3E); a.I(40, S1, T3, 0x3F);
            a.I(40, S1, T2, 0x40); a.I(40, S1, Zero, 0x41); a.J(tag + "_loop"); a.I(41, S1, Zero, 0x44);
            a.L(tag + "_remove");
        }
        a.Jal(FreeMoby); a.R(S1, Zero, A0, 0, 0x21);                       // collected before: gone
        a.J(tag + "_loop"); a.Nop();
        a.L(tag + "_here");
        // Uncollected Year of the Dragon eggs keep their placed angle.
        if (orbs && eggs)
        {
            a.I(37, S1, T0, 0x36); a.I(9, Zero, T1, ObjectiveCollectibles.OrbClass);
            a.Br(5, T0, T1, tag + "_turned"); a.Nop();
        }
        if (orbs)
        {
            a.I(9, S1, A0, 0xC); a.La(A1, SpyroPosition);
            a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: tag + "_orb_contact"));
            a.Nop();
            a.Br(5, V0, Zero, tag + "_collect"); a.Nop();
            var bounce = new NativeCaveAssembler.Block("Orb bounce", false) { Address = 0x80000000 };
            Spyro2OrbLook.EmitBounce(bounce, "Bounce", "s1", NativeSwimming.FloorSearch, SaveOrbFloor, RestoreOrbFloor);
            foreach (uint word in bounce.Encode(bounce.Labels.ToDictionary(p => p.Key, p => bounce.Address + 4u * (uint)p.Value)))
                a.Part.Emit(word);
            a.I(9, Zero, T5, Spyro2OrbLook.Resting);
            a.Br(5, T8, T5, tag + (orbGlints ? "_turned" : "_due"));
            if (orbGlints) a.Nop();
            else
            {
                a.I(9, Zero, T4, Spyro2OrbLook.Phases + ObjectiveIdleFrames);
                a.I(9, Zero, T4, 1); a.I(43, S3, T4, 4);
            }
            // The host sound wrapper stops the actor's last voice even for a missing cue.
            a.La(T0, ModelTable + 4u * ObjectiveCollectibles.OrbClass); a.I(35, T0, T0, 0);
            a.I(9, Zero, T1, 0xFF); a.Br(4, T0, Zero, tag + "_turned"); a.Nop();
            a.I(36, T0, T0, Spyro2OrbLook.LandingSoundByte); a.Nop();
            a.Br(4, T0, T1, tag + "_turned"); a.R(S1, Zero, A0, 0, 0x21);
            a.I(9, Zero, A1, Spyro2OrbLook.LandingSoundSlot);
            a.Jal(PlayModelSound); a.I(9, Zero, A2, 0);
            a.J(tag + "_turned"); a.Nop();
            if (!orbGlints) { a.L(tag + "_due"); a.I(43, S3, T4, 4); }
        }
        a.L(tag + "_turned");
        if (orbGlints)
        {
            if (eggs)
            {
                a.I(37, S1, T0, 0x36); a.I(9, Zero, T1, ObjectiveCollectibles.OrbClass);
                a.Br(5, T0, T1, tag + "_distance"); a.Nop();
            }
            CallOrbGlint(a, tag + "_glint_slot");
            a.Br(4, V0, Zero, tag + "_distance"); a.Nop();
            CallOrbGlint(a, tag + "_glint_position");
            a.L(tag + "_distance");
        }
        // Spyro's distance on each axis.
        a.La(T0, SpyroPosition);
        a.I(35, T0, T1, 0); a.I(35, T0, T2, 4); a.I(35, T0, T3, 8);
        a.I(35, S1, T4, 0xC); a.I(35, S1, T5, 0x10); a.I(35, S1, T6, 0x14); a.Nop();
        foreach (var (d, s, suffix) in new[] { (T4, T1, "_x"), (T5, T2, "_y"), (T6, T3, "_z") })
        {
            a.R(d, s, d, 0, 0x23); a.Br(1, d, 1, tag + suffix); a.Nop(); a.R(Zero, d, d, 0, 0x23);
            a.L(tag + suffix);
        }
        if (orbs)
        {
            if (eggs)
            {
                a.I(37, S1, T0, 0x36); a.I(9, Zero, T1, ObjectiveCollectibles.OrbClass);
                a.Br(4, T0, T1, tag + "_idle"); a.Nop();
            }
            else { a.J(tag + "_idle"); a.Nop(); }
        }
        if (eggs)
            foreach (var (d, radius) in new[] { (T4, PickupRadius), (T5, PickupRadius), (T6, PickupHeight) })
            { a.I(11, d, V0, radius); a.Br(4, V0, Zero, tag + "_idle"); a.Nop(); }
        a.L(tag + "_collect");
        // Save the collected bit (no treasure). The orb hides and glows, and the egg starts its hatch after counting.
        a.I(9, Zero, A0, 0); a.Jal(MarkCollected); a.R(S1, Zero, A1, 0, 0x21);
        if (orbs)
        {
            if (looseSparkles)
            {
                a.I(37, S1, T0, 0x36); a.I(9, Zero, T1, ObjectiveCollectibles.OrbClass);
                a.Br(5, T0, T1, tag + "_egg"); a.Nop();
            }
            // Stop following the orb and let the native glint fade at its last position.
            if (orbGlints) a.I(43, S3, Zero, 4);
            PlayOrbPickup(a, tag + "_orb_sound_done");
            SubmitOrbPickup(a, tag);
            a.I(9, Zero, V0, Objectives.Spyro2OrbLook.FlashState + OrbGlowFrames);
            a.I(40, S1, V0, 0x48); a.J(tag + "_glow"); a.I(40, S1, Zero, HideByte);
            a.L(tag + "_egg");
        }
        if (eggs)
        {
            a.I(37, S1, T0, 0x36); a.I(9, Zero, T1, ObjectiveCollectibles.EggClass);
            a.Br(5, T0, T1, tag + "_burst"); a.Nop();
            // The game's own egg count (as the egg thieves' egg, class 0x22, counts itself in every level's code).
            a.Part.Emit(0x3C058007); a.Part.Emit(0x8CA55964); a.Part.Emit(0x3C028007); a.Part.Emit(0x24426FE8);
            a.Part.Emit(0x00052880); a.Part.Emit(0x00A22821);
            a.I(15, Zero, V0, 0x8007); a.I(35, V0, V0, (int)(EggsTotal & 0xFFFF)); a.I(35, A1, V1, 0);
            a.I(9, V0, V0, 1); a.I(9, V1, V1, 1);
            a.I(15, Zero, At, 0x8007); a.I(43, At, V0, (int)(EggsTotal & 0xFFFF)); a.I(43, A1, V1, 0);
            a.La(T1, ModelTable + 4u * ObjectiveCollectibles.EggClass);
            a.I(35, T1, T1, 0); a.Nop(); a.Br(4, T1, Zero, tag + "_egg_fallback"); a.Nop();
            a.I(35, T1, T4, 0); a.Nop();
            a.I(9, T4, T2, -3); a.I(11, T2, T2, EggHatchDeparture.DetailedFrameCount);
            a.Br(4, T2, Zero, tag + "_egg_fallback"); a.I(35, T1, T3, 0x40);
            // Retail objects can already have their animation headers relocated.
            a.Nop(); a.Br(1, T3, Zero, tag + "_egg_sweep_header"); a.Nop(); // bltz
            a.R(T1, T3, T3, 0, 0x21);
            a.L(tag + "_egg_sweep_header"); a.I(36, T3, T2, 0xC); a.I(37, T3, T5, 0);
            a.I(9, T2, T2, -EggHatchDeparture.DetailedSpeed);
            a.Br(4, T2, Zero, tag + "_egg_hatch_start"); a.R(Zero, Zero, T3, 0, 0x21);
            // The compact single-section sweep keeps every other key.
            a.I(9, Zero, T2, 3); a.Br(5, T4, T2, tag + "_egg_hatch_start"); a.I(9, Zero, T3, EggHatchDeparture.FrameShift);
            a.I(11, T5, T5, EggHatchDeparture.FrameCount); a.R(T5, T3, T3, 0, 0x21);
            a.L(tag + "_egg_hatch_start");
            if (EggHatchAppearance.UsesLongClock)
                a.I(43, S3, Zero, EggHatchAppearance.Spyro1AgeProperty);
            a.I(43, S3, T3, 4); a.I(9, Zero, T2, EggHatchAppearance.State);
            a.I(40, S1, T2, 0x48);
            // This actor's crack cue replaces its own hum through the native model sound wrapper.
            a.I(36, T1, T0, HumSoundByte); a.I(9, Zero, T2, 0xFF);
            a.Br(4, T0, T2, tag + "_egg_view"); a.Nop();
            StartEggHum(a);
            a.L(tag + "_egg_view");
            if (hatchView)
            {
                a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: HatchStart));
                a.R(S1, Zero, A0, 0, 0x21);
            }
            a.J(tag + "_loop"); a.Nop();
            a.L(tag + "_egg_fallback");
            a.R(S1, Zero, A0, 0, 0x21); a.I(9, Zero, A1, 0); a.Jal(PlayModelSound); a.I(9, Zero, A2, 0);
        }
        if (looseSparkles)
        {
            a.L(tag + "_burst");
            a.I(9, Zero, V0, ObjectiveBurst); a.I(43, Sp, V0, 0x28);
            a.L(tag + "_spark");
            // Sparkles (the egg thieves' egg's, 0x4D) at the middle of the object, a0 of them.
            EmitObjectiveSparkleOrigin(a, ObjectiveSparkleLift);
            a.La(V0, ParticleSpawnGlobal); a.I(35, V0, V0, 0); a.I(35, Sp, A0, 0x28);
            a.I(9, Zero, A1, SparkleParticle); a.I(9, Sp, A2, 0x30);
            a.R(V0, Zero, Ra, 0, 0x09); a.R(Zero, Zero, A3, 0, 0x21);
            a.I(35, Sp, V0, 0x28); a.I(9, Zero, T0, ObjectiveIdleSparkles);
            a.Br(4, V0, T0, tag + "_loop"); a.Nop();                            // an idle sparkle: the object stays
            if (eggs)
            {
                a.I(36, S1, V0, 0x48); a.I(9, Zero, T0, EggHatchAppearance.State);
                a.Br(4, V0, T0, tag + "_loop"); a.Nop();
            }
            a.Jal(FreeMoby); a.R(S1, Zero, A0, 0, 0x21);
            a.J(tag + "_loop"); a.Nop();
        }
        a.L(tag + "_idle");
        // A sparkle now and then while Spyro is near (a cube, as the bound is a power of two), never while the game is
        // paused or changing level, nor when the object list is full (the allocator would replace another object).
        a.R(T4, T5, V0, 0, 0x25); a.R(V0, T6, V0, 0, 0x25);
        a.I(11, V0, V0, ObjectiveIdleRadius); a.Br(4, V0, Zero, tag + "_loop"); a.Nop();
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, V0, 0x5690); a.Nop(); a.Br(5, V0, Zero, tag + "_loop"); a.Nop();
        a.I(35, T0, V0, 0x57D8); a.Nop(); a.Br(5, V0, Zero, tag + "_loop"); a.Nop();
        if (orbGlints)
        {
            if (eggs)
            {
                a.I(37, S1, T0, 0x36); a.I(9, Zero, T1, ObjectiveCollectibles.OrbClass);
                a.Br(4, T0, T1, tag + "_glint_idle"); a.I(15, Zero, T0, 0x8007);
            }
            else EmitOrbGlintIdle(a, tag, S3, goldOrbLandings);
        }
        if (looseSparkles)
        {
            a.I(35, T0, T1, 0x5824); a.I(35, T0, T2, 0x5738); a.I(9, T1, T1, 0x2000);
            a.Br(4, T1, T2, tag + "_loop"); a.Nop();
            // Property word 1: the object's own sparkle countdown.
            a.I(35, S3, V0, 4); a.Nop(); a.I(9, V0, V0, -1);
            a.Br(7, V0, Zero, tag + "_loop"); a.I(43, S3, V0, 4);
            a.I(35, Sp, V0, 0x24); a.Nop(); a.I(11, V0, T0, ObjectiveIdleLimit);
            a.Br(4, T0, Zero, tag + "_loop"); a.Nop();
            a.I(9, V0, V0, 1); a.I(43, Sp, V0, 0x24);
            a.I(9, Zero, V0, ObjectiveIdleFrames); a.I(43, S3, V0, 4);
            a.I(9, Zero, V0, ObjectiveIdleSparkles); a.I(43, Sp, V0, 0x28);
            a.J(tag + "_spark"); a.Nop();
        }
        if (orbs)
        {
            a.L(tag + "_glow");
            if (orbStreaks)
            {
                a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: OrbStreakSpawn(tag)));
                a.R(S1, Zero, A0, 0, 0x21);
            }
            else
            {
                a.I(35, S1, T1, 0xC); a.I(35, S1, T2, 0x10); a.I(35, S1, T3, 0x14);
                a.I(43, Sp, T1, 0x30); a.I(43, Sp, T2, 0x34); a.I(9, T3, T3, Spyro2OrbLook.Centre); a.I(43, Sp, T3, 0x38);
                a.La(V0, ParticleSpawnGlobal); a.I(35, V0, V0, 0); a.I(9, Zero, A0, OrbGlowSparkles);
                a.Br(4, V0, Zero, tag + "_loop"); a.I(9, Zero, A1, OrbGlowParticle);
                a.I(9, Sp, A2, 0x30); a.R(V0, Zero, Ra, 0, 0x09); a.I(9, Zero, A3, OrbGlowExtra);
            }
            a.J(tag + "_loop"); a.Nop();
        }
        a.L(tag + "_done");
        if (hatchView)
        {
            a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: HatchTick));
            a.Nop();
        }
        a.I(35, Sp, Ra, 0x20); a.I(35, Sp, S0, 0x10); a.I(35, Sp, S1, 0x14);
        a.I(35, Sp, S2, 0x18); a.I(35, Sp, S3, 0x1C); a.Nop();
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x40);
        if (eggs)
        {
            EggHumGain(a, tag);
            a.L(tag + "_hatch_yaw");
            foreach (uint word in EggHatchAppearance.CollectorYaw(SpyroPosition, Angle)) a.Part.Emit(word);
            a.L(tag + "_spyro_faces");
            foreach (uint word in SceneFacing.TurnWords(SceneFacing.SpyroTheDragon)) a.Part.Emit(word);
            a.L(tag + "_shell_tilts");
            var tilts = EggHatchAppearance.ShellTilts;
            byte[] padded = new byte[(tilts.Length + 3) & ~3];
            tilts.CopyTo(padded);
            for (int i = 0; i < padded.Length; i += 4)
                a.Part.Emit(BinaryPrimitives.ReadUInt32LittleEndian(padded.AsSpan(i)));
        }
        if (orbGlints)
        {
            EmitOrbGlintSlots(a, tag, S3);
            if (eggs) EmitOrbGlintIdle(a, tag, S3, goldOrbLandings);
        }
        if (orbs)
        {
            a.L(tag + "_orb_contact");
            foreach (uint word in Spyro2OrbLook.ContactCode()) a.Part.Emit(word);
        }
        if (orbStreaks)
            a.Part.Items.AddRange(OrbStreaks(tag).Items);
        return a.Part;
    }

    private static void EmitObjectiveSparkleOrigin(Asm a, int lift)
    {
        a.I(35, S1, T1, 0xC); a.I(35, S1, T2, 0x10); a.I(35, S1, T3, 0x14);
        a.I(43, Sp, T1, 0x30); a.I(43, Sp, T2, 0x34); a.I(9, T3, T3, lift); a.I(43, Sp, T3, 0x38);
    }

    private static void EmitEggShellStar(Asm a, string tag, bool gold)
    {
        const int age = 0x2C, position = 0x30, spawn = 0x3C;
        const uint random = 0x8006272C;
        string done = tag + "_shell_star_done";
        a.I(43, Sp, V0, age);
        a.I(15, Zero, T3, UniversalMips.Hi(ParticleSpawnGlobal));
        a.I(35, T3, T1, 0x5824); a.I(35, T3, T2, 0x5738); a.I(9, T1, T1, 0x2000);
        a.Br(4, T1, T2, done); a.I(35, T3, T0, UniversalMips.Lo(ParticleSpawnGlobal));
        a.Nop(); a.Br(4, T0, Zero, done); a.Nop();

        if (gold)
        {
            // Type 12 reads the emitter's position at once. Spyro 1 takes an RGB word, so apply
            // the egg palette's spread here and restore the shell before continuing its update.
            a.I(43, Sp, T0, spawn);
            for (int axis = 0; axis < 12; axis += 4)
            {
                int lift = axis == 8 ? EggHatchAppearance.ShellStarLift : 0;
                a.I(35, S1, T0, 0xC + axis); a.Nop(); a.I(43, Sp, T0, position + axis);
                a.Jal(random); a.Nop();
                a.I(35, Sp, T0, position + axis);
                a.I(12, V0, T1, 2 * EggHatchAppearance.ShellStarSpread - 1);
                a.I(9, T0, T0, EggHatchAppearance.ShellStarSpread + lift);
                a.R(T0, T1, T0, 0, 0x23); a.I(43, S1, T0, 0xC + axis);
            }
            a.I(35, Sp, T0, spawn);
            a.I(9, Zero, A0, 1); a.I(9, Zero, A1, EggHatchAppearance.ShellStarKind);
            a.R(S1, Zero, A2, 0, 0x21); a.La(A3, EggHatchAppearance.ShellStarColour);
            a.R(T0, Zero, Ra, 0, 9); a.Nop();
            for (int axis = 0; axis < 12; axis += 4)
            {
                a.I(35, Sp, T0, position + axis); a.Nop(); a.I(43, S1, T0, 0xC + axis);
            }
        }
        else
        {
            EmitObjectiveSparkleOrigin(a, EggHatchAppearance.ShellStarLift);
            a.I(9, Zero, A0, 1); a.I(9, Zero, A1, SparkleParticle); a.I(9, Sp, A2, position);
            a.R(T0, Zero, Ra, 0, 9); a.R(Zero, Zero, A3, 0, 0x21);
        }
        a.L(done);
        a.I(35, Sp, V0, age);
    }

    private static void StartEggHum(Asm a)
    {
        const int initialGain = NativePositionalGain * EggHatchAppearance.HumGainStart >> EggHatchAppearance.HumGainScaleShift;
        const int stereoGain = initialGain | (initialGain << 16);
        // The mixer consumes this one-shot volume during key-on. Preserve an outstanding native setting
        // even when the egg cannot get a voice. Subsequent shell updates change only this egg's voice.
        a.La(T0, NextSoundOptions);
        a.I(35, T0, T1, 0); a.I(35, T0, T2, 0xC); a.I(9, Zero, T3, 1);
        a.I(43, Sp, T1, 0x2C); a.I(43, Sp, T2, 0x3C); a.I(43, T0, T3, 0);
        a.I(15, Zero, T3, stereoGain >> 16); a.I(13, T3, T3, stereoGain & 0xFFFF); a.I(43, T0, T3, 0xC);
        a.R(S1, Zero, A0, 0, 0x21); a.I(9, Zero, A1, ObjectiveCollectibles.EggHumSlot);
        a.Jal(PlayModelSound); a.I(9, Zero, A2, 0);
        a.La(T0, NextSoundOptions);
        a.I(35, Sp, T1, 0x2C); a.I(35, Sp, T2, 0x3C); a.I(43, T0, T1, 0); a.I(43, T0, T2, 0xC);
    }

    private static void EggHumGain(Asm a, string tag)
    {
        string done = tag + "_egg_hum_done";
        a.L(tag + "_egg_hum_gain");
        // The model wrapper writes a voice index to the actor. A voice can be stolen or the cue
        // can be missing, so check its owner, playing flag and exact sound before changing its gain.
        a.I(36, S1, T0, EggSoundHandle); a.La(T2, EggVoices);
        a.I(11, T0, T1, EggVoiceCount); a.Br(4, T1, Zero, done); a.R(Zero, T0, T1, 3, 0);
        a.R(T1, T0, T1, 0, 0x23); a.R(Zero, T1, T1, 2, 0); // Index * 28 bytes per voice.
        a.R(T2, T1, T2, 0, 0x21); a.I(35, T2, T4, 0); a.I(37, T2, T3, EggVoiceFlags);
        a.Br(5, S1, T4, done); a.I(12, T3, T3, 1);
        a.Br(4, T3, Zero, done); a.Nop();
        a.La(T4, ModelTable + 4u * ObjectiveCollectibles.EggClass);
        a.I(35, T4, T4, 0); a.I(36, T2, T3, EggVoiceSlot);
        a.Br(4, T4, Zero, done); a.I(9, Zero, T0, 0xFF);
        a.I(36, T4, T4, HumSoundByte); a.Nop();
        a.Br(4, T4, T0, done); a.Nop();
        a.Br(5, T3, T4, done); a.R(V0, Zero, T3, 0, 0x21);
        foreach (uint word in EggHatchAppearance.HumGainCode("t3", "t4")) a.Part.Emit(word);
        a.I(9, Zero, T4, NativePositionalGain); a.R(T3, T4, Zero, 0, 0x18);
        a.R(Zero, Zero, T3, 0, 0x12); a.R(Zero, T3, T3, EggHatchAppearance.HumGainScaleShift, 2);
        a.I(41, T2, T3, EggVoiceLeftGain); a.I(41, T2, T3, EggVoiceRightGain);
        a.L(done); a.Part.Emit(UniversalMips.JrRa); a.Nop();
    }

    // The first game's floor result is shared with its player and camera updates.
    private static void SaveOrbFloor(NativeCaveAssembler.Block code) => OrbFloorResult(code, restore: false);

    private static void RestoreOrbFloor(NativeCaveAssembler.Block code) => OrbFloorResult(code, restore: true);

    private static void OrbFloorResult(NativeCaveAssembler.Block code, bool restore)
    {
        ReadOnlySpan<int> fields = [0x7368, 0x736C, 0x7370, 0x57E4, 0x5808, (int)(NativeSwimming.FloorFlag & 0xFFFF), 0x6B88];
        if (!restore) code.Addiu("sp", "sp", -48);
        code.Lui("t0", 0x8007);
        for (int i = 0; i < fields.Length; i++)
        {
            int slot = 16 + 4 * i;
            if (restore) code.Lw("t1", slot, "sp").Nop().Sw("t1", fields[i], "t0");
            else code.Lw("t1", fields[i], "t0").Nop().Sw("t1", slot, "sp");
        }
        if (restore) code.Addiu("sp", "sp", 48);
    }

    /// <summary>Assembled objective update (tests).</summary>
    public static byte[] ObjectiveUpdateCode(IReadOnlyCollection<int> classes, uint baseAddress, bool remapSaveRows = false) =>
        UniversalBehaviorBundleBuilder.Assemble([ObjectiveUpdate(classes, "objective_upd", remapSaveRows)], baseAddress).Code;
}

public static partial class UniversalSpecialBehaviors
{
    // ---- The inventory's extra column with the other games' kinds (Spyro 2 orbs, Year of the Dragon eggs) ----
    // The column dragonfly eggs use (header at 0x800673A0, the list at 0x8003A7F8, the row code at the end of the area at
    // 0x8005EC04). With objectives in it, the list holds every placed orb (kind mark 0x7F) and Year of the Dragon egg (0x7E),
    // the orbs first: the game's counter at UniversalEggProgress.CountAddress counts the first ones (the orbs: they are in
    // 100% and the doorway to Gnasty's Loot through it; the eggs are the game's own eggs and counted as eggs). The column
    // shows one kind at a time and turns to the next every couple of seconds (ObjectiveSelect): its gold model above the
    // column, "found/placed" on every level's line (a dash where the level has none of it), and the whole game's on the
    // right under the divider below the egg row. A game with one kind shows that one all the time.
    // The area after the models: (models) kinds, select, kind counter, whole-game line, (free), row code.

    /// <summary>The column's kinds in order of display (each with its gold model) and their marks.</summary>
    public static readonly IReadOnlyList<int> ObjectiveKindMarks = [Objectives.ObjectiveCollectibles.OrbColumnColour, Objectives.ObjectiveCollectibles.EggColumnColour];
    public const int ObjectiveMaxKinds = 4, ObjectiveCycleShift = 7;
    private static int OrbHudBytes => Objectives.ObjectiveOrbHud.Model(EggModelAddress).Length;
    // The renderer removes bit 31 from the positions pointer before comparing it with the
    // model base. Use the RAM alias in the class table so it selects the orb's baked palette.
    internal const uint OrbHudModelPointer = EggModelAddress & 0x1FFFFFFF;
    public static uint EggHudAddress => Align4(EggModelAddress + (uint)OrbHudBytes);
    public static uint ObjectiveKindsAddress => Align4(EggHudAddress + (uint)Objectives.ObjectiveOrbHud.EggModel(EggHudAddress).Length);
    public static uint ObjectiveSelectAddress => ObjectiveKindsAddress + 4 * (1 + 2 * ObjectiveMaxKinds);
    public static uint ObjectiveCountKindAddress => ObjectiveSelectAddress + 4 * (uint)ObjectiveSelectWords;
    public static uint OrbTotalAddress => ObjectiveCountKindAddress + 4 * (uint)ObjectiveCountKindWords;
    // Their sizes do not depend on where they are (absolute loads, relative branches).
    private static int ObjectiveSelectWords => UniversalBehaviorBundleBuilder.Assemble([ObjectiveSelect()], 0x80000000).Code.Length / 4;
    private static int ObjectiveCountKindWords => UniversalBehaviorBundleBuilder.Assemble([ObjectiveCountKind(1)], 0x80000000).Code.Length / 4;
    private static uint Align4(uint a) => (a + 3) & ~3u;
    /// <summary>The model of a kind mark.</summary>
    public static uint ObjectiveHudAddress(int mark) => mark == Objectives.ObjectiveCollectibles.OrbColumnColour ? OrbHudModelPointer : EggHudAddress;

    /// <summary>Where the whole game's line is drawn (inventory units: the egg row's places are 24 + step x n across, at
    /// 50-66 down, up to 480; the percentage above them on the right reaches down to about 56; the divider is at 69; the
    /// world's name starts on the left at about 83; the column icons are at 110).</summary>
    public const int OrbTotalIconX = 380, OrbTotalIconY = 79, OrbTotalIconDepth = 0x1600, OrbTotalTextX = 396, OrbTotalTextY = 77,
        OrbTotalTextDepth = 0x1800, OrbTotalTextStep = 12;

    /// <summary>The column's kinds present in this list of entries, in display order.</summary>
    public static IReadOnlyList<int> ObjectiveKindsIn(IEnumerable<(int LevelIndex, int Row, int Colour)> entries) =>
        [.. ObjectiveKindMarks.Where(m => entries.Any(e => e.Colour == m))];

    /// <summary>The column's area after the row code is placed: the two models, the kinds, the select and counter
    /// routines and the whole-game line, as (address, words) to write.</summary>
    public static IReadOnlyList<(uint Address, uint[] Words)> ObjectiveColumnArea(IReadOnlyList<(int LevelIndex, int Row, int Colour)> entries)
    {
        var kinds = ObjectiveKindsIn(entries);
        if (kinds.Count == 0 || kinds.Count > ObjectiveMaxKinds) throw new InvalidDataException("The column's kinds are not the objectives'.");
        List<uint> kindWords = [(uint)kinds.Count];
        foreach (int k in kinds) { kindWords.Add((uint)k); kindWords.Add(ObjectiveHudAddress(k)); }
        while (kindWords.Count < 1 + 2 * ObjectiveMaxKinds) kindWords.Add(0);
        uint[] select = Words(UniversalBehaviorBundleBuilder.Assemble([ObjectiveSelect()], ObjectiveSelectAddress).Code);
        uint[] count = Words(UniversalBehaviorBundleBuilder.Assemble([ObjectiveCountKind(entries.Count)], ObjectiveCountKindAddress).Code);
        if (select.Length != ObjectiveSelectWords || count.Length != ObjectiveCountKindWords) throw new InvalidOperationException("The column's routines changed size.");
        return
        [
            (EggModelAddress, BytesToWords(Objectives.ObjectiveOrbHud.Model(EggModelAddress))),
            (EggHudAddress, BytesToWords(Objectives.ObjectiveOrbHud.EggModel(EggHudAddress))),
            (ObjectiveKindsAddress, [.. kindWords]),
            (ObjectiveSelectAddress, select),
            (ObjectiveCountKindAddress, count),
            (OrbTotalAddress, OrbTotalRoutine()),
        ];
    }

    private static uint[] BytesToWords(byte[] b)
    {
        byte[] padded = new byte[(b.Length + 3) & ~3]; b.CopyTo(padded, 0);
        return Words(padded);
    }

    /// <summary>The kind shown now: v0 its mark, v1 its model; uses t8, t9 only (a0-a3 kept). Turns with the treasure
    /// chest's spin counter (0x80077FE4), one kind for 2^<see cref="ObjectiveCycleShift"/> of its steps.</summary>
    private static UniversalAsmPart ObjectiveSelect()
    {
        const int T8 = 24, T9 = 25;
        var a = new Asm();
        a.I(15, Zero, T8, 0x8007); a.I(35, T8, T8, 0x7FE4);
        a.La(T9, ObjectiveKindsAddress);
        a.I(35, T9, V1, 0);
        a.R(Zero, T8, T8, ObjectiveCycleShift, 2);                    // srl
        a.R(T8, V1, Zero, 0, 0x1B);                                   // divu t8, v1
        a.R(Zero, Zero, T8, 0, 0x10);                                 // mfhi t8
        a.R(Zero, T8, T8, 3, 0); a.R(T9, T8, T9, 0, 0x21);
        a.I(35, T9, V0, 4); a.I(35, T9, V1, 8);
        a.Part.Emit(UniversalMips.JrRa); a.Nop();
        return a.Part;
    }

    /// <summary>a0 a level index (or -1: the whole game), a1 a kind mark: v0 found, v1 placed (the collected bits of the
    /// listed rows of that kind). Uses t0-t6.</summary>
    private static UniversalAsmPart ObjectiveCountKind(int entries)
    {
        var a = new Asm();
        a.La(T0, EggInventoryData); a.La(T1, CollectedMasks);
        a.I(9, Zero, T2, entries); a.R(Zero, Zero, V0, 0, 0x21); a.R(Zero, Zero, V1, 0, 0x21);
        a.L("loop");
        a.I(35, T0, T3, 0); a.I(9, T0, T0, 4);
        a.R(Zero, T3, T4, 24, 2);                                     // the kind
        a.Br(5, T4, A1, "next"); a.R(Zero, T3, T5, 16, 2);
        a.I(12, T5, T5, 255);                                         // the level
        a.Br(1, A0, 1, "level"); a.Nop();                             // bgez a0: a level
        a.J("match"); a.Nop();
        a.L("level");
        a.Br(5, T5, A0, "next"); a.Nop();
        a.L("match");
        a.I(9, V1, V1, 1);
        a.R(Zero, T5, T5, 5, 0); a.I(12, T3, T6, 0xFFFF);
        a.R(Zero, T6, T4, 5, 2); a.R(Zero, T4, T4, 2, 0); a.R(T5, T4, T5, 0, 0x21); a.R(T5, T1, T5, 0, 0x21);
        a.I(35, T5, T5, 0); a.I(12, T6, T6, 31);
        a.R(T6, T5, T5, 0, 6); a.I(12, T5, T5, 1); a.R(V0, T5, V0, 0, 0x21);
        a.L("next");
        a.I(9, T2, T2, -1); a.Br(5, T2, Zero, "loop"); a.Nop();
        a.Part.Emit(UniversalMips.JrRa); a.Nop();
        return a.Part;
    }

    public static uint[] OrbTotalRoutine()
    {
        uint address = OrbTotalAddress;
        // The format "%d/%d" follows the code; the code's length does not depend on where it is.
        uint format = address + (uint)UniversalBehaviorBundleBuilder.Assemble([OrbTotal(0x80000000)], address).Code.Length;
        uint[] words = Words(UniversalBehaviorBundleBuilder.Assemble([OrbTotal(format)], address).Code);
        return [.. words, 0x252F6425, 0x00000064];
    }

    /// <summary>The whole game's line: a second spinning model of the kind shown (the header put its model in place) and
    /// "found/placed" of that kind for the whole game, in the game's letters.</summary>
    private static UniversalAsmPart OrbTotal(uint format)
    {
        const int S0 = 16;
        var a = new Asm();
        a.I(9, Sp, Sp, -0x60); a.I(43, Sp, Ra, 0x5C); a.I(43, Sp, S0, 0x50);
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, A0, 0x5710); a.Nop(); a.I(9, A0, A0, -0x58); a.I(43, T0, A0, 0x5710);
        a.R(Zero, Zero, A1, 0, 0x21); a.Jal(ClearMemory); a.I(9, Zero, A2, 0x58);
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, A0, 0x5710); a.I(9, Zero, V1, EggHeaderClass); a.I(41, A0, V1, 0x36);
        a.I(9, Zero, V0, OrbTotalIconX); a.I(43, A0, V0, 0x0C); a.I(9, Zero, V0, OrbTotalIconY); a.I(43, A0, V0, 0x10);
        a.I(9, Zero, V0, OrbTotalIconDepth); a.I(43, A0, V0, 0x14);
        a.I(35, T0, V0, 0x7FE4); a.Nop(); a.I(40, A0, V0, 0x46);                      // spins with the treasure chest
        a.I(9, Zero, V0, 0x7F); a.I(40, A0, V0, 0x47); a.I(9, Zero, V0, 0x0B); a.I(40, A0, V0, 0x4F);
        a.I(9, Zero, V0, 0xFF); a.I(40, A0, V0, 0x50);
        // "found/placed" of the kind shown, for the whole game.
        a.Jal(ObjectiveSelectAddress); a.Nop();
        a.R(V0, Zero, A1, 0, 0x21); a.Jal(ObjectiveCountKindAddress); a.I(9, Zero, A0, -1);
        a.R(V1, Zero, A3, 0, 0x21); a.R(V0, Zero, A2, 0, 0x21);
        a.La(A1, format); a.Jal(Sprintf); a.I(9, Sp, A0, 0x38);
        a.I(9, Zero, T0, OrbTotalTextX); a.I(43, Sp, T0, 0x28); a.I(9, Zero, T0, OrbTotalTextY); a.I(43, Sp, T0, 0x2C);
        a.I(9, Zero, T0, OrbTotalTextDepth); a.I(43, Sp, T0, 0x30);
        a.I(9, Sp, A0, 0x38); a.I(9, Sp, A1, 0x28); a.I(9, Zero, A2, OrbTotalTextStep); a.Jal(DrawStatText); a.I(9, Zero, A3, 2);
        a.I(35, Sp, Ra, 0x5C); a.I(35, Sp, S0, 0x50); a.Nop();
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x60);
        return a.Part;
    }
}
