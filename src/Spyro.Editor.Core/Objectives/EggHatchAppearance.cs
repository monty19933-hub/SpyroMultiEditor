using System.Buffers.Binary;
using System.Collections.Concurrent;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The selected Sunny Villa hatch and reaction, loaded from the original disc at export time.</summary>
internal static class EggHatchAppearance
{
    // Short hatches keep their age in +0x48. Animation 0 is the shell phase; animation 1 resets the age at reveal.
    // The original Sunny Villa scene cracks and reveals the hatchling on the same update, 90 updates after pickup.
    internal const int State = 0x10, AppearAt = 90;
    internal static int DepartureAt => Selected.DepartureAt;
    internal static int VisibleTicks => Selected.VisibleTicks;
    internal static int MaxPhaseTicks => Math.Max(AppearAt, VisibleTicks);
    // A moby state of 0x80 or higher is outside the active renderer. Longer hatches keep
    // the state marker in the row and count world updates in the actor's private properties.
    internal static bool UsesLongClock => MaxPhaseTicks > 0x80 - State;
    internal const int Spyro1AgeProperty = 8, Spyro2AgeProperty = 0;
    // Sunny Villa emits one type-12 star on every shell update, including the crack. The
    // shell's origin rises 128 units for the spawn, and palette 5 scatters by 256 along each axis.
    internal const int ShellStarKind = 12, ShellStarPalette = 5, ShellStarLift = 128, ShellStarSpread = 256;
    internal const uint ShellStarColour = 0x2E60A0C0;
    internal const int HumGainStart = 1, HumGainScaleShift = 12;
    private sealed record Hatchling(int Egg, string Name, int JumpFrames, int DepartureAt, int VisibleTicks,
        int ReactionTicks = 2, IReadOnlyList<byte>? JumpTicks = null);
    private static readonly Hatchling Miles = new(SunnyVillaHatchlings.Miles, nameof(CrossoverHatchling.Miles), 46,
        DepartureAt: 91, VisibleTicks: 106);
    // Vanessa slows down again at key 30, then uses six updates per reaction key.
    private static readonly Hatchling Vanessa = new(4, nameof(CrossoverHatchling.Vanessa), 44,
        DepartureAt: 67, VisibleTicks: 80, ReactionTicks: 6,
        JumpTicks: [4, .. Enumerable.Repeat((byte)2, 9), .. Enumerable.Repeat((byte)1, 20), .. Enumerable.Repeat((byte)2, 13)]);
    // Sanders changes tempo throughout his jump. The first duration includes the pose before reveal.
    private static readonly Hatchling Sanders = new(0, nameof(CrossoverHatchling.Sanders), 87,
        DepartureAt: 227, VisibleTicks: 242, ReactionTicks: 6,
        JumpTicks:
        [
            4, 2, 2, 4, 2, 2, 4, 4, 2, 2, 4, 2, 2, 4, 2, 2,
            4, 4, 2, 6, 3, 3, 3, 3, 4, 4, 4, 4, 4, 2, 2, 2,
            2, 3, 2, 2, 2, 2, 2, 2, 2, 3, 2, 2, 2, 2, 2, 2,
            2, 2, 3, 3, 4, 1, 1, 4, 5, 3, 4, 2, 2, 2, 4, 2,
            2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2,
            2, 8, 2, 2, 2, 4,
        ]);
    private static readonly Hatchling Lucy = new(1, nameof(CrossoverHatchling.Lucy), 46, DepartureAt: 91, VisibleTicks: 103);
    private static readonly Hatchling Emily = new(2, nameof(CrossoverHatchling.Emily), 31,
        DepartureAt: 61, VisibleTicks: 73, ReactionTicks: 6);
    private static readonly Hatchling Daisy = new(3, nameof(CrossoverHatchling.Daisy), 48,
        DepartureAt: 95, VisibleTicks: 110, ReactionTicks: 1);

