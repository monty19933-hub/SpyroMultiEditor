using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>A place's outer edge at one corner (counter-clockwise from above): where the made land round it joins it. A
/// floor's edge is met at its own height; a wall's by land behind it, a little under its top.</summary>
/// <param name="Floor">The edge from this corner to the next is the floor's own (an opening, or a floor that ends), not a wall's.</param>
/// <param name="FloorZ">The height of the place's floor nearest the corner.</param>
/// <param name="Top">How high what stands at the corner reaches, a little under its top (at a jamb: the jamb's): where land that keeps its height as a wall does joins.</param>
internal readonly record struct PlaceRim(Vector3f At, bool Floor, float FloorZ, float Top);

/// <summary>A way in: the rim corners its floor edge runs between, the middle of the line between them, that line's length,
/// the way out of the place there (unit), and how far its floor reaches out past the line.</summary>
internal sealed record PlaceOpening(int From, int To, Vector3f Middle, float Width, float Dx, float Dy, float Front);

/// <summary>A whole room of one of the games' levels: its floor, walls and architecture as its level has them, about a point
/// of its floor with open floor round it (x, y) and its floor's main height (z 0).</summary>
internal sealed class RealPlace
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required SceneryGame Game { get; init; }
    public required string Level { get; init; }
    public required string LevelName { get; init; }
    public SceneryLook Look { get; init; }
    public required IReadOnlyList<SceneryFace> Faces { get; init; }
    /// <summary>Each picture at 8 by 8 (red, green, blue): which of them look alike.</summary>
    public IReadOnlyDictionary<int, byte[]> Thumbs { get; init; } = new Dictionary<int, byte[]>();
    /// <summary>Each picture's colour as a whole.</summary>
    public IReadOnlyDictionary<int, ColorRgba> Averages { get; init; } = new Dictionary<int, ColorRgba>();
    public PlaceKind Kind { get; init; }
    /// <summary>What each picture is for in its level (<see cref="TextureRoles"/>).</summary>
    public IReadOnlyDictionary<int, TextureRole> Roles { get; init; } = new Dictionary<int, TextureRole>();
    public required PlaceRim[] Rim { get; init; }
    public required IReadOnlyList<PlaceOpening> Openings { get; init; }
    /// <summary>Whether Spyro walks (and jumps, as in its own level) from one opening to another and back.</summary>
    public required bool[][] Through { get; init; }
    /// <summary>Where the middle stood in its level.</summary>
    public Vector3f At { get; init; }
    /// <summary>How far the edge reaches from the middle at most.</summary>
    public float Radius { get; init; }
    /// <summary>Points of its floor (32 apart): where Spyro can stand, and how far each is from a wall or a drop.</summary>
    public required (Vector3f At, float Room)[] Floor { get; init; }
    /// <summary>The games' places this one was joined from (<see cref="PlaceJoin"/>), each with where its middle stands in it; null: it is one itself.</summary>
    public IReadOnlyList<(RealPlace Place, Vector3f At)>? Joined { get; init; }
    public IReadOnlyList<(RealPlace Place, Vector3f At)> Parts => Joined ?? [(this, default)];
    private IReadOnlySet<int>? _pictures;
    public IReadOnlySet<int> Pictures => _pictures ??= Faces.Where(f => f.Picture >= 0).Select(f => f.Picture).ToHashSet();

    /// <summary>The place with some of its pictures taking others'.</summary>
    public RealPlace Repainted(IReadOnlyDictionary<int, int> to) => With([.. Faces.Select(f => to.TryGetValue(f.Picture, out int p) && p != f.Picture ? f with { Picture = p } : f)]);

    /// <summary>The place with other faces (the same ones painted otherwise).</summary>
    public RealPlace With(IReadOnlyList<SceneryFace> faces, PlaceRim[]? rim = null) => new()
    {
        Id = Id, Name = Name, Game = Game, Level = Level, LevelName = LevelName, Look = Look, Kind = Kind, Thumbs = Thumbs, Averages = Averages, Roles = Roles, Rim = rim ?? Rim, Openings = Openings, Through = Through, At = At, Radius = Radius, Floor = Floor, Joined = Joined,
        Faces = faces,
    };
}

/// <summary>What a place is, for the layout.</summary>
internal enum PlaceKind
{
    /// <summary>Open to the sky: a court, a square, a garden, a canyon floor.</summary>
    Court,
    /// <summary>A room under a roof.</summary>
    Hall,
    /// <summary>A gate, a tunnel, a bridge: a place to pass through.</summary>
    Way,
}

/// <summary>A reviewed place: its level, a point of the floor of each of the rooms it is made of, and how it is cut.</summary>
internal sealed record PlaceDefinition(SceneryGame Game, string Level, string Name, (int X, int Y, int Z)[] Rooms, SceneryLook Look = SceneryLook.None)
{
    /// <summary>How far past its narrow places the cut goes (so an arch or a gate comes whole with a step of floor beyond it).</summary>
    public int Past { get; init; } = 130;
    public PlaceKind Kind { get; init; }
    /// <summary>How far from its floor what belongs to it may stand.</summary>
    public int Reach { get; init; } = 420;
    /// <summary>How high over its floor the land behind its walls may stand.</summary>
    public int Cap { get; init; } = 300;
    /// <summary>Nothing higher than this over its floor (0: all).</summary>
    public int Top { get; init; }
    /// <summary>Places (a point, a radius) whose faces are left out.</summary>
    public (int X, int Y, int R)[] Without { get; init; } = [];
}
