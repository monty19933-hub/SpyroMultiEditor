using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Chooses the new objectives of a level made anew, for Spyro 2 (<see cref="Spyro2Tasks"/>) and Year of the Dragon
/// (<see cref="YearOfTheDragon.YearOfTheDragonTasks"/>) alike: somebody of the level near the way asks for something this ground has,
/// each reward in another way.</summary>
internal sealed class TaskChooser
{
    /// <summary>One of the level's own people: their object, class and name, and whether they still stand in the level as themself.</summary>
    internal sealed record Look(int Index, int Class, string Called, bool Here);

    public required Spyro2RewardGround Ground { get; init; }
    public required Vector3f Start { get; init; }
    /// <summary>What stops Spyro, and what is drawn (<see cref="Spyro2TalkGround.Seen"/>, <see cref="Spyro2TalkGround.SeenWell"/>).</summary>
    public required IReadOnlyList<(Vector3f A, Vector3f B, Vector3f C)> Walls { get; init; }
    public required IReadOnlyList<(Vector3f A, Vector3f B, Vector3f C)> Drawn { get; init; }
    /// <summary>Where the level's things are, its creatures that attack, and everybody who talks.</summary>
    public required IReadOnlyList<Vector3f> Live { get; init; }
    public required IReadOnlyList<Vector3f> Enemies { get; init; }
    public required IReadOnlyList<Vector3f> Talkers { get; init; }
    public required IReadOnlyList<Look> Looks { get; init; }
    /// <summary>Whether somebody gives a reward in the game itself.</summary>
    public required Func<int, string, bool> Gives { get; init; }
    /// <summary>Whether they leave the level once their reward is asked for in another way (so that they themselves can ask).</summary>
    public bool GiversLeave { get; init; }
    /// <summary>People who are somebody in particular: nobody else looks like them.</summary>
    public required IReadOnlySet<int> OneOfAKind { get; init; }
    /// <summary>Names somebody of the game has already: nobody of ours is called so.</summary>
    public IReadOnlySet<string>? Known { get; init; }
    /// <summary>The kinds of animals that can be lost, and how many creatures and containers Spyro reaches.</summary>
    public required IReadOnlyList<int> Animals { get; init; }
    public required int Creatures { get; init; }
    public required int Containers { get; init; }
    /// <summary>As high over the floor as the games stand a kind.</summary>
    public required Func<int, Vector3f, Vector3f> Over { get; init; }
    /// <summary>Places to hide so many things at (floor points), clear of the taken ones.</summary>
    public required Func<int, long, IReadOnlyList<Vector3f>, IReadOnlyList<Vector3f>> Spots { get; init; }
    /// <summary>How far in front of whoever gives a reward Spyro stands.</summary>
    public float Front { get; init; } = Spyro2TalkGround.InFront;
    /// <summary>Whether a place may be taken by somebody at all.</summary>
    public Func<Vector3f, bool>? May { get; init; }