    private static Hatchling Selected => CrossoverHatchlingScope.Selected switch
    {
        CrossoverHatchling.Vanessa => Vanessa,
        CrossoverHatchling.Sanders => Sanders,
        CrossoverHatchling.Lucy => Lucy,
        CrossoverHatchling.Emily => Emily,
        CrossoverHatchling.Daisy => Daisy,
        _ => Miles,
    };
    internal static string HatchlingName => Selected.Name;
    internal static int FinishAt => AppearAt + VisibleTicks;
    internal static int FrameShift => Selected.JumpTicks?.Any(ticks => (ticks & 1) != 0) == true ? 0 : 1;
    internal static int FrameTicks => 1 << FrameShift;
    internal static int FrameCount => BodyKeyCount(FrameTicks);
    internal static bool EveryReactionUpdate => Selected.ReactionTicks == 1;
    internal static bool HasSmallestSpyro2Variant => UsesLongClock || EveryReactionUpdate;
    // Start at age -1 so samples coincide with the original jump keys at ages 3, 5, …
    internal const int Lead = 1, MediumTicks = 4, CompactTicks = 8, SmallestBodyTicks = 16;
    // One pose per 30 Hz update from the Sunny Villa pickup to the reveal. The low and high signed
    // nibbles tilt around X and Y respectively. The slight initial twitches grow into alternating tilts.
    internal static ReadOnlySpan<byte> ShellTilts =>
    [
        0x00, 0x00, 0x0F, 0x00, 0x01, 0xF1, 0xF0, 0x00, 0x0F, 0x00, 0x0F, 0x00, 0x01, 0xF1, 0xF0,
        0x00, 0x0F, 0x1F, 0x10, 0x00, 0xF0, 0xE0, 0xF0, 0x01, 0x11, 0xF1, 0x01, 0x00, 0x0F, 0x0E,
        0x0F, 0x10, 0x11, 0x22, 0x21, 0x10, 0x1F, 0x1E, 0x0D, 0x0E, 0x0F, 0x22, 0x12, 0x01, 0xF1,
        0xE1, 0xD0, 0xE0, 0xF0, 0x00, 0x01, 0x02, 0x03, 0x04, 0x03, 0x02, 0x01, 0x00, 0x10, 0x20,
        0x30, 0x40, 0x30, 0x20, 0x10, 0xF0, 0x00, 0x01, 0x02, 0x03, 0x04, 0x03, 0x02, 0x01, 0x00,
        0x10, 0x20, 0x30, 0x40, 0x30, 0x20, 0x10, 0xF0, 0x00, 0x01, 0x02, 0x03, 0x04, 0x03, 0x02,
    ];

    private const int ReactionBlendTicks = 3;
    private static readonly ConcurrentDictionary<(string DiscPath, int Egg), DragonRescueAppearance.Art> Models = new();
    internal enum Spyro1Detail { Full, Compact, Minimum, Smallest }

    internal static DragonRescueAppearance.Art Model(YearOfTheDragonDisc disc) => Models.GetOrAdd((disc.ImagePath, Selected.Egg), key =>
    {
        var hatchlingSource = SunnyVillaHatchlings.Read(disc, key.Egg);
        if (!string.Equals(hatchlingSource.Name, HatchlingName, StringComparison.Ordinal))
            throw new InvalidDataException("Sunny Villa's hatchling name and model selection differ.");
        var donor = hatchlingSource.Models;
        var art = new YearOfTheDragonSpyroModel.Art(donor);
        var full = YearOfTheDragonSpyroModel.Build(donor, hatchlingSource.ModelOffset, hatchlingSource.Name, [new(0, true), new(1, true)],
            0.80, collision: false, art: art);
        var shape = Spyro1Models.Read(full.Package);
        var pose = shape.Animations[0];
        int floor = pose.Frames[^1].Max(v => v.Z);
        var poses = Timeline(pose.Frames, shape.Animations[1].Frames, floor);
        var hatchling = shape with { Animations = [pose with
        {
            FrameSounds = Enumerable.Repeat(-1, poses.Length).ToArray(),
            Frames = poses
        }] };
        var pieces = EggHatchFragments.Models(donor, art);
        var glow = EggHatchDeparture.Place(art, EggHatchDeparture.ReadSample(donor.Vram));
        return new(hatchling, art.Vram, ShellPieces: pieces, HatchGlow: glow);
    });

