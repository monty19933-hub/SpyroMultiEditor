using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;

namespace Spyro.Editor.Core.Exporting;

public static class LevelMusicPatchExporter
{
    private const int TrackCount = 48;
    private const int MappedLevelCount = 36;
    private const int LateAlternateLevelCount = 35;
    private const int LateAlternateCountPerLevel = 3;
    private const int MappingAndLateAlternateByteCount =
        (TrackCount + LateAlternateLevelCount * LateAlternateCountPerLevel) * sizeof(int);

    public static async Task<LevelMusicBatchPatchResult> ExportBatchAsync(
        LevelMusicBatchPatchRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(request.SourceImagePath))
            throw new FileNotFoundException("Missing source disc image.", request.SourceImagePath);
        if (request.Edits.Count == 0)
            throw new InvalidOperationException("Choose at least one saved level-music edit.");

        string outputPrefix = string.IsNullOrWhiteSpace(request.OutputPrefix)
            ? Path.Combine(Path.GetDirectoryName(request.SourceImagePath) ?? "", "Spyro the Dragon (USA)-level-music")
            : request.OutputPrefix;
        string outputImagePath = $"{outputPrefix}.bin";
        string outputCuePath = $"{outputPrefix}.cue";
        string outputPlanPath = $"{outputPrefix}.level-music-batch-plan.json";
        // Songs from other games are written into their free song place; the plan maps the levels to it. The places are
        // shared out over every such song in the game (the rest of Create BIN may add songs of its own).
        MusicTrackEntry[] custom = request.Edits
            .Select(edit => MusicTrackCatalog.FindAny(edit.TrackId))
            .OfType<MusicTrackEntry>()
            .Where(track => track.CustomSlot != null)
            .ToArray();
        IReadOnlyDictionary<int, int> places = ForeignSongPlaces(request.SourceImagePath, custom, request.Game);
        LevelMusicBatchPatchPlan plan = await Task.Run(
            () => BuildBatchPlan(
                request.SourceImagePath,
                outputImagePath,
                outputCuePath,
                request.Edits,
                places,
                request.Game),
            cancellationToken);

        Directory.CreateDirectory(Path.GetDirectoryName(outputPlanPath) ?? ".");
        await File.WriteAllTextAsync(
            outputPlanPath,
            JsonSerializer.Serialize(plan, new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);

        bool wroteImage = request.WriteImage && (plan.Patches.Count > 0 || custom.Length > 0);
        if (wroteImage)
        {
            await WriteImageAsync(
                request.SourceImagePath,
                request.SourceCuePath,
                outputImagePath,
                outputCuePath,
                plan,
                request.ConsumeDisposableSourceImage,
                cancellationToken);
            if (custom.Length > 0)
                await Task.Run(() => CustomMusicSlots.Install(outputImagePath, custom, request.Crash, request.Yotd, request.Spyro2, places, request.NewSongs), cancellationToken);
        }

        return new LevelMusicBatchPatchResult(outputImagePath, outputCuePath, outputPlanPath, plan, wroteImage);
    }

    /// <summary>The free song place of every song from another game in the game being made: over
    /// <paramref name="songs"/> and those of <paramref name="game"/> (the whole game's music, when known: Spyro's own tracks
    /// nobody hears any more are then places too), with the places' sizes on the image.</summary>
    public static IReadOnlyDictionary<int, int> ForeignSongPlaces(string imagePath, IEnumerable<MusicTrackEntry> songs, SpyroGameMusic? game = null) =>
        CustomMusicSlots.Assign([.. songs, .. (game?.Songs ?? []).Select(MusicTrackCatalog.FindAny).OfType<MusicTrackEntry>()],
            slot => CustomMusicSlots.Capacity(imagePath, slot), CustomMusicSlots.Freed(game));

