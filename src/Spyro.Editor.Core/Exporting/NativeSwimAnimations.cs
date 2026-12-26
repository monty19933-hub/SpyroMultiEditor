using System.Buffers.Binary;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Spyro 2's own swimming on Spyro the Dragon's Spyro (the owner, 2026-11-29: "Swimming still looks really odd"; before,
/// "He seems still and doesnt really dive under" and "he is like flying"). Spyro 2's five swims (pieces 40-44 of its water
/// levels, read from the user's Spyro 2 disc) are moved onto his own body (<see cref="Spyro2SwimRetarget"/>) and written as five
/// player animations of his own (<see cref="NativeSpyroFrames"/>, ids <see cref="SurfaceIdle"/> and on, which no level of the game
/// has), added to the player stream of each level that swims; the swim controller's late part (<see cref="NativeSwimming"/>) plays
/// them: floating, swimming on the surface, the dive and swimming under water, still under water and □'s fast swim. Without the
/// Spyro 2 disc, or where a level has no room, he swims with his own stroke and fall as before. With Spyro's look set to Spyro 2's
/// Spyro the look shows Spyro 2's own swims and these are not added.</summary>
public static class NativeSwimAnimations
{
    /// <summary>His swims' ids (player animation slots no level of the game uses; the game's waiting poses would reach them,
    /// <see cref="NativeIdlePoses"/>) and the Spyro 2 animation each is made from.</summary>
    public const int SurfaceIdle = 44, SurfaceSwim = 43, Dive = 39, UnderIdle = 41, Dash = 42;
    public static readonly IReadOnlyList<(int Id, int Spyro2Id, string Name)> Swims =
    [
        (SurfaceIdle, Spyro2SpyroModel.SurfaceIdle, "floating"),
        (SurfaceSwim, Spyro2SpyroModel.SurfaceSwim, "swimming on the surface"),
        (Dive, Spyro2SpyroModel.Dive, "diving and swimming under water"),
        (UnderIdle, Spyro2SpyroModel.UnderwaterIdle, "still under water"),
        (Dash, Spyro2SpyroModel.Dash, "swimming fast under water"),
    ];
    public static IReadOnlyList<int> Ids { get; } = [.. Swims.Select(s => s.Id)];

    // Spyro 2's Summer Forest waterline motion, centered on the resting height and sampled at 30 Hz.
    internal static ReadOnlySpan<sbyte> SurfaceBobSamples =>
    [
        0, 4, 8, 12, 20, 24, 32, 36, 40, 48, 52, 56, 60, 64, 68, 72,
        72, 76, 76, 80, 80, 80, 80, 80, 80, 76, 76, 72, 72, 68, 64, 60,
        56, 52, 48, 44, 40, 32, 28, 20, 16, 12, 4, 0, -4, -12, -16, -20,
        -28, -32, -40, -44, -48, -52, -56, -60, -64, -68, -72, -72, -76, -76, -80, -80,
        -80, -80, -80, -80, -76, -76, -72, -72, -68, -64, -60, -56, -52, -48, -40, -36,
        -32, -24, -20, -12, -8, -4,
    ];

    // Summer Forest's rendered pose pairs, measured per 30 Hz update. The assets also
    // contain poses beyond the loop. A held dash repeats from pose index 4.
    internal const int DashLoopFrame = 4, PaddleFrame = 1;
    internal const int TimingSlots = 16, TimingPlanBytes = (SurfaceIdle - Dive + 1) * TimingSlots;
    private static readonly byte[][] FrameTicks =
    [
        [4, 4, 4, 4, 4, 4, 4, 4, 4], // dive
        [],
        [4, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5], // tread
        [2, 2, 1, 1, 2, 2, 2, 2, 2, 2], // dash
        [3, 2, 4, 5, 5, 5, 5, 5, 5], // paddle
        [4, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5], // float
    ];

    // Key poses selected by comparing interpolated motion against the full
    // Summer Forest cycles. Both reduced sets keep the paddle contact at 1
    // and the third dash pose at the start of the repeating part of the dash.
    private static readonly int[] HalfPaddlePoses = [0, PaddleFrame, 4, 5, 6, 7];
    private static readonly int[][] LowMemoryPoses =
    [
        [0, 2, 4, 6],                     // dive
        [],
        [0, 3, 6, 10],                    // tread
        [0, 2, DashLoopFrame, 7, 9],      // dash
        [0, PaddleFrame, 4, 5, 7],        // paddle
        [0, 5, 8],                       // float
    ];

    internal static byte[] PlaybackTicks() => [.. PlaybackTicks(Plan.Full), .. PlaybackTicks(Plan.Half)];

    internal static byte[] PlaybackTicks(Plan plan)
    {
        var result = new byte[TimingPlanBytes];
        foreach (var (id, _, _) in Swims)
        {
            int row = (id - Dive) * TimingSlots;
            byte[] frames = FrameTicks[id - Dive];
            int[] retained = [.. RetainedPoses(id, plan), frames.Length];
            for (int i = 0; i < retained.Length - 1; i++)
                result[row + i] = (byte)frames[retained[i]..retained[i + 1]].Sum(ticks => ticks);
        }
        return result;
    }

    private static IEnumerable<int> RetainedPoses(int id, Plan plan)
    {
        int count = FrameTicks[id - Dive].Length;
        return plan switch
        {
            Plan.Full => Enumerable.Range(0, count),
            Plan.Half when id == SurfaceSwim => HalfPaddlePoses,
            Plan.Half => Enumerable.Range(0, count).Where(i => i % 2 == 0 || id == Dash && i == count - 1),
            Plan.LowMemory => LowMemoryPoses[id - Dive],
            _ => throw new ArgumentOutOfRangeException(nameof(plan))
        };
    }

    /// <summary>Spyro 2 keeps his origin higher over the water than Spyro the Dragon does on the swim floor (his origin is 32 world
    /// units over the water there, <see cref="NativeSwimming.SwimDepth"/>): his surface swims are lifted this much (model units,
    /// about world units) so the water cuts him where it cuts Spyro 2 (head, shoulders and wings out, the rest under it).</summary>
    public const int SurfaceLift = 300;
    /// <summary>Under water his swims are lifted this much (model units): his origin is where the glide carries him.</summary>
    public const int UnderLift = 0;

    /// <summary>Spyro 2's vertices that are its wings (its body's faces with these palettes, CLUT x/y; not the ones that join its
    /// back), and Spyro the Dragon's wing palettes (<see cref="NativeSpyroColours.Palettes"/>: wing bones, skin and tips).</summary>
    private static readonly HashSet<(int, int)> Spyro2WingPalettes = [(960, 260), (976, 259), (976, 260), (992, 259)];
    private static readonly HashSet<ushort> WingPalettes = [0x787F, 0x78BF, 0x797F];

    /// <summary>The full pose stream and two reduced streams that retain the contact poses and cycle lengths.</summary>
    public enum Plan { Full = 1, Half = 2, LowMemory = 3 }

    // ---- Setting (an export scope, opened by Create BIN with the user's Spyro 2 disc) ----
    private static Scope? s_scope;
    /// <summary>Whether the export in progress gives swimming levels Spyro 2's swims.</summary>
    public static bool Enabled => Volatile.Read(ref s_scope) is { Spyro2Disc: not null };
    /// <summary>Opens the export scope: <paramref name="spyro2Disc"/> the user's Spyro 2 disc ("" or null: none, he swims as before).</summary>
    public static Scope Use(string? spyro2Disc) => new(string.IsNullOrEmpty(spyro2Disc) || !File.Exists(spyro2Disc) ? null : spyro2Disc);
    public sealed class Scope : IDisposable
    {
        private readonly Scope? _previous;
        internal string? Spyro2Disc { get; }
        internal List<string> LevelsWithout { get; } = [];
        internal List<string> LevelsWithoutSounds { get; } = [];
        internal List<(string Level, int Count)> PartialSoundLevels { get; } = [];
        internal List<string> LevelsWithSharedDiveCue { get; } = [];
        internal NativeSwimSounds.Bank? Sounds { get; set; }
        internal bool UnavailableSounds { get; set; }
        internal NativeSwimSpray.Art? Spray { get; set; }
        internal bool UnavailableSpray { get; set; }
        internal List<string> LevelsWithoutSpray { get; } = [];
        internal List<(string Level, Plan Plan, int Bytes)> Installed { get; } = [];
        internal Dictionary<(string, Plan), byte[]> Streams { get; } = [];
        internal Scope(string? disc) { Spyro2Disc = disc; _previous = Interlocked.Exchange(ref s_scope, this); }
        public void Dispose() => Interlocked.CompareExchange(ref s_scope, _previous, this);
    }
    /// <summary>Swimming levels of the export in progress without room for his swims (he swims with his own moves there).</summary>
    public static IReadOnlyList<string> CurrentLevelsWithout => Volatile.Read(ref s_scope)?.LevelsWithout ?? [];
    /// <summary>The levels of the export in progress that got his swims, how much of them, and the bytes they took.</summary>
    public static IReadOnlyList<(string Level, Plan Plan, int Bytes)> CurrentInstalls => Volatile.Read(ref s_scope)?.Installed ?? [];

    /// <summary>What Create BIN says about levels without room (nothing when every swimming level had room).</summary>
    public static string NoRoomNote(IReadOnlyCollection<string> levels) => levels.Count == 0 ? ""
        : $" Swimming: no room for Spyro 2's swims in {string.Join(", ", levels)}, so Spyro swims there with his own moves.";

    /// <summary>Reports where the donor sounds or spray could not be installed.</summary>
    public static string SoundExportNote()
    {
        var scope = Volatile.Read(ref s_scope);
        if (scope == null) return "";
        string note = scope.LevelsWithoutSounds.Count == 0 ? ""
            : $" Swimming uses the built-in sounds in {string.Join(", ", scope.LevelsWithoutSounds.Distinct())}.";
        foreach (var group in scope.PartialSoundLevels.GroupBy(level => level.Count).OrderByDescending(group => group.Key))
            note += $" Swimming uses {group.Key} of Spyro 2's five cues in {string.Join(", ", group.Select(level => level.Level).Distinct())}.";
        if (scope.LevelsWithSharedDiveCue.Count > 0)
            note += $" Swimming uses the waterline splash when diving in {string.Join(", ", scope.LevelsWithSharedDiveCue.Distinct())}.";
        if (scope.LevelsWithoutSpray.Count > 0)
            note += $" Swimming uses untextured spray in {string.Join(", ", scope.LevelsWithoutSpray.Distinct())}.";
        return note;
    }

    /// <summary>The sector-aligned space Random Game reserves for the full swim stream from the USA discs.</summary>
    public const int RoomNeeded = 12 * 2048;

    /// <summary>His five swims as a complete player stream (records, then -1), made from the user's discs: the original USA game
    /// (his body, the step table, a record's header) and Spyro 2 (the swims).</summary>
    public static byte[] Stream(NativePlayerAnimationSource spyro1, Spyro2SpyroModel spyro2, Plan plan = Plan.Full)
    {
        var records = Records(spyro1, spyro2, plan);
        byte[] stream = new byte[records.Sum(r => r.Length) + 4];
        int at = 0;
        foreach (var r in records) { r.CopyTo(stream, at); at += r.Length; }
        BinaryPrimitives.WriteInt32LittleEndian(stream.AsSpan(at), -1);
        return stream;
    }

    /// <summary>His five swims as records of the level's player stream (<see cref="Swims"/>' order).</summary>
    public static IReadOnlyList<byte[]> Records(NativePlayerAnimationSource spyro1, Spyro2SpyroModel spyro2, Plan plan = Plan.Full)
    {
        var (retarget, template, steps) = Prepare(spyro1, spyro2);
        List<byte[]> records = [];
        foreach (var (id, s2, _) in Swims)
        {
            bool surface = s2 is Spyro2SpyroModel.SurfaceIdle or Spyro2SpyroModel.SurfaceSwim;
            int lift = surface ? SurfaceLift : UnderLift;
            var source = spyro2.Frames(s2);
            int framesToPlay = FrameTicks[id - Dive].Length;
            if (source.Count < framesToPlay)
                throw new InvalidDataException($"Spyro 2's swim animation {s2} has {source.Count} poses, fewer than its {framesToPlay} playing frames.");
            var frames = RetainedPoses(id, plan).Select(i => Frame(retarget, source[i], lift, surface)).ToList();
            records.Add(NativeSpyroFrames.EncodeCompact(id, frames, template, steps));
        }
        return records;
    }

    /// <summary>His frames for one of Spyro 2's (tests and pictures).</summary>
    public static IReadOnlyList<NativeSpyroFrame> Frames(NativePlayerAnimationSource spyro1, Spyro2SpyroModel spyro2, int spyro2Id, int lift = 0)
    {
        var (retarget, _, _) = Prepare(spyro1, spyro2);
        return [.. spyro2.Frames(spyro2Id).Select(f => Frame(retarget, f, lift))];
    }

    /// <summary>His standing pose (the idle's first frame), from the resident package.</summary>
    public static NativeSpyroFrame Standing(NativePlayerAnimationSource spyro1)
    {
        var package = spyro1.ResidentPackage;
        int root = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(package[0x38..]));
        return NativeSpyroFrames.Decode(package, root, 0, NativeSpyroFrames.StepTable(spyro1.Executable), NativePlayerAnimationSource.ResidentGeometryOffset);
    }

    private static (Spyro2SwimRetarget Retarget, byte[] Template, uint[] Steps) Prepare(NativePlayerAnimationSource spyro1, Spyro2SpyroModel spyro2)
    {
        var package = spyro1.ResidentPackage;
        int root = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(package[0x38..]));
        var steps = NativeSpyroFrames.StepTable(spyro1.Executable);
        var stand = NativeSpyroFrames.Decode(package, root, 0, steps, NativePlayerAnimationSource.ResidentGeometryOffset);
        byte[] template = package.Slice(root, NativeSpyroFrames.HeaderBytes).ToArray();
        // His parts: head, wings (vertices only on wing faces), the rest; the neck and the tail's root are carried as points.
        var wing = PureVertices(SpyroFaces(package, NativePlayerAnimationSource.ResidentGeometryOffset + (int)BinaryPrimitives.ReadUInt32LittleEndian(package[(root + 0x14)..])),
            NativeSpyroFrames.Vertices, f => WingPalettes.Contains(f.Palette));
        var whole = stand.Whole().ToList();
        List<Spyro2SwimRetarget.Part> parts = [.. Enumerable.Range(0, NativeSpyroFrames.Vertices).Select(i =>
            i is >= NativeSpyroFrames.BodyVertices and < NativeSpyroFrames.HeadEnd ? Spyro2SwimRetarget.Part.Head
            : wing[i] ? Spyro2SwimRetarget.Part.Wing : Spyro2SwimRetarget.Part.Body)];
        whole.Add(stand.Neck); parts.Add(Spyro2SwimRetarget.Part.Body);
        whole.Add(stand.TailRoot); parts.Add(Spyro2SwimRetarget.Part.Body);
        var s2Faces = spyro2.Faces.Select(f => (f.Vertices, Palette: (f.Texture!.ClutX, f.Texture!.ClutY))).ToList();
        var s2Wing = PureVertices(s2Faces.Select(f => (f.Vertices, f.Palette)).ToList(), Spyro2SpyroModel.Vertices,
            f => Spyro2WingPalettes.Contains(f.Palette) && f.Vertices.All(v => v < Spyro2SpyroModel.BodyVertices));
        var s2Parts = Enumerable.Range(0, Spyro2SpyroModel.Vertices).Select(i =>
            i >= Spyro2SpyroModel.BodyVertices ? Spyro2SwimRetarget.Part.Head : s2Wing[i] ? Spyro2SwimRetarget.Part.Wing : Spyro2SwimRetarget.Part.Body).ToList();
        var retarget = new Spyro2SwimRetarget(whole, parts, spyro2.Frames(Spyro2SpyroModel.Idle)[0], s2Parts);
        return (retarget, template, steps);
    }

    private static NativeSpyroFrame Frame(Spyro2SwimRetarget retarget, IReadOnlyList<(int X, int Y, int Z)> spyro2Frame, int lift, bool surface = false)
    {
        var p = retarget.Frame(spyro2Frame).Select(v => (X: v.X, Y: v.Y, Z: v.Z - lift)).ToArray();
        var neck = p[NativeSpyroFrames.Vertices];
        var root = p[NativeSpyroFrames.Vertices + 1];
        var body = p[..NativeSpyroFrames.BodyVertices];
        var head = p[NativeSpyroFrames.BodyVertices..NativeSpyroFrames.HeadEnd].Select(v => (v.X - neck.X, v.Y - neck.Y, v.Z - neck.Z)).ToArray();
        var tail = p[NativeSpyroFrames.HeadEnd..NativeSpyroFrames.Vertices].Select(v => (v.X - root.X, v.Y - root.Y, v.Z - root.Z)).ToArray();
        // The fake collision floor is below the waterline. A shadow projected onto it looks like Spyro is standing.
        byte[] shadow = surface ? [1, 1, 1, 1, 1, 1, 1, 1] : NativeSpyroFrames.Shadow(p[..NativeSpyroFrames.Vertices]);
        return new(body, head, tail, neck, root, shadow);
    }

    /// <summary>Which of <paramref name="count"/> vertices lie only on faces that <paramref name="pick"/> chooses.</summary>
    private static bool[] PureVertices<T>(IReadOnlyList<(int[] Vertices, T Palette)> faces, int count, Func<(int[] Vertices, T Palette), bool> pick)
    {
        var on = new int[count]; var off = new int[count];
        foreach (var f in faces)
            foreach (int v in f.Vertices.Distinct()) if (v < count) { if (pick(f)) on[v]++; else off[v]++; }
        return [.. Enumerable.Range(0, count).Select(v => on[v] > 0 && off[v] == 0)];
    }

    /// <summary>His faces (vertex indices and palette) from the shared geometry: a length, then triangles of 20 bytes (word 0: three
    /// indices at bits 22, 13 and 4; bit 31 clear) and quadrangles of 24 (bit 31 set; the fourth index in bits 2-10 of word 2), each
    /// ending with the picture's 12 bytes (palette at +2).</summary>
    public static List<(int[] Vertices, ushort Palette)> SpyroFaces(ReadOnlySpan<byte> buffer, int at)
    {
        int end = at + 4 + checked((int)BinaryPrimitives.ReadUInt32LittleEndian(buffer[at..]));
        List<(int[], ushort)> faces = [];
        for (int a = at + 4; a < end;)
        {
            uint w0 = BinaryPrimitives.ReadUInt32LittleEndian(buffer[a..]);
            int i0 = (int)(w0 >> 22) & 0x1FF, i1 = (int)(w0 >> 13) & 0x1FF, i2 = (int)(w0 >> 4) & 0x1FF;
            if ((w0 >> 31) != 0)
            {
                int i3 = (int)(BinaryPrimitives.ReadUInt32LittleEndian(buffer[(a + 8)..]) >> 2) & 0x1FF;
                faces.Add(([i0, i1, i3, i2], BinaryPrimitives.ReadUInt16LittleEndian(buffer[(a + 14)..])));
                a += 24;
            }
            else
            {
                faces.Add(([i0, i1, i2], BinaryPrimitives.ReadUInt16LittleEndian(buffer[(a + 10)..])));
                a += 20;
            }
        }
        return faces;
    }

    /// <summary>The level data with his swims in its player stream (the same bytes when it already has them), or null when the level
    /// has no room for them. They never cost a level its place on a PlayStation (as Hover's flap, <see cref="NativeHoverFlap"/>): a
    /// level that fits 2 MB must still fit it with them, in the 8 MB mode too; a level that already needs 8 MB takes them when that
    /// layout has room.</summary>
    public static byte[]? Merge(NativePlayerAnimationSource spyro1, byte[] levelData, uint copyBuffer, byte[] stream)
    {
        var layout = spyro1.MergeOwn(levelData, stream, Ids);
        if (layout.AddedIds.Count == 0) return levelData;
        if (!layout.AddedIds.Order().SequenceEqual(Ids.Order())) throw new InvalidDataException("Spyro's swims met animations of the same ids in the level.");
        var merged = new UniversalLevelData(layout.CopyFinalBytes());
        if (GameRam.FitsPlayStation(merged, copyBuffer)) return merged.Bytes;
        if (!GameRam.Extended || GameRam.FitsPlayStation(new UniversalLevelData(levelData), copyBuffer)) return null;
        return GameRam.FitsExtended(merged, copyBuffer) ? merged.Bytes : null;
    }

    /// <summary>Whether a level's data carries his swims (all five ids in its player stream).</summary>
    public static bool Carries(byte[] levelData)
    {
        int start = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(levelData.AsSpan(0x50))), end = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(levelData.AsSpan(0x54)));
        HashSet<int> found = [];
        for (int at = start; at + 8 <= end;)
        {
            int id = BinaryPrimitives.ReadInt32LittleEndian(levelData.AsSpan(at));
            if (id == -1) break;
            found.Add(id);
            at += 8 + BinaryPrimitives.ReadInt32LittleEndian(levelData.AsSpan(at + 4));
        }
        return Ids.All(found.Contains);
    }

    /// <summary>The export step: with the Spyro 2 disc in the scope, each level whose swim controller plays its late part (and that
    /// does not draw Spyro 2's Spyro by the look) gets his swims, all their frames where it has room, else a compact stream,
    /// else none (noted).</summary>
    public static Task ApplyForExportAsync(string originalUSA, IDictionary<int, byte[]> replacements, Func<int, byte[]> entryBytes,
        byte[] exe, IEnumerable<LevelDefinition> levels, CancellationToken token = default) => Task.Run(async () =>
    {
        if (Volatile.Read(ref s_scope) is not { Spyro2Disc: not null } scope) return;
        NativePlayerAnimationSource? spyro1 = null;
        Spyro2SpyroModel? spyro2 = null;
        foreach (var level in levels)
        {
            token.ThrowIfCancellationRequested();
            if (level.SourceWadEntry < 1) continue;
            byte[] Current(int entry) => replacements.TryGetValue(entry, out var bytes) ? bytes : entryBytes(entry);
            byte[] overlay = Current(level.SourceWadEntry - 1), data = Current(level.SourceWadEntry);
            if (!NativeSwimming.PlaysLate(exe, level.LevelId, overlay)) continue;
            var (updatedOverlay, updatedData) = (overlay, data);
            if (!Carries(data) && !NativeSpyroLook.Carries(exe, level.LevelId, overlay))
            {
                spyro1 ??= await NativePlayerAnimationSource.CaptureAsync(originalUSA, token);
                spyro2 ??= Spyro2SpyroModel.Read(new Spyro2Disc(scope.Spyro2Disc), Spyro2SpyroModel.SwimmingLevel);
                (updatedOverlay, updatedData) = MergeInto(scope, spyro1, spyro2, exe, level.LevelId, overlay, data, level.DisplayName) ?? (overlay, data);
            }
            (updatedOverlay, updatedData) = MergeEffects(scope, originalUSA, exe, level, updatedOverlay, updatedData);
            if (updatedOverlay != overlay) replacements[level.SourceWadEntry - 1] = updatedOverlay;
            if (updatedData != data) replacements[level.SourceWadEntry] = updatedData;
        }
    }, token);

    /// <summary>A level of the world (70-74) that swims (its controller hooks its late part in at play, <see cref="NativeSwimming.RuntimeChain"/>):
    /// its data with his swims, as <see cref="ApplyForExportAsync"/> gives them to the game's places (all frames, else compact, else
    /// none, noted); the same data without a Spyro 2 disc in the scope, or when the look draws Spyro 2's Spyro. <paramref name="levelId"/>:
    /// the slot its bindings are read in (its template's).</summary>
    public static async Task<(byte[] Overlay, byte[] Data)> ApplyToWorldLevelAsync(string originalUSA, byte[] exe, int levelId, byte[] overlay, byte[] data, string name,
        CancellationToken token = default)
    {
        if (Volatile.Read(ref s_scope) is not { Spyro2Disc: not null } scope) return (overlay, data);
        if (!Carries(data) && !NativeSpyroLook.Carries(exe, levelId, overlay))
        {
            var spyro1 = await NativePlayerAnimationSource.CaptureAsync(originalUSA, token);
            var spyro2 = Spyro2SpyroModel.Read(new Spyro2Disc(scope.Spyro2Disc), Spyro2SpyroModel.SwimmingLevel);
            (overlay, data) = MergeInto(scope, spyro1, spyro2, exe, levelId, overlay, data, name) ?? (overlay, data);
        }
        int index = levelId == NativeLevelWindow.FreshTemplate ? NativeLevelWindow.WindowIndex : (levelId / 10 - 1) * 6 + levelId % 10;
        var level = new LevelDefinition { LevelId = levelId, SourceWadEntry = 10 + 2 * index, DisplayName = name };
        return MergeEffects(scope, originalUSA, exe, level, overlay, data);
    }

    private static (byte[] Overlay, byte[] Data) MergeEffects(Scope scope, string originalUSA, byte[] exe, LevelDefinition level,
        byte[] overlay, byte[] data)
    {
        lock (scope.LevelsWithoutSounds)
        {
            if (!scope.UnavailableSounds && scope.Sounds == null)
            {
                try { scope.Sounds = NativeSwimSounds.Source(scope.Spyro2Disc!); }
                catch (InvalidDataException) { scope.UnavailableSounds = true; }
            }
            if (scope.Sounds != null && NativeSwimSounds.Install(scope.Sounds, exe, level.LevelId, overlay, data) is { } sounds)
            {
                (overlay, data) = (sounds.Overlay, sounds.Data);
                if (sounds.OriginalCues < 5) scope.PartialSoundLevels.Add((level.DisplayName, sounds.OriginalCues));
                if (sounds.SharedDiveCue) scope.LevelsWithSharedDiveCue.Add(level.DisplayName);
            }
            else
                scope.LevelsWithoutSounds.Add(level.DisplayName);

            if (!scope.UnavailableSpray && scope.Spray == null)
            {
                try { scope.Spray = NativeSwimSpray.Source(scope.Spyro2Disc!); }
                catch (InvalidDataException) { scope.UnavailableSpray = true; }
            }
            if (scope.Spray != null)
            {
                try
                {
                    if (NativeSwimSpray.Install(scope.Spray, originalUSA, level, exe, overlay, data) is { } textured)
                        return textured;
                }
                catch (InvalidDataException)
                {
                    // Keep the original upload and the controller's flat particles when its ownership cannot be read.
                }
            }
            scope.LevelsWithoutSpray.Add(level.DisplayName);
            return (overlay, data);
        }
    }

    private static (byte[] Overlay, byte[] Data)? MergeInto(Scope scope, NativePlayerAnimationSource spyro1, Spyro2SpyroModel spyro2, byte[] exe, int levelId, byte[] overlay,
        byte[] data, string name)
    {
        uint copy = new UniversalOverlay(overlay, UniversalExeBindings.Read(exe, levelId)).CopyBuffer;
        foreach (var plan in new[] { Plan.Full, Plan.Half, Plan.LowMemory })
        {
            byte[] stream;
            lock (scope.Streams)
                if (!scope.Streams.TryGetValue((scope.Spyro2Disc!, plan), out stream!))
                    scope.Streams[(scope.Spyro2Disc!, plan)] = stream = Stream(spyro1, spyro2, plan);
            var merged = Merge(spyro1, data, copy, stream);
            if (merged == null || NativeSwimming.ApplyAnimationPlan(exe, levelId, overlay, plan) is not { } updated) continue;
            lock (scope.Installed) scope.Installed.Add((name, plan, merged.Length - data.Length));
            return (updated, merged);
        }
        lock (scope.LevelsWithout) scope.LevelsWithout.Add(name);
        return null;
    }
}
