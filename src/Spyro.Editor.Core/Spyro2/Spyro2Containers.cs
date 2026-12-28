using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro 2's gem containers and what opens them (read from the levels' code, 2026-12-23, and played).
/// <list type="bullet">
/// <item>the basket (200) on any hit; the striped vase (201) on a charge; the vase of class 202 on a headbash; the clam of
/// class 209 on a charge, and on a flame while the thing it names is out; 207 by flames in time, 208 (a balloon) by any hit, but it
/// floats: Spyro's flame and charge meet it from a jump only when it hangs right over his floor;</item>
/// <item>the strong chest (203) on none of these: its rocket (204) has to fly into it, or a supercharged Spyro. 201, 202 and
/// 203 are one piece of code, which only asks the class which hit opens it;</item>
/// <item>the vase with the question mark (206) hops to the next place of a list with every hit and breaks at the last.</item>
/// </list>
/// The rocket's way, the supercharge's run and the hopping vase's places are the level's own ground. On a new ground the rocket
/// flew past the chest and the later places had no floor, so the gems in them could not be had (588 gems in 14 of the 21 levels of a Random
/// Game). A made level therefore has the level's own container of a kind that opens anywhere in their place, with the same
/// number, so that the gems hidden in it (class 128, which name their container by number) come out of it.
/// <para>The metal box a power-up is for (<see cref="Powers.Spyro2Powers.AddMetalBox"/>) is empty in its own game. Up to
/// three gems hidden in the level's fullest container move into it (<see cref="Fill"/>): they name the box instead.</para></summary>
public static class Spyro2Containers
{
    public const int HiddenGem = 128, Basket = 200, StripedVase = 201, StrongChest = 203, Rocket = 204, HoppingVase = 206, Balloon = 208, Clam = 209;
    /// <summary>What no fire opens: for a charge, a headbash, a rocket or a power-up (186: the metal box).</summary>
    internal static IReadOnlyList<int> Shut { get; } = [StripedVase, 202, StrongChest, Clam, 186];

    /// <summary>How high over the floor a balloon may hang for a jump to meet it (played: five of five opened at the floor, none of
    /// two with 79 units under it, where Spyro jumps some 40).</summary>
    internal const float BalloonReach = 24;

    /// <summary>Containers that need something of the level's own ground.</summary>
    public static bool NeedsOwnGround(int cls) => cls is StrongChest or HoppingVase;

    /// <summary>Whether a level's containers are changed: a playable level the editor made (<see cref="Spyro2NewGround.CheckCompletion"/>).</summary>
    public static bool Changes(Spyro2LevelEdits? edits) => edits?.NewGround is { IsEmpty: false, CheckCompletion: true };

    private const int VaseBytes = 28, TableWord = 0x18;

    /// <summary>One container that becomes another: the object, and the placed object it becomes like.</summary>
    internal sealed record Swap(int Index, int Like, int Into);

    /// <summary>What takes the place of each strong chest and hopping vase still in the level: the level's striped vase, else
    /// its basket, else its clam (Aquaria Towers).</summary>
    internal static IReadOnlyList<Swap> Swaps(IReadOnlyList<byte[]> records, IReadOnlyList<byte[]> release, IReadOnlySet<int> fixups)
    {
        var away = Enumerable.Range(0, records.Count).Where(i => NeedsOwnGround(Class(records[i])) && records[i][0x48] < 0x80).ToList();
        if (away.Count == 0) return [];
        int Like(int cls) => Enumerable.Range(0, release.Count).FirstOrDefault(i => Class(release[i]) == cls && I32(release[i], 0) is var own and > 0
            && (cls != StripedVase || fixups.Contains(own + TableWord)), -1);
        foreach (int cls in new[] { StripedVase, Basket, Clam })
            if (Like(cls) is >= 0 and var like) return [.. away.Select(i => new Swap(i, like, cls))];
        return [];
    }

    /// <summary>The rockets of the level, which have nothing to fly into any more.</summary>
    internal static IReadOnlyList<int> Rockets(IReadOnlyList<byte[]> records) =>
        [.. Enumerable.Range(0, records.Count).Where(i => Class(records[i]) == Rocket && records[i][0x48] < 0x80)];