    public static LevelMusicBatchPatchPlan BuildBatchPlan(
        string sourceImagePath,
        string outputImagePath,
        string outputCuePath,
        IReadOnlyList<LevelMusicReplacement> edits,
        IReadOnlyDictionary<int, int>? places = null,
        SpyroGameMusic? game = null)
    {
        places ??= ForeignSongPlaces(sourceImagePath, edits.Select(edit => MusicTrackCatalog.FindAny(edit.TrackId)).OfType<MusicTrackEntry>().Where(t => t.CustomSlot != null));
        DiscLayout discLayout = DiscImage.DetectLayout(sourceImagePath);
        using FileStream source = File.OpenRead(sourceImagePath);
        DiscFileRecord executable = DiscImage.FindRootFileRecord(source, discLayout, IsExecutableName);
        byte[] exeBytes = DiscImage.ReadFileBytes(source, discLayout, executable.Lba, 0, executable.Size);
        int[] peteXaLbas = Enumerable.Range(0, 6)
            .Select(index => DiscImage.FindRootFileRecord(
                source,
                discLayout,
                name => name.Equals($"PETEXA{index}.STR", StringComparison.OrdinalIgnoreCase)).Lba)
            .ToArray();
        MusicTableLayout tableLayout = LocateTables(exeBytes, peteXaLbas);

        List<LevelMusicReplacement> normalizedEdits = edits
            .GroupBy(edit => LevelCatalog.NormalizeKey(edit.Level.Key), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Last())
            .OrderBy(edit => MusicTrackCatalog.GetLevelIndex(edit.Level))
            .ToList();
        List<LevelMusicPatch> patches = [];
        // The twins' places this game uses (none with two songs from other games or fewer): each must hold the same
        // sound as its twin on this disc, and a level given that built-in track plays its twin instead.
        int[] twins = places.Values.Where(MusicTrackCatalog.IsTwinSlot).Distinct().Order().ToArray();
        foreach (int slot in twins) CustomMusicSlots.RequireTwin(sourceImagePath, slot);
        RequireUnheard(exeBytes, tableLayout, places, game, normalizedEdits);
        foreach (LevelMusicReplacement edit in normalizedEdits)
        {
            MusicTrackEntry track = MusicTrackCatalog.FindAny(edit.TrackId)
                ?? throw new InvalidOperationException($"Music track {edit.TrackId} does not exist.");
            if (!track.IsSelectable)
                throw new InvalidOperationException($"{track.DisplayName} is reserved for future custom-audio support.");

            int levelIndex = MusicTrackCatalog.GetLevelIndex(edit.Level);
            if (levelIndex < 0 || levelIndex >= LateAlternateLevelCount)
                throw new InvalidOperationException($"{edit.Level.DisplayName} does not have an editable level-music slot.");

            AddPatchIfChanged(
                patches,
                discLayout,
                executable.Lba,
                exeBytes,
                edit.Level,
                track,
                "level-track",
                tableLayout.MappingTableOffset + levelIndex * sizeof(int),
                track.CustomSlot == null ? (twins.Contains(edit.TrackId) ? MusicTrackCatalog.TwinOf(edit.TrackId) : edit.TrackId)
                    : places.TryGetValue(track.TrackId, out int place) ? place
                    : throw new InvalidOperationException($"{track.DisplayName} was given no free song place."),
                track.CustomSlot == null ? "Changes the level's initial XA music track."
                    : "Plays the song written into the unused XA slot.");

            for (int alternate = 0; alternate < LateAlternateCountPerLevel; alternate++)
            {
                AddPatchIfChanged(
                    patches,
                    discLayout,
                    executable.Lba,
                    exeBytes,
                    edit.Level,
                    track,
                    "late-alternate-source-index",
                    tableLayout.LateAlternateTableOffset +
                        (levelIndex * LateAlternateCountPerLevel + alternate) * sizeof(int),
                    levelIndex,
                    "Keeps the selected track active when the late-music timer chooses an alternate slot.");
            }
        }
        // A twin's place freed: its entry of the level-to-track table (the late-music table names entries of it) plays
        // the twin, the same sound, and the track itself takes a song from another game.
        if (normalizedEdits.Count > 0)
            foreach (int slot in twins)
                AddPatchIfChanged(
                    patches,
                    discLayout,
                    executable.Lba,
                    exeBytes,
                    normalizedEdits[0].Level,
                    places.Where(p => p.Value == slot).Select(p => MusicTrackCatalog.FindAny(p.Key)).OfType<MusicTrackEntry>().First(),
                    "free-song-place",
                    tableLayout.MappingTableOffset + slot * sizeof(int),
                    MusicTrackCatalog.TwinOf(slot),
                    $"Late music that named track {slot} plays its identical twin, track {MusicTrackCatalog.TwinOf(slot)}, so slot {slot} holds a song from another game.");

        return new LevelMusicBatchPatchPlan(
            GeneratedAt: DateTimeOffset.UtcNow,
            SourceImagePath: sourceImagePath,
            OutputImagePath: outputImagePath,
            OutputCuePath: outputCuePath,
            ExeName: executable.Name,
            ExeLba: executable.Lba,
            SectorSize: discLayout.SectorSize,
            UserOffset: discLayout.UserOffset,
            MappingTableFileOffset: tableLayout.MappingTableOffset,
            LateAlternateTableFileOffset: tableLayout.LateAlternateTableOffset,
            PeteXaStartTableFileOffset: tableLayout.PeteXaStartTableOffset,
            EditedLevelCount: normalizedEdits.Count,
            PatchCount: patches.Count,
            Levels: normalizedEdits.Select(edit => edit.Level.DisplayName).ToArray(),
            Patches: patches,
            Notes:
            [
                "The table locator is anchored to the six PETEXA stream LBAs from this disc's ISO directory.",
                "Each selected level keeps its chosen XA track when the native 8-12 minute alternate-music timer fires.",
                "No music audio sectors are copied into the plan; built-in selection patches executable table values only."
            ]);
    }

