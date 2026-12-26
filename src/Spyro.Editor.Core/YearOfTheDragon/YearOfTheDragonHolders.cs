using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>How the game's own gem holders open, and what a new ground does with them (USA Rev 1; read from each kind's code and
/// played on new grounds, 2026-12-23). The game gives an object the hits it got as bits in its record's word +0x18: flame 0x10000,
/// charge 0x20000, a headbash on top (Spyro's, Sheila's stomp) 0x80000, Sheila's kick 0x2000000, Bentley's swing 0x4000000, and
/// 0x40000, 0x100000 or 0x4000000 from the level's cannons, rockets and bombs.
/// <list type="bullet">
/// <item><b>Open by the player's own moves anywhere:</b> basket 0x0C8 and bottle 0x0D1 (any hit), vase 0x0C9 (charge), the chest with
/// a stone lid 0x0CA and Sheila's lid 0x09A (headbash), the rocket vase 0x0CF (flame or charge: it flies up and bursts), the vase
/// on a balloon 0x0D0 (any hit; from the ground a jump and a headbash), Sheila's boulders 0x06E.</item>
/// <item><b>The strong chest 0x0CB</b> takes only the level's own hits: cannons and rockets that belong to the old ground. Of the friends
/// Bentley breaks it himself; Sgt. Byrd's rockets (0x10000) don't. On a new ground it is written as a basket, as the game itself keeps
/// a basket with several gems in Agent 9's Lab.</item>
/// <item><b>The "?" vase 0x0CE</b> hops to the next of its fixed places at every hit and bursts when it has no place left (12 of them, all
/// on the old ground). On a new ground it has none: the first hit bursts it.</item>
/// <item><b>The locked chest 0x0CD</b> waits for its key (own word 7 names the record, class 0x0D4) and opens when Spyro stands in front of
/// it. Its key and the place in front lie where Spyro walks from his start and back.</item>
/// <item><b>On a totem 0x045</b> (Bentley's Outpost: seven strong chests and a creature): its own word 1 names what it carries, and as the
/// level starts the game sets that on top of it, wherever its own record stands. Bentley knocks the totem away and it falls to its foot.</item>
/// </list>
/// What a holder with more than one gem gives are records of their own, class 0x3F3: own word 0 names the holder, and once that is gone
/// the gem flies from it to <b>where the 0x3F3 record stands</b>. The game has those about 136 units from their holder (95 % within 400).</summary>
public static class YearOfTheDragonHolders
{
    public const int WaitingGem = 0x3F3, Basket = 0x0C8, StrongChest = 0x0CB, LockedChest = 0x0CD, HoppingVase = 0x0CE, ChestKey = 0x0D4, Totem = 0x045;
    /// <summary>The locked chest's own word that names its key's record.</summary>
    public const int KeyWord = 7;
    /// <summary>How far in front of a locked chest Spyro must be able to stand (its code: within 168 units and 45 degrees).</summary>
    public const float FrontReach = 110;
    /// <summary>The one level whose player breaks strong chests himself (Bentley's Outpost).</summary>
    private const int BentleysOutpost = 24;
    private const int RecordTint = 0x54, RiderWord = 1;
    /// <summary>How far from its totem the record of what it carries may stand (the game has them within 13 units).</summary>
    private const float OnTotem = 64;

    /// <summary>What opens a holder.</summary>
    public enum Opening
    {
        /// <summary>A move of whoever is played in the level.</summary>
        Move,
        /// <summary>Its key, then Spyro in front of it.</summary>
        Key,
        /// <summary>Only a thing of the level's own ground.</summary>
        OldGround,
        /// <summary>A hit at each of its places on the level's own ground.</summary>
        Places,
    }

    /// <summary>What opens a class in a level, or null for one that is not known to hold gems.</summary>
    public static Opening? Opens(int level, int cls) => cls switch
    {
        Basket or 0x0C9 or 0x0D1 or 0x0CA or 0x09A or 0x0CF or 0x0D0 or 0x06E => Opening.Move,
        LockedChest => Opening.Key,
        StrongChest => level == BentleysOutpost ? Opening.Move : Opening.OldGround,
        HoppingVase => Opening.Places,
        _ => YearOfTheDragonClasses.Find(cls).Kind == "enemy" ? Opening.Move : null,
    };

