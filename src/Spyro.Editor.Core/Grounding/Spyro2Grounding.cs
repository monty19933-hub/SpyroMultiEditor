using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Grounding;

/// <summary><see cref="ObjectGrounding"/> for a Spyro 2 level's edits: the objects the editor placed or moved (on a new
/// ground, every gem, gem holder and creature; elsewhere the ones moved, copied, brought from another level or from
/// Spyro the Dragon or Year of the Dragon, the placed orbs and talismans), stood on the level's ground as written (the
/// new ground's collision when it has one). The level's own objects where the game put them, and its fixed things
/// (doorways, people, bosses, swimmers, unseen helpers), are left as they are.</summary>
public static class Spyro2Grounding
{
    /// <summary>The game's free-standing orb (<see cref="Spyro2Rewards"/> places it for a task that needed the old ground).</summary>
    public const int FreeOrbClass = 113;

    /// <summary>The level's ground as Create BIN writes it (its new ground or its terrain edits; objects play no part).</summary>
    public static GroundFloor Floor(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits) => Context(disc, level, edits).Floor;

    /// <summary>The level's ground as Create BIN writes it and the floor Spyro reaches on it from his start.</summary>
    public static (GroundFloor Floor, GroundReach Reach) Context(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits)
    {
        Spyro2LevelData data;
        if (edits.NewGround is { IsEmpty: false } || edits.Terrain is { IsEmpty: false })
        {
            var ground = new Spyro2LevelEdits { Level = edits.Level, LevelName = edits.LevelName, NewGround = edits.NewGround, Terrain = edits.Terrain };
            data = Spyro2Export.Preview(disc, level, ground).Level;
        }
        else data = Spyro2LevelData.Read(disc, level);
        return (GroundFloor.From(data.Collision, data.GroundKinds), GroundReach.From(Spyro2ScatterFloor.From(data), edits.Start?.Position ?? data.Start));
    }

    private sealed record Item(string Id, GroundObject Object, Action<Vector3f> Set);

    private static List<Item> Items(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits) =>
        Items(level, Spyro2LevelData.Read(disc, level), edits, other => Spyro2LevelData.Read(disc, Spyro2Levels.All[other]));