    /// <summary>Checks on this disc's own tables that none of Spyro's tracks a song is written over is still played: by a level
    /// that keeps its music, by the late music it changes to, or by a level given that track.</summary>
    private static void RequireUnheard(byte[] exe, MusicTableLayout tables, IReadOnlyDictionary<int, int> places, SpyroGameMusic? game, IReadOnlyList<LevelMusicReplacement> edits)
    {
        HashSet<int> over = [.. places.Values.Where(p => !MusicTrackCatalog.FreeSlots.Contains(p))];
        if (over.Count == 0) return;
        Dictionary<int, int> given = new(game?.Levels ?? new Dictionary<int, int>());
        foreach (var edit in edits) given[MusicTrackCatalog.GetLevelIndex(edit.Level)] = edit.TrackId;
        int Word(int at) => BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(at));
        for (int level = 0; level < MappedLevelCount; level++)
        {
            List<int> heard = [];
            if (given.TryGetValue(level, out int track)) heard.Add(track);
            else
            {
                heard.Add(Word(tables.MappingTableOffset + 4 * level));
                if (level < LateAlternateLevelCount)
                    for (int k = 0; k < LateAlternateCountPerLevel; k++)
                        heard.Add(Word(tables.MappingTableOffset + 4 * Word(tables.LateAlternateTableOffset + 4 * (LateAlternateCountPerLevel * level + k))));
            }
            if (heard.FirstOrDefault(over.Contains, -1) is >= 0 and int still)
                throw new InvalidDataException($"Track {still} of this disc is still played by a level of the game, so no song can be written over it: give fewer levels songs from other games or brand-new ones (eight always fit).");
        }
    }

    /// <summary>Where the level-to-track table is in an executable (found next to the PETEXA LBA table).</summary>
    public static int MappingTableOffset(byte[] exeBytes, IReadOnlyList<int> peteXaLbas) =>
        LocateTables(exeBytes, peteXaLbas).MappingTableOffset;

    private static MusicTableLayout LocateTables(byte[] exeBytes, IReadOnlyList<int> peteXaLbas)
    {
        byte[] lbaSignature = new byte[peteXaLbas.Count * sizeof(int)];
        for (int i = 0; i < peteXaLbas.Count; i++)
            BinaryPrimitives.WriteInt32LittleEndian(lbaSignature.AsSpan(i * sizeof(int), sizeof(int)), peteXaLbas[i]);

        List<MusicTableLayout> candidates = [];
        int lbaOffset = DiscImage.IndexOfBytes(exeBytes, lbaSignature, 0);
        while (lbaOffset >= 0)
        {
            int mappingOffset = lbaOffset - MappingAndLateAlternateByteCount;
            int lateAlternateOffset = mappingOffset + TrackCount * sizeof(int);
            if (ValidateTables(exeBytes, mappingOffset, lateAlternateOffset, lbaOffset))
                candidates.Add(new MusicTableLayout(mappingOffset, lateAlternateOffset, lbaOffset));

            lbaOffset = DiscImage.IndexOfBytes(exeBytes, lbaSignature, lbaOffset + 1);
        }

        MusicTableLayout[] unique = candidates.Distinct().ToArray();
        if (unique.Length != 1)
            throw new InvalidOperationException($"Expected one validated level-music table next to the PETEXA LBA table, found {unique.Length}.");

        return unique[0];
    }

    private static bool ValidateTables(byte[] exeBytes, int mappingOffset, int lateAlternateOffset, int lbaOffset)
    {
        if (mappingOffset < 0 ||
            lateAlternateOffset != mappingOffset + TrackCount * sizeof(int) ||
            lbaOffset != lateAlternateOffset + LateAlternateLevelCount * LateAlternateCountPerLevel * sizeof(int) ||
            lbaOffset > exeBytes.Length)
        {
            return false;
        }

        for (int index = 0; index < MappedLevelCount; index++)
        {
            int trackId = ReadInt32(exeBytes, mappingOffset + index * sizeof(int));
            if (trackId < 0 || trackId >= TrackCount)
                return false;
        }
        for (int index = MappedLevelCount; index < TrackCount; index++)
        {
            // Each entry names its own track, or (a freed song place) its identical twin.
            int value = ReadInt32(exeBytes, mappingOffset + index * sizeof(int));
            if (value != index && !(MusicTrackCatalog.IsTwinSlot(index) && value == MusicTrackCatalog.TwinOf(index)))
                return false;
        }
        for (int index = 0; index < LateAlternateLevelCount * LateAlternateCountPerLevel; index++)
        {
            int sourceLevelIndex = ReadInt32(exeBytes, lateAlternateOffset + index * sizeof(int));
            if (sourceLevelIndex < 0 || sourceLevelIndex >= TrackCount)
                return false;
        }

        return true;
    }

    private static void AddPatchIfChanged(
        ICollection<LevelMusicPatch> patches,
        DiscLayout discLayout,
        int exeLba,
        byte[] exeBytes,
        LevelDefinition level,
        MusicTrackEntry track,
        string kind,
        int fileOffset,
        int afterValue,
        string note)
    {
        int beforeValue = ReadInt32(exeBytes, fileOffset);
        if (beforeValue == afterValue)
            return;

        byte[] beforeBytes = exeBytes.AsSpan(fileOffset, sizeof(int)).ToArray();
        byte[] afterBytes = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(afterBytes, afterValue);
        patches.Add(new LevelMusicPatch(
            LevelKey: level.Key,
            LevelName: level.DisplayName,
            SelectedTrackId: track.TrackId,
            SelectedTrackName: track.DisplayName,
            Kind: kind,
            ExeFileOffset: fileOffset,
            ImageOffset: DiscImage.ConvertFileOffsetToImageOffset(discLayout, exeLba, fileOffset),
            ByteLength: sizeof(int),
            BeforeValue: beforeValue,
            AfterValue: afterValue,
            BeforeHexPreview: ToHex(beforeBytes),
            AfterHexPreview: ToHex(afterBytes),
            Note: note));
    }

    private static async Task WriteImageAsync(
        string sourceImagePath,
        string sourceCuePath,
        string outputImagePath,
        string outputCuePath,
        LevelMusicBatchPatchPlan plan,
        bool consumeDisposableSourceImage,
        CancellationToken cancellationToken)
    {
        await DiscImageWorkingCopy.StageAsync(
            sourceImagePath,
            outputImagePath,
            consumeDisposableSourceImage,
            cancellationToken);
        await using (FileStream stream = File.Open(outputImagePath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            DiscLayout layout = new(plan.SectorSize, plan.UserOffset, 0, 0);
            foreach (LevelMusicPatch patch in plan.Patches)
                DiscImage.WriteFileBytes(stream, layout, plan.ExeLba, patch.ExeFileOffset, HexToBytes(patch.AfterHexPreview));
        }

        string cueText = DiscImage.BuildCueText(sourceCuePath, Path.GetFileName(outputImagePath), sourceImagePath, outputImagePath);
        await File.WriteAllTextAsync(outputCuePath, cueText, DiscCueSheet.TextEncoding, cancellationToken);
    }

    internal static bool IsExecutableName(string name)
    {
        string upper = name.ToUpperInvariant();
        return upper.StartsWith("SCUS", StringComparison.Ordinal)
            || upper.StartsWith("SCES", StringComparison.Ordinal)
            || upper.StartsWith("SCPS", StringComparison.Ordinal)
            || upper.StartsWith("SLUS", StringComparison.Ordinal)
            || upper.StartsWith("SLES", StringComparison.Ordinal)
            || upper.StartsWith("SLPS", StringComparison.Ordinal);
    }

    private static int ReadInt32(byte[] bytes, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, sizeof(int)));

    private static string ToHex(byte[] bytes) => string.Join(" ", bytes.Select(value => $"{value:X2}"));

    private static byte[] HexToBytes(string text) => text
        .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(part => Convert.ToByte(part, 16))
        .ToArray();

    private sealed record MusicTableLayout(
        int MappingTableOffset,
        int LateAlternateTableOffset,
        int PeteXaStartTableOffset);
}

