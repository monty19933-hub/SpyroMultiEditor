using System.Text.Json;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>What changes about one object an area places, keyed by its index in the release's object list
/// (<see cref="YotdAreaObject.Index"/>; the writer never renumbers objects, so the key stays valid after any edit). Null
/// fields keep the release's value.</summary>
public sealed class YotdObjectChange
{
    public int Index { get; set; }
    /// <summary>New position in editor units (the game's world units / 16).</summary>
    public Vector3f? Position { get; set; }
    /// <summary>New heading byte (0 = +x, 64 = +y, 0-255).</summary>
    public int? Heading { get; set; }
    /// <summary>New gem value for a gem or gem holder (1 red, 2 green, 5 blue, 10 gold, 25 pink).</summary>
    public int? GemValue { get; set; }
    /// <summary>Taken out of the area (the record stays in place, so no other object's number changes).</summary>
    public bool Removed { get; set; }
    /// <summary>A moved object takes the places its own data keeps along (its home, where it comes back to life, and its
    /// path): set when a new ground places a level's creatures, people and props afresh.</summary>
    public bool? PlacesFollow { get; set; }

    internal YotdObjectChange Copy() => (YotdObjectChange)MemberwiseClone();

    [JsonIgnore] public bool IsEmpty => Position is null && Heading is null && GemValue is null && !Removed;
}

/// <summary>An object added to an area: a copy of a placed object (its record and its own data) at a new place and heading.
/// The copied object is one of this area's own (<see cref="FromLevel"/> and <see cref="FromArea"/> null), or one placed in
/// another area of this level or of another level; it can be added only when this area can draw it (the area registers a
/// model for its class) and this level's code runs it (the level places that class itself). <see cref="Id"/> is unique within
/// the area and never reused.</summary>
public sealed class YotdAddedObject
{
    public int Id { get; set; }
    /// <summary>The level of the object copied (null: this level).</summary>
    public int? FromLevel { get; set; }
    /// <summary>The area of the object copied (null: this area; 0 the main area, 1-4 a sub-area).</summary>
    public int? FromArea { get; set; }
    /// <summary>Index of the placed object copied (release numbering of its area).</summary>
    public int Source { get; set; }
    public Vector3f Position { get; set; }
    public int Heading { get; set; }
    /// <summary>Gem value for a copied gem or gem holder; null keeps the source's.</summary>
    public int? GemValue { get; set; }

    [JsonIgnore] public bool Copied => FromLevel is null && FromArea is null;
    /// <summary>Set only by <see cref="YearOfTheDragonForeignWriter"/> for an object of another game: the copy's record is
    /// changed so (its own class, scenery fields); the writer then skips the check that the area draws the copied kind.</summary>
    [JsonIgnore] public YotdRecordPatch? Patch { get; set; }
}

/// <summary>Where Spyro starts in the level's main area (editor units, heading byte): the object file's header, which the
/// game uses when the level is entered from its homeworld or a new game.</summary>
public sealed class YotdStartChange
{
    public Vector3f Position { get; set; }
    public int Heading { get; set; }
}

/// <summary>One area's edits: changed placed objects, added copies and (main area only) Spyro's start.</summary>
public sealed class YotdAreaEdits
{
    public int Level { get; set; }
    /// <summary>0: the main area; 1-4: a sub-area.</summary>
    public int Area { get; set; }
    /// <summary>The area's name when the edits were saved (for people reading the file; <see cref="Level"/> and
    /// <see cref="Area"/> decide).</summary>
    public string AreaName { get; set; } = "";
    public List<YotdObjectChange> Objects { get; set; } = [];
    public List<YotdAddedObject> Added { get; set; } = [];
    public YotdStartChange? Start { get; set; }
    private List<YotdForeignObject> _foreign = [];
    /// <summary>Objects of Spyro the Dragon and Spyro 2 put into the area (<see cref="YearOfTheDragonForeign"/>; saved as
    /// "foreign", left out of the file while there are none).</summary>
    [JsonIgnore] public List<YotdForeignObject> Foreign { get => _foreign; set => _foreign = value ?? []; }
    [JsonPropertyName("foreign")] public List<YotdForeignObject>? ForeignSaved { get => _foreign.Count == 0 ? null : _foreign; set => _foreign = value ?? []; }

