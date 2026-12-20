using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Options for <see cref="Spyro2Export.Build"/>.</summary>
public sealed record Spyro2ExportOptions
{
    /// <summary>Let a level's gems add up to something other than the release's total. The game counts a level as
    /// complete (and the game's 10,000) only at exactly its release total, kept in its code; off by default.</summary>
    public bool AllowGemTotalChange { get; init; }

    /// <summary>The user's Spyro the Dragon (USA) disc, for levels holding objects from it (<see cref="Spyro2Spyro1Import"/>).</summary>
    public Universal.UniversalSourceLibrary? Spyro1 { get; init; }

    /// <summary>The user's Spyro: Year of the Dragon disc image, for levels playing its songs (<see cref="Spyro2SongsFromSpyro1"/>).</summary>
    public string? YearOfTheDragonDisc { get; init; }

    internal int ObjectiveCount { get; init; }
}

/// <summary>A problem <see cref="Spyro2Export.Build"/> would refuse with: the level it is about (its index; null: the whole
/// game's) and the words.</summary>
public sealed record Spyro2ExportProblem(int? Level, string Message);

/// <summary>The code a Random Game will put in a level after making it (<see cref="Spyro2Export.Refusal(Spyro2Disc, Spyro2Level, Spyro2LevelEdits, Universal.UniversalSourceLibrary?, Spyro2GameCode)"/>
/// measures the level with it): its fly-in (where the level can have one), the dragons and eggs' code (every level carries it
/// once the game holds any dragon, egg or placed talisman; <see cref="Objectives"/>: how many the game will hold, its table
/// growing with them), the power shrines' code (every level carries it once the game holds a shrine; <see cref="ShrineSets"/>:
/// its requirement sets).</summary>
public sealed record Spyro2GameCode(bool FlyIn = false, int Objectives = 0, int ShrineSets = 0)
{
    public bool IsEmpty => !FlyIn && Objectives == 0 && ShrineSets == 0;

    /// <summary>This code and <paramref name="other"/>'s together (the more of each).</summary>
    public Spyro2GameCode With(Spyro2GameCode other) => new(FlyIn || other.FlyIn, Math.Max(Objectives, other.Objectives), Math.Max(ShrineSets, other.ShrineSets));

    /// <summary><paramref name="count"/> dragons standing for the game's objectives (the code and its table are the same size
    /// for any objectives of that number).</summary>
    public static IReadOnlyList<Spyro2ObjectivePlaced> Placeholders(int count) =>
        [.. Enumerable.Range(0, Math.Clamp(count, 0, Spyro2ObjectiveExe.MaxObjectives)).Select(i => new Spyro2ObjectivePlaced(i % Spyro2Levels.Count, 255 - i / Spyro2Levels.Count, Spyro2ObjectiveKind.Dragon))];
}

/// <summary>One level as written.</summary>
public sealed record Spyro2ExportLevel(Spyro2Level Level, int PlacedObjects, int AddedObjects, int RemovedObjects, int Gems,
    int ReleaseGems, int DynamicSlots, int MemoryGrowth, int MemoryRoom, int EntryBytes, int ReleaseEntryBytes);

/// <summary>What <see cref="Spyro2Export.Build"/> wrote.</summary>
public sealed record Spyro2ExportResult(string BinPath, string CuePath, IReadOnlyList<Spyro2ExportLevel> Levels, int WadBytes,
    int ReleaseWadBytes, int SectorsWritten)
{
    /// <summary>Sectors the WAD may still grow by before SPEECH.STR.</summary>
    public int WadRoomSectors { get; init; }
}

/// <summary>Builds a playable Spyro 2: Ripto's Rage! (USA) disc image from the user's disc and the editor's
/// <see cref="Spyro2Edits"/>:
/// <list type="bullet">
/// <item>each edited level's data entry is rewritten by <see cref="Spyro2LevelWriter"/>; every other WAD entry is kept
/// byte for byte;</item>
/// <item>WAD.WAD keeps its place (sector 500: the executable reads its 197-entry table from there at boot,
/// 0x80011B70, and finds every entry through that table) and its order; entries after a level that grew move up, and the
/// table says where. It may grow into the unused sectors before SPEECH.STR (sector 90,000; 3,116 sectors,
/// 6.4 MB);</item>
/// <item>only sectors whose contents change are written, as Mode 2 Form 1 with fresh EDC and ECC; the ISO directory
/// gives WAD.WAD's new size. With no edits the image is the source image, byte for byte.</item>
/// </list>
/// The source disc is only read. Refusals are <see cref="InvalidDataException"/>s in words for the user.</summary>
public static class Spyro2Export
{
    public const int WadLba = 500, RawSector = 2352, UserOffset = 24, User = 2048;

    /// <summary>The problems Build would refuse with, without writing anything (empty: buildable).</summary>
    public static IReadOnlyList<string> Check(Spyro2Disc disc, Spyro2Edits edits, Spyro2ExportOptions? options = null) =>
        [.. Problems(disc, edits, options).Select(p => p.Message)];