    private static string Name(int cls) => cls switch
    {
        StrongChest => "strong chest", LockedChest => "locked chest", HoppingVase => "\"?\" vase", ChestKey => "chest key", 0x0CA or 0x09A => "headbash chest", 0x0CF => "rocket vase",
        0x0D0 => "balloon vase", _ => YearOfTheDragonClasses.Find(cls).Name.ToLowerInvariant(),
    };

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static int Class(ReadOnlySpan<byte> record) => BinaryPrimitives.ReadUInt16LittleEndian(record[0x36..]);
    /// <summary>It holds a gem itself and is none of the baskets, vases and bottles the editor counts by name (nor a creature).</summary>
    private static bool Holds(YotdAreaObject o) => o.Remembered && o.Class is not (1 or WaitingGem) && YotdEdits.GemValues.Contains(o.Byte50)
        && YearOfTheDragonClasses.Gems(o) == 0 && YearOfTheDragonClasses.Find(o.Class).Kind != "enemy";

    /// <summary>What a main area's holders beside the baskets, vases and bottles are worth: the waiting gems and those that hold one
    /// themselves.</summary>
    public static int Worth(IEnumerable<YotdAreaObject> objects) =>
        objects.Where(o => o.Class == WaitingGem && YotdEdits.GemValues.Contains(o.Byte50) || Holds(o)).Sum(o => o.Byte50);

    // -----------------------------------------------------------------------------------------------------------------
    // As the ground is made: the gems by their holder, the key and the place in front of its chest within reach.

