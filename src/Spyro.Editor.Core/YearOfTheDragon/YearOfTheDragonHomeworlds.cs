using System.Buffers.Binary;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Where Spyro: Year of the Dragon (USA Rev 1) puts Spyro when he comes back into a homeworld, measured in the
/// emulator (2026-11-22, Sunny Villa's doorway in Sunrise Spring watched with write breakpoints):
/// <list type="bullet">
/// <item>walking into a doorway, 0x80053FD0 takes the doorway's record from the homeworld's doorway table (the ground
/// file's block after the sky: <see cref="YearOfTheDragonTerrainFile.PortalTable"/>; *0x8006C610 in memory) and keeps
/// its apex 128 units behind the opening, 62 down, as the place he reappears (0x800723CC), and the destination's level
/// from the record (+66);</item>
/// <item>leaving the level (Exit Level), he reappears there and walks out (state 17) to the level's RETURN PLACE in the
/// executable, then stands facing its heading: the slot of the level (byte table 0x8006711C, by level index), the slot's
/// place (0x80067144 + 8 x slot: x, y, z as 16-bit quarters of world units, and a word whose non-zero value walks him out
/// another way) and heading (bytes 0x80067214, 256ths of a turn). Load Game uses the same places (0x80058A48);</item>
/// <item>coming back from the homeworld's boss he stands at the homeworld's boss place (0x800672E8 + 16 x (home - 1):
/// x, y, z world words, 22 units over the floor less, heading word).</item>
/// </list>
/// All three tables lie after the code the game checksums (<see cref="YearOfTheDragonSongs.ChecksummedCodeEnd"/>). A new
/// ground for a homeworld moves its doorways, so the doorway records and these places move with them (<see cref="Executable"/>):
/// without that Spyro walked out of a level to where its doorway stood on the old ground, over nothing, and fell.</summary>
public static class YearOfTheDragonHomeworlds
{
    public const uint SlotTable = 0x8006711C, PlaceTable = 0x80067144, HeadingTable = 0x80067214, BossTable = 0x800672E8;
    public const int Slots = 25, Levels = 37;
    private const uint LoadAddress = 0x80010000;
    private const int ExeHeader = 0x800;

    /// <summary>Executable offset of a RAM address.</summary>
    public static int Offset(uint address) => (int)(address - LoadAddress) + ExeHeader;

    /// <summary>The release's slots (level index → slot; 0 also means none: only Sunny Villa has slot 0).</summary>
    private static readonly byte[] ReleaseSlots = [0, 0, 1, 2, 3, 4, 5, 0, 0, 0, 6, 7, 8, 9, 10, 11, 0, 0, 0, 12, 13, 14, 15, 16, 17, 0, 0, 0, 18, 19, 20, 21, 22, 23, 0, 0, 24];

    /// <summary>The homeworld a level belongs to (its homeworld itself for a homeworld).</summary>
    public static YearOfTheDragonLevel HomeOf(YearOfTheDragonLevel level) => YearOfTheDragonLevels.All[level.Index < 9 ? 0 : level.Index < 18 ? 9 : level.Index < 27 ? 18 : 27];

    /// <summary>The levels a homeworld's doorways lead to (with a return place each), in order.</summary>
    public static IReadOnlyList<YearOfTheDragonLevel> LevelsOf(YearOfTheDragonLevel home) =>
        [.. YearOfTheDragonLevels.All.Where(l => SlotOf(l) is not null && HomeOf(l).Index == home.Index && l.Index != home.Index)];

    /// <summary>A level's slot in the return places (null: the level has none).</summary>
    public static int? SlotOf(YearOfTheDragonLevel level) => level.Index == 1 ? 0 : level.Index < ReleaseSlots.Length && ReleaseSlots[level.Index] != 0 ? ReleaseSlots[level.Index] : null;