    internal static (int X, int Y, int Z)[][] Timeline(IReadOnlyList<(int X, int Y, int Z)[]> jump,
        IReadOnlyList<(int X, int Y, int Z)[]> reaction, int floor)
    {
        const int launchTicks = 4, normalTicks = 2;
        var hatchling = Selected;
        if (jump.Count != hatchling.JumpFrames || reaction.Count == 0 ||
            hatchling.JumpTicks is { } jumpTicks && jumpTicks.Count != jump.Count - 1)
            throw new InvalidDataException($"{HatchlingName}'s hatch has an unexpected number of poses.");
        List<(int X, int Y, int Z)[]> poses = new(hatchling.VisibleTicks + Lead + 1);
        for (int key = 0; key < jump.Count - 1; key++)
        {
            int ticks = hatchling.JumpTicks?[key] ?? (key == 0 ? launchTicks : normalTicks);
            for (int elapsed = 0; elapsed < ticks; elapsed++)
                poses.Add(Blend(jump[key], jump[key + 1], elapsed, ticks));
        }
        if (poses.Count != hatchling.DepartureAt + Lead)
            throw new InvalidDataException($"{HatchlingName}'s jump timing differs from the measured departure.");
        for (int elapsed = 1; elapsed <= ReactionBlendTicks; elapsed++)
            poses.Add(Blend(jump[^1], reaction[0], elapsed, ReactionBlendTicks + 1));
        for (int elapsed = 0; poses.Count <= hatchling.VisibleTicks + Lead; elapsed++)
        {
            int key = Math.Min(elapsed / hatchling.ReactionTicks, reaction.Count - 1);
            poses.Add(Blend(reaction[key], reaction[Math.Min(key + 1, reaction.Count - 1)],
                elapsed % hatchling.ReactionTicks, hatchling.ReactionTicks));
        }
        return poses.ToArray();

        (int X, int Y, int Z)[] Blend((int X, int Y, int Z)[] a, (int X, int Y, int Z)[] b, int part, int total)
        {
            int Mix(int x, int y) => x + (y - x) * part / total;
            return a.Select((v, i) => (Mix(v.X, b[i].X), Mix(v.Y, b[i].Y), Mix(v.Z, b[i].Z) - floor)).ToArray();
        }
    }

    internal static int BodyKeyCount(int stride) => EggHatchDeparture.StartsAt / stride + 2;

    internal static Spyro1Animation BodyKeys(Spyro1Animation timeline, int stride)
    {
        int frames = BodyKeyCount(stride);
        return timeline with
        {
            Frames = Enumerable.Range(0, frames).Select(i => timeline.Frames[i * stride]).ToArray(),
            FrameSounds = Enumerable.Repeat(-1, frames).ToArray(),
        };
    }

    /// <summary>Returns the direction from the egg (a0) to Spyro in the host's 4,096-unit turn.
    /// At the same horizontal position, the hatchling faces back toward Spyro's approach.</summary>
    internal static uint[] CollectorYaw(uint spyro, uint angle)
    {
        var c = new NativeCaveAssembler.Block("Hatchling facing", false) { Address = 0x80010000 };
        c.La("t0", spyro).Lw("a1", 0x10, "a0").Lw("t1", 4, "t0").Lw("a0", 0x0C, "a0").Lw("t2", 0, "t0");
        c.Subu("a1", "t1", "a1").Subu("a0", "t2", "a0").Or("t1", "a0", "a1");
        c.Beqz("t1", "Coincident").Li("a2", 1).J(angle).Nop();
        c.Label("Coincident").Lbu("v0", 0x0E, "t0").Nop().Addiu("v0", "v0", 128).Jr("ra").Sll("v0", "v0", 4);
        return c.Encode(c.Labels.ToDictionary(p => p.Key, p => c.Address + 4u * (uint)p.Value));
    }

    /// <summary>Replaces the shell's elapsed age (0 through 89) with Sunny Villa's gain for that update.</summary>
    internal static uint[] HumGainCode(string age, string scratch)
    {
        const int wrapAt = 64, wrapLength = wrapAt - 47;
        var c = new NativeCaveAssembler.Block("Egg hum gain", false);
        foreach (int threshold in new[] { wrapAt + wrapLength, wrapAt })
            c.Sltiu(scratch, age, threshold).Addiu(scratch, scratch, -1).Andi(scratch, scratch, wrapLength).Subu(age, age, scratch);
        c.Sll(age, age, 6).Addiu(age, age, HumGainStart);
        return c.Encode(new Dictionary<string, uint>());
    }

