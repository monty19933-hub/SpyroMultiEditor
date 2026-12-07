using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>A short animation from the first Artisans rescue stream, read from the user's Spyro the Dragon disc.</summary>
internal static class DragonRescueAppearance
{
    internal const int Animation = 1, State = 0x20, FrameCount = 9, FrameShift = 2, FrameTicks = 1 << FrameShift;
    internal const int AppearAt = 24, HoldTicks = 24, FinishAt = AppearAt + (FrameCount - 1) * FrameTicks + HoldTicks;
    internal const int SmallestModel = 4;
    private const int StandingPose = 34;
    internal const int BreakColour = 1;

    private sealed record SoundAsset(byte[] Descriptor, byte[] Sample);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, SoundAsset> BreakSounds = new();

    /// <summary>The burst from the Artisans rescue, converted to the sequels' one-shot descriptor.</summary>
    internal static (byte[] Descriptor, byte[] Sample)? BreakSound(UniversalSourceLibrary disc)
    {
        try
        {
            var effect = BreakSounds.GetValue(disc, library =>
            {
                // The native rescue calls PlaySound with common selector 0x31 when the statue breaks.
                var bank = new NativeLevelSoundLayout(library.Get("artisans").Data.Bytes).Sound;
                var source = bank.Descriptors[bank.Map[0x31]];
                if (!source.IsSupportedOneShot)
                    throw new InvalidDataException("The Artisans crystal break is not a one-shot sound.");
                byte[] descriptor = new byte[20];
                BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(6), 0x2665); // Match the sequel's orb pickup level.
                BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(0xA), 0x500); // The sequel's one-shot envelope.
                BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(0xC), source.Pitch);
                BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(0xE), source.Pitch);
                descriptor[0x11] = 0x80;
                return new(descriptor, source.Sample.CopyBytes());
            });
            return (effect.Descriptor, effect.Sample);
        }
        catch (InvalidDataException) { return null; }
    }

    private static readonly byte[] OpeningPoses = [0, 4, 8, 12, 16, 20, 24, 28, 32];
    internal const byte LastSpeechPose = 175, DeparturePose = byte.MaxValue;
    // Fit the original motion at each disc budget, with extra weight on Nestor's face
    // and fixed keys on either side of the reaction cut. The exit uses one key per budget.
    internal static readonly byte[][] DialoguePoses =
    [
        [.. OpeningPoses, 70, 98, 130, 131, 144, LastSpeechPose, DeparturePose],
        [.. OpeningPoses, 37, 48, 56, 64, 72, 91, 98, 130, 131, 148, 166, LastSpeechPose, DeparturePose],
        [.. OpeningPoses, 36, 39, 43, 47, 52, 56, 62, 65, 69, 73, 78, 84, 92, 98, 130, 131, 146, 151, 156, 163, 167, LastSpeechPose, DeparturePose],
    ];
    internal static readonly byte[] ExpandedCompactPoses =
        [.. OpeningPoses, 36, 39, 47, 51, 57, 64, 68, 73, 89, 98, 130, 131, 146, 151, 158, 166, LastSpeechPose, DeparturePose];
    internal const int ShortFrameCount = (FinishAt - AppearAt) / FrameTicks + 1;
    internal const int NativePoseTicks = 6, FullSpeechStart = ShortFrameCount,
        FullDialogueFrameCount = FullSpeechStart + LastSpeechPose + 2;

    internal static int DialogueFrameCount(ReadOnlySpan<byte> keys) => ShortFrameCount + keys.Length;

    internal sealed record Art(Spyro1Model Shape, byte[] Pictures, bool Crystal = false, Spyro1Model? Dialogue = null,
        IReadOnlyList<double>? PortraitDetail = null, IReadOnlyList<Spyro1Animation>? ShellPieces = null,
        EggHatchDeparture.Material? HatchGlow = null);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, Art> Models = new();

    public static Art Model(UniversalSourceLibrary disc) => Models.GetValue(disc, library =>
    {
        var data = library.Get("artisans").Data;
        var first = data.Subfiles()[4];
        var stream = data.Bytes.AsSpan(first.Offset, first.Length);
        var (offset, length) = NativeDragonRescueCamera.Models(stream)[0];
        var original = Spyro1Models.Read(stream.Slice(offset, length));
        var motion = original.Animations[0];

        // The rescue stream's vertices are already world coordinates relative to the statue.
        // Keep the same height and ground origin when the adult dragon replaces the crystal.
        var poses = motion.Frames;
        var upright = poses[OpeningPoses[^1]];
        var closed = CloseToLine(upright);
        // The short scene can play its whole track on the existing four-tick clock.
        // Hold the last opening key twice, then close in three steps and hold the line.
        (int X, int Y, int Z)[][] shortFrames =
            [.. OpeningPoses.Select(i => poses[i]), upright, upright,
                BlendPose(upright, closed, 1), BlendPose(upright, closed, 2), closed, closed];
        var clip = original with
        {
            Animations = [motion with { Frames = shortFrames, FrameSounds = Enumerable.Repeat(-1, ShortFrameCount).ToArray() }],
        };
        var dialogue = poses.Count > LastSpeechPose && DragonRescueDialogue.ForSource(library) != null
            ? original with { Animations = [motion with { Frames = poses, FrameSounds = Enumerable.Repeat(-1, poses.Count).ToArray() }] }
            : null;
        // Assign detail before selecting playback keys. Pose 34 looks forward with the face and both feet clear.
        var portrait = PortraitDetailWeights(poses[Math.Min(StandingPose, poses.Count - 1)]);
        return new(clip, data.Vram().ToArray(), Crystal: true, Dialogue: dialogue, PortraitDetail: portrait);
    });

    private static (int X, int Y, int Z)[] CloseToLine((int X, int Y, int Z)[] pose)
    {
        int centreX = (pose.Min(v => v.X) + pose.Max(v => v.X)) / 2;
        int centreY = (pose.Min(v => v.Y) + pose.Max(v => v.Y)) / 2;
        return pose.Select(v => (centreX, centreY, v.Z)).ToArray();
    }

    private static (int X, int Y, int Z)[] BlendPose((int X, int Y, int Z)[] start, (int X, int Y, int Z)[] end, int third)
    {
        int Lerp(int from, int to) => from + (to - from) * third / 3;
        return start.Select((v, i) => (Lerp(v.X, end[i].X), Lerp(v.Y, end[i].Y), v.Z)).ToArray();
    }

    private static double[] PortraitDetailWeights((int X, int Y, int Z)[] standing)
    {
        int front = standing.Max(v => v.X), top = standing.Min(v => v.Z);
        int length = Math.Max(1, front - standing.Min(v => v.X));
        int height = Math.Max(1, standing.Max(v => v.Z) - top);
        int width = Math.Max(1, standing.Max(v => v.Y) - standing.Min(v => v.Y));
        return standing.Select(v =>
        {
            double rearward = (front - v.X) / (double)length;
            double down = (v.Z - top) / (double)height;
            double side = Math.Abs(v.Y) / (double)width;
            bool muzzle = rearward < .106 && down is > .144 and < .284;
            bool eye = rearward < .160 && down is > .056 and < .154 && side < .048;
            bool horn = rearward < .160 && down < .077 && side > .030;
            if (muzzle || eye || horn) return 5;
            // Keep the toes on the floor and the broad chest and wing tips readable in the wide shot.
            if (rearward < .5 && down > .822) return 13;
            if (side > .183 && down < .476) return 3;
            if (rearward < .533 && down is > .268 and < .823 && side < .113) return 3.5;
            bool head = rearward < .22 && down < .275 && side < .11;
            return head ? 1.7 : 1;
        }).ToArray();
    }

    internal static byte[] Add(byte[] statue, Art appearance, Spyro2TextureSpace space, byte[] vram,
        Spyro2PaletteStacks fade, uint[] steps, Spyro2Spyro1Kind kind, string level, int radiusUnit, int lean = 0,
        int? hatchBodyTicks = null, bool shareNearFaces = false, int? dialoguePoseCount = null, int? portraitTriangles = null,
        bool compactPacking = false, bool smallCrystalBurst = false)
    {
        bool compactPortrait = portraitTriangles != null;
        bool keepMotion = lean < SmallestModel || compactPortrait;
        (int X, int Y, int Z)[]? standing = null;
        (int X, int Y, int Z)[][]? compactReference = null;
        if (appearance.Dialogue is { } dialogue && keepMotion)
        {
            var original = dialogue.Animations[0];
            standing = original.Frames[StandingPose];
            // The native dragon closes to an upright line before the camera returns.
            var departure = CloseToLine(original.Frames[LastSpeechPose]);
            var shortFrames = appearance.Shape.Animations[0].Frames;
            (int X, int Y, int Z)[] SourcePose(byte index) => index == DeparturePose ? departure : original.Frames[index];
            int defaultProfile = lean <= 1 ? DialoguePoses.Length - 1 : lean == 2 ? 1 : 0;
            // Keep the opening and closing available when the native speech slot is busy.
            (int X, int Y, int Z)[][] frames = dialoguePoseCount == FullDialogueFrameCount
                ? [.. shortFrames, .. original.Frames.Take(LastSpeechPose + 1), departure]
                : [.. shortFrames, .. (dialoguePoseCount switch
                {
                    int requested when requested == DialogueFrameCount(ExpandedCompactPoses) => ExpandedCompactPoses,
                    int requested => DialoguePoses.Single(keys => DialogueFrameCount(keys) == requested),
                    _ => DialoguePoses[defaultProfile],
                }).Select(SourcePose)];
            if (compactPortrait && frames.Length > DialogueFrameCount(DialoguePoses[0]) && frames.Length < FullDialogueFrameCount)
                compactReference = [.. shortFrames, .. DialoguePoses[0].Select(SourcePose)];
            appearance = appearance with { Shape = dialogue with
            {
                Animations = [original with { Frames = frames, FrameSounds = Enumerable.Repeat(-1, frames.Length).ToArray() }],
            } };
        }

        bool hatch = kind == Spyro2Objectives.Egg;
        // The compact models leave their saved memory for the rescue camera and original speech.
        var hatchGlow = hatch && lean == 0 ? appearance.HatchGlow : null;
        var shellPieces = hatch ? appearance.ShellPieces : null;
        if (lean >= 2 && shellPieces != null)
            shellPieces = EggHatchFragments.Compact(appearance.Shape with { Animations = shellPieces }).Animations;
        int shellVertices = shellPieces?.Sum(p => p.VertexCount) ?? 0;
        int lightVertices = hatchGlow is not null ? EggHatchDeparture.LightVertices : EggHatchDeparture.FallbackLightVertices;
        int bodyVertices = Spyro2ModelWriter.MaxVertices - shellVertices - (hatch ? lightVertices : 0);
        int bodyTicks = hatchBodyTicks ?? (lean switch
        {
            0 => EggHatchAppearance.FrameTicks,
            1 => EggHatchAppearance.MediumTicks,
            _ => EggHatchAppearance.CompactTicks,
        });
        byte[] Write(Spyro1Model model, int shrink = 1, bool directColour = false)
        {
            if (hatch)
            {
                if (shellPieces is { } pieces)
                {
                    if (model.Animations[0].Faces.All(f => !f.Textured))
                        pieces = YearOfTheDragonForeignWriter.Plain(model with { Animations = pieces }, appearance.Pictures).Animations;
                    model = model with { Animations = [EggHatchFragments.Add(model.Animations[0], pieces)] };
                }
                if (hatchGlow is { } material)
                {
                    var saved = space.Save();
                    try { return Pack(EggHatchDeparture.WithLight(model, bodyTicks, material), shrink); }
                    catch (InvalidDataException e) when (TextureDoesNotFit(e))
                    {
                        space.Restore(saved);
                    }
                }
                model = EggHatchDeparture.WithLight(model, bodyTicks);
            }
            return Pack(model, shrink, directColour);
        }

        byte[] Pack(Spyro1Model model, int shrink, bool directColour = false)
        {
            var spec = Spyro2Spyro1Convert.Spec(model, appearance.Pictures, space, vram, fade, kind, null, steps, "The rescued dragon", level,
                out _, out _, out _, shrink: shrink, directColour: directColour);
            var frames = model.Animations[0].Frames;
            int[] durations = hatch
                ? [.. Enumerable.Repeat(bodyTicks, EggHatchAppearance.BodyKeyCount(bodyTicks)),
                    .. Enumerable.Repeat(EggHatchDeparture.Spyro2FrameTicks, EggHatchDeparture.Spyro2FrameCount)]
                : Enumerable.Repeat(FrameTicks, frames.Count).ToArray();
            var clip = new Spyro2ModelAnimation(frames, durations, Enumerable.Repeat(-1, frames.Count).ToArray());
            var motion = spec with
            {
                Animations = [clip], ShareNearFaces = shareNearFaces,
                PackQuads = compactPacking || compactPortrait && dialoguePoseCount.HasValue,
                CompactVertices = compactPacking,
                MinimumVertexShift = !hatch && (lean >= 2 || compactPortrait) ? 3 : hatch && compactPacking && lean >= 3 ? 2 : 0,
            };
            if (appearance.Crystal) motion = CrystalFragments(motion, smallCrystalBurst ? 3 : 8);
            if (appearance.Crystal)
            {
                // Shared poses cost a frame index and no additional vertex data.
                var packed = motion.Animations[0];
                var unique = packed.Frames.ToArray();
                for (int i = 1; i < unique.Length; i++)
                    if (unique[i].AsSpan().SequenceEqual(unique[i - 1])) unique[i] = unique[i - 1];
                if (frames.Count > ShortFrameCount)
                    for (int i = 0; i < OpeningPoses.Length; i++)
                    {
                        int voicedFrame = ShortFrameCount + (frames.Count == FullDialogueFrameCount ? OpeningPoses[i] : i);
                        unique[voicedFrame] = unique[i];
                    }
                motion = motion with { Animations = [packed with { Frames = unique }] };
            }
            return Spyro2ModelWriter.AddAnimation(statue, Spyro2ModelWriter.Write(motion, steps, radiusUnit));
        }

        byte[]? WithPictures(Spyro1Model model)
        {
            if (model.Animations[0].VertexCount > bodyVertices) return null;
            var saved = space.Save();
            bool paletteFull = false;
            byte[]? TryWrite(int shrink, bool directColour = false)
            {
                try { return Write(model, shrink, directColour); }
                catch (InvalidDataException e) when (TextureDoesNotFit(e))
                {
                    paletteFull |= PaletteDoesNotFit(e);
                    space.Restore(saved);
                    return null;
                }
            }

            int smallestTexture = appearance.Crystal ? 4 : 2;
            for (int shrink = 2; shrink <= smallestTexture; shrink *= 2)
                if (TryWrite(shrink) is { } textured) return textured;

            // A crowded level can have room for the picture and nowhere to place its palette.
            // Keep the original texel colours in a smaller direct-colour texture.
            if (appearance.Crystal && paletteFull)
                return TryWrite(4, directColour: true) ?? TryWrite(8, directColour: true);
            return null;
        }

        static bool PaletteDoesNotFit(InvalidDataException e) =>
            e.Message.Contains("has no room left for its colours", StringComparison.Ordinal);

        static bool TextureDoesNotFit(InvalidDataException e) =>
            e.Message.Contains("texture memory has no room", StringComparison.Ordinal) ||
            PaletteDoesNotFit(e) ||
            e.Message.Contains("half of texture memory Spyro the Dragon shares", StringComparison.Ordinal);

        if (lean == 0 && WithPictures(appearance.Shape) is { } full) return full;

        int triangles = lean switch
        {
            0 when shellVertices > 0 => int.MaxValue,
            <= 1 => 205,
            2 => 180,
            3 when shellVertices == 0 => 125,
            _ => 80,
        };
        // The departure collapses to a line. Use the standing pose to place detail on the face and feet.
        var poses = appearance.Shape.Animations[0].Frames;
        var rest = standing ?? (appearance.Crystal ? poses[FrameCount - 1] : poses[^1]);
        int front = rest.Max(v => v.X), back = rest.Min(v => v.X);
        int top = rest.Min(v => v.Z), ground = rest.Max(v => v.Z);
        double headFront = front - (front - back) * 0.20, headBase = top + (ground - top) * 0.28;
        double legFront = (front + back) / 2.0, legTop = ground - (ground - top) * 0.19;
        int left = rest.Min(v => v.Y), right = rest.Max(v => v.Y);
        double centre = (left + right) / 2.0, headHalfWidth = (right - left) * 0.09;
        bool Details((int X, int Y, int Z) v) =>
            (v.X > headFront && v.Z < headBase && Math.Abs(v.Y - centre) < headHalfWidth) ||
            (v.X > legFront && v.Z > legTop);

        Func<(int X, int Y, int Z), bool>? focus = keepMotion ? Details : null;
        Spyro1Model Reduce(Spyro1Model model) =>
            ((lean == 3 || compactPortrait) && appearance.PortraitDetail is { } portrait
                ? DragonRescueMesh.Reduce(model, portraitTriangles ?? 128, portrait, compactReference) : null)
            ?? Spyro2Spyro1Convert.Simpler(model, portraitTriangles ?? triangles, keepMotion: true, focus: focus, maxVertices: bodyVertices,
                referencePose: standing);

        if (keepMotion && WithPictures(Reduce(appearance.Shape)) is { } reduced)
            return reduced;
        return Write(Reduce(YearOfTheDragonForeignWriter.Plain(appearance.Shape, appearance.Pictures)));
    }

    internal static bool HasDialogueMotion(ReadOnlySpan<byte> model)
    {
        int count = RescueFrameCount(model);
        return count == FullDialogueFrameCount || count == DialogueFrameCount(ExpandedCompactPoses)
            || DialoguePoses.Any(profile => DialogueFrameCount(profile) == count);
    }

    internal static bool HasFullDialogue(ReadOnlySpan<byte> model) => RescueFrameCount(model) == FullDialogueFrameCount;

    internal static int RescueFrameCount(ReadOnlySpan<byte> model)
    {
        if (model.Length < 0x44 || BinaryPrimitives.ReadUInt32LittleEndian(model) < 2) return 0;
        uint animation = BinaryPrimitives.ReadUInt32LittleEndian(model[0x40..]);
        return animation < (uint)model.Length ? model[(int)animation] : 0;
    }

    private static Spyro2ModelSpec CrystalFragments(Spyro2ModelSpec spec, int fragmentLimit)
    {
        var animation = spec.Animations[0];
        int first = animation.Frames[0].Length;
        int count = Math.Min(fragmentLimit, (Spyro2ModelWriter.MaxVertices - first) / 3);
        if (count == 0) return spec;
        const int flight = 5;
        var near = spec.Faces.SelectMany(f => f.Colours).Distinct().ToArray();
        var far = spec.FarColours ?? spec.Faces.SelectMany(f => f.Colours).ToArray();
        var distant = far.Distinct().ToArray();
        (byte, byte, byte)[] greens = [(24, 108, 67), (65, 200, 129), (153, 239, 195)];
        static (byte, byte, byte)[] Facet((byte R, byte G, byte B)[] palette, (byte R, byte G, byte B)[] tones) =>
            palette.Length <= Spyro2ModelWriter.MaxColours - tones.Length ? tones : tones.Select(g => palette.MinBy(c =>
                (c.R - g.R) * (c.R - g.R) + (c.G - g.G) * (c.G - g.G) + (c.B - g.B) * (c.B - g.B))).ToArray();
        var facet = Facet(near, greens);
        var farFacet = Facet(distant, greens);
        var height = Math.Max(300, animation.Frames[^1].Max(v => v.Z) - animation.Frames[^1].Min(v => v.Z));
        var floor = animation.Frames[^1].Max(v => v.Z);
        var frames = new (int X, int Y, int Z)[animation.Frames.Count][];
        // The complete clip includes the intermediate opening poses, but the burst still spans the same time.
        for (int frame = 0; frame < frames.Length; frame++)
        {
            double step = frame < ShortFrameCount ? frame
                : (frame - ShortFrameCount) / (frames.Length == FullDialogueFrameCount ? (double)OpeningPoses[1] : 1);
            double age = Math.Min(step, flight);
            var pose = frames[frame] = new (int X, int Y, int Z)[first + count * 3];
            animation.Frames[frame].CopyTo(pose, 0);
            for (int i = 0; i < count; i++)
            {
                // Small, uneven facets spread away from the crystal, tumble and dwindle.
                double heading = (i + 0.25) * 2 * Math.PI / count;
                double radius = 130 + i % 3 * 43 + age * (61 + i % 4 * 24);
                int z = (int)Math.Round(floor - height * (2 + i % 5) / 9 - age * (101 + i % 3 * 26) + age * age * 20);
                int x = (int)Math.Round(radius * Math.Cos(heading)), y = (int)Math.Round(radius * Math.Sin(heading));
                int size = (int)((105 + i % 3 * 26) * (flight - age) / flight);
                double tip = heading + age * (0.68 + i % 3 * 0.27);
                int dx = (int)Math.Round(size * Math.Cos(tip)), dy = (int)Math.Round(size * Math.Sin(tip));
                int corner = first + i * 3;
                pose[corner] = (x + dx, y + dy / 2, z + dy);
                pose[corner + 1] = (x - dy / 2, y + dx, z - dx / 2);
                pose[corner + 2] = (x - dx / 2, y - dy / 3, z + dx);
            }
        }
        var shards = Enumerable.Range(0, count)
            .Select(i => new Spyro2ModelFace([first + i * 3, first + i * 3 + 1, first + i * 3 + 2], facet, true, null));
        return spec with
        {
            Animations = [animation with { Frames = frames }],
            Faces = [.. spec.Faces, .. shards],
            FarColours = [.. far, .. Enumerable.Range(0, count).SelectMany(_ => farFacet)]
        };
    }

    internal static void EmitStart(NativeCaveAssembler.Block code, uint models, string noCameo, int eggClass)
    {
        // Only start when the exported model owns both animations.
        code.La("t1", models).Lhu("t2", 0x36, "s0").Li("t3", eggClass);
        code.Bne("t2", "t3", "SceneModel").Li("t4", State);
        if (EggHatchAppearance.UsesLongClock)
            code.Lw("t0", 0, "s0").Nop().Beqz("t0", noCameo).Nop().Sw("zero", EggHatchAppearance.Spyro2AgeProperty, "t0");
        code.Li("t4", EggHatchAppearance.State);
        code.Label("SceneModel").Sll("t2", "t2", 2).Addu("t1", "t1", "t2");
        code.Lw("t0", 0, "t1").Nop().Beqz("t0", noCameo).Nop().Lw("t0", 0, "t0").Li("t1", 2);
        code.Bne("t0", "t1", noCameo).Nop().Sb("t4", 0x48, "s0");
    }

    internal static void EmitAdvance(NativeCaveAssembler.Block code, string label, string done, string resume, uint spyro)
    {
        const int lastFrame = ShortFrameCount - 1;
        // The renderer updates the substate byte, so encode the playback tick in the private state range.
        code.Lbu("t0", 0x48, "s0").Li("a0", Animation * 0x101).Addiu("t0", "t0", -State);
        code.Sltiu("t1", "t0", FinishAt - 1).Beqz("t1", done).Addiu("t0", "t0", 1);
        code.Addiu("t1", "t0", State).Sb("t1", 0x48, "s0").Sltiu("t1", "t0", AppearAt);
        code.Bnez("t1", resume).Addiu("t0", "t0", -AppearAt);
        // Give the short, unvoiced cameo its opening heading. The spoken scene
        // uses the line from the dragon to Spyro when its own camera and speech start.
        code.Bnez("t0", label + "Pose").LuiHi("t4", spyro + 0x0E);
        code.LoLoad(0x24, "t4", "t4", spyro + 0x0E).Nop().Addiu("t4", "t4", 128).Sb("t4", 0x46, "s0");
        code.Label(label + "Pose");
        code.Sh("a0", 0x3C, "s0");
        // Both sequels' model renderers read 0..15 as linear fractions of the next frame.
        code.Andi("t2", "t0", FrameTicks - 1).Sll("t2", "t2", 4 - FrameShift);
        code.Word((uint)(8 << 16 | 8 << 11 | FrameShift << 6 | 2)); // srl t0, t0, FrameShift
        code.Sltiu("t1", "t0", lastFrame).Bnez("t1", label + "Frame").Addiu("t3", "t0", 1);
        code.Li("t0", lastFrame).Move("t3", "t0");
        code.Label(label + "Frame").Sb("t0", 0x3E, "s0").Sb("t3", 0x3F, "s0").Sb("zero", 0x41, "s0");
        code.B(resume).Sb("t2", 0x40, "s0");
    }
}