    /// <summary>Puts what belongs to a holder where it belongs on a new ground, after everything has its place (so no other object
    /// moves): each waiting gem on floor near its holder, a locked chest with room in front of it, its key on floor Spyro walks from
    /// his start and back, away from the chest; and any of them that stands where he can't come back from, where he can.</summary>
    public static List<YotdPlacement> Settle(IReadOnlyList<YotdPlacement> placed, IReadOnlyList<YotdAreaObject> objects, byte[] logic, string name, int level,
        Func<Spyro2ScatterSurvey> walked, List<string> notes)
    {
        var result = placed.ToList();
        var own = YearOfTheDragonEverythingNew.OwnWords(logic, name, 1);
        var at = new Dictionary<int, int>();
        for (int i = 0; i < result.Count; i++) at[result[i].Index] = i;
        var gems = objects.Where(o => o.Class == WaitingGem && at.ContainsKey(o.Index) && own.TryGetValue(o.Index, out var w) && at.ContainsKey(w[0]))
            .GroupBy(o => own[o.Index][0]).OrderBy(g => g.Key).ToList();
        var holders = objects.Where(o => at.ContainsKey(o.Index) && (Holds(o) || o.Class == LockedChest)).Select(o => o.Index)
            .Concat(gems.Select(g => g.Key).Where(h => YearOfTheDragonClasses.Find(objects[h].Class).Kind != "enemy")).Distinct().Order().ToList();
        if (holders.Count == 0 && gems.Count == 0) return result;
        var survey = walked();
        var floor = survey.Floor;
        Spyro2ScatterFloor.Place? Cell(Vector3f p) => floor.Under(p, 24, 96) is { } c && survey.Reached(c) ? c : null;
        static float Far(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        bool Free(Vector3f p, float room, int but) => !result.Any(o => o.Index != but && Far(o.Position, p) < room && MathF.Abs(o.Position.Z - p.Z) < 120);
        void Put(int index, Vector3f p) => result[at[index]] = result[at[index]] with { Position = new(MathF.Round(p.X), MathF.Round(p.Y), MathF.Round(p.Z)) };
        // The walked place nearest to a wish that suits, in the walk's own order (the same ground gives the same place).
        Vector3f? Nearest(Func<Vector3f, float> wish, Func<Spyro2ScatterFloor.Place, bool> suits)
        {
            Vector3f? best = null;
            float least = float.MaxValue;
            foreach (var c in survey.Order)
            {
                var p = floor.Point(c);
                float d = wish(p);
                if (d >= least || survey.Openness(c) < 2 || !floor.IsPlain(c) || !suits(c)) continue;
                (best, least) = (p, d);
            }
            return best;
        }
        // What a totem carries stands where the totem does (the game puts it there), and that where he walks.
        foreach (var (totem, rider) in Riders(logic, name, objects))
        {
            if (!at.ContainsKey(totem) || !at.ContainsKey(rider)) continue;
            var foot = result[at[totem]].Position;
            if (Cell(foot) == null && Nearest(p => Far(p, foot), c => Free(floor.Point(c), 60, totem)) is { } walkable) Put(totem, walkable);
            Put(rider, result[at[totem]].Position);
        }
        int locks = 0;
        foreach (int h in holders)
        {
            var where = result[at[h]].Position;
            if (Cell(where) == null && Nearest(p => Far(p, where), c => Free(floor.Point(c), 60, h)) is { } reached) Put(h, reached);
        }
        foreach (int h in holders.Where(h => objects[h].Class == LockedChest))
        {
            // A place in front of it: turned by eighths, else the nearest place that has one.
            int? Front(Vector3f p, int heading)
            {
                for (int k = 0; k < 8; k++)
                {
                    int turned = (heading + 32 * k) & 0xFF;
                    if (Cell(InFront(p, turned) with { Z = p.Z + 24 }) is { } c && MathF.Abs(floor.Point(c).Z - p.Z) <= 24 && survey.ClearWalk(floor.Point(c), p)) return turned;
                }
                return null;
            }
            var stands = result[at[h]];
            if (Front(stands.Position, stands.Heading) == null && Nearest(p => Far(p, stands.Position), c => Free(floor.Point(c), 60, h) && Front(floor.Point(c), stands.Heading) != null) is { } roomy)
            {
                Put(h, roomy);
                stands = result[at[h]];
            }
            if (Front(stands.Position, stands.Heading) is { } facing) result[at[h]] = stands with { Heading = facing };
            if (KeyOf(logic, name, h) is not { } key || !at.ContainsKey(key)) continue;
            var lies = result[at[key]].Position;
            locks++;
            if (Cell(lies) != null && Far(lies, stands.Position) >= ChestGuard.KeyAway) continue;
            bool Apart(Spyro2ScatterFloor.Place c, float apart) => Far(floor.Point(c), stands.Position) >= apart && Free(floor.Point(c), 60, key);
            if ((Nearest(p => Far(p, lies), c => Apart(c, ChestGuard.KeyAway)) ?? Nearest(p => -Far(p, stands.Position), c => Apart(c, 0))) is { } found) Put(key, found);
        }
        // The gems last, round where their holder now stands: as far and in the order the game has them, turned until there is floor.
        int near = 0;
        foreach (var group in gems)
        {
            var centre = result[at[group.Key]].Position;
            int k = 0;
            foreach (var gem in group.OrderBy(o => o.Index))
            {
                Vector3f? spot = null;
                for (int t = 0; t < 48 && spot == null; t++)
                {
                    double turn = Math.PI * 2 * (k + t) / 8 + (t / 8) * 0.35;
                    float reach = (t / 8) switch { 0 => 120, 1 => 150, 2 => 95, 3 => 180, 4 => 70, _ => 45 };
                    var p = new Vector3f(centre.X + reach * (float)Math.Cos(turn), centre.Y + reach * (float)Math.Sin(turn), centre.Z + 24);
                    if (Cell(p) is { } c && MathF.Abs(floor.Point(c).Z - centre.Z) <= 48 && floor.IsPlain(c) && Free(p with { Z = floor.Point(c).Z }, 30, gem.Index)) spot = p with { Z = floor.Point(c).Z };
                }
                Put(gem.Index, spot ?? centre);
                k++; near++;
            }
        }
        if (near > 0) notes.Add($"{near} gems lie around the chests and vases that give them.");
        if (locks > 0) notes.Add($"{(locks == 1 ? "The locked chest's key lies" : $"The {locks} locked chests' keys lie")} where Spyro walks from his start and back.");
        int strong = holders.Count(h => Opens(level, objects[h].Class) == Opening.OldGround), hops = holders.Count(h => objects[h].Class == HoppingVase);
        if (strong > 0) notes.Add($"{(strong == 1 ? "A strong chest" : $"{strong} strong chests")} only {name}'s own ground could open {(strong == 1 ? "is a basket" : "are baskets")} here, with the same gems: a flame or a charge opens {(strong == 1 ? "it" : "them")}.");
        if (hops > 0) notes.Add($"{(hops == 1 ? "The \"?\" vase bursts" : "The \"?\" vases burst")} at the first hit: the places it hopped to lay on {name}'s own ground.");
        return result;
    }

