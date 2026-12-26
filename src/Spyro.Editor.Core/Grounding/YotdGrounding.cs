using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Grounding;

/// <summary><see cref="ObjectGrounding"/> for a Year of the Dragon area's edits: the objects the editor placed or moved
/// (on a new ground, every gem, gem holder, egg, creature and person, and the eggs to pick up; elsewhere the ones moved,
/// copied, or brought from Spyro the Dragon or Spyro 2), stood on the area's ground as written. People move at most a
/// step (where they stand can matter to what they say); a homeworld's vehicle group, its way to the Sorceress and
/// Moneybags' chase move only as a whole (YearOfTheDragonEverythingNew places them), so they are left as they are, as are
/// the level's other things (doorways, unseen helpers, the start), what is put away, and its own objects where the game
/// put them.</summary>
public static class YotdGrounding
{
    /// <summary>The area's ground as Create BIN writes it (its new ground's collision when it has one).</summary>
    public static GroundFloor Floor(YearOfTheDragonDisc disc, YearOfTheDragonArea area, YotdAreaEdits edits) => Context(disc, area, edits).Floor;

    /// <summary>The area's ground as Create BIN writes it, the floor Spyro reaches on it from his start, and the level's
    /// fall height (under it the game takes his life).</summary>
    public static (GroundFloor Floor, GroundReach Reach) Context(YearOfTheDragonDisc disc, YearOfTheDragonArea area, YotdAreaEdits edits)
    {
        YearOfTheDragonAreaData data;
        if (edits.NewGround is { IsEmpty: false })
        {
            var written = YearOfTheDragonExport.Preview(disc, area.Level, [GroundAlone(edits)]);
            data = YearOfTheDragonAreaData.Parse(area, written.Entry);
        }
        else data = YearOfTheDragonAreaData.Read(disc, area);
        float? fall = null;
        try { fall = YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), area.Level, area.Number) is > 0 and var f ? f : null; }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        return (GroundFloor.From(data.Collision, data.GroundKinds), Reach(data, edits.Start?.Position ?? data.Start, fall, edits.NewGround?.CheckCompletion == true));
    }

    /// <summary>An area's new ground without what was placed on it, but for its egg thieves and their eggs: the ground holds their
    /// course, and is not written unless they stand on it. (Without them no level with a thief was ever checked, nor anything
    /// in it stood on the floor: Midday Garden, Bamboo Terrace, Midnight Mountain, 2026-12-23.)</summary>
    internal static YotdAreaEdits GroundAlone(YotdAreaEdits edits)
    {
        var ground = new YotdAreaEdits { Level = edits.Level, Area = edits.Area, AreaName = edits.AreaName, NewGround = edits.NewGround };
        foreach (var o in edits.Objects.Where(o => o.Position is not null && edits.NewGround?.OnThiefChase(o.Index) == true)) ground.Move(o.Index, o.Position!.Value);
        return ground;
    }

    /// <summary>The floor Spyro reaches in an area from <paramref name="start"/> (its collision as Spyro 2's walk reads it);
    /// <paramref name="wayBack"/>: and comes back from, for a generated ground, whose gems and eggs Create BIN holds to that.</summary>
    public static GroundReach Reach(YearOfTheDragonAreaData data, Vector3f start, float? fall = null, bool wayBack = false) =>
        wayBack && GroundReach.WithWayBack(YearOfTheDragonRandomObjects.FloorOf(data), start, fall) is { Count: > 0 } route ? route : GroundReach.From(new Spyro.Editor.Core.Spyro2.Spyro2ScatterFloor(data.Collision.Select(t => (t.A, t.B, t.C,
            t.Water ? Spyro.Editor.Core.Spyro2.Spyro2ScatterFloor.Ground.Water
            : t.Kind >= 0 && t.Kind < data.GroundKinds.Count ? data.GroundKinds[t.Kind].Type switch
            {
                0 or 1 => Spyro.Editor.Core.Spyro2.Spyro2ScatterFloor.Ground.Hazard, 6 => Spyro.Editor.Core.Spyro2.Spyro2ScatterFloor.Ground.Doorway,
                _ => Spyro.Editor.Core.Spyro2.Spyro2ScatterFloor.Ground.Plain,
            } : Spyro.Editor.Core.Spyro2.Spyro2ScatterFloor.Ground.Plain))), start, fall);

    private sealed record Item(string Id, GroundObject Object, Action<Vector3f> Set);

    private static List<Item> Items(YearOfTheDragonDisc disc, YearOfTheDragonArea area, YotdAreaEdits edits) =>
        Items(area, YearOfTheDragonAreaData.Read(disc, area), edits, other => YearOfTheDragonAreaData.Read(disc, other));

    private static List<Item> Items(YearOfTheDragonArea area, YearOfTheDragonAreaData release, YotdAreaEdits edits, Func<YearOfTheDragonArea, YearOfTheDragonAreaData> donorArea)
    {
        bool newGround = edits.NewGround is { IsEmpty: false };
        var items = new List<Item>();
        int key = 0;
        string Name(int cls) => YearOfTheDragonClasses.Find(cls) is { Known: true } c ? c.Name : $"object {cls}";
        // What a homeworld keeps whole (its vehicle with its helpers and the people at it, the way to the Sorceress) and
        // Moneybags' chase (his runs are written for where he stands) move only together: never one by one here.
        var together = YearOfTheDragonEverythingNew.Groups(area.Level, release.Objects, new HashSet<int>()).SelectMany(g => g.Members.Select(m => m.Index)).ToHashSet();
        bool Whole(int cls) => YearOfTheDragonEverythingNew.VehicleClasses.Contains(cls) || cls is YearOfTheDragonEverythingNew.SorceressGate or YearOfTheDragonEverythingNew.SorceressPortal
            or YearOfTheDragonEverythingNew.Bianca or YearOfTheDragonEverythingNew.ChaseClass;
        GroundObject Ruled(GroundObject g, string role) => role switch
        {
            "gem" or "container" or "egg" or "enemy" => g with { Reach = true },
            "fodder" => g,
            "character" => g with { MaxShift = 48 },
            _ => g with { Free = true },
        };
        foreach (var o in release.Objects)
        {
            var change = edits.Find(o.Index);
            if (change?.Removed == true) continue;
            if (change?.Position is null && !newGround) continue;
            var p = change?.Position ?? o.Position;
            int index = o.Index;
            var own = Ruled(ObjectRest.Own(key++, RestGame.Yotd, o.Class, p, area.Name, name: Name(o.Class)), YearOfTheDragonNewGroundObjects.Role(o));
            if (edits.NewGround?.OnThiefChase(index) == true) own = own with { Free = true, Reach = false };
            else if (together.Contains(index) || Whole(o.Class)) own = own with { Free = true };
            items.Add(new($"placed:{index}", own, q => edits.Move(index, q)));
        }
        var donors = new Dictionary<(int, int), YearOfTheDragonAreaData>();
        foreach (var a in edits.Added)
        {
            var from = a.Copied ? area : new YearOfTheDragonArea(YearOfTheDragonLevels.All[a.FromLevel ?? area.Level.Index], a.FromArea ?? 0);
            if (!donors.TryGetValue((from.Level.Index, from.Number), out var donor))
                donors[(from.Level.Index, from.Number)] = donor = a.Copied || from == area ? release : donorArea(from);
            if (a.Source < 0 || a.Source >= donor.Objects.Count) continue;
            var src = donor.Objects[a.Source];
            int id = a.Id;
            var copy = Ruled(ObjectRest.Own(key++, RestGame.Yotd, src.Class, a.Position, from.Name, name: Name(src.Class)), YearOfTheDragonNewGroundObjects.Role(src));
            items.Add(new($"added:{id}", Whole(src.Class) ? copy with { Free = true } : copy, q => edits.MoveAdded(id, q)));
        }
        foreach (var f in edits.Foreign)
        {
            if (YearOfTheDragonForeign.Find(f.Kind) is not { } kind) continue;
            int id = f.Id;
            var game = kind.Game == YotdForeignGame.SpyroTheDragon ? RestGame.Spyro1 : RestGame.Spyro2;
            var g = ObjectRest.Foreign(key++, game, kind.SourceClass, f.Position, name: $"{kind.GameName}'s {kind.Name}");
            // Spyro 2's orb: its model holds its middle OrbCentre up and its code bounces it from there (Spyro2OrbLook), so its
            // origin is on the floor (Spyro 2's own orb, whose origin is its middle, rests 19 units up: not this one's).
            if (kind == YearOfTheDragonObjectives.Orb) g = new(g.Key, f.Position, 0, 10, 36) { Hovers = true, Name = g.Name };
            bool reach = kind.Role is YotdForeignRole.Gem or YotdForeignRole.Holder or YotdForeignRole.Enemy or YotdForeignRole.Objective;
            // (A metal chest at a supercharge track's foot is reached down the track, which no walk takes: CheckRoute tests that.)
            if (f.Kind == YearOfTheDragonSupercharge.MetalChestKind && edits.NewGround?.CheckCompletion == true) reach = false;
            items.Add(new($"foreign:{id}", kind.Role is YotdForeignRole.Gem or YotdForeignRole.Holder or YotdForeignRole.Enemy or YotdForeignRole.Fodder or YotdForeignRole.Objective ? g with { Reach = reach } : g with { MaxShift = 0 },
                q => edits.MoveForeign(id, q)));
        }
        if (edits.NewGround?.TaskEggs is { } eggs)
            foreach (var row in eggs.Where(r => r.Length == 5))
            {
                var r = row;
                var p = new Vector3f(r[1] / 16f, r[2] / 16f, r[3] / 16f);
                items.Add(new($"egg:{r[0]}", ObjectRest.Own(key++, RestGame.Yotd, YearOfTheDragonEverythingNew.EggClass, p, area.Name, name: "an egg to pick up") with { Reach = true },
                    q => { r[1] = (int)MathF.Round(q.X * 16); r[2] = (int)MathF.Round(q.Y * 16); r[3] = (int)MathF.Round(q.Z * 16); }));
            }
        return items;
    }

    /// <summary>The same for an area read already (<paramref name="release"/>: the area as released; no disc), over
    /// <paramref name="floor"/>.</summary>
    public static GroundingReport Ground(YearOfTheDragonArea area, YearOfTheDragonAreaData release, YotdAreaEdits edits, GroundFloor floor, bool check = false, GroundReach? reach = null)
    {
        var items = Items(area, release, edits, _ => throw new InvalidDataException("Objects copied from other areas need the disc."));
        if (check) return ObjectGrounding.Check(floor, [.. items.Select(i => i.Object)], reach);
        var report = ObjectGrounding.Ground(floor, [.. items.Select(i => i.Object)], reach);
        for (int i = 0; i < items.Count; i++)
            if (report.Objects[i].Changed) items[i].Set(report.Objects[i].Position);
        return report;
    }

    /// <summary>Checks the area's placed objects without moving any.</summary>
    public static GroundingReport Check(YearOfTheDragonDisc disc, YearOfTheDragonArea area, YotdAreaEdits edits, (GroundFloor Floor, GroundReach Reach)? context = null)
    {
        var (floor, reach) = context ?? Context(disc, area, edits);
        return ObjectGrounding.Check(floor, [.. Items(disc, area, edits).Select(i => i.Object)], reach);
    }

    /// <summary>Stands the area's placed objects on its ground (their places in <paramref name="edits"/> set).</summary>
    public static GroundingReport Ground(YearOfTheDragonDisc disc, YearOfTheDragonArea area, YotdAreaEdits edits, (GroundFloor Floor, GroundReach Reach)? context = null, Func<string, bool>? only = null)
    {
        var items = Items(disc, area, edits).Where(i => only == null || only(i.Id)).ToList();
        var (floor, reach) = context ?? Context(disc, area, edits);
        var report = ObjectGrounding.Ground(floor, [.. items.Select(i => i.Object)], reach);
        for (int i = 0; i < items.Count; i++)
            if (report.Objects[i].Changed) items[i].Set(report.Objects[i].Position);
        return report;
    }
}