    private static List<Item> Items(Spyro2Level level, Spyro2LevelData release, Spyro2LevelEdits edits, Func<int, Spyro2LevelData> donorLevel)
    {
        bool newGround = edits.NewGround is { IsEmpty: false };
        var items = new List<Item>();
        var hunt = Spyro2GlimmerHunt.Active(level, edits);
        var lamps = Spyro2LampChase.Active(level, edits);
        int key = 0;
        bool Moves(int cls) => Spyro2Scatter.Role(cls) != Spyro2ScatterRole.Fixed || cls == FreeOrbClass;
        // What Spyro must reach: gems, gem holders, enemies (they give gems), the free orb.
        bool Reached(int cls) => Spyro2Scatter.Role(cls) is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder or Spyro2ScatterRole.Enemy || cls == FreeOrbClass;
        string Name(int cls) => Spyro2Classes.Find(cls).Name is var n && !n.StartsWith("Object 0x", StringComparison.Ordinal) ? n : $"object {cls}";
        foreach (var o in release.Objects)
        {
            var change = edits.Find(o.Index);
            if (change?.Removed == true || o.Removed || hunt?.Actors.ContainsKey(o.Index) == true || lamps?.Includes(o.Index) == true) continue;
            if (change?.Position is not { } at && !newGround) continue;
            var p = change?.Position ?? o.Position;
            int index = o.Index;
            var g = ObjectRest.Own(key++, RestGame.Spyro2, o.Class, p, level.Name, name: Name(o.Class));
            items.Add(new($"placed:{index}", (Moves(o.Class) ? g : g with { Free = true }) with { Reach = Reached(o.Class) }, q => edits.Move(index, q)));
        }
        foreach (var a in edits.Added)
        {
            if (a.Source < 0 || a.Source >= release.Objects.Count) continue;
            int cls = release.Objects[a.Source].Class, id = a.Id;
            var g = ObjectRest.Own(key++, RestGame.Spyro2, cls, a.Position, level.Name, name: Name(cls));
            items.Add(new($"added:{id}", (Moves(cls) ? g : g with { Free = true }) with { Reach = Reached(cls) }, q => edits.MoveAdded(id, q)));
        }
        var donors = new Dictionary<int, Spyro2LevelData>();
        foreach (var b in edits.Imported?.Objects ?? [])
        {
            if (b.SourceLevel < 0 || b.SourceLevel >= Spyro2Levels.Count) continue;
            if (!donors.TryGetValue(b.SourceLevel, out var donor)) donors[b.SourceLevel] = donor = b.SourceLevel == level.Index ? release : donorLevel(b.SourceLevel);
            if (b.SourceIndex < 0 || b.SourceIndex >= donor.Objects.Count) continue;
            int cls = donor.Objects[b.SourceIndex].Class, id = b.Id;
            var g = ObjectRest.Own(key++, RestGame.Spyro2, cls, b.Position, Spyro2Levels.All[b.SourceLevel].Name, name: Name(cls));
            var imported = edits.Imported!;
            items.Add(new($"imported:{id}", (Moves(cls) ? g : g with { Free = true }) with { Reach = Reached(cls) }, q => imported.Move(id, q)));
        }
        foreach (var s in edits.FromSpyro1?.Objects ?? [])
        {
            int id = s.Id;
            var from = edits.FromSpyro1!;
            GroundObject g = s.Class switch
            {
                // A placed talisman: a card 60 tall whose foot Spyro2Rewards stands TalismanLift over the floor (only its
                // height is set: a reward is not moved away from where Spyro reaches it); a Year of the Dragon egg stands
                // as its own game's.
                Spyro2Objectives.TalismanId => new(key++, s.Position, Spyro2Rewards.TalismanLift, 12, 60) { Hovers = true, MaxShift = 0, Name = "a talisman" },
                Spyro2Objectives.EggId => ObjectRest.Foreign(key++, RestGame.Yotd, Spyro.Editor.Core.Objectives.ObjectiveCollectibles.EggYotdClass, s.Position, name: "a Year of the Dragon egg"),
                // A Year of the Dragon kind rides as its Spyro the Dragon conversion, which stands it on its feet.
                _ when Spyro2ToSpyro1.YotdIntoSpyro1.OfSpyro2Object(s) is { } yotd => ObjectRest.Foreign(key++, RestGame.Yotd, yotd.Spyro2Class, s.Position,
                    ObjectRest.OnItsFeet(ObjectRest.Find(RestGame.Yotd, yotd.Spyro2Class)?.Model), $"Year of the Dragon's {yotd.Name}"),
                _ => ObjectRest.Foreign(key++, RestGame.Spyro1, s.Class, s.Position, name: Spyro2Spyro1Catalog.Find(s.Class) is { } k ? $"Spyro the Dragon's {k.Name.ToLowerInvariant()}" : "a Spyro the Dragon object"),
            };
            // Brought from the other games: gems, holders, creatures and the objectives, all for Spyro to reach.
            items.Add(new($"spyro1:{id}", g with { Reach = true }, q => from.Move(id, q)));
        }
        return items;
    }

    /// <summary>Checks the level's placed objects without moving any.</summary>
    public static GroundingReport Check(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, (GroundFloor Floor, GroundReach Reach)? context = null)
    {
        var (floor, reach) = context ?? Context(disc, level, edits);
        return ObjectGrounding.Check(floor, [.. Items(disc, level, edits).Select(i => i.Object)], reach);
    }

    /// <summary>Stands the level's placed objects on its ground (their places in <paramref name="edits"/> set).</summary>
    public static GroundingReport Ground(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, (GroundFloor Floor, GroundReach Reach)? context = null, Func<string, bool>? only = null)
    {
        var items = Items(disc, level, edits).Where(i => only == null || only(i.Id)).ToList();
        var (floor, reach) = context ?? Context(disc, level, edits);
        var report = ObjectGrounding.Ground(floor, [.. items.Select(i => i.Object)], reach);
        for (int i = 0; i < items.Count; i++)
            if (report.Objects[i].Changed) items[i].Set(report.Objects[i].Position);
        return report;
    }

    /// <summary>The same for a level read already (<paramref name="release"/>: the level as released; no disc), over
    /// <paramref name="floor"/>; objects brought from other levels are read with <paramref name="donorLevel"/>.</summary>
    public static GroundingReport Ground(Spyro2Level level, Spyro2LevelData release, Spyro2LevelEdits edits, GroundFloor floor, Func<int, Spyro2LevelData>? donorLevel = null, bool check = false, GroundReach? reach = null)
    {
        var items = Items(level, release, edits, donorLevel ?? (_ => throw new InvalidDataException("Objects brought from other levels need the disc.")));
        if (check) return ObjectGrounding.Check(floor, [.. items.Select(i => i.Object)], reach);
        var report = ObjectGrounding.Ground(floor, [.. items.Select(i => i.Object)], reach);
        for (int i = 0; i < items.Count; i++)
            if (report.Objects[i].Changed) items[i].Set(report.Objects[i].Position);
        return report;
    }
}
