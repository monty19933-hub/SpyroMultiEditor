using System.Text.Json.Serialization;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>An object of Spyro the Dragon put into a Spyro 2 level: Spyro the Dragon's class
/// <see cref="Class"/>, with the model that level <see cref="SourceLevel"/> (Spyro the Dragon's level key, as its level
/// catalog names it: "stonehill"; empty for a model every level shares, as the gems') registers for it, at a place and
/// heading in the Spyro 2 level. In the game it does the job of the nearest Spyro 2 kind
/// (<see cref="Spyro2Spyro1Catalog"/>): a gem is a Spyro 2 gem of <see cref="GemValue"/> (null: the value of its own
/// colour), a basket a Spyro 2 basket, and so on. <see cref="Id"/> is unique within the level and never reused.</summary>
public sealed class Spyro2Spyro1Object
{
    public int Id { get; set; }
    public int Class { get; set; }
    public string SourceLevel { get; set; } = "";
    public Vector3f Position { get; set; }
    public int Heading { get; set; }
    /// <summary>Gem value of a gem or gem holder (1, 2, 5, 10, 25); null: a gem's own colour, a holder's usual gems.</summary>
    public int? GemValue { get; set; }
    /// <summary>Optional message for a Japanese sign. Null selects a hint for the level.</summary>
    public string? SignText { get; set; }
    /// <summary>Placed by Random objects with both games (<see cref="Spyro2Scatter"/>): its next arrangement takes it out
    /// again. Null: put there by the user.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Random { get; set; }
    /// <summary>The level's own gem or gem holder (release numbering) it stands in for, with the same gems: Random
    /// objects took that one out, so the level's gems still add up. Null: none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Replaces { get; set; }
    /// <summary>It takes over the number of the object it replaces (2026-12-23), as the game remembers what was taken only among a level's
    /// first 255; null: numbered after the level's own (projects made before keep their numbers, so their saved games stay right).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? InPlace { get; set; }
    /// <summary>An objective counted in the Guidebook (<see cref="Spyro2Objectives"/>): a dragon to free (<see cref="Class"/>
    /// the dragon statue's) or a Year of the Dragon egg (<see cref="Class"/> <see cref="Spyro2Objectives.EggId"/>). Null:
    /// an ordinary object.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Objective { get; set; }
    /// <summary>A spring chest's gem as the level is built (never saved): the gems that chest holds.</summary>
    [JsonIgnore]
    internal int? SpringValue { get; set; }
}

/// <summary>A Spyro 2 level's objects from Spyro the Dragon (hung off <see cref="Spyro2LevelEdits.FromSpyro1"/>; saved in
/// spyro2-edits.json as "fromSpyro1": {"objects": [...]}). They follow the level's placed objects, its copies and the
/// objects brought from other Spyro 2 levels, in this order.</summary>
public sealed class Spyro2Spyro1Edits
{
    private List<Spyro2Spyro1Object> _objects = [];
    public List<Spyro2Spyro1Object> Objects { get => _objects; set => _objects = value ?? []; }

    [JsonIgnore] public bool IsEmpty => Objects.Count == 0;

    /// <summary>Adds Spyro the Dragon's class <paramref name="cls"/> (its model from <paramref name="sourceLevel"/>;
    /// empty for a shared model) and returns it.</summary>
    public Spyro2Spyro1Object Add(int cls, string sourceLevel, Vector3f position, int heading, int? gemValue = null)
    {
        if (cls is <= 0 or >= 0x200) throw new ArgumentOutOfRangeException(nameof(cls), "A Spyro the Dragon class is 1-511.");
        var added = new Spyro2Spyro1Object
        {
            Id = Objects.Count == 0 ? 1 : Objects.Max(o => o.Id) + 1, Class = cls, SourceLevel = sourceLevel ?? "",
            Position = position, Heading = Spyro2Edits.CheckHeading(heading), GemValue = gemValue is { } v ? Spyro2Edits.CheckGemValue(v) : null,
        };
        Objects.Add(added);
        return added;
    }

    public Spyro2Spyro1Object Find(int id) => Objects.FirstOrDefault(o => o.Id == id) ?? throw new ArgumentException($"No object {id} from Spyro the Dragon.", nameof(id));
    public void Move(int id, Vector3f position) => Find(id).Position = position;
    public void Turn(int id, int heading) => Find(id).Heading = Spyro2Edits.CheckHeading(heading);
    public void SetGemValue(int id, int value) => Find(id).GemValue = Spyro2Edits.CheckGemValue(value);
    public bool Remove(int id) => Objects.RemoveAll(o => o.Id == id) > 0;
}