    internal static void ReadLongClock(NativeCaveAssembler.Block code, string actor, string age,
        string properties, string inactive)
    {
        code.Lbu(age, 0x48, actor).Li(properties, State).Bne(age, properties, inactive).Lw(properties, 0, actor);
        code.Nop().Beqz(properties, inactive).Nop().Lw(age, Spyro2AgeProperty, properties).Nop();
    }

    internal static void EmitAdvance(NativeCaveAssembler.Block code, uint modelPointer, string resume,
        string removed, string departed, string playCue)
    {
        if (UsesLongClock)
        {
            ReadLongClock(code, "s0", "t0", "t2", removed);
            code.Lbu("t3", 0x3C, "s0").Sltiu("t1", "t0", MaxPhaseTicks);
            code.Beqz("t1", removed).Addiu("t0", "t0", 1);
            code.Bnez("t3", "HatchAge").Sw("t0", Spyro2AgeProperty, "t2");
        }
        else
        {
            code.Lbu("t0", 0x48, "s0").Lbu("t3", 0x3C, "s0").Addiu("t0", "t0", 1 - State);
            code.Addiu("t1", "t0", -1).Sltiu("t1", "t1", MaxPhaseTicks).Beqz("t1", removed).Addiu("t1", "t0", State);
            code.Bnez("t3", "HatchAge").Sb("t1", 0x48, "s0");
        }
        code.Jal("PassEggShellStar").Sw("t0", 16, "sp").Lw("t0", 16, "sp");
        code.Li("t1", AppearAt).Beq("t0", "t1", "HatchReveal").Nop();
        code.La("t1", Spyro2ObjectiveExe.HatchShellTilts).Addu("t1", "t1", "t0").Lbu("t2", 0, "t1").Nop();
        code.Sll("t1", "t2", 28).Sra("t1", "t1", 28).Sb("t1", 0x44, "s0");
        code.Sll("t1", "t2", 24).Sra("t1", "t1", 28).B(resume).Sb("t1", 0x45, "s0");

        code.Label("HatchReveal").Jal(playCue).Move("a0", "zero");
        code.Jal("HatchCollectorYaw").Move("a0", "s0").Sra("v0", "v0", 4).Li("t1", State);
        code.Sb("v0", 0x46, "s0");
        if (UsesLongClock)
            code.Lw("t2", 0, "s0").Nop().Sw("zero", Spyro2AgeProperty, "t2");
        else
            code.Sb("t1", 0x48, "s0");
        code.B("HatchPose").Move("t0", "zero");
        code.Label("HatchAge");
        code.Li("t1", VisibleTicks).Beq("t0", "t1", departed).Li("t1", DepartureAt);
        code.Bne("t0", "t1", "HatchPose").Nop().Jal(playCue).Li("a0", 1).Li("t0", DepartureAt);
        code.Label("HatchPose").Li("a0", DragonRescueAppearance.Animation * 0x101).Sh("a0", 0x3C, "s0");
        // Spyro 2 relocates the animation header pointer when it loads the model.
        // The header counts the body keys followed by the fixed-length sweep.
        code.LuiHi("t6", modelPointer).LoLoad(0x23, "t6", "t6", modelPointer).Nop();
        code.Lw("t6", 0x40, "t6").Nop().Lbu("t6", 0, "t6").Sltiu("t1", "t0", EggHatchDeparture.StartsAt);
        code.Beqz("t1", "HatchSweep").Addiu("t6", "t6", -EggHatchDeparture.Spyro2FrameCount);
        code.Sltiu("t4", "t6", FrameCount);
        // The one-update variant skips the two-update stride when it needs a smaller model.
        if (FrameShift == 0) code.Sll("t4", "t4", 1);
        code.Sltiu("t5", "t6", BodyKeyCount(MediumTicks));
        code.Addu("t4", "t4", "t5").Addiu("t4", "t4", FrameShift);
        if (HasSmallestSpyro2Variant)
            code.Sltiu("t5", "t6", BodyKeyCount(CompactTicks)).Addu("t4", "t4", "t5");
        code.Addiu("t0", "t0", Lead).Srlv("t3", "t0", "t4");
        code.Word(12u << 21 | 11u << 16 | 10u << 11 | 4); // sllv t2, t3, t4
        code.Subu("t2", "t0", "t2").Li("t5", 4).Subu("t5", "t5", "t4");
        code.Word(13u << 21 | 10u << 16 | 10u << 11 | 4); // sllv t2, t2, t5
        code.B("HatchWritePose").Move("t0", "t3");
        code.Label("HatchSweep").Addiu("t3", "t0", -EggHatchDeparture.ClipAt);
        code.Slti("t1", "t3", 0).Bnez("t1", "HatchLight").Nop();
        // The sequel renderer treats the sign bit of +0x54 as a world-space horizontal clipping plane.
        code.Lw("t4", 0x14, "s0").Li("t1", EggHatchDeparture.Rise).Mult("t3", "t1").Lui("t5", 0x8000).Mflo("t3");
        code.Addu("t4", "t4", "t3").Or("t4", "t4", "t5").Sw("t4", 0x54, "s0");
        code.Label("HatchLight").Addiu("t0", "t0", -EggHatchDeparture.StartsAt);
        code.Andi("t2", "t0", EggHatchDeparture.Spyro2FrameTicks - 1).Sll("t2", "t2", 4 - EggHatchDeparture.Spyro2FrameShift);
        code.Srl("t0", "t0", EggHatchDeparture.Spyro2FrameShift);
        code.Addu("t0", "t0", "t6");
        code.Label("HatchWritePose").Sb("t0", 0x3E, "s0").Addiu("t3", "t0", 1).Sb("t3", 0x3F, "s0");
        code.Sb("t2", 0x40, "s0").Sb("zero", 0x41, "s0").B(resume).Sh("zero", 0x44, "s0");
    }

