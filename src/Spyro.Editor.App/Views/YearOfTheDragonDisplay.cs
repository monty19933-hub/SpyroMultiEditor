using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>A Year of the Dragon area as the tab lists it: its level (place in the game's order), its area (0 the main
/// area, 1-4 a sub-area), the name shown, its homeworld, what kind of level it is and who plays it.</summary>
public sealed record YotdAreaRow(int Level, int Area, string Name, string Homeworld, string Kind, string Player = "Spyro")
{
    public bool Main => Area == 0;
    /// <summary>"Sunny Villa", or "Sunny Villa – sub-area 2".</summary>
    public string FullName => Main ? Name : $"{LevelName} – {Name.ToLowerInvariant()}";
    public string LevelName { get; init; } = Name;
    public string Key => $"{Level:00}.{Area}";
    public override string ToString() => FullName;
}

/// <summary>A Year of the Dragon object as the tab shows it: its number in the area's list, class, name, kind, place (editor
/// units), heading (0-255), the gems it is or holds, and its animation byte (a static model's part; its picture follows). With
/// the project's changes: <see cref="Removed"/> (taken out), an added copy's <see cref="AddedId"/> and the object it copies
/// (<see cref="Source"/>, in <see cref="FromLevel"/>'s area <see cref="FromArea"/> when it comes from elsewhere), an object of
/// another game's <see cref="ForeignId"/> and kind (<see cref="ForeignKind"/>, <see cref="YotdForeignKind.Key"/>); somebody of a
/// new objective its <see cref="Task"/> (<see cref="TaskPart"/>: 0 who asks, 1 the friend, 2 and on the lost animals).</summary>
public sealed record YotdObjectRow(int Index, int Class, string Name, string Kind, Vector3f Position, int Heading, int Gems = 0, int Part = 0, bool Named = true,
    bool Removed = false, int? AddedId = null, int Source = -1, int? FromLevel = null, int? FromArea = null, int? ForeignId = null, string? ForeignKind = null,
    bool TaskEgg = false, Spyro.Editor.Core.Spyro2.Spyro2LevelTask? Task = null, int TaskPart = 0);

/// <summary>A Year of the Dragon area ready to show: its ground (each face's material carries its picture file), its objects,
/// its sky (colour and block), a line about it, where the view starts, and how long reading and building it took.</summary>
public sealed record YotdAreaShown(SceneDocument Scene, IReadOnlyList<YotdObjectRow> Objects, ColorRgba? Sky, string Summary,
    Vector3f Start = default, int StartHeading = 0, byte[]? SkyBlock = null, IReadOnlyList<string>? Report = null, double LoadMilliseconds = 0);

/// <summary>Where the Year of the Dragon tab gets the game from (the user's disc; a made-up game in tests).</summary>
public interface IYotdSource
{
    IReadOnlyList<YotdAreaRow> Areas { get; }
    Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token);
    /// <summary>The user's disc (null for a made-up game: no pictures of objects are made then).</summary>
    YearOfTheDragonDisc? Disc { get; }
    /// <summary>An object kind's picture (96x96, null: no model for it in its area or elsewhere); only with a disc.</summary>
    Rgba32[]? Picture(YotdAreaRow area, int cls, int part, (byte R, byte G, byte B)? light) => null;

    /// <summary>The other games' discs, for objects of Spyro the Dragon and Spyro 2 (null: none, as in tests without discs).</summary>
    YotdForeignSources? Foreign => null;
    /// <summary>What stops Create BIN with these edits (empty: it can be made).</summary>
    IReadOnlyList<string> Check(YotdEdits edits) => Disc is { } disc ? YearOfTheDragonExport.Check(disc, edits, Foreign) : [];
    /// <summary>Makes the game (BIN and CUE) and returns the CUE's path.</summary>
    Task<string> BuildAsync(YotdEdits edits, string output, CancellationToken token)
    {
        var foreign = Foreign;
        return Disc is { } disc
            ? Task.Run(() => YearOfTheDragonExport.Build(disc.ImagePath, edits, output, foreign).CuePath, token)
            : throw new InvalidDataException("Open your Year of the Dragon disc first: the game is made from it.");
    }
    /// <summary>The same, with what the player should know about the game that was made.</summary>
    async Task<(string Cue, IReadOnlyList<string> Notes)> MakeAsync(YotdEdits edits, string output, CancellationToken token) => (await BuildAsync(edits, output, token), []);
    /// <summary>Why a level's edits can't be written (null: they can; the gem balance is the gem line's).</summary>
    string? Refusal(int level, IEnumerable<YotdAreaEdits> edits) => Disc is { } disc ? YearOfTheDragonExport.Refusal(disc, YearOfTheDragonLevels.All[level], edits, Foreign) : null;
    /// <summary>The kinds of Spyro the Dragon and Spyro 2 Add Object offers in an area, each with the level's kind whose job it
    /// does or why it can't come in (every kind refused without a disc).</summary>
    IReadOnlyList<YotdForeignChoice> ForeignChoices(YotdAreaRow host)
    {
        if (Disc is not { } disc)
            return [.. YearOfTheDragonForeign.Kinds.Select(k => new YotdForeignChoice(k, 0, "", "Open your Year of the Dragon disc first."))];
        var level = YearOfTheDragonLevels.All[host.Level];
        return YearOfTheDragonForeignWriter.ForArea(level, YearOfTheDragonLevels.ReadEntry(disc, level), disc.WadEntry(level.WadEntry + 1), host.Area, Foreign ?? new(null, null));
    }
    /// <summary>Spyro the Dragon's dragon and Spyro 2's orb for an area (<see cref="YearOfTheDragonObjectives"/>), each with why it
    /// can't come in (both refused without a disc).</summary>
    IReadOnlyList<YotdForeignChoice> ObjectiveChoices(YotdAreaRow host)
    {
        if (Disc is not { } disc)
            return [.. YearOfTheDragonObjectives.Kinds.Select(k => new YotdForeignChoice(k, 0, "", "Open your Year of the Dragon disc first."))];
        var level = YearOfTheDragonLevels.All[host.Level];
        return YearOfTheDragonForeignWriter.ObjectivesForArea(level, YearOfTheDragonLevels.ReadEntry(disc, level), disc.WadEntry(level.WadEntry + 1), host.Area, Foreign ?? new(null, null));
    }
    /// <summary>The power-up and the power shrine for an area (<see cref="Spyro.Editor.Core.Powers.YotdPowers"/>), each with why it
    /// can't come in (both refused without a disc).</summary>
    IReadOnlyList<YotdForeignChoice> PowerChoices(YotdAreaRow host)
    {
        if (Disc is not { } disc)
            return [.. Spyro.Editor.Core.Powers.YotdPowers.Kinds.Select(k => new YotdForeignChoice(k, 0, "", "Open your Year of the Dragon disc first."))];
        var level = YearOfTheDragonLevels.All[host.Level];
        return YearOfTheDragonForeignWriter.PowersForArea(level, YearOfTheDragonLevels.ReadEntry(disc, level), disc.WadEntry(level.WadEntry + 1), host.Area, Foreign ?? new(null, null));
    }
    /// <summary>The level's placed gems with its edits and as released (every area); null when they can't be counted.</summary>
    (int Now, int Release)? LevelGems(int level, IEnumerable<YotdAreaEdits> edits)
    {
        if (Disc is not { } disc) return null;
        try { var r = YearOfTheDragonExport.Preview(disc, YearOfTheDragonLevels.All[level], edits, Foreign); return (r.Gems, r.ReleaseGems); }
        catch (InvalidDataException) { return null; }
    }
    /// <summary>The kinds an area places, for Add Object in the open area (empty without a disc).</summary>
    IReadOnlyList<YotdAddChoice> AddChoices(YotdAreaRow host, int fromLevel, int fromArea)
    {
        if (Disc is not { } disc) return [];
        var hostLevel = YearOfTheDragonLevels.All[host.Level];
        var source = YearOfTheDragonLevels.All[fromLevel];
        return YearOfTheDragonObjectChoices.For(hostLevel, YearOfTheDragonLevels.ReadEntry(disc, hostLevel), host.Area, source, YearOfTheDragonLevels.ReadEntry(disc, source), fromArea);
    }
    /// <summary>An object placed in another area (for a copy of it): its row as the tab shows it (null: not found).</summary>
    YotdObjectRow? SourceObject(int level, int area, int index) => null;
    /// <summary>A level's main area with a new ground (Create › Random Level Here) in place of its own; null: the source
    /// can't show one (a made-up game), and the area's own ground is shown.</summary>
    Task<YotdAreaShown>? LoadWithGroundAsync(YotdAreaRow area, YotdNewGround ground, string pictureFolder, CancellationToken token) => null;
}