    /// <summary>A whole new ground in place of the main area's own (Create › Random Level Here; main area only).</summary>
    public YotdNewGround? NewGround { get; set; }

    /// <summary>The level's fly-in (main area only; <see cref="YearOfTheDragonFlyIn"/>): true asks for it; null (left out of
    /// the file) none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? FlyIn { get; set; }

    [JsonIgnore] public bool IsEmpty => Start is null && Added.Count == 0 && Foreign.Count == 0 && NewGround is null && FlyIn is null && Objects.All(o => o.IsEmpty);

    /// <summary>The change record of a placed object (created when missing).</summary>
    public YotdObjectChange Change(int index)
    {
        if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
        var change = Objects.FirstOrDefault(o => o.Index == index);
        if (change is null) { change = new YotdObjectChange { Index = index }; Objects.Add(change); Objects.Sort((a, b) => a.Index.CompareTo(b.Index)); }
        return change;
    }

    /// <summary>The change of a placed object, or null when it is unchanged.</summary>
    public YotdObjectChange? Find(int index) => Objects.FirstOrDefault(o => o.Index == index && !o.IsEmpty);

    public void Move(int index, Vector3f position) => Change(index).Position = position;
    public void Turn(int index, int heading) => Change(index).Heading = YotdEdits.CheckHeading(heading);
    public void SetGemValue(int index, int value) => Change(index).GemValue = YotdEdits.CheckGemValue(value);
    public void Remove(int index) => Change(index).Removed = true;

    /// <summary>Puts a placed object back as the release has it (drops every change to it).</summary>
    public void Restore(int index) => Objects.RemoveAll(o => o.Index == index);

    /// <summary>Adds a copy of a placed object (of this area, or of <paramref name="fromLevel"/>'s area
    /// <paramref name="fromArea"/>) and returns it.</summary>
    public YotdAddedObject Add(int source, Vector3f position, int heading, int? gemValue = null, int? fromLevel = null, int? fromArea = null)
    {
        if (source < 0) throw new ArgumentOutOfRangeException(nameof(source));
        if (fromLevel == Level && (fromArea ?? Area) == Area) { fromLevel = null; fromArea = null; }
        if (fromLevel is null && fromArea == Area) fromArea = null;
        var added = new YotdAddedObject
        {
            Id = Added.Count == 0 ? 1 : Added.Max(a => a.Id) + 1, Source = source, Position = position, FromLevel = fromLevel, FromArea = fromArea,
            Heading = YotdEdits.CheckHeading(heading), GemValue = gemValue is { } v ? YotdEdits.CheckGemValue(v) : null,
        };
        Added.Add(added);
        return added;
    }

    public YotdAddedObject AddedObject(int id) => Added.FirstOrDefault(a => a.Id == id) ?? throw new ArgumentException($"No added object {id}.", nameof(id));
    public void MoveAdded(int id, Vector3f position) => AddedObject(id).Position = position;
    public void TurnAdded(int id, int heading) => AddedObject(id).Heading = YotdEdits.CheckHeading(heading);
    public void SetAddedGemValue(int id, int value) => AddedObject(id).GemValue = YotdEdits.CheckGemValue(value);
    public bool RemoveAdded(int id) => Added.RemoveAll(a => a.Id == id) > 0;

    public void SetStart(Vector3f position, int heading)
    {
        if (Area != 0) throw new InvalidOperationException("Only a level's main area has a start the editor can move.");
        Start = new YotdStartChange { Position = position, Heading = YotdEdits.CheckHeading(heading) };
    }
    public void ResetStart() => Start = null;

    /// <summary>Drops empty change records (kept tidy before saving).</summary>
    public void Tidy() => Objects.RemoveAll(o => o.IsEmpty);

    public YotdAreaEdits Clone() => YotdEdits.FromJson(new YotdEdits { Areas = [this] }.ToJson()).Areas[0];
}

/// <summary>All Year of the Dragon areas' edits, as stored in one JSON file (<see cref="FileName"/>; the editor keeps it in
/// the project under _local/yotd/). Missing areas are unedited.</summary>
public sealed class YotdEdits
{
    public const string FileName = "yotd-edits.json";