    /// <summary>Where Spyro stands coming back out of the level (editor units: the place's z is where the game holds him,
    /// <see cref="Spyro2.Spyro2TerrainCompiler.SpyroHeight"/> over the floor), the way he faces then (0-255), the place's other word.</summary>
    public static (Vector3f At, int Heading, int Flag)? ReturnOf(byte[] exe, YearOfTheDragonLevel level)
    {
        Check(exe);
        if (SlotOf(level) is not int slot) return null;
        int at = Offset(PlaceTable) + 8 * slot;
        short x = BinaryPrimitives.ReadInt16LittleEndian(exe.AsSpan(at)), y = BinaryPrimitives.ReadInt16LittleEndian(exe.AsSpan(at + 2)), z = BinaryPrimitives.ReadInt16LittleEndian(exe.AsSpan(at + 4));
        return (new(x / 4f, y / 4f, z / 4f), exe[Offset(HeadingTable) + slot], BinaryPrimitives.ReadInt16LittleEndian(exe.AsSpan(at + 6)));
    }

    /// <summary>Where Spyro stands coming back from the homeworld's boss (editor units) and the game's heading word for it.</summary>
    public static (Vector3f At, int Heading)? BossReturnOf(byte[] exe, YearOfTheDragonLevel home)
    {
        Check(exe);
        if (home.Kind != YearOfTheDragonLevelKind.Homeworld) return null;
        int at = Offset(BossTable) + 16 * (home.Index / 9);
        return (new(BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(at)) / 16f, BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(at + 4)) / 16f, BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(at + 8)) / 16f),
            BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(at + 12)));
    }

    /// <summary>The levels behind a homeworld's doorways, in the doorways' order (its four levels, its speedway and its friend's;
    /// Midnight Mountain's seventh is the Super Bonus Round), for <see cref="RandomLevelOptions.DoorwayLooks"/>; null for other levels.</summary>
    public static string? Behind(YearOfTheDragonLevel level) => YearOfTheDragonTerrainCompiler.DoorwayCount(level) is not (var n and > 0) ? null
        : DoorwayStyles.Behind(Enumerable.Range(1, n).Select(k => k == 7 ? 36 : level.Index + k).Select(i => (i, RandomLevelLooks.YotdKeyFor(YearOfTheDragonLevels.All[i].Name))));

    /// <summary>The places a homeworld's random level keeps (<see cref="RandomLevelOptions.Doorways"/>): one for each doorway
    /// (<see cref="YearOfTheDragonTerrainCompiler.DoorwayCount"/>, in their order) and one where Spyro comes back from the
    /// boss (up to <see cref="MaxPlaces"/>); 0 for other levels.</summary>
    public static int Places(YearOfTheDragonLevel level) => YearOfTheDragonTerrainCompiler.DoorwayCount(level) is var n and > 0 ? Math.Min(n + 1, MaxPlaces) : 0;

    /// <summary>The most places asked of a random level (more often failed to fit: Midnight Mountain's seven doorways take them
    /// all, and its way back from the boss goes by Spyro's start).</summary>
    public const int MaxPlaces = 7;

    /// <summary>A homeworld level's id as its doorway records name it (11-16, 21-26, 31-36, 41-46, 50) as a level index
    /// (null: none).</summary>
    public static int? IndexOfId(int id) => id == 50 ? 36 : id / 10 is >= 1 and <= 4 && id % 10 is >= 1 and <= 8 ? (id / 10 - 1) * 9 + id % 10 : null;

    /// <summary>Objects that stand this near a doorway's bottom middle (or the boss's place), across, and within
    /// <see cref="AttachHeight"/> of its floor, move with it as one piece (Moneybags and the cage at a friend's doorway, a
    /// doorway's signs): the game's people and gates keep their places round the doorway.</summary>
    public const float AttachRadius = 340, AttachHeight = 260;

    /// <summary>Objects at the same spot as another (within this many units across, <see cref="StackHeight"/> up: the parts of
    /// a balloon, an egg on its stand) are placed together (<see cref="Stacks"/>).</summary>
    public const float StackRadius = 40, StackHeight = 96;

    /// <summary>How high over the floor Spyro stands where he walks out to (the release's: 22-25 units).</summary>
    public const float WalkOutLow = 16, WalkOutHigh = 32;

    /// <summary>Where a return place goes when the game's own, carried with its doorway, has no floor under it on the new
    /// ground: this far straight out in front of the doorway (the release's lie 160-250 in front).</summary>
    public const float FrontDistance = 170;

    /// <summary>One of a homeworld's fixed places on its old ground and where it stands on the new (scene units before the
    /// new ground is turned into place): its bottom middle, its floor, the way out (0-255). <see cref="Map"/> carries a point
    /// of the old ground near it to the new ground as one rigid piece (turned by the change of the way out).</summary>
    public sealed record Anchor(Vector3f OldAt, float OldFloor, int OldOut, Vector3f NewAt, float NewFloor, int NewOut)
    {
        public int Turn => (NewOut - OldOut) & 0xFF;
        public Vector3f Map(Vector3f p)
        {
            double a = Turn / 256.0 * Math.PI * 2, c = Math.Cos(a), s = Math.Sin(a);
            double x = p.X - OldAt.X, y = p.Y - OldAt.Y;
            return new((float)(NewAt.X + x * c - y * s), (float)(NewAt.Y + x * s + y * c), p.Z - OldFloor + NewFloor);
        }
        public int MapHeading(int heading) => (heading + Turn) & 0xFF;
    }

    /// <summary>A homeworld's fixed places moved onto a new ground: each doorway (from its old record's outline to its new
    /// opening, <paramref name="openings"/> by doorway number) and the boss's place (the executable's, to
    /// <paramref name="bossSpot"/>); the objects that stand at them (<see cref="AttachRadius"/>; not its gems, eggs,
    /// creatures, unseen helpers or the doorway markers, which have their own places) with their new places and headings;
    /// the return places of the doorways' levels and of the boss (world units, <see cref="YotdNewGround.Returns"/>, before
    /// the turn into place: <paramref name="toWorld"/> turns a scene point into the level's).</summary>
    public static (Dictionary<int, (Vector3f At, int Heading)> Attached, List<(int Level, Vector3f At, int Heading, float Above, Vector3f Front)> Returns, List<string> Notes) Anchors(
        YearOfTheDragonLevel home, YearOfTheDragonAreaData data, YearOfTheDragonTerrainFile file, byte[] exe, IReadOnlyList<YotdDoorway> doors,
        IReadOnlyDictionary<int, (Vector3f At, int Heading, IReadOnlyList<Vector3f> Outline)> openings, DoorwaySpot? bossSpot, (Vector3f At, int Heading)? start = null)
    {
        List<(Anchor A, int Level)> anchors = [];
        List<(int Level, Vector3f At, int Heading, float Above, Vector3f Front)> returns = [];
        List<string> notes = [];
        foreach (var door in doors)
        {
            if (door.Record < 0 || door.Outline.Count != 5 || !openings.TryGetValue(door.Param, out var open)) continue;
            int id = file.PortalLevel(door.Record);
            if (IndexOfId(id) is not int index || ReturnOf(exe, YearOfTheDragonLevels.All[index]) is not var (target, heading, _))
                throw new InvalidDataException($"{home.Name}'s doorway {door.Param} leads to a level the editor doesn't know (id {id}).");
            var o = door.Outline;
            var oldAt = new Vector3f((o[0].X + o[4].X) / 2, (o[0].Y + o[4].Y) / 2, MathF.Min(o[0].Z, o[4].Z));
            var n = open.Outline;
            var newAt = new Vector3f((n[0].X + n[4].X) / 2, (n[0].Y + n[4].Y) / 2, MathF.Min(n[0].Z, n[4].Z));
            var a = new Anchor(oldAt, oldAt.Z, heading, newAt, newAt.Z, open.Heading);
            anchors.Add((a, index));
            // How high over the floor under it the game holds Spyro there (the floor in front of a doorway can lie lower than
            // the doorway's own: Molten Crater's 25 units). Evening Lake's five raised doorways have him jump down to a place
            // in the air (the place's other word: walking out another way, states 40-41, which on a new ground's level floor
            // left him standing in state 41, unable to move, in the emulator): on a new ground every doorway walks him out
            // (state 17) to stand on the floor in front of it (Write clears that word).
            float above = Math.Clamp(target.Z - (FloorBelow(data, target) ?? oldAt.Z), WalkOutLow, WalkOutHigh);
            double way = open.Heading / 256.0 * Math.PI * 2;
            returns.Add((index, a.Map(target), a.MapHeading(heading), above, new(newAt.X + FrontDistance * (float)Math.Cos(way), newAt.Y + FrontDistance * (float)Math.Sin(way), newAt.Z + above)));
        }
        if (BossReturnOf(exe, home) is var (bossAt, bossHeading))
        {
            // Its own place of the random level's, else (none left: Midnight Mountain's seven doorways fill the random levels'
            // places) by Spyro's start.
            var (spotAt, spotOut) = bossSpot is { } s ? (s.Position, (s.Heading + 128) & 0xFF) : start is { } st ? (st.At, st.Heading & 0xFF)
                : throw new InvalidDataException($"{home.Name}'s random level has no place for the way back from its boss: make it again with its doorways.");
            float floor = FloorBelow(data, bossAt) ?? bossAt.Z - Spyro2.Spyro2TerrainCompiler.SpyroHeight;
            var a = new Anchor(bossAt with { Z = floor }, floor, bossHeading & 0xFF, spotAt, spotAt.Z, spotOut);
            anchors.Add((a, home.Index));
            float above = Math.Clamp(bossAt.Z - floor, WalkOutLow, WalkOutHigh);
            returns.Add((home.Index, a.Map(bossAt), (bossHeading & ~0xFF) | a.MapHeading(bossHeading), above, spotAt with { Z = spotAt.Z + above }));
        }
        Dictionary<int, (Vector3f, int)> attached = [];
        foreach (var obj in data.Objects)
        {
            if (obj.Class is YearOfTheDragonTerrainCompiler.DoorwayMarker || YearOfTheDragonNewGroundObjects.Role(obj) is "start" or "gem" or "container" or "egg" or "enemy" or "fodder" or "helper") continue;
            var near = anchors.Select(x => x.A).Where(x => MathF.Abs(obj.Position.Z - x.OldFloor) <= AttachHeight)
                .Select(x => (A: x, D: MathF.Sqrt((obj.Position.X - x.OldAt.X) * (obj.Position.X - x.OldAt.X) + (obj.Position.Y - x.OldAt.Y) * (obj.Position.Y - x.OldAt.Y))))
                .Where(x => x.D <= AttachRadius).OrderBy(x => x.D).FirstOrDefault();
            if (near.A is null) continue;
            attached[obj.Index] = (near.A.Map(obj.Position), near.A.MapHeading(obj.Heading));
        }
        if (attached.Count > 0) notes.Add($"{attached.Count} of {home.Name}'s people and things that stand at its doorways (or where Spyro comes back from its boss) moved with them.");
        return (attached, returns, notes);
    }

    /// <summary>The old ground's floor under a point (its highest collision under it, at most 64 over it), or null.</summary>
    public static float? FloorBelow(YearOfTheDragonAreaData data, Vector3f p)
    {
        float? best = null;
        foreach (var t in data.Collision)
        {
            if (Triangle(t.A, t.B, t.C, p.X, p.Y) is not float z || z > p.Z + 64) continue;
            if (best is null || z > best) best = z;
        }
        return best;
    }

    private static float? Triangle(Vector3f a, Vector3f b, Vector3f c, float x, float y)
    {
        float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
        if (MathF.Abs(d) < 1e-3f) return null;
        float u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, v = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d, w = 1 - u - v;
        if (u < -1e-4f || v < -1e-4f || w < -1e-4f) return null;
        return u * a.Z + v * b.Z + w * c.Z;
    }

    /// <summary>Objects standing at one spot (<see cref="StackRadius"/>): each stack's first object that is not a gem, egg or
    /// creature leads (placed as itself) and the others follow it, keeping their places beside it and their headings turned as
    /// its (the parts of a balloon; an egg on its stand). Gems, gem holders, the start and the unseen helpers stand alone.
    /// An egg beneath its cover leads its stack. Returns follower index → leader index.</summary>
    public static Dictionary<int, int> Stacks(IReadOnlyList<YotdAreaObject> objects, IReadOnlySet<int> fixedPlaces)
    {
        var free = objects.Where(o => !fixedPlaces.Contains(o.Index) && YearOfTheDragonNewGroundObjects.Role(o) is not ("start" or "gem" or "container" or "helper")).ToList();
        Dictionary<int, int> follows = [];
        foreach (var o in free)
        {
            if (follows.ContainsKey(o.Index) || YearOfTheDragonNewGroundObjects.Role(o) is "egg" or "enemy" or "fodder") continue;
            foreach (var other in free)
            {
                if (other.Index == o.Index || follows.ContainsKey(other.Index) || follows.ContainsValue(other.Index)) continue;
                float dx = other.Position.X - o.Position.X, dy = other.Position.Y - o.Position.Y, dz = other.Position.Z - o.Position.Z;
                if (dx * dx + dy * dy <= StackRadius * StackRadius && MathF.Abs(dz) <= StackHeight) follows[other.Index] = o.Index;
            }
        }
        // Sunrise Spring's egg is 32 below the origin of its cover. If that origin is
        // grounded first, the egg goes underground. Seat the egg and carry the entire
        // stack up with it, preserving the original offsets and headings.
        foreach (var egg in free.Where(o => YearOfTheDragonNewGroundObjects.Role(o) == "egg"))
        {
            if (!follows.TryGetValue(egg.Index, out int leader) ||
                free.First(o => o.Index == leader).Position.Z <= egg.Position.Z) continue;
            follows.Remove(egg.Index);
            foreach (int id in follows.Where(p => p.Value == leader).Select(p => p.Key).ToList())
                follows[id] = egg.Index;
            follows[leader] = egg.Index;
        }
        return follows;
    }

    /// <summary>Refuses an executable whose slots are not the release's (another version of the game).</summary>
    public static void Check(byte[] exe)
    {
        if (exe.Length < Offset(BossTable) + 64) throw new InvalidDataException("The Year of the Dragon executable is too short.");
        if (!exe.AsSpan(Offset(SlotTable), ReleaseSlots.Length).SequenceEqual(ReleaseSlots))
            throw new InvalidDataException("This Year of the Dragon executable's homeworld return places differ from the USA Rev 1 release.");
    }

    /// <summary>The executable with the return places the edits' new homeworld grounds give their levels (<see cref="YotdNewGround.Returns"/>);
    /// the same array when none do. Every byte written lies after the code the game checks.</summary>
    public static byte[] Executable(byte[] exe, YotdEdits edits)
    {
        var returns = edits.Areas.Where(a => a.Area == 0 && a.NewGround is { Returns.Count: > 0 }).SelectMany(a => a.NewGround!.Returns!).ToList();
        if (returns.Count == 0) return exe;
        Check(exe);
        if (PlaceTable <= YearOfTheDragonSongs.ChecksummedCodeEnd) throw new InvalidOperationException("The return places must lie after the code the game checks.");
        byte[] result = (byte[])exe.Clone();
        foreach (var r in returns) Write(result, r);
        return result;
    }

    /// <summary>Writes one return place (<see cref="YotdNewGround.Returns"/>: [level index, x, y, z world units, heading 0-255]).</summary>
    public static void Write(byte[] exe, int[] r)
    {
        if (r.Length != 5 || r[0] < 0 || r[0] >= Levels) throw new InvalidDataException("A homeworld's return place is not laid out as the game's.");
        var level = YearOfTheDragonLevels.All[r[0]];
        if (level.Kind == YearOfTheDragonLevelKind.Homeworld)
        {
            // The boss place: [home, x, y, z, heading word].
            int b = Offset(BossTable) + 16 * (level.Index / 9);
            for (int k = 0; k < 3; k++) BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(b + 4 * k), r[1 + k]);
            BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(b + 12), r[4]);
            return;
        }
        if (SlotOf(level) is not int slot) throw new InvalidDataException($"{level.Name} has no return place in its homeworld.");
        int at = Offset(PlaceTable) + 8 * slot;
        for (int k = 0; k < 3; k++)
        {
            int q = (int)Math.Round(r[1 + k] / 4.0);
            if (q is < 0 or > short.MaxValue) throw new InvalidDataException($"{level.Name}'s return place lies outside the game's space.");
            BinaryPrimitives.WriteInt16LittleEndian(exe.AsSpan(at + 2 * k), (short)q);
        }
        // He walks out (state 17) to stand there, as from every doorway but Evening Lake's five raised ones.
        BinaryPrimitives.WriteInt16LittleEndian(exe.AsSpan(at + 6), 0);
        exe[Offset(HeadingTable) + slot] = (byte)(r[4] & 0xFF);
    }
}