/// <summary>The Year of the Dragon tab's game from the user's disc (<see cref="YearOfTheDragonDiscLocator"/> remembers it,
/// the same setting Look › Music uses for its songs). Reading an area and drawing its objects happens off the window's
/// thread; the last few areas read are kept for their pictures.</summary>
internal sealed class YotdDiscSource : IYotdSource
{
    private readonly YearOfTheDragonDisc _disc;
    private readonly Dictionary<string, YearOfTheDragonAreaData> _read = new(StringComparer.Ordinal);
    private readonly List<string> _order = [];
    private uint[]? _shift;
    private Dictionary<int, (int Level, int Area)>? _modelAreas;

    public async Task<(string Cue, IReadOnlyList<string> Notes)> MakeAsync(YotdEdits edits, string output, CancellationToken token)
    {
        var foreign = ((IYotdSource)this).Foreign;
        var made = await Task.Run(() => YearOfTheDragonExport.Build(_disc.ImagePath, edits, output, foreign), token);
        return (made.CuePath, made.Notes);
    }

    public YotdDiscSource(YearOfTheDragonDisc disc)
    {
        _disc = disc;
        var levels = YearOfTheDragonLevels.Read(disc);
        Areas = [.. levels.SelectMany(level => YearOfTheDragonAreas.Of(level).Select(a => Row(a)))];
    }