    /// <summary>The problems Build would refuse with (<see cref="Check"/>), each with the level it is about when it is about
    /// one (the level whose own edits or memory stop it; null: the whole game's). Measured as Build writes the game: every
    /// level's edits, then the code every level carries (the dragons and eggs', the power shrines'), the executable and the
    /// other entries, the extra homeworld, and the disc space the WAD may grow into.</summary>
    public static IReadOnlyList<Spyro2ExportProblem> Problems(Spyro2Disc disc, Spyro2Edits edits, Spyro2ExportOptions? options = null)
    {
        options ??= new();
        List<Spyro2ExportProblem> problems = [];
        void Add(Spyro2Level? level, string message)
        {
            if (!problems.Any(p => p.Message == message)) problems.Add(new(level?.Index ?? NamedLevel(message), message));
        }
        List<Spyro2ObjectivePlaced> objectives = [];
        // Power-ups and shrines (Powers.Spyro2Powers): the shrines' requirement sets numbered.
        if (Powers.Spyro2Powers.Refusal(edits, Powers.Spyro2Powers.Totals(edits)) is { } powerProblem) Add(null, powerProblem);
        var (powerEdits, powerSets) = Powers.Spyro2Powers.Prepare(edits);
        edits = UpgradeOldGrounds(disc, powerEdits, options);
        options = options with { ObjectiveCount = edits.Levels.Sum(Spyro2Spyro1Import.ObjectiveCount) };
        var levels = Spyro2Levels.Read(disc);
        Dictionary<int, byte[]> written = [];
        foreach (var level in levels)
        {
            var levelEdits = Spyro2LookWriter.Find(edits, level);
            if (levelEdits is null) continue;
            try
            {
                var r = WriteLevel(disc, level, levelEdits, options);
                if (levelEdits.NewGround?.CheckCompletion == true) Spyro2Rewards.CheckRoute(level, levelEdits, Spyro2LevelData.Parse(level, r.Entry));
                written[level.DataEntry] = r.Entry;
                if (r.Overlay is { } code) written[level.OverlayEntry] = code;
                objectives.AddRange(r.Objectives);
            }
            catch (InvalidDataException e) { Add(level, e.Message); }
        }
        var places = WritePlaces(disc, edits, options, (level, why) => Add(level, why));
        if (objectives.Count > 0 && Spyro2ObjectiveExe.Refusal(disc.Executable(), objectives) is { } objectiveProblem) Add(null, objectiveProblem);
        else if (objectives.Count > 0 && problems.Count == 0)
        {
            // Every level carries the dragons and eggs' code: each must have the memory for it.
            int shrineBytes = ShrineBytes(powerSets, objectives);
            foreach (var (index, bytes) in Spyro2ObjectiveExe.Overlays(disc, written, objectives, (level, why) => Add(level, why), rescueSource: options.Spyro1, shrineBytes: shrineBytes)) written[index] = bytes;
            CarryInPlaces(disc, edits, places, (entries, place) => Spyro2ObjectiveExe.Overlays(disc, entries, objectives, (level, why) => Add(level, why), place, options.Spyro1, shrineBytes));
        }
        if (powerSets.Count > 0 && problems.Count == 0)
        {
            // Every level carries the shrines' code: each must have the memory for it.
            foreach (var (index, bytes) in Powers.Spyro2Powers.Overlays(disc, written, powerSets, objectives, (level, why) => Add(level, why))) written[index] = bytes;
            CarryInPlaces(disc, edits, places, (entries, place) => Powers.Spyro2Powers.Overlays(disc, entries, powerSets, objectives, (level, why) => Add(level, why), place));
        }
        foreach (var p in Spyro2LookWriter.Check(disc, edits)) Add(null, p);
        if (edits.NewWorld is { IsEmpty: false } world && Spyro2NewWorld.Refusal(world) is { } worldProblem) Add(null, worldProblem);
        if (options.Spyro1 == null && Spyro2Levels.All.FirstOrDefault(l => Spyro2LookEditing.Spyro1SongOf(edits, l) is { } t && !Spyro2SongsFromSpyro1.IsYotd(t)) is { } wantsSong)
            Add(wantsSong, $"{wantsSong.Name} plays a song of Spyro the Dragon, copied from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first.");
        if (options.YearOfTheDragonDisc is not { Length: > 0 } && Spyro2Levels.All.FirstOrDefault(l => Spyro2LookEditing.Spyro1SongOf(edits, l) is { } t && Spyro2SongsFromSpyro1.IsYotd(t)) is { } wantsYotd)
            Add(wantsYotd, $"{wantsYotd.Name} plays a song of Spyro: Year of the Dragon, copied from your Year of the Dragon disc: choose it first (Create ▾ › New Level from Spyro: Year of the Dragon… on Spyro the Dragon's tab).");
        if (problems.Count == 0)
        {
            // The disc space Build lays the WAD out in (the levels as written, the other entries, the extra homeworld's).
            try
            {
                foreach (var (index, bytes) in Spyro2LookWriter.OtherEntries(disc, edits)) written[index] = bytes;
                if (edits.NewWorld is { IsEmpty: false } plan)
                {
                    byte[] DataOf(int i) => written.TryGetValue(levels[i].DataEntry, out var d) ? d : disc.WadEntry(levels[i].DataEntry);
                    byte[] CodeOf(int i) => written.TryGetValue(levels[i].OverlayEntry, out var c) ? c : disc.WadEntry(levels[i].OverlayEntry);
                    var built = Spyro2NewWorld.Build(plan, DataOf, CodeOf, written.TryGetValue(1, out var loading) ? loading : disc.WadEntry(1), PlaceOf(disc, places));
                    written[1] = built.LoadingOverlay;
                    written[levels[plan.Home].DataEntry] = built.EntranceData;
                }
                if (WadRoomRefusal(disc.ImagePath, written) is { } room) Add(null, room);
            }
            catch (InvalidDataException e) { Add(null, e.Message); }
        }
        return problems;
    }

    /// <summary>The extra homeworld's places (<see cref="Spyro2NewWorld.Places"/>) written as levels: each its template's
    /// code and data with its own edits (none: its template's as released), by place index. A place that can't be written
    /// is told to <paramref name="refused"/> (null: refused).</summary>
    private static Dictionary<int, (byte[] Data, byte[] Code)> WritePlaces(Spyro2Disc disc, Spyro2Edits edits, Spyro2ExportOptions options, Action<Spyro2Level, string>? refused)
    {
        Dictionary<int, (byte[] Data, byte[] Code)> places = [];
        foreach (var place in Spyro2NewWorld.Places(edits.NewWorld))
        {
            try
            {
                var levelEdits = Spyro2LookWriter.Find(edits, place) ?? new Spyro2LevelEdits { Level = place.Index, LevelName = place.Name };
                var r = WriteLevel(disc, place, levelEdits, options);
                if (levelEdits.NewGround?.CheckCompletion == true) Spyro2Rewards.CheckRoute(place, levelEdits, Spyro2LevelData.Parse(place, r.Entry));
                if (r.Objectives.Count > 0)
                    throw new InvalidDataException($"{place.Name} is a level of the extra homeworld: Spyro the Dragon's dragons, Year of the Dragon's eggs and placed talismans can't go there (the game saves them for its own 29 levels). Take them out of {place.Name}.");
                if (Spyro2LookEditing.Spyro1SongOf(edits, place) is not null)
                    throw new InvalidDataException($"{place.Name} is a level of the extra homeworld: it plays one of Spyro 2's own songs. Choose one of them on its Look tab.");
                places[place.Index] = (r.Entry, r.Overlay ?? Spyro2Levels.ReadOverlay(disc, place));
            }
            catch (InvalidDataException e) when (refused is not null) { refused(place, e.Message); }
        }
        return places;
    }

