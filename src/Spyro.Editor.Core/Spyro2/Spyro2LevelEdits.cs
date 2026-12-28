using System.Text.Json;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What changes about one object the level places, keyed by its index in the release's object list (the
/// index the reader gives, <see cref="Spyro2Object.Index"/>; the writer never renumbers objects, so the key stays valid
/// after any edit). Null fields keep the release's value.</summary>
public sealed class Spyro2ObjectChange
{
    public int Index { get; set; }
    /// <summary>New position in editor units (the game's world units / 16).</summary>
    public Vector3f? Position { get; set; }
    /// <summary>New heading byte (0 = +x, 64 = +y, 0-255).</summary>
    public int? Heading { get; set; }
    /// <summary>New gem value for a gem or gem holder (1 red, 2 green, 5 blue, 10 gold, 25 pink).</summary>
    public int? GemValue { get; set; }
    /// <summary>Taken out of the level (the record stays in place, dead, so no other object's number changes).</summary>
    public bool Removed { get; set; }
    /// <summary>With <see cref="Position"/>: the places the object keeps in its own data (a creature's home and path,
    /// <see cref="Spyro2ScatterPlaces"/>) move with it, so it lives at its new place (Random objects sets it).</summary>
    public bool? PlacesFollow { get; set; }

    [JsonIgnore] public bool IsEmpty => Position is null && Heading is null && GemValue is null && !Removed;
}

/// <summary>An object added to a level: a copy of one of the level's own placed objects (same class, same record and
/// its own data copied) at a new place and heading. <see cref="Id"/> is unique within the level and never reused, so
/// the editor can keep referring to it; added objects keep their order and follow the level's placed objects.</summary>
public sealed class Spyro2AddedObject
{
    public int Id { get; set; }
    /// <summary>Index of the placed object copied (release numbering).</summary>
    public int Source { get; set; }
    public Vector3f Position { get; set; }
    public int Heading { get; set; }
    /// <summary>Gem value for a copied gem or gem holder; null keeps the source's.</summary>
    public int? GemValue { get; set; }
}

/// <summary>Where Spyro starts in the level (editor units, heading byte). The game uses it when the level is entered
/// through its portal or a new game; returning to a homeworld from one of its levels places him by that level's portal
/// instead (positions the game's code keeps per level).</summary>
public sealed class Spyro2StartChange
{
    public Vector3f Position { get; set; }
    public int Heading { get; set; }
}

/// <summary>One Spyro 2 level's edits: changed placed objects, added copies and Spyro's start. Keyed by the level's
/// index in the game's order (<see cref="Spyro2Level.Index"/>).</summary>
public sealed class Spyro2LevelEdits
{
    public int Level { get; set; }
    /// <summary>The level's name when the edits were saved (for people reading the file; <see cref="Level"/> decides).</summary>
    public string LevelName { get; set; } = "";
    public List<Spyro2ObjectChange> Objects { get; set; } = [];
    public List<Spyro2AddedObject> Added { get; set; } = [];
    public Spyro2StartChange? Start { get; set; }
    /// <summary>The level's name, song and sky (the Look tab; <see cref="Spyro2LookEdits"/>).</summary>
    public Spyro2LookEdits? Look { get; set; }

    /// <summary>The level's ground edits (<see cref="Spyro2TerrainEdits"/>; null: none).</summary>
    public Spyro2TerrainEdits? Terrain { get; set; }

    /// <summary>Objects brought from other levels (<see cref="Spyro2ObjectImport"/>); null when there are none.</summary>
    public Spyro2ImportEdits? Imported { get; set; }

    /// <summary>The level's whole ground replaced by another (<see cref="Spyro2TerrainCompiler"/>); null: its own.</summary>
    public Spyro2NewGround? NewGround { get; set; }
    /// <summary>Objects from Spyro the Dragon (<see cref="Spyro2Spyro1Import"/>); null when there are none.</summary>
    public Spyro2Spyro1Edits? FromSpyro1 { get; set; }
    /// <summary>The new objectives of a level made anew (<see cref="Spyro2Tasks"/>); null when there are none.</summary>
    public List<Spyro2LevelTask>? Tasks { get; set; }

    [JsonIgnore] public bool IsEmpty => Start is null && Added.Count == 0 && Objects.All(o => o.IsEmpty) && (Look is null || Look.IsEmpty) && (Terrain is null || Terrain.IsEmpty) && (Imported?.IsEmpty ?? true) && (NewGround?.IsEmpty ?? true) && (FromSpyro1?.IsEmpty ?? true) && (Tasks is null || Tasks.Count == 0);