    /// <summary>Adds a hatchling animation with a separate mesh to Spyro the Dragon's egg model.</summary>
    internal static byte[] AddToSpyro1(byte[] shell, YearOfTheDragonDisc disc, Spyro1Detail detail = Spyro1Detail.Full,
        EggHatchDeparture.Material? glow = null)
    {
        var art = Model(disc);
        var painted = YearOfTheDragonForeignWriter.Plain(art.Shape, art.Pictures);
        int triangles = detail switch
        {
            Spyro1Detail.Full => 132,
            Spyro1Detail.Compact => 120,
            Spyro1Detail.Minimum => 60,
            _ => 38,
        };
        bool smallModel = detail is Spyro1Detail.Minimum or Spyro1Detail.Smallest;
        var model = Spyro2Spyro1Convert.Simpler(painted, triangles, keepMotion: true);
        var departureSource = detail == Spyro1Detail.Minimum
            ? Spyro2Spyro1Convert.Simpler(painted, 46, keepMotion: true) : model;
        var departure = EggHatchDeparture.Clipped(departureSource, glow, leanLight: smallModel);
        var shellPieces = YearOfTheDragonForeignWriter.Plain(art.Shape with { Animations = art.ShellPieces! }, art.Pictures);
        if (smallModel) shellPieces = EggHatchFragments.Compact(shellPieces);
        int bodyTicks = detail switch
        {
            Spyro1Detail.Full => FrameTicks,
            Spyro1Detail.Smallest => SmallestBodyTicks,
            _ => CompactTicks,
        };
        var hatch = BodyKeys(EggHatchFragments.Add(model.Animations[0], shellPieces.Animations), bodyTicks);
        var sweep = departure.Animations[0];
        if (detail != Spyro1Detail.Full)
        {
            // Keep the terminal pose even when it falls between the four-update keys.
            // The final interval still needs an endpoint for the renderer to blend toward.
            int lastFrame = sweep.Frames.Count - 1;
            var keys = Enumerable.Range(0, sweep.Frames.Count).Where(i => i % 2 == 0 || i == lastFrame).ToArray();
            sweep = sweep with
            {
                Frames = keys.Select(i => sweep.Frames[i]).ToArray(),
                FrameSounds = keys.Select(i => sweep.FrameSounds[i]).ToArray(),
            };
        }
        return Join(shell, Package(hatch, "Hatch", art.Pictures), Package(sweep, "Departure", art.Pictures));
    }