    /// <summary>The code every level carries (<paramref name="pass"/>: the dragons and eggs', the shrines') added to each
    /// place's: its entries given to the pass under its template's entry numbers.</summary>
    private static void CarryInPlaces(Spyro2Disc disc, Spyro2Edits edits, Dictionary<int, (byte[] Data, byte[] Code)> places,
        Func<IReadOnlyDictionary<int, byte[]>, Spyro2Level, Dictionary<int, byte[]>> pass)
    {
        foreach (var place in Spyro2NewWorld.Places(edits.NewWorld))
        {
            if (!places.TryGetValue(place.Index, out var p)) continue;
            var result = pass(new Dictionary<int, byte[]> { [place.DataEntry] = p.Data, [place.OverlayEntry] = p.Code }, place);
            if (result.TryGetValue(place.OverlayEntry, out var code)) places[place.Index] = (p.Data, code);
        }
    }

    /// <summary>A place's written entries for <see cref="Spyro2NewWorld.Build"/> (one not written: its template's release).</summary>
    private static Func<int, (byte[] Data, byte[] Code)> PlaceOf(Spyro2Disc disc, IReadOnlyDictionary<int, (byte[] Data, byte[] Code)> places) => index =>
        places.TryGetValue(index, out var p) ? p : throw new InvalidDataException($"The extra homeworld's place {index} could not be written.");

    /// <summary>The level a problem's words name (the longest name found; null: none).</summary>
    private static int? NamedLevel(string message) =>
        Spyro2Levels.All.Where(l => message.Contains(l.Name, StringComparison.Ordinal)).OrderByDescending(l => l.Name.Length).FirstOrDefault()?.Index;

    /// <summary>Why the WAD, with <paramref name="replaced"/> written, would not fit before the game's speech and music
    /// (null: it fits), measured as <see cref="Build"/> lays it out.</summary>
    private static string? WadRoomRefusal(string image, IReadOnlyDictionary<int, byte[]> replaced)
    {
        using var input = File.OpenRead(image);
        var layout = DiscImage.DetectLayout(input);
        var (wadLba, wadSize, _, nextLba) = Locate(input, layout);
        var old = Table(DiscImage.ReadFileBytes(input, layout, wadLba, 0, User));
        var table = Layout(old, [.. old.Select((e, i) => replaced.TryGetValue(i, out var r) ? r.Length : e.Size)]);
        int newSize = Math.Max(wadSize, table.Where(e => e.Size > 0).Select(e => e.Offset + Align(e.Size)).DefaultIfEmpty(0).Max());
        int sectors = (newSize + User - 1) / User;
        return wadLba + sectors > nextLba ? WadRoomWords(newSize, wadSize, wadLba, nextLba) : null;
    }

    private static string WadRoomWords(int newSize, int wadSize, int wadLba, int nextLba) =>
        $"The edited levels need {(newSize - wadSize) / 1024:N0} KB more disc space than the {((long)(nextLba - wadLba) * User - wadSize) / 1024:N0} KB free before the game's speech and music.";

    private static int ShrineBytes(IReadOnlyList<Powers.PowerNeeds> sets, IReadOnlyList<Spyro2ObjectivePlaced> objectives) =>
        sets.Count == 0 ? 0 : Powers.Spyro2Powers.OverlayBytes(sets, objectives);