    /// <summary>Where the editor keeps the edits in a project: _local/yotd/yotd-edits.json.</summary>
    public static string WorkspacePath(string workspaceRoot) => Path.Combine(workspaceRoot, "_local", "yotd", FileName);
    public const int CurrentVersion = 1;
    public static readonly int[] GemValues = [1, 2, 5, 10, 25];

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public int Version { get; set; } = CurrentVersion;
    public string Game { get; set; } = "Spyro: Year of the Dragon (USA, Rev 1)";
    public List<YotdAreaEdits> Areas { get; set; } = [];
    /// <summary>The levels' songs and skies (Look › Music, Look › Sky; <see cref="YotdLevelLook"/>).</summary>
    public List<YotdLevelLook> Looks { get; set; } = [];
    /// <summary>The user's other discs Create BIN copies songs from (set by the editor before a build; never saved).</summary>
    [JsonIgnore] public YotdOtherDiscs? Discs { get; set; }
    /// <summary>The extra homeworld and its two levels (<see cref="YearOfTheDragonNewWorld"/>), or null.</summary>
    public YotdNewWorldPlan? NewWorld { get; set; }
    /// <summary>The whole game is played as Hunter (<see cref="YearOfTheDragonHunter"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool PlayAsHunter { get; set; }
    /// <summary>The whole game is played as Ripto (<see cref="Ripto.RiptoModel"/>, from the user's Spyro 2 disc).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool PlayAsRipto { get; set; }
    /// <summary>The two above as one choice.</summary>
    [JsonIgnore] public Hunter.PlayAs PlayAs
    {
        get => PlayAsRipto ? Hunter.PlayAs.Ripto : PlayAsHunter ? Hunter.PlayAs.Hunter : Hunter.PlayAs.Spyro;
        set => (PlayAsHunter, PlayAsRipto) = (value == Hunter.PlayAs.Hunter, value == Hunter.PlayAs.Ripto);
    }

    [JsonIgnore] public bool IsEmpty => Areas.All(a => a.IsEmpty) && Looks.All(l => l.IsEmpty) && NewWorld is null && PlayAs == Hunter.PlayAs.Spyro;

    /// <summary>A level's look edits (created when missing).</summary>
    public YotdLevelLook Look(YearOfTheDragonLevel level)
    {
        var look = Looks.FirstOrDefault(l => l.Level == level.Index);
        if (look is null) { look = new YotdLevelLook { Level = level.Index, LevelName = level.Name }; Looks.Add(look); Looks.Sort((a, b) => a.Level.CompareTo(b.Level)); }
        return look;
    }

    /// <summary>A level's look edits, or null when it has none.</summary>
    public YotdLevelLook? LookOf(int level) => Looks.FirstOrDefault(l => l.Level == level && !l.IsEmpty);

    /// <summary>Drops empty look records.</summary>
    public void TidyLooks() => Looks.RemoveAll(l => l.IsEmpty);

    /// <summary>The edits of an area (created when missing).</summary>
    public YotdAreaEdits For(YearOfTheDragonArea area)
    {
        var edits = Areas.FirstOrDefault(a => a.Level == area.Level.Index && a.Area == area.Number);
        if (edits is null)
        {
            edits = new YotdAreaEdits { Level = area.Level.Index, Area = area.Number, AreaName = area.Name };
            Areas.Add(edits);
            Areas.Sort((a, b) => a.Level != b.Level ? a.Level.CompareTo(b.Level) : a.Area.CompareTo(b.Area));
        }
        return edits;
    }

    /// <summary>The edits of an area, or null when it has none.</summary>
    public YotdAreaEdits? Find(int level, int area) => Areas.FirstOrDefault(a => a.Level == level && a.Area == area && !a.IsEmpty);

    /// <summary>The edited areas of a level (main area first).</summary>
    public IReadOnlyList<YotdAreaEdits> OfLevel(int level) => [.. Areas.Where(a => a.Level == level && !a.IsEmpty).OrderBy(a => a.Area)];