    private static float Flat(Vector3f p, Vector3f q) => MathF.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));

    /// <summary>Objectives for at most <paramref name="most"/> of the rewards, in their order; one nobody can ask for is left out.
    /// <paramref name="taken"/>: places kept free.</summary>
    public List<(Spyro2LevelTask Task, string Id)> Choose(IReadOnlyList<(int Bit, string Id)> rewards, int most, IEnumerable<Vector3f> kept, Random rng, long seed)
    {
        List<(Spyro2LevelTask, string)> chosen = [];
        // Somebody whose name stands in the level twice is there if one of them is.
        HashSet<string> spoken = [.. Looks.Where(x => x.Here).Select(x => x.Called)], cast = [];
        var names = new Queue<string>(Spyro2Tasks.Names.OrderBy(_ => rng.Next()).Where(n => Known?.Contains(n) != true));
        (int Index, string? Name)? Somebody(string? reward)
        {
            var own = Looks.Where(x => !spoken.Contains(x.Called) || GiversLeave && reward != null && !cast.Contains(x.Called) && Gives(x.Index, reward)).OrderBy(x => reward != null && Gives(x.Index, reward) ? 0 : 1).ThenBy(_ => rng.Next()).ToList();
            if (own.Count > 0) { spoken.Add(own[0].Called); cast.Add(own[0].Called); return (own[0].Index, null); }
            var like = Looks.Where(x => !OneOfAKind.Contains(x.Class)).ToList();
            if (like.Count == 0 || names.Count == 0) return null;
            string name = names.Dequeue();
            return (like[rng.Next(like.Count)].Index, name);
        }

        var floor = Ground.Floor; var survey = Ground.Survey;
        List<Vector3f> taken = [.. kept];
        // Where somebody stands: beside the way, a little off it, with room round them and floor to talk on, facing where Spyro comes from.
        // Nobody stands by an enemy, whether or not Spyro defeats it; nor close to somebody else who talks: he would speak up first, or
        // answer in their place.
        (Vector3f At, int Heading)? Stand(double from, double to, float apart, Vector3f? away = null)
        {
            var spots = survey.Order.Where(c => survey.Depth(c) is var d && d >= from && d <= to && !Ground.OnWay(c) && floor.IsPlain(c) && floor.IsLevel(c) && survey.Openness(c) >= 3)
                .Select(c => (Cell: c, At: floor.Point(c))).Where(c => ByWay(c.Cell) && !floor.NearDoorway(c.At, 260) && Flat(c.At, Start) >= 260
                    && Live.All(o => MathF.Abs(o.Z - c.At.Z) > 200 || Flat(o, c.At) >= 130) && Enemies.All(o => MathF.Abs(o.Z - c.At.Z) > 200 || Flat(o, c.At) >= 330)
                    && Talkers.All(o => MathF.Abs(o.Z - c.At.Z) > 200 || Flat(o, c.At) >= apart)
                    && taken.All(p => Flat(p, c.At) >= apart) && May?.Invoke(c.At) != false).OrderBy(_ => rng.Next()).Take(60).ToList();
            if (away is { } far) spots = [.. spots.OrderByDescending(c => Flat(c.At, far))];
            // Where the talk's camera sees them well from either side, first of all.
            foreach (bool well in new[] { true, false })
                foreach (var (cell, at) in spots)
                {
                    var come = survey.Approach(at);
                    int toward = (int)Math.Round(Math.Atan2(come.Y - at.Y, come.X - at.X) / Math.PI * 128) & 0xFF;
                    if (Spyro2TalkGround.Facing(floor, at, toward, Walls, Front, may: well ? turn => Spyro2TalkGround.SeenWell(Drawn, Live, at, turn) : null) is not int way
                        || !Spyro2TalkGround.Seen(Walls, at, way)) continue;
                    taken.Add(at); taken.Add(Spyro2TalkGround.Spot(at, way));
                    return (at, way);
                }
            return null;
        }
        bool ByWay(Spyro2ScatterFloor.Place c)
        {
            for (int dx = -7; dx <= 7; dx++) for (int dy = -7; dy <= 7; dy++) if (Ground.OnWay(new(c.X + dx, c.Y + dy, 0))) return true;
            return false;
        }
        Vector3f Standing(int index, Vector3f at) => Over(Looks.First(x => x.Index == index).Class, at);

        var kinds = new List<Spyro2TaskKind>();
        if (Creatures >= 5) kinds.Add(Spyro2TaskKind.Creatures);
        if (Containers >= 4) kinds.Add(Spyro2TaskKind.Containers);
        if (Animals.Count > 0) kinds.Add(Spyro2TaskKind.Strays);
        if (Looks.Count > 0) kinds.Add(Spyro2TaskKind.Friend);
        // Every level has containers and few have animals or somebody to look up: those come first more often, so that a whole game's
        // tasks are of all sorts.
        kinds = [.. kinds.OrderBy(k => -Math.Log(1 - rng.NextDouble()) / (k switch { Spyro2TaskKind.Containers => 0.45, Spyro2TaskKind.Creatures => 1, _ => 1.7 }))];
        int Some(int least, int top) => rng.Next(Math.Min(least, top), top + 1);
        for (int i = 0; i < rewards.Count && chosen.Count < most && kinds.Count > 0; i++)
        {
            var (bit, id) = rewards[i];
            var (from, to) = chosen.Count switch { 0 => (0.08, 0.35), 1 => (0.25, 0.6), _ => (0.45, 0.85) };
            if ((Stand(from, to, 420) ?? Stand(0.05, 0.9, 300)) is not { } place || Somebody(id) is not { } giver) break;
            foreach (var kind in kinds)
            {
                var task = new Spyro2LevelTask { Orb = bit, Kind = kind, Giver = giver.Index, Name = giver.Name, Position = Standing(giver.Index, place.At), Heading = place.Heading, Words = rng.Next(Spyro2TaskWords.Wordings) };
                if (kind == Spyro2TaskKind.Creatures) task.Need = Some(3, Spyro2Tasks.Creature(Creatures));
                else if (kind == Spyro2TaskKind.Containers) task.Need = Some(4, Spyro2Tasks.Container(Containers));
                else if (kind == Spyro2TaskKind.Strays)
                {
                    var spots = Spots(3 + rng.Next(3), seed + 31 * i + 7, taken);
                    if (spots.Count < 3) continue;
                    task.Stray = Animals[rng.Next(Animals.Count)]; task.Need = spots.Count;
                    task.Places = [.. spots.Select(s => Over(task.Stray.Value, s))];
                    taken.AddRange(spots);
                }
                else
                {
                    var here = survey.Depth(floor.Under(place.At, 24, 48) ?? default);
                    if ((here < 0.5 ? Stand(here + 0.3, 1, 420, place.At) : Stand(0.05, here - 0.3, 420, place.At)) is not { } there || Somebody(null) is not { } friend) continue;
                    (task.Friend, task.FriendName, task.FriendAt, task.FriendHeading) = (friend.Index, friend.Name, Standing(friend.Index, there.At), there.Heading);
                }
                kinds.Remove(kind);
                chosen.Add((task, id));
                break;
            }
        }
        return chosen;
    }
}