    /// <summary>Why a level's edits can't be written once it also carries the code the game will put in it
    /// (<paramref name="carried"/>: a Random Game's fly-in, the dragons and eggs' code, the power shrines' code), measured as
    /// <see cref="Build"/> measures it (every check but the gem total; null: they can).</summary>
    public static string? Refusal(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Universal.UniversalSourceLibrary? spyro1, Spyro2GameCode carried)
    {
        try
        {
            var trial = edits;
            if (carried.FlyIn && !Spyro2FlyIn.Wanted(edits) && Spyro2FlyIn.Refusal(level) is null)
            {
                trial = System.Text.Json.JsonSerializer.Deserialize<Spyro2LevelEdits>(System.Text.Json.JsonSerializer.Serialize(edits))!;
                trial.EnsureLook().FlyIn = true;
            }
            var result = WriteLevel(disc, level, trial, new Spyro2ExportOptions
            {
                AllowGemTotalChange = true, Spyro1 = spyro1, ObjectiveCount = carried.Objectives
            });
            List<Spyro2ObjectivePlaced> objectives = [.. result.Objectives];
            // Stand-ins for the game's others (the program and its table are the same size for any of that number).
            if (carried.Objectives > objectives.Count) objectives.AddRange(Spyro2GameCode.Placeholders(carried.Objectives - objectives.Count));
            Dictionary<int, byte[]> written = new() { [level.DataEntry] = result.Entry };
            if (result.Overlay is { } code) written[level.OverlayEntry] = code;
            bool shrines = carried.ShrineSets > 0 || Powers.Spyro2Powers.Shrines(new Spyro2Edits { Levels = { trial } }).Any();
            IReadOnlyList<Powers.PowerNeeds> sets = shrines ? Powers.Spyro2Powers.PlaceholderSets(Math.Max(carried.ShrineSets, 1)) : [];
            if (objectives.Count > 0)
                foreach (var (index, bytes) in Spyro2ObjectiveExe.Overlays(disc, written, objectives, only: level, rescueSource: spyro1, shrineBytes: ShrineBytes(sets, objectives))) written[index] = bytes;
            if (shrines)
                _ = Powers.Spyro2Powers.Overlays(disc, written, sets, objectives, only: level);
            return null;
        }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>Writes the edited image to <paramref name="outputBin"/> and a .cue beside it. Refuses an output path
    /// that is the source image.</summary>
    public static Spyro2ExportResult Build(string sourceDisc, Spyro2Edits edits, string outputBin, Spyro2ExportOptions? options = null)
    {
        options ??= new();
        string source = Path.GetFullPath(sourceDisc), output = Path.GetFullPath(outputBin);
        if (string.Equals(source, output, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a new file for the built game; the editor never writes to your Spyro 2 disc.");
        if (!output.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The built game must be saved as a .bin file (a .cue is written beside it).");
        var disc = new Spyro2Disc(source);
        var levels = Spyro2Levels.Read(disc);
        if (Powers.Spyro2Powers.Refusal(edits, Powers.Spyro2Powers.Totals(edits)) is { } powerProblem) throw new InvalidDataException(powerProblem);
        var (powerEdits, powerSets) = Powers.Spyro2Powers.Prepare(edits);
        edits = UpgradeOldGrounds(disc, powerEdits, options);
        options = options with { ObjectiveCount = edits.Levels.Sum(Spyro2Spyro1Import.ObjectiveCount) };

        // Rewrite the edited levels' data entries.
        Dictionary<int, byte[]> replaced = [];
        List<Spyro2ExportLevel> written = [];
        List<HuntEgg> hunt = [];
        List<Spyro2ObjectivePlaced> objectives = [];
        var rescues = new List<(Spyro2LevelEdits Edits, Spyro2LevelWriteResult Written, int ReportIndex)>();
        foreach (var level in levels)
        {
            var levelEdits = Spyro2LookWriter.Find(edits, level);
            if (levelEdits is null) continue;
            var r = WriteLevel(disc, level, levelEdits, options);
            if (levelEdits.NewGround?.CheckCompletion == true) Spyro2Rewards.CheckRoute(level, levelEdits, Spyro2LevelData.Parse(level, r.Entry));
            if (r.Objectives.Any(p => p.Kind == Spyro2ObjectiveKind.Dragon)) rescues.Add((levelEdits, r, written.Count));
            replaced[level.DataEntry] = r.Entry;
            if (r.Overlay is { } code) replaced[level.OverlayEntry] = code;
            objectives.AddRange(r.Objectives);
            hunt.AddRange(r.DragonflyBits.Select(bit => new HuntEgg(level.Index, bit)));
            written.Add(new(level, r.PlacedObjects, r.AddedObjects, r.RemovedObjects, r.Gems, r.ReleaseGems, r.DynamicSlots,
                r.MemoryGrowth, r.MemoryRoom, r.Entry.Length, disc.WadEntrySize(level.DataEntry)));
        }
        foreach (var (index, bytes) in Spyro2LookWriter.OtherEntries(disc, edits)) replaced[index] = bytes;
        // The extra homeworld's places, each with its own edits (Spyro2NewWorld.Places).
        var places = WritePlaces(disc, edits, options, null);
        // The dragons and eggs' code in every level (Spyro2Objectives).
        int shrineBytes = objectives.Count == 0 ? 0 : ShrineBytes(powerSets, objectives);
        foreach (var (index, bytes) in Spyro2ObjectiveExe.Overlays(disc, replaced, objectives, rescueSource: options.Spyro1, shrineBytes: shrineBytes)) replaced[index] = bytes;
        CarryInPlaces(disc, edits, places, (entries, place) => Spyro2ObjectiveExe.Overlays(disc, entries, objectives, null, place, options.Spyro1, shrineBytes));
        // The power shrines' code in every level, after the dragons and eggs' (Powers.Spyro2Powers).
        foreach (var (index, bytes) in Powers.Spyro2Powers.Overlays(disc, replaced, powerSets, objectives)) replaced[index] = bytes;
        CarryInPlaces(disc, edits, places, (entries, place) => Powers.Spyro2Powers.Overlays(disc, entries, powerSets, objectives, null, place));
        // The extra homeworld (Spyro2NewWorld): copies of the levels as written above; its six entries go after the image's
        // end, the loading overlay (entry 1) and the entrance homeworld's data change in the WAD.
        Spyro2NewWorldBuild? world = null;
        if (edits.NewWorld is { IsEmpty: false } plan)
        {
            byte[] DataOf(int i) => replaced.TryGetValue(levels[i].DataEntry, out var d) ? d : disc.WadEntry(levels[i].DataEntry);
            byte[] CodeOf(int i) => replaced.TryGetValue(levels[i].OverlayEntry, out var c) ? c : disc.WadEntry(levels[i].OverlayEntry);
            world = Spyro2NewWorld.Build(plan, DataOf, CodeOf, replaced.TryGetValue(1, out var loading) ? loading : disc.WadEntry(1), PlaceOf(disc, places));
            replaced[1] = world.LoadingOverlay;
            replaced[levels[plan.Home].DataEntry] = world.EntranceData;
        }
        int imageEnd = Spyro2LookWriter.ImageSectors(disc), worldSectors = world?.Sectors ?? 0;
        var (songsPlan, songsProblem) = Spyro2SongsFromSpyro1.Plan(edits, imageEnd + worldSectors);
        if (songsProblem != null) throw new InvalidDataException(songsProblem);
        var dialogue = objectives.Any(o => o.Kind == Spyro2ObjectiveKind.Dragon) ? DragonRescueDialogue.ForSource(options.Spyro1) : null;
        int speechStart = dialogue?.Bind(songsPlan?.ImageSectors ?? imageEnd + worldSectors,
            Spyro2SongsFromSpyro1.MaxImageSectors, levels.Where(l => replaced.ContainsKey(l.OverlayEntry)).Select(l => replaced[l.OverlayEntry])
                .Concat(world?.Entries ?? [])) ?? 0;

        // The WAD: entries in order, each at the next 2,048-byte boundary (as the release lays them out). Only what
        // changes is written: the table sector when a size or place changes, then every entry from the first one that
        // changes or moves.
        using var input = File.OpenRead(source);
        var layout = DiscImage.DetectLayout(input);
        var (wadLba, wadSize, rootRecord, nextLba) = Locate(input, layout);
        if (wadLba != WadLba) throw new InvalidDataException("This Spyro 2 disc's WAD.WAD is not where the game reads it.");
        byte[] head = DiscImage.ReadFileBytes(input, layout, wadLba, 0, User);
        var old = Table(head);
        var sizes = old.Select((e, i) => replaced.TryGetValue(i, out var r) ? r.Length : e.Size).ToArray();
        var table = Layout(old, sizes);
        int End() => table.Where(e => e.Size > 0).Select(e => e.Offset + Align(e.Size)).DefaultIfEmpty(old.Where(e => e.Size > 0).Min(e => e.Offset)).Max();
        int roomOnDisc = (nextLba - wadLba) * User - End();
        // Once the camera, effects, and other level code fit, spend spare room on the original poses.
        foreach (var (levelEdits, compact, index) in rescues)
        {
            var level = compact.Level;
            if (speechStart == 0 || roomOnDisc <= 0 || edits.NewWorld is { IsEmpty: false } extension && extension.Home == level.Index) continue;
            byte[] code = replaced[level.OverlayEntry];
            if (!DragonRescueDialogue.HasVoice(code)) continue;
            // The camera's address was made for this exact level data layout.
            if (Spyro2DemoHatchCamera.IsAttached(replaced[level.DataEntry], level.Name)) continue;
            Spyro2LevelWriteResult complete;
            try { complete = WriteLevel(disc, level, levelEdits, options, fullDialogue: true); }
            catch (InvalidDataException) { continue; }
            int extra = Align(complete.Entry.Length) - Align(compact.Entry.Length);
            if (extra > roomOnDisc || !compact.Overlay.AsSpan().SequenceEqual(complete.Overlay) || !compact.Objectives.SequenceEqual(complete.Objectives)) continue;
            var dragon = Spyro2Models.Registered(complete.Entry).FirstOrDefault(r => r.Slot > 0 && r.Class == Spyro2Objectives.DragonClass);
            if (dragon.Slot == 0 || !DragonRescueAppearance.HasFullDialogue(complete.Entry.AsSpan(dragon.EntryOffset))
                || DragonRescueDialogue.LocalDeparture(complete.Entry.AsSpan(dragon.EntryOffset)) != DragonRescueDialogue.ReadLocalDeparture(code)) continue;
            int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), code.Length, level, complete.Entry);
            if (room < Spyro2LevelWriter.MemoryMargin) continue;
            replaced[level.DataEntry] = complete.Entry;
            sizes[level.DataEntry] = complete.Entry.Length;
            written[index] = written[index] with { EntryBytes = complete.Entry.Length, MemoryGrowth = complete.MemoryGrowth };
            roomOnDisc -= extra;
        }
        table = Layout(old, sizes);
        int newSize = End();
        // Levels that shrink (a new ground smaller than the level's own) leave the WAD's end where it was: the entries
        // after them move up, and the sectors after the last one keep the release's bytes, which the game never reads (it
        // finds every entry through the table); the file keeps its size and its end-of-file mark.
        if (newSize < wadSize) newSize = wadSize;
        int sectors = (newSize + User - 1) / User, oldSectors = (wadSize + User - 1) / User;
        if (wadLba + sectors > nextLba)
            throw new InvalidDataException(WadRoomWords(newSize, wadSize, wadLba, nextLba));

        string? folder = Path.GetDirectoryName(output);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = output + "." + Guid.NewGuid().ToString("N") + ".part";
        // A disc image kept read-only gives its copy the same mode: the copy is ours to write.
        Exporting.DiscImageCopy.WritableCopy(source, temp);
        int changed = 0;
        try
        {
            using (var fs = new FileStream(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                byte[] raw = new byte[RawSector];
                // Writes one 2,048-byte sector of the WAD unless it already holds exactly that.
                void Put(int sector, ReadOnlySpan<byte> user)
                {
                    byte sub = (byte)(sector == sectors - 1 ? 0x89 : 0x08);
                    fs.Position = (long)(wadLba + sector) * RawSector;
                    fs.ReadExactly(raw);
                    if (sector < oldSectors && raw.AsSpan(UserOffset, User).SequenceEqual(user) && raw[16] == 0 && raw[17] == 0 && raw[18] == sub && raw[19] == 0 && raw.AsSpan(16, 4).SequenceEqual(raw.AsSpan(20, 4))) return;
                    WriteSector(fs, wadLba + sector, user, sub);
                    changed++;
                }
                byte[] newHead = (byte[])head.Clone();
                for (int i = 0; i < Spyro2Disc.WadEntries; i++)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(newHead.AsSpan(8 * i), table[i].Offset);
                    BinaryPrimitives.WriteInt32LittleEndian(newHead.AsSpan(8 * i + 4), table[i].Size);
                }
                int firstEntrySector = old.Where(e => e.Size > 0).Min(e => e.Offset) / User;
                for (int k = 0; k < firstEntrySector; k++)
                    Put(k, k == 0 ? newHead : DiscImage.ReadFileBytes(input, layout, wadLba + k, 0, User));
                int first = Enumerable.Range(0, Spyro2Disc.WadEntries).FirstOrDefault(i => replaced.ContainsKey(i) || table[i] != old[i], -1);
                byte[] user = new byte[User];
                for (int i = first; i >= 0 && i < Spyro2Disc.WadEntries; i++)
                {
                    if (table[i].Size == 0) continue;
                    byte[] data = replaced.TryGetValue(i, out var r) ? r : DiscImage.ReadFileBytes(input, layout, wadLba, old[i].Offset, old[i].Size);
                    for (int at = 0; at < data.Length; at += User)
                    {
                        Array.Clear(user);
                        data.AsSpan(at, Math.Min(User, data.Length - at)).CopyTo(user);
                        Put((table[i].Offset + at) / User, user);
                    }
                }
                // The release's last WAD sector loses its end-of-file mark when the WAD grew past it.
                if (sectors > oldSectors && first < 0) throw new InvalidOperationException("The WAD grew without a changed entry.");
                if (newSize != wadSize) { PatchSize(fs, rootRecord, newSize); changed++; }
                // The extra homeworld's entries after the image's end, found through the rows its code puts in the WAD
                // table (offsets from WAD.WAD's start); songs from other games after them.
                List<(int Offset, int Size)> newRows = [];
                if (world != null)
                {
                    int lba = imageEnd;
                    foreach (var entry in world.Entries)
                    {
                        newRows.Add(((lba - wadLba) * User, entry.Length));
                        int n = (entry.Length + User - 1) / User;
                        for (int k = 0; k < n; k++)
                        {
                            Array.Clear(user);
                            entry.AsSpan(k * User, Math.Min(User, entry.Length - k * User)).CopyTo(user);
                            WriteSector(fs, lba + k, user, (byte)(k == n - 1 ? 0x89 : 0x08));
                            changed++;
                        }
                        lba += n;
                    }
                }
                Func<byte[], byte[]>? last = world == null ? null : exe => Spyro2NewWorld.Executable(exe, edits.NewWorld!,
                    [.. Enumerable.Range(Spyro2NewWorld.FirstFilmRow, 6).Select(i => (table[i].Offset, table[i].Size))], newRows, edits, disc.Executable());
                changed += Spyro2LookWriter.WriteExecutable(fs, disc, edits, objectives, imageEnd + worldSectors, last);
                // Songs from Spyro the Dragon: after the end of the image, which grows (Spyro2SongsFromSpyro1).
                if (songsPlan is { } songs)
                {
                    // (Year of the Dragon's songs from its disc; Spyro the Dragon's from its own.)
                    string usa = songs.Songs.All(s => Spyro2SongsFromSpyro1.IsYotd(s.Track)) ? "" : options.Spyro1?.ImagePath
                        ?? throw new InvalidDataException("Songs of Spyro the Dragon are copied from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first.");
                    if (songs.Songs.Any(s => Spyro2SongsFromSpyro1.IsYotd(s.Track)) && options.YearOfTheDragonDisc is not { Length: > 0 })
                        throw new InvalidDataException("Songs of Spyro: Year of the Dragon are copied from your Year of the Dragon disc: choose it first (Create ▾ › New Level from Spyro: Year of the Dragon… on Spyro the Dragon's tab).");
                    changed += Spyro2SongsFromSpyro1.Append(fs, songs, usa, options.YearOfTheDragonDisc);
                }
                if (speechStart != 0) changed += dialogue!.Append(fs, speechStart);
            }
            string tempCue = temp + ".cue";
            File.WriteAllText(tempCue, $"FILE \"{Path.GetFileName(output)}\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n", DiscCueSheet.TextEncoding);
            try
            {
                _ = ExportArtifactTransaction.Publish(Path.GetDirectoryName(output)!,
                    [new(output, temp), .. PocketHunt.Stage(output, temp, 2, hunt), new(Path.ChangeExtension(output, ".cue"), tempCue)]);
            }
            catch (ExportArtifactRollbackException) { throw; }
            catch
            {
                File.Delete(tempCue);
                File.Delete(temp + ".hunt.tmp");
                throw;
            }
        }
        catch (ExportArtifactRollbackException) { throw; }
        catch
        {
            try { File.Delete(temp); } catch (IOException) { }
            throw;
        }
        string cue = Path.ChangeExtension(output, ".cue");
        return new(output, cue, written, newSize, wadSize, changed) { WadRoomSectors = nextLba - wadLba - sectors };
    }

    private static (int Offset, int Size)[] Table(byte[] head) =>
        [.. Enumerable.Range(0, Spyro2Disc.WadEntries).Select(i => (BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8 * i)), BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8 * i + 4))))];

    /// <summary>Where each entry goes: in index order from the first entry's offset, each starting on a 2,048-byte
    /// boundary; an empty entry takes the offset of the one after it (as the release has them).</summary>
    private static (int Offset, int Size)[] Layout((int Offset, int Size)[] old, int[] sizes)
    {
        var table = new (int Offset, int Size)[old.Length];
        long at = old.Where(e => e.Size > 0).Min(e => e.Offset);
        for (int i = 0; i < old.Length; i++)
        {
            if (at > int.MaxValue) throw new InvalidDataException("The edited WAD would be too large.");
            table[i] = ((int)at, sizes[i]);
            at += Align(sizes[i]);
        }
        return table;
    }

    /// <summary>The level as it reads with the edits written (objects, removed ones marked <see cref="Spyro2Object.Removed"/>,
    /// copies after the placed ones, the start), and what writing it costs. Every check but the gem total applies (an
    /// unbalanced total is reported by <see cref="Check"/> and refused by <see cref="Build"/>).</summary>
    public static (Spyro2LevelData Level, Spyro2LevelWriteResult Write) Preview(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Universal.UniversalSourceLibrary? spyro1 = null)
    {
        var result = WriteLevel(disc, level, edits, new Spyro2ExportOptions { AllowGemTotalChange = true, Spyro1 = spyro1 });
        return (Spyro2LevelData.Parse(level, result.Entry), result);
    }

    /// <summary>Why a level's edits can't be written (every check but the gem total: memory, sky, objects; null: they
    /// can). <paramref name="spyro1"/>: the Spyro the Dragon disc's library, for objects brought from it.</summary>
    public static string? Refusal(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Universal.UniversalSourceLibrary? spyro1 = null)
    {
        try { _ = WriteLevel(disc, level, edits, new Spyro2ExportOptions { AllowGemTotalChange = true, Spyro1 = spyro1 }); return null; }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>The edits with every new ground made before Spyro drowned in every level (2026-11-29: its deadly liquids are
    /// holes Spyro falls through, the level's fall height under them) upgraded (2026-11-30, no remake: HurtWater.FillHoles):
    /// the holes become the level's deadly sinking ground and the fall height the level's own, so Create BIN gives the level
    /// Spyro's sinking as it does a ground made now. A level the upgrade would not fit (memory) keeps its old ground. The
    /// same edits when none needs it (otherwise a copy: the user's edits are never changed).</summary>
    public static Spyro2Edits UpgradeOldGrounds(Spyro2Disc disc, Spyro2Edits edits, Spyro2ExportOptions? options = null)
    {
        Spyro2Edits? copy = null;
        foreach (var le in edits.Levels)
        {
            if (le.NewGround is not { IsEmpty: false, FallHeight: not null } ground || le.Level is < 0 or >= Spyro2Levels.Count || !Spyro2SinkDeath.Supported(le.Level)) continue;
            var level = Spyro2Levels.All[le.Level];
            List<Spyro2GroundKindRecord> kinds;
            try
            {
                byte[] entry = Spyro2Levels.ReadEntry(disc, level);
                var subs = Spyro2LevelData.Subfile(entry, level.Name);
                kinds = ground.Kinds is { } brought ? [.. brought.Select(k => new Spyro2GroundKindRecord(k[0], [.. k.Skip(1)]))]
                    : Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name).Kinds;
            }
            catch (InvalidDataException) { continue; }
            if (HurtWater.FillHoles(ground.Sectors, ground.Collision, kinds, level.Name) is not { } filled) continue;
            copy ??= Spyro2Edits.FromJson(edits.ToJson());
            var target = copy.Levels.First(l => l.Level == le.Level && l.NewGround is not null);
            var g = target.NewGround!;
            var (collision, triangles, kindList, fall) = (g.Collision, g.Triangles, g.Kinds, g.FallHeight);
            (g.Collision, g.Triangles, g.Kinds, g.FallHeight) = (filled.Collision, filled.Triangles, filled.Kinds, null);
            try { _ = WriteLevel(disc, level, target, (options ?? new()) with { AllowGemTotalChange = true }); }
            catch (InvalidDataException) { (g.Collision, g.Triangles, g.Kinds, g.FallHeight) = (collision, triangles, kindList, fall); }
        }
        return copy ?? edits;
    }

    /// <summary>A level's edits written into its data entry, with every check.</summary>
    internal static Spyro2LevelWriteResult WriteLevel(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Spyro2ExportOptions options,
        bool fullDialogue = false)
    {
        // The extra homeworld: its template's boss door is no way to a boss from there (Spyro2NewWorld.HomeEdits).
        if (level.IsExtraPlace && level.IsHomeworld)
        {
            byte[] release = Spyro2Levels.ReadEntry(disc, level);
            var subs = Spyro2LevelData.Subfile(release, level.Name);
            edits = Spyro2NewWorld.HomeEdits(level, edits, Spyro2LevelData.Parse(level, release), release.AsSpan(subs[3].Offset, subs[3].Size).ToArray());
        }
        byte[] entry = Spyro2LookWriter.Entry(disc, level, edits);
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, entry);
        var local = Spyro2ObjectImport.Write(disc, Spyro2LevelWriter.Apply(level, entry, edits, room), edits);
        var result = fullDialogue
            ? Spyro2Spyro1Import.WriteFullRescue(disc, local, edits, options.Spyro1, options.ObjectiveCount)
            : Spyro2Spyro1Import.Write(disc, local, edits, options.Spyro1, options.ObjectiveCount);
        // This level's colours last, so kinds brought from other levels can be given one too.
        var colours = Spyro2CreatureColours.Colours(edits.Look);
        if (colours.Count > 0) result = result with { Entry = Spyro2CreatureColours.Apply(result.Entry, level.Name, colours) };
        if (Spyro2FlyIn.Wanted(edits)) result = Spyro2FlyIn.Apply(disc, level, result, edits.Look?.Name ?? level.Name, result.Spyro1GemClasses);
        // A homeworld on a new ground: its boss's door opens on the door's own condition (Spyro2Homeworlds.BossDoorOverlay).
        if (Spyro2Homeworlds.BossTriggers.ContainsKey(level.Index) && edits.NewGround is { Portals.Count: > 0 })
            result = result with { Overlay = Spyro2Homeworlds.BossDoorOverlay(level, result.Overlay ?? Spyro2Levels.ReadOverlay(disc, level)) };
        // Spyro the Dragon's deadly liquids in a level without sinking of its own: Mystic Marsh's sinking (the code, and
        // Spyro's sinking piece when the memory allows; Spyro2SinkDeath).
        if (Spyro2SinkDeath.Wanted(level, edits.NewGround))
        {
            byte[] release = Spyro2Levels.ReadOverlay(disc, level), exe = disc.Executable(), shared = disc.WadEntry(0);
            var (code, sunk, _) = Spyro2SinkDeath.Apply(level, result.Overlay ?? release, release, result.Entry,
                Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[Spyro2SinkDeath.PieceSource]), (bytes, e) => Spyro2Memory.Room(exe, shared, bytes, level, e),
                edits.NewGround?.Spray is [var uvPalette, var uvPage] ? ((uint)uvPalette, (uint)uvPage) : null);
            result = result with { Overlay = code, Entry = sunk };
        }
        // A new ground: the people's lines that point at its old places, or at tasks whose rewards were placed on it, say
        // neutral words instead (Spyro2Talk; in their own bytes).
        if (edits.NewGround is { IsEmpty: false }) result = result with { Entry = Spyro2Talk.Apply(level, result.Entry, Spyro2Rewards.Placed(level, edits)).Entry };
        // Spyro's supercharge where the level's own code has none (Hurricos' states 61 and 25, his supercharged run and
        // jump), and the routine that supercharges a charging Spyro on a supercharge track (Spyro2Supercharge). After the
        // sinking: its wrappers then go on to the sinking's.
        if (Spyro2Supercharge.Wanted(level, edits))
        {
            byte[] release = Spyro2Levels.ReadOverlay(disc, level), exe = disc.Executable(), shared = disc.WadEntry(0);
            var donor = Spyro2Levels.All[Spyro2Supercharge.DonorLevel];
            var (code, charged) = Spyro2Supercharge.Apply(level, result.Overlay ?? release, result.Entry, Spyro2Levels.ReadOverlay(disc, donor), Spyro2Levels.ReadEntry(disc, donor),
                (bytes, e) => Spyro2Memory.Room(exe, shared, bytes, level, e), Spyro2Supercharge.Tracks(edits.NewGround, null, level.Name), Spyro2Overlay.Parse(level, release).UpdateReturn,
                Spyro2Supercharge.NeedsCode(level, edits), Spyro2Supercharge.NeedsRoutine(level, edits) && (edits.Imported?.Objects ?? []).Any(Powers.Spyro2Powers.IsMetalBox));
            result = result with { Overlay = code, Entry = charged };
        }
        // Apply this cosmetic layer last, after the budget for all gameplay objects,
        // dialogue and scripted events has been accounted for.
        if (edits.NewGround is { IsEmpty: false, FloorTint: { } tint })
        {
            var file = Spyro2LevelData.Subfile(result.Entry, level.Name)[1];
            int padding = file.Size - Spyro2Memory.Kept(result.Entry.AsSpan(file.Offset, file.Size));
            int spare = result.MemoryRoom - result.MemoryGrowth - Spyro2LevelWriter.MemoryMargin;
            var (backed, extra) = Sky.NativeSkyBelow.BackSequel(result.Entry, tint, padding, spare,
                () => Spyro2Sky.Read(level, result.Entry).Block, block => Spyro2Sky.Replace(level, result.Entry, block));
            if (extra > 0) result = result with { Entry = backed, MemoryGrowth = result.MemoryGrowth + extra };
        }
        CheckGems(result, options);
        return result;
    }

    /// <summary>Refuses a level whose gems no longer add up to the release's total (unless the options allow it).</summary>
    public static void CheckGems(Spyro2LevelWriteResult result, Spyro2ExportOptions? options = null)
    {
        if (options?.AllowGemTotalChange == true || result.Gems == result.ReleaseGems) return;
        string name = result.Level.Name;
        throw new InvalidDataException(result.ReleaseGems == 0
            ? $"{name}'s gems would add up to {result.Gems}, but the game expects none there: take out the gems added to it."
            : $"{name}'s gems would add up to {result.Gems}, not {result.ReleaseGems}. The game counts a level as finished (and the game's 10,000 gems) only at exactly {result.ReleaseGems}: change gem values, or add or take out gems, until they add up to {result.ReleaseGems} (now {(result.Gems < result.ReleaseGems ? $"{result.ReleaseGems - result.Gems} short" : $"{result.Gems - result.ReleaseGems} too many")}).");
    }

    /// <summary>WAD.WAD rebuilt: the same 2,048-byte table sector (with the entries' new offsets and sizes), then the
    /// entries in order, each starting on a 2,048-byte boundary; an empty entry takes the offset of the one after it.
    /// Unchanged entries come out byte for byte, and with no replacements the WAD is the release's.</summary>
    internal static byte[] RebuildWad(byte[] wad, IReadOnlyDictionary<int, byte[]> replaced)
    {
        var old = Table(wad);
        var table = Layout(old, [.. old.Select((e, i) => replaced.TryGetValue(i, out var r) ? r.Length : e.Size)]);
        int first = old.Where(e => e.Size > 0).Min(e => e.Offset);
        long total = table.Where(e => e.Size > 0).Select(e => (long)e.Offset + Align(e.Size)).DefaultIfEmpty(first).Max();
        byte[] result = new byte[total];
        wad.AsSpan(0, first).CopyTo(result);
        for (int i = 0; i < old.Length; i++)
        {
            ReadOnlySpan<byte> data = replaced.TryGetValue(i, out var r) ? r : wad.AsSpan(old[i].Offset, old[i].Size);
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * i), table[i].Offset);
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * i + 4), table[i].Size);
            data.CopyTo(result.AsSpan(table[i].Offset));
        }
        return result;
    }

    private static int Align(int n) => (n + User - 1) / User * User;

    /// <summary>WAD.WAD's first sector and size, where its ISO directory record lies (byte offset in the user data of
    /// the directory's sectors, as lba x 2048 + offset), and the first sector of the next file on the disc.</summary>
    private static (int Lba, int Size, long Record, int NextLba) Locate(Stream fs, DiscLayout layout)
    {
        byte[] pvd = DiscImage.ReadFileBytes(fs, layout, 16, 0, User);
        int rootLba = BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(156 + 2)), rootLength = BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(156 + 10));
        if (rootLength is <= 0 or > 0x10000) throw new InvalidDataException("This is not the Spyro 2: Ripto's Rage! (USA) disc (SCUS-94425).");
        byte[] root = DiscImage.ReadFileBytes(fs, layout, rootLba, 0, rootLength);
        (int Lba, int Size, long Record)? wad = null;
        List<int> starts = [];
        for (int o = 0; o < root.Length;)
        {
            int length = root[o];
            if (length == 0) { o = (o / User + 1) * User; continue; }
            if (length < 34 || o + length > root.Length) break;
            int lba = BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 2)), size = BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 10));
            string name = Encoding.Latin1.GetString(root, o + 33, root[o + 32]).Split(';')[0];
            if (name.Equals("WAD.WAD", StringComparison.OrdinalIgnoreCase)) wad = (lba, size, (long)rootLba * User + o);
            if (root[o + 32] > 1 || root[o + 33] > 1) starts.Add(lba);
            o += length;
        }
        if (wad is not { } w) throw new InvalidDataException("WAD.WAD is missing from the Spyro 2: Ripto's Rage! disc.");
        int next = starts.Where(s => s > w.Lba).DefaultIfEmpty(int.MaxValue).Min();
        if (next == int.MaxValue) throw new InvalidDataException("This Spyro 2 disc has no file after WAD.WAD; it is not laid out as the release.");
        return (w.Lba, w.Size, w.Record, next);
    }

    private static void WriteSector(FileStream fs, int lba, ReadOnlySpan<byte> user, byte subMode)
    {
        byte[] s = new byte[RawSector];
        for (int k = 1; k < 11; k++) s[k] = 0xFF;
        int abs = lba + 150;
        s[12] = Bcd(abs / 75 / 60); s[13] = Bcd(abs / 75 % 60); s[14] = Bcd(abs % 75); s[15] = 2;
        s[18] = subMode; s[22] = subMode;
        user.CopyTo(s.AsSpan(UserOffset));
        UniversalDiscImage.Mode2Form1.Finish(s);
        fs.Position = (long)lba * RawSector;
        fs.Write(s);
    }

    private static byte Bcd(int v) => (byte)(((v / 10) << 4) | (v % 10));

    private static void PatchSize(FileStream fs, long record, int size)
    {
        int lba = (int)(record / User), at = (int)(record % User) + 10;
        byte[] raw = new byte[RawSector];
        fs.Position = (long)lba * RawSector;
        fs.ReadExactly(raw);
        BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(UserOffset + at), size);
        BinaryPrimitives.WriteInt32BigEndian(raw.AsSpan(UserOffset + at + 4), size);
        UniversalDiscImage.Mode2Form1.Finish(raw);
        fs.Position = (long)lba * RawSector;
        fs.Write(raw);
    }
}