    /// <summary>The list row of an area.</summary>
    internal static YotdAreaRow Row(YearOfTheDragonArea a) =>
        new(a.Level.Index, a.Number, a.Main ? a.Level.Name : $"Sub-area {a.Number}", YearOfTheDragonAreas.Homeworld(a.Level),
            YearOfTheDragonAreas.KindWords(a.Level), YearOfTheDragonAreas.Player(a.Level)) { LevelName = a.Level.Name };

    public IReadOnlyList<YotdAreaRow> Areas { get; }
    public YearOfTheDragonDisc? Disc => _disc;
    /// <summary>Gives the other games' discs as the window knows them now (Spyro the Dragon's tab, the Spyro 2 tab).</summary>
    public Func<YotdForeignSources>? ForeignSource { get; init; }
    public YotdForeignSources? Foreign => ForeignSource?.Invoke();

    private YearOfTheDragonAreaData Data(int level, int area)
    {
        string key = $"{level:00}.{area}";
        lock (_read)
            if (_read.TryGetValue(key, out var known)) return known;
        var data = YearOfTheDragonAreaData.Read(_disc, new YearOfTheDragonArea(YearOfTheDragonLevels.All[level], area));
        lock (_read)
        {
            _read[key] = data;
            _order.Remove(key); _order.Add(key);
            while (_order.Count > 6) { _read.Remove(_order[0]); _order.RemoveAt(0); }
        }
        return data;
    }

