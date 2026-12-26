using System.Text.Json.Serialization;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>An object added to a level from another Spyro 2 level: a copy of object <see cref="SourceIndex"/> (release
/// numbering) of level <see cref="SourceLevel"/> (game order), at a new place and heading. Its model, pictures,
/// sounds, settings and, when the level it goes to has no code for it, its behaviour travel with it
/// (<see cref="Spyro2ObjectImport"/>). <see cref="Id"/> is unique within the level it goes to and never reused.</summary>
public sealed class Spyro2ImportedObject
{
    public int Id { get; set; }
    public int SourceLevel { get; set; }
    public int SourceIndex { get; set; }
    public Vector3f Position { get; set; }
    public int Heading { get; set; }
    /// <summary>Gem value for a gem or gem holder; null keeps the source's.</summary>
    public int? GemValue { get; set; }
    /// <summary>Words of the copy's own data to set (word index to value): a power-up gate's power, time and enemies
    /// (<see cref="Powers.Spyro2Powers"/>); null keeps the source's.</summary>
    public Dictionary<int, int>? OwnWords { get; set; }
    /// <summary>A power shrine: the power it gives for good and what it asks for first (<see cref="Powers.Spyro2Powers"/>).</summary>
    public Powers.PowerShrine? Shrine { get; set; }
}

/// <summary>A level's objects brought from other levels (hung off <see cref="Spyro2LevelEdits.Imported"/>). They follow
/// the level's placed objects and its copies, in this order.</summary>
public sealed class Spyro2ImportEdits
{
    private List<Spyro2ImportedObject> _objects = [];
    /// <summary>The brought objects (an edits file saying null reads as none).</summary>
    public List<Spyro2ImportedObject> Objects { get => _objects; set => _objects = value ?? []; }

    [JsonIgnore] public bool IsEmpty => Objects.Count == 0;

    /// <summary>Adds a copy of object <paramref name="sourceIndex"/> of <paramref name="source"/> and returns it.</summary>
    public Spyro2ImportedObject Add(Spyro2Level source, int sourceIndex, Vector3f position, int heading, int? gemValue = null)
    {
        if (sourceIndex < 0) throw new ArgumentOutOfRangeException(nameof(sourceIndex));
        var added = new Spyro2ImportedObject
        {
            Id = Objects.Count == 0 ? 1 : Objects.Max(o => o.Id) + 1, SourceLevel = source.Index, SourceIndex = sourceIndex,
            Position = position, Heading = Spyro2Edits.CheckHeading(heading), GemValue = gemValue is { } v ? Spyro2Edits.CheckGemValue(v) : null,
        };
        Objects.Add(added);
        return added;
    }

    public Spyro2ImportedObject Find(int id) => Objects.FirstOrDefault(o => o.Id == id) ?? throw new ArgumentException($"No object {id} brought from another level.", nameof(id));
    public void Move(int id, Vector3f position) => Find(id).Position = position;
    public void Turn(int id, int heading) => Find(id).Heading = Spyro2Edits.CheckHeading(heading);
    public void SetGemValue(int id, int value) => Find(id).GemValue = Spyro2Edits.CheckGemValue(value);
    /// <summary>The objects added by hand that <paramref name="stops"/> (what Create BIN stopped with) names as what can't be
    /// in the level, each with why (<paramref name="refusal"/>, <see cref="Spyro2ObjectImport.Refusal"/>, asked once for each
    /// kind of object). A power-up, its metal box and a placed reward are the game's own and are not asked about.</summary>
    public List<(Spyro2ImportedObject Object, string Why)> Refused(IReadOnlyCollection<string> stops, Func<Spyro2ImportedObject, string?> refusal)
    {
        var asked = new Dictionary<(int, int), string?>();
        List<(Spyro2ImportedObject, string)> refused = [];
        foreach (var o in Objects.Where(o => o.OwnWords is null && o.Shrine is null && !Powers.Spyro2Powers.IsMetalBox(o)))
        {
            if (!asked.TryGetValue((o.SourceLevel, o.SourceIndex), out var why)) asked[(o.SourceLevel, o.SourceIndex)] = why = refusal(o);
            if (why is not null && stops.Any(s => s.Contains(why, StringComparison.Ordinal))) refused.Add((o, why));
        }
        return refused;
    }
    public bool Remove(int id) => Objects.RemoveAll(o => o.Id == id) > 0;
}