    /// <summary>The totems and what each carries.</summary>
    private static List<(int Totem, int Rider)> Riders(byte[] logic, string name, IReadOnlyList<YotdAreaObject> objects)
    {
        var own = YearOfTheDragonEverythingNew.OwnWords(logic, name, RiderWord + 1);
        return [.. objects.Where(o => o.Class == Totem && own.TryGetValue(o.Index, out var w) && w[RiderWord] >= 0 && w[RiderWord] < objects.Count).Select(o => (o.Index, own[o.Index][RiderWord]))];
    }

    private static Vector3f InFront(Vector3f chest, int heading)
    {
        double a = heading / 256.0 * Math.PI * 2;
        return new(chest.X + FrontReach * (float)Math.Cos(a), chest.Y + FrontReach * (float)Math.Sin(a), chest.Z);
    }

    private static int? KeyOf(byte[] logic, string name, int chest) =>
        YearOfTheDragonEverythingNew.OwnWords(logic, name, KeyWord + 1).TryGetValue(chest, out var w) ? w[KeyWord] : null;

    // -----------------------------------------------------------------------------------------------------------------
    // As the level is written (grounds made before this too).

    /// <summary>Writes a new ground's strong chests as baskets: the record of a basket with several gems differs from a strong
    /// chest's in its class and one tint word, and a basket's code wants its first own word 0, as a strong chest has it.</summary>
    internal static int OpenStrongChests(int level, IReadOnlyList<byte[]> records)
    {
        if (Opens(level, StrongChest) != Opening.OldGround || !records.Any(r => Class(r) == Basket)) return 0;
        int n = 0;
        foreach (var r in records.Where(r => Class(r) == StrongChest))
        {
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), Basket);
            r.AsSpan(RecordTint, 4).Clear();
            n++;
        }
        return n;
    }

    /// <summary>Takes a new ground's "?" vases their places: own word 0 points at [places, the one it is at (16 bits each), ...],
    /// and with no places left the next hit bursts it.</summary>
    internal static int StopHops(IReadOnlyList<byte[]> records, byte[] logic, byte[] ownData, int ownAt)
    {
        int n = 0;
        foreach (var r in records.Where(r => Class(r) == HoppingVase))
        {
            if (PlacesAt(r, logic, ownAt, ownAt + ownData.Length) is not int at) continue;
            ownData.AsSpan(at - ownAt, 4).Clear();
            n++;
        }
        return n;
    }

    private static int? PlacesAt(ReadOnlySpan<byte> record, byte[] logic, int ownAt, int ownEnd)
    {
        int own = I32(record, 0);
        if (own <= ownAt || own + 4 > ownEnd) return null;
        int at = I32(logic, own);
        return at > ownAt && at + 4 <= ownEnd ? at : null;
    }

    // -----------------------------------------------------------------------------------------------------------------
    // The finished level.

    /// <summary>Asks of every holder of a written main area how it opens, and that Spyro reaches it, its key, the place in front of a
    /// locked one and every gem it gives; and that they are worth what the level's own are (<see cref="YotdNewGround.HolderGems"/>).
    /// What the edits took out by hand is meant so (as a loose gem is) and leaves the sum. Only the level's own records (the first <paramref name="count"/>): what other games brought is checked with them. Throws in plain
    /// words at the first that fails.</summary>
    internal static void Check(YearOfTheDragonLevel level, YearOfTheDragonAreaData data, byte[] logic, YotdAreaEdits main, int count, int want, Action<Vector3f, string> require)
    {
        var own = YearOfTheDragonEverythingNew.OwnWords(logic, level.Name, 1);
        bool ByHand(YotdAreaObject o) => main.Find(o.Index)?.Removed == true;
        bool Gone(YotdAreaObject o) => o.Position.Z < -4096 || ByHand(o);
        HashSet<int> holders = [];
        int worth = 0;
        foreach (var o in data.Objects.Take(count))
        {
            if (ByHand(o)) want -= Worth([o]);
            else if (o.Class == WaitingGem && YotdEdits.GemValues.Contains(o.Byte50))
            {
                if (Gone(o)) throw new InvalidDataException($"{level.Name} is missing a gem of {o.Byte50} (object {o.Index}) that a chest gives. Put it back or try another seed.");
                require(o.Position, $"the gem #{o.Index} a chest gives");
                worth += o.Byte50;
                if (own.TryGetValue(o.Index, out var w) && w[0] >= 0 && w[0] < data.Objects.Count && !Gone(data.Objects[w[0]])) holders.Add(w[0]);
            }
            else if (Holds(o) && !Gone(o))
            {
                holders.Add(o.Index);
                worth += o.Byte50;
            }
        }
        foreach (var (totem, rider) in Riders(logic, level.Name, data.Objects))
        {
            Vector3f foot = data.Objects[totem].Position, stands = data.Objects[rider].Position;
            if (totem < count && !Gone(data.Objects[totem]) && !Gone(data.Objects[rider]) && MathF.Max(MathF.Abs(foot.X - stands.X), MathF.Abs(foot.Y - stands.Y)) > OnTotem)
                throw new InvalidDataException($"{level.Name}'s totem #{totem} carries {Name(data.Objects[rider].Class)} #{rider}, which stands elsewhere.");
        }
        foreach (int i in holders.Order())
        {
            var o = data.Objects[i];
            string what = $"{Name(o.Class)} #{i}";
            switch (Opens(level.Index, o.Class))
            {
                case null: throw new InvalidDataException($"{level.Name}'s {what} holds gems, and nothing says how it opens.");
                case Opening.OldGround: throw new InvalidDataException($"{level.Name}'s {what} opens only by something of the level's own ground.");
                case Opening.Places when PlacesLeft(level.Name, logic, i) != 0: throw new InvalidDataException($"{level.Name}'s {what} hops to places on the level's own ground.");
                case Opening.Key:
                    if (KeyOf(logic, level.Name, i) is not { } key || key < 0 || key >= data.Objects.Count || data.Objects[key].Class != ChestKey || Gone(data.Objects[key]))
                        throw new InvalidDataException($"{level.Name}'s {what} has no key.");
                    require(data.Objects[key].Position, $"the key of {what}");
                    require(InFront(o.Position, o.Heading), $"the front of {what}");
                    break;
            }
            require(o.Position, what);
        }
        if (worth != want) throw new InvalidDataException($"{level.Name}'s chests give {worth} gems on the new ground and {want} on its own. Try another seed.");
    }

    private static int PlacesLeft(string name, byte[] logic, int index)
    {
        var file = YearOfTheDragonLogicFile.Parse(logic, name);
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        return PlacesAt(logic.AsSpan(objectsAt + 8 + index * YotdAreaObject.RecordBytes, YotdAreaObject.RecordBytes), logic, ownAt, ownAt + ownLength) is int at
            ? BinaryPrimitives.ReadUInt16LittleEndian(logic.AsSpan(at)) : -1;   // (not to be read: not known to open)
    }
}
