using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Grounding;

/// <summary>The floor Spyro reaches in a level, walking, jumping and gliding from his start (the walk the placers
/// themselves use: <see cref="LevelFill.FloorGrid.Walk"/> for a level you built, <see cref="Spyro2ScatterFloor.Walk"/>
/// for Spyro 2's and Year of the Dragon's), and the height under which the game takes his life (its death height; null
/// when the level has none known). An object that must be reached (a gem, a chest, an orb, an egg, a key, a dragon, a
/// talisman, an enemy that gives gems) stands on or just over such floor, inside the level, over that height.</summary>
public sealed class GroundReach
{
    private const float Cell = 64;
    private readonly Dictionary<(int, int), List<Vector3f>> _cells = [];
    private readonly List<Vector3f> _points = [];
    private Func<Vector3f, bool>? OnReturnRoute { get; init; }

    /// <summary>The level's death height (editor units; null: none known).</summary>
    public float? DeathZ { get; init; }

    /// <summary>Reached floor points (the middles of the walk's cells).</summary>
    public GroundReach(IEnumerable<Vector3f> reached)
    {
        foreach (var p in reached)
        {
            _points.Add(p);
            var key = ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));
            if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = [];
            list.Add(p);
        }
    }

    public int Count => _points.Count;

    /// <summary>Whether reached floor lies within <paramref name="radius"/> across and <paramref name="dz"/> up or down of
    /// the point (the floor an object stands on).</summary>
    public bool Near(Vector3f p, float radius, float dz)
    {
        if (OnReturnRoute != null && !OnReturnRoute(p)) return false;
        int x0 = (int)MathF.Floor((p.X - radius) / Cell), x1 = (int)MathF.Floor((p.X + radius) / Cell);
        int y0 = (int)MathF.Floor((p.Y - radius) / Cell), y1 = (int)MathF.Floor((p.Y + radius) / Cell);
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                if (_cells.TryGetValue((x, y), out var list))
                    foreach (var q in list)
                        if (MathF.Abs(q.Z - p.Z) <= dz && (q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y) <= radius * radius) return true;
        return false;
    }

    /// <summary>Reached floor points within <paramref name="max"/> across of the point, nearest first (ties in a fixed order).</summary>
    public IEnumerable<Vector3f> Around(Vector3f p, float max) =>
        _points.Select(q => (q, d: (q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y) + (q.Z - p.Z) * (q.Z - p.Z) / 4))
            .Where(t => t.d <= max * max).OrderBy(t => t.d).ThenBy(t => t.q.X).ThenBy(t => t.q.Y).Select(t => t.q);

    /// <summary>A level you built: the walk from Spyro's start (swimming where the level lets him).</summary>
    public static GroundReach From(SceneDocument scene)
    {
        // Use the same jumps and return routes during placement, reopening and
        // Create BIN. The general walk can drop to a lower storey instead of
        // jumping a short bank, or count an adjacent cell across a wall.
        if (scene.Design is { Count: > 0 }) return ForRewards(scene);
        var grid = new LevelFill.FloorGrid(scene);
        return new(grid.Walk(scene.Spawn, swim: scene.Swimming).Keys.Select(grid.Point));
    }

    /// <summary>Generated land rewards must have a stable way back, including after the
    /// footprint check shifts them. Diving rewards keep their separate underwater placement.</summary>
    public static GroundReach ForRewards(SceneDocument scene)
    {
        var grid = new LevelFill.FloorGrid(scene);
        var route = grid.RewardWalk(scene.Spawn, scene.Swimming);
        return new(route.Keys.Where(p => !grid.IsWater(p)).Select(grid.Point))
        {
            OnReturnRoute = p => grid.OnRewardFloor(p, route),
        };
    }

    /// <summary>The same with a way back: the floor Spyro reaches from <paramref name="start"/> and returns from, tested as
    /// Create BIN tests a generated level's gems and eggs (<see cref="YearOfTheDragon.YearOfTheDragonRandomObjects.CheckRoute"/>).</summary>
    public static GroundReach WithWayBack(Spyro2ScatterFloor floor, Vector3f start, float? deathZ = null)
    {
        var walk = floor.Walk(start, requireReturn: true);
        return new(walk.Keys.Select(floor.Point)) { DeathZ = deathZ, OnReturnRoute = p => floor.Under(p, 24, 96) is { } cell && walk.ContainsKey(cell) };
    }

    /// <summary>A Spyro 2 or Year of the Dragon level: the walk from <paramref name="start"/> over its collision.</summary>
    public static GroundReach From(Spyro2ScatterFloor floor, Vector3f start, float? deathZ = null) =>
        new(floor.Walk(start).Keys.Select(floor.Point)) { DeathZ = deathZ };
}