    internal static (byte[] Full, byte[] BlendedCut, byte[] JoinedCut, byte[] Face) AddPicturesToSpyro1(byte[] shell, DragonRescueAppearance.Art donor,
        YearOfTheDragonSpyroModel.Art target)
    {
        var original = donor.Shape.Animations[0];
        var painted = YearOfTheDragonForeignWriter.Plain(donor.Shape, donor.Pictures).Animations[0];
        var last = original.Frames[^1];
        // Keep the eyes, muzzle and horns from Sunny Villa when the rest of the model needs fewer textures.
        static bool Head((int X, int Y, int Z) v) => v.Z < -385 && v.Y is > -150 and < 175;
        var portrait = original with
        {
            Faces = original.Faces.Select((face, i) => face.Corners.All(c => Head(last[c.Vertex])) ? face : painted.Faces[i]).ToArray(),
        };
        var full = Prepare(original, donor.ShellPieces!, 224, sectioned: true);
        var face = Prepare(portrait, YearOfTheDragonForeignWriter.Plain(donor.Shape with { Animations = donor.ShellPieces! },
            donor.Pictures).Animations, 132, sectioned: false);
        var space = new UniversalVramAllocator(target.OccupiedRows());
        byte[][] sections = [.. full.Detailed, .. full.Sections];
        byte[][] pictures = [full.Hatch, full.Departure, .. sections, face.Hatch, face.Departure];
        var imports = pictures.Distinct().Select(p => (p, donor.Pictures, HatchlingName)).ToArray();
        var swept = Enumerable.Range(0, imports.Length).Where(i => sections.Contains(imports[i].p)).ToHashSet();
        UniversalAssetImport.ImportTexturesBatch(imports, target.Vram, space, hatchTextures: swept);
        var joined = Join(shell, full.Hatch, full.Departure);
        var blended = full.Sections.Length > 0 ? Join([shell, full.Hatch, .. full.Sections]) : joined;
        var detailed = full.Detailed.Length > 0 ? Join([shell, full.Hatch, .. full.Detailed]) : blended;
        return (detailed, blended, joined, Join(shell, face.Hatch, face.Departure));

        (byte[] Hatch, byte[] Departure, byte[][] Sections, byte[][] Detailed) Prepare(Spyro1Animation animation, IReadOnlyList<Spyro1Animation> pieces,
            int triangles, bool sectioned)
        {
            int bodyVertices = Spyro2ModelWriter.MaxVertices - pieces.Sum(p => p.VertexCount);
            var shape = donor.Shape with { Animations = [animation] };
            var body = Simplify(triangles);
            var sweep = EggHatchDeparture.TryClipped(body, donor.HatchGlow);
            foreach (int budget in new[] { 184, 152, 132, 112, 96, 76 })
            {
                if (sweep != null) break;
                if (budget < triangles) sweep = EggHatchDeparture.TryClipped(Simplify(budget), donor.HatchGlow);
            }
            if (sweep is null || body.VertexCount > bodyVertices)
                throw new InvalidDataException($"{HatchlingName}'s textured hatch does not fit the animated model's vertex budget.");
            var hatch = BodyKeys(EggHatchFragments.Add(body, pieces), FrameTicks);
            byte[] departure = Package(sweep, "Departure", donor.Pictures);
            return (Package(hatch, "Hatch", donor.Pictures), departure,
                sectioned ? BakeSections(body, everyUpdate: false) : [],
                sectioned ? BakeSections(body, everyUpdate: true) : []);

            byte[][] BakeSections(Spyro1Animation body, bool everyUpdate)
            {
                var sections = EggHatchDeparture.ClipSections(body, donor.HatchGlow, everyUpdate);
                if (sections is null) return [];
                List<byte[]> clips = [];
                foreach (var section in sections)
                {
                    var clip = Package(section.Animation, "Departure", donor.Pictures, absoluteEndpoints: true, everyUpdate: everyUpdate);
                    var patched = Spyro1HatchTextures.Add(clip, section.Animation, section.TextureKeys);
                    if (patched is null) return [];
                    clips.Add(patched);
                }
                return clips.ToArray();
            }

            // The cut may need to split several edges. Keep the detailed body for the jump and
            // reaction, then reserve the extra vertices for that clip while protecting the head.
            Spyro1Animation Simplify(int budget) => Spyro2Spyro1Convert.Simpler(shape, budget,
                keepMotion: true, focus: Head, maxVertices: bodyVertices).Animations[0];
        }
    }