    /// <summary>The record of <paramref name="like"/> at the place of <paramref name="r"/>, with its number of gems and its own data.</summary>
    internal static byte[] Record(byte[] r, byte[] like)
    {
        byte[] made = (byte[])like.Clone();
        foreach (var (at, length) in new[] { (0x00, 4), (0x0C, 12), (0x44, 3), (0x50, 1) }) r.AsSpan(at, length).CopyTo(made.AsSpan(at));
        return made;
    }

    /// <summary>Its own data as the new kind keeps it: the vase's 24 bytes of state and the pointer to its table of swings (the
    /// level's vases share one), the basket's word, the clam's "beside nothing". <paramref name="block"/> is block 9 (its data at
    /// <paramref name="own"/> less <paramref name="blockAt"/>); returns the pointer words the data no longer has, and the new
    /// one with its target.</summary>
    internal static (IReadOnlyList<int> Gone, (int At, int Target)? New) OwnData(Swap swap, byte[] block, int blockAt, int own, int next, int likeTable, IReadOnlyCollection<int> fixups)
    {
        int size = swap.Into == StripedVase ? VaseBytes : 4;
        if (own + size > next) throw new InvalidDataException($"Object {swap.Index}'s own data is not laid out as the game's.");
        block.AsSpan(own - blockAt, size).Clear();
        if (swap.Into == Clam) BinaryPrimitives.WriteInt32LittleEndian(block.AsSpan(own - blockAt), -1);
        return ([.. fixups.Where(f => f >= own && f < own + size)], swap.Into == StripedVase ? (own + TableWord, likeTable) : null);
    }

    internal const int Table = TableWord;

    /// <summary>How far from their container the gems hidden in it land, in the order tried (the games have them about 130 units
    /// off, nineteen in twenty of a container that stays where it is within 290).</summary>
    private static readonly float[] Reaches = [120, 150, 95, 180, 70, 45];
    private const float ContainerRoom = 60, GemRoom = 30;

