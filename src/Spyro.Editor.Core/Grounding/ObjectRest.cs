using System.Text.Json;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Grounding;

/// <summary>Which game's numbering a class is in.</summary>
public enum RestGame { Spyro1, Spyro2, Yotd }

/// <summary>A class as its own game stands it: its resting height over the floor (editor units), whether its copies
/// agree on one (<see cref="Free"/>: they do not, or it has no model: fliers, swimmers, things on walls or on other
/// objects, unseen helpers), its model's reach and how many copies were measured, and the levels whose copies stand at
/// another height (Year of the Dragon and Spyro 2 number some classes per level).</summary>
public sealed record RestClass(float Rest, bool Free, ModelExtent? Model, int Copies, IReadOnlyDictionary<string, float> Levels)
{
    /// <summary>How many levels (areas) its copies were measured in.</summary>
    public int Places { get; init; } = 1;

    /// <summary>Its game keeps it hovering over the floor in at least <see cref="ObjectRest.HoverPlaces"/> levels: a
    /// hover seen in fewer may be its standing on something there (a raft, a platform) and is not copied, but for those known
    /// to fly (<see cref="Flies"/>).</summary>
    public bool Hovers => Model is { } m && Clearance > ObjectGrounding.Tolerance(m.Height) && (Flies || Places >= ObjectRest.HoverPlaces);

    /// <summary>It has wings and is in the air wherever its game has it, though that is in one or two levels only.</summary>
    public bool Flies { get; init; }

    /// <summary>How high its game keeps the model's lowest point over the floor (0 for what stands on it; more for what
    /// hovers: gems a little, keys and fairies more).</summary>
    public float Clearance => Model is { } m ? Rest + m.Bottom : 0;
}

/// <summary>The three games' own resting heights, measured in every level of each (the median height of a class's
/// copies over the floor under them; data/object-rest.json, shipped with the editor). For a class not measured an
/// object stands with its model's lowest point on the floor.</summary>
public static class ObjectRest
{
    /// <summary>The size assumed for an object whose model is not known.</summary>
    public static readonly ModelExtent Unknown = new(0, 24, 12);

    /// <summary>The fewest levels a class must hover in for its hover to be copied (<see cref="RestClass.Hovers"/>).</summary>
    public const int HoverPlaces = 3;

    /// <summary>Who flies though seen in one or two levels only (looked at in the game, 2026-12-23): Year of the Dragon's
    /// mosquitoes (Spooky Swamp), Gabrielle the ice fairy (Frozen Altars) and the fairies of Charmed Ridge. Stood on their feet
    /// they knelt on the floor of a new ground.</summary>
    private static readonly HashSet<(RestGame, int)> Fliers = [(RestGame.Yotd, 0x015), (RestGame.Yotd, 0x181), (RestGame.Yotd, 0x184)];

    private static readonly Lazy<Dictionary<(RestGame, int), RestClass>> Table = new(Load);

    private static Dictionary<(RestGame, int), RestClass> Load()
    {
        using var stream = typeof(ObjectRest).Assembly.GetManifestResourceStream("Spyro.Editor.Core.Grounding.Data.object-rest.json")
            ?? throw new InvalidDataException("The editor's table of resting heights is missing.");
        using var doc = JsonDocument.Parse(stream);
        var table = new Dictionary<(RestGame, int), RestClass>();
        foreach (var c in doc.RootElement.GetProperty("classes").EnumerateArray())
        {
            var game = c.GetProperty("game").GetString() switch { "s1" => RestGame.Spyro1, "s2" => RestGame.Spyro2, _ => RestGame.Yotd };
            ModelExtent? model = c.TryGetProperty("bottom", out var b) ? new(b.GetSingle(), c.GetProperty("top").GetSingle(), c.GetProperty("radius").GetSingle()) : null;
            var levels = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            if (c.TryGetProperty("levels", out var l)) foreach (var p in l.EnumerateObject()) levels[p.Name] = p.Value.GetSingle();
            bool free = c.TryGetProperty("free", out var f) && f.GetBoolean() || model == null;
            table[(game, c.GetProperty("class").GetInt32())] = new(c.GetProperty("rest").GetSingle(), free, model, c.GetProperty("n").GetInt32(), levels)
            { Places = c.TryGetProperty("lv", out var lv) ? lv.GetInt32() : 1, Flies = Fliers.Contains((game, c.GetProperty("class").GetInt32())) };
        }
        return table;
    }

    /// <summary>The class as its game stands it (null: not measured).</summary>
    public static RestClass? Find(RestGame game, int cls) => Table.Value.TryGetValue((game, cls), out var r) ? r : null;

    /// <summary>How many classes the table holds.</summary>
    public static int Count => Table.Value.Count;

    /// <summary>The object to ground for one of a game's own classes in that game: its resting height and size from the
    /// table (for the named level when its copies there stand otherwise), else with <paramref name="model"/>'s lowest
    /// point on the floor.</summary>
    public static GroundObject Own(int key, RestGame game, int cls, Vector3f position, string? level = null, ModelExtent? model = null, string name = "an object")
    {
        if (Find(game, cls) is { } r)
        {
            float rest = level != null && r.Levels.TryGetValue(level, out float there) ? there : r.Rest;
            var m = r.Model ?? model ?? Unknown;
            // Hovering seen in only a level or two: stood with its model's lowest point on the floor instead.
            if (r.Model is { } own && r.Clearance > ObjectGrounding.Tolerance(own.Height) && !r.Hovers) rest = -own.Bottom;
            return new(key, position, rest, m.Radius, m.Height) { Free = r.Free, Name = name };
        }
        // Not measured: its model's lowest point on the floor; without its model (an unseen helper, a control) left alone.
        var e = model ?? Unknown;
        return new(key, position, -e.Bottom, e.Radius, e.Height) { Name = name, Free = model == null };
    }

    /// <summary>How high over a floor point one of a game's own classes stands when it is put there afresh: as its game has it
    /// (<see cref="Own"/>); one that stands at no one height there (a swimmer, a flier) with its model's lowest point on the
    /// floor, or as deep in it as the game mostly has it; 0 for what has no model.</summary>
    public static float OverFloor(RestGame game, int cls, string? level = null) =>
        Find(game, cls) is not { Model: { } m } r ? 0 : r.Free ? Math.Clamp(-m.Bottom, 0, Math.Max(0, r.Rest)) : Own(0, game, cls, default, level).Rest;

    /// <summary>The object to ground for a class of another game brought into this one: its model kept at its game's
    /// clearance over the floor (<see cref="RestClass.Clearance"/>). <paramref name="hostModel"/>: the model as the host
    /// game draws it, when known (a conversion may stand it on its feet); else the source game's.</summary>
    public static GroundObject Foreign(int key, RestGame from, int cls, Vector3f position, ModelExtent? hostModel = null, string name = "an object")
    {
        var r = Find(from, cls);
        var m = hostModel ?? r?.Model ?? Unknown;
        float clearance = r is { Free: false, Hovers: true } ? r.Clearance : 0;
        return new(key, position, clearance - m.Bottom, m.Radius, m.Height) { Free = r is { Free: true, Model: not null }, Name = name };
    }

    /// <summary>A model of another game converted into Spyro the Dragon's format stands on its feet (its lowest point
    /// raised to its origin when it reached below it: <see cref="Spyro2ToSpyro1.Spyro2ToSpyro1Model"/>).</summary>
    public static ModelExtent? OnItsFeet(ModelExtent? model) => model is { } m && m.Bottom < 0 ? new(0, m.Top - m.Bottom, m.Radius) : model;
}