    /// <summary>The change record of a placed object (created when missing).</summary>
    public Spyro2ObjectChange Change(int index)
    {
        if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
        var change = Objects.FirstOrDefault(o => o.Index == index);
        if (change is null) { change = new Spyro2ObjectChange { Index = index }; Objects.Add(change); Objects.Sort((a, b) => a.Index.CompareTo(b.Index)); }
        return change;
    }

    /// <summary>The change of a placed object, or null when it is unchanged.</summary>
    public Spyro2ObjectChange? Find(int index) => Objects.FirstOrDefault(o => o.Index == index && !o.IsEmpty);

    public void Move(int index, Vector3f position) => Change(index).Position = position;
    public void Turn(int index, int heading) => Change(index).Heading = Spyro2Edits.CheckHeading(heading);
    public void SetGemValue(int index, int value) => Change(index).GemValue = Spyro2Edits.CheckGemValue(value);
    public void Remove(int index) => Change(index).Removed = true;

    /// <summary>Puts a placed object back as the release has it (drops every change to it).</summary>
    public void Restore(int index) => Objects.RemoveAll(o => o.Index == index);

    /// <summary>Adds a copy of placed object <paramref name="source"/> (release numbering) and returns it.</summary>
    public Spyro2AddedObject Add(int source, Vector3f position, int heading, int? gemValue = null)
    {
        if (source < 0) throw new ArgumentOutOfRangeException(nameof(source));
        var added = new Spyro2AddedObject
        {
            Id = Added.Count == 0 ? 1 : Added.Max(a => a.Id) + 1, Source = source, Position = position,
            Heading = Spyro2Edits.CheckHeading(heading), GemValue = gemValue is { } v ? Spyro2Edits.CheckGemValue(v) : null,
        };
        Added.Add(added);
        return added;
    }

    public Spyro2AddedObject AddedObject(int id) => Added.FirstOrDefault(a => a.Id == id) ?? throw new ArgumentException($"No added object {id}.", nameof(id));
    public void MoveAdded(int id, Vector3f position) => AddedObject(id).Position = position;
    public void TurnAdded(int id, int heading) => AddedObject(id).Heading = Spyro2Edits.CheckHeading(heading);
    public void SetAddedGemValue(int id, int value) => AddedObject(id).GemValue = Spyro2Edits.CheckGemValue(value);
    public bool RemoveAdded(int id) => Added.RemoveAll(a => a.Id == id) > 0;

    public void SetStart(Vector3f position, int heading) => Start = new Spyro2StartChange { Position = position, Heading = Spyro2Edits.CheckHeading(heading) };
    public void ResetStart() => Start = null;

    /// <summary>Drops empty change records (kept tidy before saving).</summary>
    public void Tidy() { Objects.RemoveAll(o => o.IsEmpty); if (Look is { IsEmpty: true }) Look = null; if (Terrain is { IsEmpty: true }) Terrain = null; if (Imported is { IsEmpty: true }) Imported = null; if (NewGround is { IsEmpty: true }) NewGround = null; if (FromSpyro1 is { IsEmpty: true }) FromSpyro1 = null; if (Tasks is { Count: 0 }) Tasks = null; }
}

/// <summary>All Spyro 2 levels' edits, as stored in one JSON file (<see cref="FileName"/>; the editor keeps it in the
/// workspace under _local/spyro2/). Missing levels are unedited.</summary>
public sealed class Spyro2Edits
{
    public const string FileName = "spyro2-edits.json";

    /// <summary>Where the editor keeps the edits in a workspace: _local/spyro2/spyro2-edits.json.</summary>
    public static string WorkspacePath(string workspaceRoot) => Path.Combine(workspaceRoot, "_local", "spyro2", FileName);
    public const int CurrentVersion = 1;
    public static readonly int[] GemValues = [1, 2, 5, 10, 25];

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public int Version { get; set; } = CurrentVersion;
    public string Game { get; set; } = "Spyro 2: Ripto's Rage! (USA)";
    public List<Spyro2LevelEdits> Levels { get; set; } = [];
    /// <summary>Changes to the whole game (the Game tab; <see cref="Spyro2GameEdits"/>).</summary>
    public Spyro2GameEdits? WholeGame { get; set; }
    /// <summary>The extra homeworld and its two levels (<see cref="Spyro2NewWorld"/>), or null.</summary>
    public Spyro2NewWorldPlan? NewWorld { get; set; }