    /// <summary>A made level's hidden gems beside their container. A gem hidden in a container (class 128) stands in the file where
    /// it lands: once the container is gone it flies there. The placing gave each of them a place of its own like any gem, up to
    /// 5,500 units off, so an opened chest threw its gems across the level. A container Spyro can't walk to goes to the nearest
    /// floor where he can. No dice in it: the same level gives the same places. Everything else stays where it is.</summary>
    internal static byte[] Settle(Spyro2Level level, byte[] entry)
    {
        var data = Spyro2LevelData.Parse(level, entry);
        var logic = Spyro2LevelData.Subfile(entry, level.Name)[3];
        int Own(Spyro2Object o) => logic.Offset + (int)o.PropertiesOffset;
        var hidden = data.Objects.Where(o => o.Class == HiddenGem && o.Gems > 0).Select(o => (Gem: o, Container: BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(Own(o)))))
            .Where(h => h.Container >= 0 && h.Container < data.Objects.Count && !data.Objects[h.Container].Removed).GroupBy(h => h.Container).OrderBy(g => g.Key).ToList();
        var balloons = data.Objects.Where(o => o.Class == Balloon && !o.Removed && o.Record[0x48] < 0x80).ToList();
        if (hidden.Count == 0 && balloons.Count == 0) return entry;
        var floor = Spyro2ScatterFloor.From(data);
        var survey = floor.Survey(data.Start, requireReturn: true);
        if (survey.Walk.Count == 0) return entry;
        entry = (byte[])entry.Clone();
        int objectsAt = logic.Offset + Spyro2LogicFile.Parse(entry.AsSpan(logic.Offset, logic.Size).ToArray(), level.Name).Block(Spyro2LogicFile.ObjectBlock).At + 8;
        var waiting = hidden.SelectMany(g => g).Select(h => h.Gem.Index).ToHashSet();
        var stand = data.Objects.Where(o => !o.Removed && !waiting.Contains(o.Index)).ToDictionary(o => o.Index, o => o.Position);
        static float Flat(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        bool Free(Vector3f p, float room, int but) => !stand.Any(o => o.Key != but && Flat(o.Value, p) < room && MathF.Abs(o.Value.Z - p.Z) < 120);
        Spyro2ScatterFloor.Place? Reached(Vector3f p, float up, float down) => floor.Under(p, up, down) is { } c && survey.Reached(c) ? c : null;
        void Put(Spyro2Object o, Vector3f p, bool lands)
        {
            foreach (int at in lands ? new[] { objectsAt + o.Index * Spyro2Object.RecordBytes + 0x0C, Own(o) + 4 } : [objectsAt + o.Index * Spyro2Object.RecordBytes + 0x0C])
                foreach (var (k, v) in new[] { (0, p.X), (4, p.Y), (8, p.Z) }) BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(at + k), (int)MathF.Round(v * 16));
            stand[o.Index] = p;
        }
        // The nearest floor Spyro walks to.
        void ToTheWalk(Spyro2Object o)
        {
            var near = survey.Order.Where(c => survey.Openness(c) >= 2 && Free(floor.Point(c), ContainerRoom, o.Index)).Select(floor.Point)
                .OrderBy(p => Flat(p, o.Position) + 2 * MathF.Abs(p.Z - o.Position.Z)).Take(1).ToList();
            if (near.Count == 1) Put(o, near[0], false);
        }
        // (In its own level a balloon hangs over a ledge, a slope or a way through the air, up to 540 units high.)
        foreach (var o in balloons.Where(o => floor.Under(o.Position, 24, BalloonReach) is not { } c || !survey.Reached(c)))
            if (Reached(o.Position, 24, 600) is { } below) Put(o, o.Position with { Z = floor.Point(below).Z }, false);
            else ToTheWalk(o);
        foreach (var group in hidden)
        {
            var container = data.Objects[group.Key];
            if (Reached(stand[container.Index], 24, 96) is null) ToTheWalk(container);
            var centre = stand[container.Index];
            var foot = Reached(centre, 24, 96) is { } under ? floor.Point(under) : centre;
            int k = 0;
            foreach (var (gem, _) in group.OrderBy(h => h.Gem.Index))
            {
                float over = floor.Under(gem.Position, 24, 96) is { } was && gem.Position.Z - floor.Point(was).Z is var z and >= 0 and <= 64 ? z : 32;
                Vector3f? spot = null;
                for (int t = 0; t < 8 * Reaches.Length && spot is null; t++)
                {
                    double turn = Math.PI * 2 * (k + t) / 8 + t / 8 * 0.35;
                    var p = new Vector3f(foot.X + Reaches[t / 8] * (float)Math.Cos(turn), foot.Y + Reaches[t / 8] * (float)Math.Sin(turn), foot.Z);
                    if (Reached(p, 48, 48) is { } c && floor.IsPlain(c) && floor.IsLevel(c) && Free(p with { Z = floor.Point(c).Z }, GemRoom, gem.Index) && survey.ClearWalk(foot, p with { Z = floor.Point(c).Z }))
                        spot = p with { Z = floor.Point(c).Z };
                }
                Put(gem, (spot ?? foot) is var at ? at with { Z = at.Z + over } : default, true);
                k++;
            }
        }
        return entry;
    }

    /// <summary>How many hidden gems a metal box takes over, and how many stay in the container they come from.</summary>
    internal const int BoxGems = 3, Stay = 1;

    /// <summary>The hidden gems of a level that its metal box can take: the best of the container that holds the most, which keeps
    /// one. Empty: no container holds two.</summary>
    public static IReadOnlyList<int> Spare(Spyro2LevelData data, byte[] entry)
    {
        var logic = Spyro2LevelData.Subfile(entry, data.Level.Name)[3];
        var fullest = data.Objects.Where(o => o.Class == HiddenGem && o.Gems > 0 && !o.Removed)
            .Select(o => (o.Index, o.Gems, Container: BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(logic.Offset + (int)o.PropertiesOffset))))
            .Where(h => h.Container >= 0 && h.Container < data.Objects.Count && !data.Objects[h.Container].Removed && data.Objects[h.Container].Class != Powers.Spyro2Powers.MetalBoxClass)
            .GroupBy(h => h.Container).Where(g => g.Count() > Stay).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Sum(h => h.Gems)).ThenBy(g => g.Key).FirstOrDefault();
        return fullest is null ? [] : [.. fullest.OrderByDescending(h => h.Gems).ThenBy(h => h.Index).Take(Math.Min(BoxGems, fullest.Count() - Stay)).Select(h => h.Index)];
    }

    /// <summary>A level's data with the gems <see cref="Spare"/> names in the metal box <paramref name="box"/> (an object's number).
    /// <see cref="Settle"/> then has them land beside it.</summary>
    internal static byte[] Fill(Spyro2Level level, byte[] entry, int box)
    {
        var data = Spyro2LevelData.Parse(level, entry);
        if (Spare(data, entry) is not { Count: > 0 } gems) return entry;
        var logic = Spyro2LevelData.Subfile(entry, level.Name)[3];
        entry = (byte[])entry.Clone();
        foreach (int gem in gems) BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(logic.Offset + (int)data.Objects[gem].PropertiesOffset), box);
        return entry;
    }

    /// <summary>The metal box beside a power-up in a finished level (null: none): the last one, brought after the level's own.</summary>
    internal static int? PowerBox(Spyro2LevelData data) =>
        data.Objects.LastOrDefault(o => o.Class == Powers.Spyro2Powers.MetalBoxClass && !o.Removed) is { } box ? box.Index : null;

    /// <summary>The gems of a finished level that Spyro can't have, by the container that keeps them (empty is right). On a level's
    /// own ground each has its way (the rocket beside it, the supercharge's run).</summary>
    public static IReadOnlyList<(int Container, int Class, int Gems)> Locked(Spyro2LevelData data, byte[] entry, bool ownGround)
    {
        if (ownGround) return [];
        var logic = Spyro2LevelData.Subfile(entry, data.Level.Name)[3];
        Dictionary<int, int> held = [];
        foreach (var o in data.Objects.Where(o => o.Class == HiddenGem && o.Gems > 0))
        {
            int container = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(logic.Offset + (int)o.PropertiesOffset));
            held[container] = held.GetValueOrDefault(container) + o.Gems;
        }
        // A balloon no jump meets keeps what it holds, its own gems too.
        HashSet<int> high = [];
        var balloons = data.Objects.Where(o => o.Class == Balloon && !o.Removed && o.Record[0x48] < 0x80).ToList();
        if (balloons.Count > 0)
        {
            var floor = Spyro2ScatterFloor.From(data);
            foreach (var o in balloons.Where(o => floor.Under(o.Position, 24, BalloonReach) is null)) { high.Add(o.Index); held[o.Index] = held.GetValueOrDefault(o.Index) + o.Gems; }
        }
        // A metal box waits for a power-up that breaks it.
        bool power = data.Objects.Any(o => o.Class == Powers.Spyro2Powers.GateClass && !o.Removed && o.Record[0x48] < 0x80
            && Powers.Spyro2Powers.KindOfType(BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(logic.Offset + (int)o.PropertiesOffset + 4 * Powers.Spyro2Powers.PowerWord))) is Powers.PowerKind.Superflame or Powers.PowerKind.Supercharge);
        return [.. held.Where(h => h.Value > 0 && (h.Key < 0 || h.Key >= data.Objects.Count || data.Objects[h.Key].Removed || NeedsOwnGround(data.Objects[h.Key].Class) || high.Contains(h.Key)
                || data.Objects[h.Key].Class == Powers.Spyro2Powers.MetalBoxClass && !power))
            .Select(h => (h.Key, h.Key >= 0 && h.Key < data.Objects.Count ? data.Objects[h.Key].Class : -1, h.Value)).OrderBy(x => x.Key)];
    }

    private static int Class(byte[] r) => BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36));
    private static int I32(byte[] r, int at) => BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(at));
}