    public Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token) => Task.Run(async () =>
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        token.ThrowIfCancellationRequested();
        var data = Data(area.Level, area.Area);
        token.ThrowIfCancellationRequested();
        return await Shown(data, pictureFolder, watch, token);
    }, token);

    public Task<YotdAreaShown>? LoadWithGroundAsync(YotdAreaRow area, YotdNewGround ground, string pictureFolder, CancellationToken token) => Task.Run(async () =>
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var level = YearOfTheDragonLevels.All[area.Level];
        byte[] written = YearOfTheDragonTerrainCompiler.Write(level, YearOfTheDragonLevels.ReadEntry(_disc, level), ground);
        token.ThrowIfCancellationRequested();
        var shown = await Shown(YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), written), pictureFolder, watch, token);
        return shown with { Summary = $"{shown.Scene.Surfaces.Count:N0} faces of its new ground ({ground.Name}), {shown.Objects.Count:N0} objects." };
    }, token);

    /// <summary>An area ready to show: its scene (pictures written once per level), its objects as rows, a line about it.</summary>
    private static async Task<YotdAreaShown> Shown(YearOfTheDragonAreaData data, string pictureFolder, System.Diagnostics.Stopwatch watch, CancellationToken token)
    {
        var result = await YearOfTheDragonScene.BuildAsync(data, pictureFolder, token);
        var objects = result.Objects.Select(o => new YotdObjectRow(o.Object.Index, o.Object.Class, o.Label, o.Class.Kind, o.Object.Position, o.Object.Heading,
            YearOfTheDragonClasses.Gems(o.Object), o.Object.AnimationByte, o.Class.Known)).ToList();
        int named = objects.Count(o => o.Named);
        string summary = $"{result.Scene.Surfaces.Count:N0} faces, {objects.Count:N0} objects ({named:N0} named).";
        return new YotdAreaShown(result.Scene, objects, data.SkyBackground, summary, data.Start, data.StartHeading, data.SkyBlock, result.Report,
            watch.Elapsed.TotalMilliseconds);
    }

    public YotdObjectRow? SourceObject(int level, int area, int index)
    {
        var data = Data(level, area);
        if (index < 0 || index >= data.Objects.Count) return null;
        var o = data.Objects[index];
        var c = YearOfTheDragonClasses.Find(o.Class);
        return new YotdObjectRow(o.Index, o.Class, YearOfTheDragonClasses.Label(o), c.Kind, o.Position, o.Heading, YearOfTheDragonClasses.Gems(o), o.AnimationByte, c.Known);
    }

    public Rgba32[]? Picture(YotdAreaRow area, int cls, int part, (byte R, byte G, byte B)? light)
    {
        _shift ??= YearOfTheDragonModelPictures.ShiftTable(_disc);
        var own = Data(area.Level, area.Area);
        if (own.FindModel(cls) is { } entry) return YearOfTheDragonModelPictures.Render(own, _shift, cls, entry.Animated ? 0 : part, light);
        // A kind its own area has no model for: drawn from the first area of the game that has one.
        if (ModelAreas().TryGetValue(cls, out var other) && (other.Level, other.Area) != (area.Level, area.Area))
        {
            var elsewhere = Data(other.Level, other.Area);
            if (elsewhere.FindModel(cls) is { } found) return YearOfTheDragonModelPictures.Render(elsewhere, _shift, cls, found.Animated ? 0 : part, light);
        }
        return null;
    }

    /// <summary>Where each class's model is: the first area of the game that registers one (read once).</summary>
    private Dictionary<int, (int Level, int Area)> ModelAreas()
    {
        lock (_read)
            if (_modelAreas != null) return _modelAreas;
        Dictionary<int, (int, int)> found = [];
        foreach (var level in YearOfTheDragonLevels.All)
        {
            byte[] entry;
            try { entry = YearOfTheDragonLevels.ReadEntry(_disc, level); }
            catch (InvalidDataException) { continue; }
            foreach (var area in YearOfTheDragonAreas.Of(level))
            {
                try
                {
                    foreach (var m in YearOfTheDragonAreaData.Parse(area, entry).Models)
                        if (m.Slot > 0 && m.Class != 0) found.TryAdd(m.Class, (level.Index, area.Number));
                }
                catch (InvalidDataException) { }
            }
        }
        lock (_read) return _modelAreas ??= found;
    }
}