    [JsonIgnore] public bool IsEmpty => Levels.All(l => l.IsEmpty) && (WholeGame is null || WholeGame.IsEmpty) && NewWorld is null;

    /// <summary>The edits of a level (created when missing).</summary>
    public Spyro2LevelEdits For(Spyro2Level level)
    {
        var edits = Levels.FirstOrDefault(l => l.Level == level.Index);
        if (edits is null) { edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name }; Levels.Add(edits); Levels.Sort((a, b) => a.Level.CompareTo(b.Level)); }
        return edits;
    }

    /// <summary>The edits of a level, or null when it has none.</summary>
    public Spyro2LevelEdits? Find(int level) => Levels.FirstOrDefault(l => l.Level == level && !l.IsEmpty);

    /// <summary>The level of that index: one of the game's 29, or a place of the extra homeworld (<see cref="NewWorld"/>).</summary>
    public Spyro2Level LevelOf(int index) => Spyro2NewWorld.LevelOf(index, NewWorld);

    /// <summary>Reads the edits file (an empty set when the file does not exist). Throws <see cref="InvalidDataException"/>
    /// when it cannot be read as Spyro 2 edits.</summary>
    public static Spyro2Edits Read(string path)
    {
        if (!File.Exists(path)) return new Spyro2Edits();
        Spyro2Edits? edits;
        try { edits = JsonSerializer.Deserialize<Spyro2Edits>(File.ReadAllText(path), Json); }
        catch (JsonException e) { throw new InvalidDataException($"The Spyro 2 edits file {Path.GetFileName(path)} is damaged: {e.Message}", e); }
        if (edits is null || edits.Levels is null) throw new InvalidDataException($"The Spyro 2 edits file {Path.GetFileName(path)} is empty.");
        if (edits.Version > CurrentVersion) throw new InvalidDataException($"The Spyro 2 edits file {Path.GetFileName(path)} was saved by a newer editor.");
        foreach (var level in edits.Levels)
        {
            // (29-31: the extra homeworld's places, Spyro2NewWorld.)
            if (level.Level is < 0 || level.Level >= Spyro2Levels.Count && !Spyro2NewWorld.IsPlace(level.Level)) throw new InvalidDataException($"The Spyro 2 edits file names level {level.Level}, which the game does not have.");
            level.Objects ??= []; level.Added ??= [];
            UpgradeBonusEggs(level);
            if (string.IsNullOrEmpty(level.LevelName)) level.LevelName = Spyro2NewWorld.FindLevel(level.Level, edits.NewWorld)?.Name ?? $"Level {level.Level}";
        }
        if (edits.Levels.GroupBy(l => l.Level).Any(g => g.Count() > 1)) throw new InvalidDataException($"The Spyro 2 edits file lists a level twice.");
        return edits;
    }

    /// <summary>Writes the edits (empty change records dropped) through a temporary file, so a failed write never leaves a
    /// half-written file.</summary>
    public void Write(string path)
    {
        foreach (var level in Levels) level.Tidy();
        Levels.RemoveAll(l => l.IsEmpty);
        if (WholeGame is { IsEmpty: true }) WholeGame = null;
        string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = path + ".tmp";
        File.WriteAllText(temp, ToJson());
        File.Move(temp, path, overwrite: true);
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static Spyro2Edits FromJson(string json)
    {
        var edits = JsonSerializer.Deserialize<Spyro2Edits>(json, Json) ?? throw new InvalidDataException("The Spyro 2 edits are empty.");
        foreach (var level in edits.Levels) UpgradeBonusEggs(level);
        return edits;
    }

    // Earlier previews used a reskinned gem. Keep the level's original treasure row
    // and move the optional credit to the imported object's separate save bit.
    private static void UpgradeBonusEggs(Spyro2LevelEdits level)
    {
        if (level.FromSpyro1 == null) return;
        foreach (var o in level.FromSpyro1.Objects)
        {
            if (!Universal.CrossoverBonus.IsEgg(o.Class) || o.GemValue == null) continue;
            if (o.Random == true && o.Replaces is int old && level.Find(old) is { Removed: true } row)
                row.Removed = false;
            o.Replaces = null;
            o.GemValue = null;
        }
    }

    internal static int CheckHeading(int heading) =>
        heading is >= 0 and <= 255 ? heading : throw new ArgumentOutOfRangeException(nameof(heading), "A heading is 0-255.");

    internal static int CheckGemValue(int value) =>
        Array.IndexOf(GemValues, value) >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), "A gem value is 1, 2, 5, 10 or 25.");
}