    /// <summary>Reads the edits file (an empty set when the file does not exist). Throws <see cref="InvalidDataException"/>
    /// when it cannot be read as Year of the Dragon edits.</summary>
    public static YotdEdits Read(string path)
    {
        if (!File.Exists(path)) return new YotdEdits();
        YotdEdits? edits;
        try { edits = JsonSerializer.Deserialize<YotdEdits>(File.ReadAllText(path), Json); }
        catch (JsonException e) { throw new InvalidDataException($"The Year of the Dragon edits file {Path.GetFileName(path)} is damaged: {e.Message}", e); }
        if (edits is null || edits.Areas is null) throw new InvalidDataException($"The Year of the Dragon edits file {Path.GetFileName(path)} is empty.");
        if (edits.Version > CurrentVersion) throw new InvalidDataException($"The Year of the Dragon edits file {Path.GetFileName(path)} was saved by a newer editor.");
        foreach (var area in edits.Areas)
        {
            if (area.Level is < 0 or >= YearOfTheDragonLevels.Count) throw new InvalidDataException($"The Year of the Dragon edits file names level {area.Level}, which the game does not have.");
            var level = YearOfTheDragonLevels.All[area.Level];
            if (area.Area < 0 || area.Area > YearOfTheDragonAreas.SubAreaCount(level)) throw new InvalidDataException($"The Year of the Dragon edits file names area {area.Area} of {level.Name}, which the game does not have.");
            area.Objects ??= []; area.Added ??= [];
            UpgradeBonusEggs(area);
            if (string.IsNullOrEmpty(area.AreaName)) area.AreaName = new YearOfTheDragonArea(level, area.Area).Name;
        }
        if (edits.Areas.GroupBy(a => (a.Level, a.Area)).Any(g => g.Count() > 1)) throw new InvalidDataException("The Year of the Dragon edits file lists an area twice.");
        edits.Looks ??= [];
        foreach (var look in edits.Looks)
            if (look.Level is < 0 or >= YearOfTheDragonLevels.Count) throw new InvalidDataException($"The Year of the Dragon edits file gives a song or sky to level {look.Level}, which the game does not have.");
        if (edits.Looks.GroupBy(l => l.Level).Any(g => g.Count() > 1)) throw new InvalidDataException("The Year of the Dragon edits file lists a level's look twice.");
        return edits;
    }

    /// <summary>Writes the edits (empty change records dropped) through a temporary file, so a failed write never leaves a
    /// half-written file.</summary>
    public void Write(string path)
    {
        foreach (var area in Areas) area.Tidy();
        Areas.RemoveAll(a => a.IsEmpty);
        TidyLooks();
        string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = path + ".tmp";
        File.WriteAllText(temp, ToJson());
        File.Move(temp, path, overwrite: true);
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static YotdEdits FromJson(string json)
    {
        var edits = JsonSerializer.Deserialize<YotdEdits>(json, Json) ?? throw new InvalidDataException("The Year of the Dragon edits are empty.");
        foreach (var area in edits.Areas) UpgradeBonusEggs(area);
        return edits;
    }

    // The old generator always stored the replaced object's position. Only undo
    // an unambiguous, exact swap. Never resurrect nearby hand-deleted objects.
    private static void UpgradeBonusEggs(YotdAreaEdits area)
    {
        foreach (var o in area.Foreign)
        {
            if (o.GemValue == null || YearOfTheDragonForeign.Find(o.Kind) is not { } kind ||
                !Universal.CrossoverBonus.IsBonus(kind) || !Universal.CrossoverBonus.IsEgg(kind.SourceClass)) continue;
            var matches = area.Objects.Where(r => r.Removed && r.Position == o.Position).Take(2).ToList();
            if (matches.Count == 1)
            {
                matches[0].Removed = false;
                matches[0].GemValue = o.GemValue;
                o.Random = true;
            }
            o.GemValue = null;
        }
    }

    internal static int CheckHeading(int heading) =>
        heading is >= 0 and <= 255 ? heading : throw new ArgumentOutOfRangeException(nameof(heading), "A heading is 0-255.");

    internal static int CheckGemValue(int value) =>
        Array.IndexOf(GemValues, value) >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), "A gem value is 1, 2, 5, 10 or 25.");
}