public sealed record LevelMusicReplacement(LevelDefinition Level, int TrackId);

public sealed record LevelMusicBatchPatchRequest(
    string SourceImagePath,
    string SourceCuePath,
    string OutputPrefix,
    IReadOnlyList<LevelMusicReplacement> Edits,
    bool WriteImage,
    bool ConsumeDisposableSourceImage = false,
    Spyro.Editor.Core.Crash.CrashWarpedDisc? Crash = null,
    Spyro.Editor.Core.Music.YearOfTheDragonDisc? Yotd = null,
    Spyro.Editor.Core.Spyro2.Spyro2Disc? Spyro2 = null,
    SpyroGameMusic? Game = null,
    NewSongDiscs? NewSongs = null);

public sealed record LevelMusicBatchPatchResult(
    string OutputImagePath,
    string OutputCuePath,
    string OutputPlanPath,
    LevelMusicBatchPatchPlan Plan,
    bool WroteImage);

public sealed record LevelMusicBatchPatchPlan(
    DateTimeOffset GeneratedAt,
    string SourceImagePath,
    string OutputImagePath,
    string OutputCuePath,
    string ExeName,
    int ExeLba,
    int SectorSize,
    int UserOffset,
    int MappingTableFileOffset,
    int LateAlternateTableFileOffset,
    int PeteXaStartTableFileOffset,
    int EditedLevelCount,
    int PatchCount,
    IReadOnlyList<string> Levels,
    IReadOnlyList<LevelMusicPatch> Patches,
    IReadOnlyList<string> Notes);

public sealed record LevelMusicPatch(
    string LevelKey,
    string LevelName,
    int SelectedTrackId,
    string SelectedTrackName,
    string Kind,
    int ExeFileOffset,
    long ImageOffset,
    int ByteLength,
    int BeforeValue,
    int AfterValue,
    string BeforeHexPreview,
    string AfterHexPreview,
    string Note);