    private static byte[] Package(Spyro1Animation animation, string name, byte[] pictures, bool absoluteEndpoints = false,
        bool everyUpdate = false)
    {
        byte[]? Field(Spyro1Face face)
        {
            if (!face.Textured) return null;
            var a = face.Corners;
            return [a[0].U, a[0].V, (byte)face.Clut, (byte)(face.Clut >> 8),
                a[1].U, a[1].V, (byte)face.Page, (byte)(face.Page >> 8), a[2].U, a[2].V, a[2].U, a[2].V];
        }

        var frames = animation.Frames.Select(f => f.Select(v => ((double)v.X, (double)v.Y, (double)v.Z)).ToArray()).ToArray();
        var faces = animation.Faces.Select(f => new CrashSpyroModel.Triangle(
            [.. f.Corners.Select(c => c.Vertex)], [.. f.Corners.Select(c => (c.R, c.G, c.B))], f.TwoSided,
            Field(f), f.Textured && !f.SemiTransparent ? YearOfTheDragonForeignWriter.TextureAverage(f, pictures) : ((byte)128, (byte)128, (byte)128))
            { SemiTransparent = f.SemiTransparent }).ToArray();
        var settings = new CrashSpyroModel.Animation(name, !everyUpdate) { AbsoluteEndpoints = absoluteEndpoints };
        return CrashSpyroModel.Package("Hatchling", [settings], [frames], faces,
            collision: false, sounds: null, vram: [], storedLimit: YearOfTheDragonSpyroModel.StoredLimit, shareFaceData: true).Package;
    }

    private static byte[] Join(params byte[][] animations)
    {
        static int Read(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
        static void Write(byte[] b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);
        foreach (var model in animations)
            if (Read(model, 0) != 1 || Read(model, 0x14) != 0)
                throw new InvalidDataException("The egg and hatchling must each have one animation without collision.");

        int head = 0x38 + animations.Length * 4;
        int newData = (head + animations.Sum(m => Read(m, 0x34) - Read(m, 0x38)) + 7) & ~7;
        byte[] joined = new byte[newData + animations.Sum(m => m.Length - Read(m, 0x34))];
        animations[0].AsSpan(0, 0x38).CopyTo(joined);
        Write(joined, 0, animations.Length);
        Write(joined, 0x34, newData);
        int shift = 0;
        for (int a = 0; a < animations.Length; a++)
        {
            var model = animations[a];
            int sourceHead = Read(model, 0x38), sourceData = Read(model, 0x34);
            int headBytes = sourceData - sourceHead;
            Write(joined, 0x38 + 4 * a, head);
            model.AsSpan(sourceHead, headBytes).CopyTo(joined.AsSpan(head));
            model.AsSpan(sourceData).CopyTo(joined.AsSpan(newData + shift));
            for (int field = 0x14; field <= 0x20; field += 4)
                Write(joined, head + field, Read(joined, head + field) + shift);
            int frames = BinaryPrimitives.ReadUInt16LittleEndian(joined.AsSpan(head));
            for (int f = 0; f < frames; f++)
            {
                int field = head + 0x24 + 8 * f;
                int word = Read(joined, field);
                int offset = (word & 0x1FFFFF) + shift;
                Write(joined, field, (word & ~0x1FFFFF) | offset);
                Spyro1HatchTextures.MoveStream(joined.AsSpan(field + 4), shift);
            }
            head += headBytes;
            shift += model.Length - sourceData;
        }
        return joined;
    }
}
