using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>One of a level's sub-area doorways as its main area has it: the portal object (class
/// <see cref="YearOfTheDragonSubDoorways.PortalClass"/>, unseen) whose own area is the main area, the sub-area it leads to,
/// its record's place and heading (where Spyro comes back out of the sub-area, facing that way) and its own data's words.</summary>
public sealed record YotdSubDoor(int Index, int Area, Vector3f Record, int Heading, IReadOnlyList<int> Words)
{
    /// <summary>The middle of the doorway's trigger box (editor units).</summary>
    public Vector3f Box => new(Words[0] / 16f, Words[1] / 16f, Words[2] / 16f);
}

/// <summary>A level's sub-area doorways on a new ground (Spyro: Year of the Dragon, USA Rev 1, measured 2026-11-22).
/// <list type="bullet">
/// <item><b>The portal.</b> Every area's object file holds a copy of every portal of the level (class 0x3FE, an unseen
/// helper); each copy's own data (19 words) is: 0-2 its trigger box's middle (world units), 3-4 the box's half length and
/// half width, 5 its turn (0-255); 6-11 a second box the same way (where Spyro stands after coming through it: the portal
/// waits until he has left it, plus 1,024 units, before it can take him again); 12 its partner (the portal at the other
/// end, by its number in that same file); 13 the area it leads to; 14 how far above or below the trigger's middle Spyro
/// may be; 15 the same for the second box; 16 the area it stands in; 17-18 how the arrival looks (copied by the game when
/// it takes Spyro through). The level's code (e.g. 0x8007A318 in Sunny Villa's) runs only the copies of the area Spyro is
/// in: when he is inside the box (0x80036244: his offset turned by the box's turn, within the half sizes, and within word 14
/// above or below) it calls 0x80052998 with the area and the partner's record, which puts him at the partner's RECORD
/// place, facing its record heading (+0x46), in the area loaded.</item>
/// <item><b>So</b> walking into a sub-area takes the main area's copy of the main-area portal (its box), and coming back
/// out puts Spyro at the record of the copy that the SUB-AREA's file holds of that same portal. Moving a doorway moves the
/// box, the second box and the record of that portal in every area's file (<see cref="Patch"/>).</item>
/// <item><b>On a new ground</b> the doorway's old ground piece is gone (a cave mouth, a door, a tower's foot): a doorway
/// frame stands at a place the random level keeps (<see cref="WithFrames"/>, the homeworlds' doorway frames, open: the
/// trigger box stands in the opening), the portal moves into it (<see cref="Rows"/>), and the people and things that stood
/// at the old doorway move with it as one piece (signs, Moneybags, the doorway's look: <see cref="Attached"/>).</item>
/// <item><b>Doors with a condition.</b> In the game a friend's doorway or one Moneybags keeps is closed by a piece of the
/// old ground that the level's code opens (a moving door: class 0x3E1 restarts the ground animation when the friend's
/// level's first egg is in (0x800703E0 + level, bit 0); Moneybags' payment the same way). A new ground has no such piece,
/// so the condition is kept by the editor's code: the portal's record byte +0x50 (0xFF in every release portal) names it,
/// and the level's class table sends the portal class through <see cref="YearOfTheDragonDoorGates"/>, which runs the
/// game's own portal code only when the condition is met (the friend's first egg, or Moneybags' row paid).</item>
/// </list></summary>
public static class YearOfTheDragonSubDoorways
{
    public const int PortalClass = 0x3FE, OwnWords = 19;
    public const int WBox = 0, WLong = 3, WWide = 4, WTurn = 5, WBack = 6, WBackLong = 9, WBackWide = 10, WBackTurn = 11, WPartner = 12, WTo = 13, WReach = 14, WBackReach = 15, WOwn = 16;
    /// <summary>The record byte that names a doorway's condition (<see cref="NoGate"/> in the release).</summary>
    public const int GateByte = 0x50, NoGate = 0xFF;
    /// <summary>A condition: Moneybags' price-table row paid (0x80 | row) or a friend's level's first egg (0xC0 | level).</summary>
    public const int PaidGate = 0x80, FriendGate = 0xC0;

    /// <summary>Where Spyro comes back out (this far in front of the opening, on its floor: the release's lie 145-350 in
    /// front), the second box's middle in front of it, the trigger box's half depth, and the least height the trigger
    /// reaches (world units).</summary>
    public const float ArriveNear = 150, ArriveFar = 200, BackOut = 80, BoxDepth = 48;
    public const int LeastReach = 2000;
    /// <summary>Objects this near the old doorway (its trigger box or where Spyro comes back out), across, and within
    /// <see cref="AttachHeight"/> of its floor move with it.</summary>
    public const float AttachRadius = 340, AttachHeight = 260;

    /// <summary>Moneybags' rows in the price table (0x80066F84 + 4 x row: price, paid), by the map's cost id.</summary>
    public static readonly IReadOnlyDictionary<string, int> MoneybagsRows = new Dictionary<string, int>
    {
        ["cloudspires.moneybags.bellows"] = 0, ["spookyswamp.moneybags.door"] = 1, ["sunrisespring.moneybags.sheila"] = 2, ["icypeak.moneybags.rink"] = 3,
        ["moltencrater.moneybags.thieves"] = 4, ["charmedridge.moneybags.steps"] = 5, ["middaygarden.moneybags.byrd"] = 6, ["eveninglake.moneybags.bentley"] = 7,
        ["desertruins.moneybags.tomb"] = 8, ["midnightmountain.moneybags.agent9"] = 9, ["frozenaltars.moneybags.hockey"] = 10, ["crystalislands.moneybags.bridge"] = 11,
    };

    /// <summary>A level's key as the progression map names it ("sunnyvilla", "sgtbyrdsbase").</summary>
    public static string Key(YearOfTheDragonLevel level) =>
        new([.. (level.Name.EndsWith(" Home", StringComparison.Ordinal) ? level.Name[..^5] : level.Name).ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    private static void W32(byte[] b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);

    /// <summary>Every portal in an area's object file: its number, where its record and own data lie in the file, its words.</summary>
    public static List<(int Index, int RecordAt, int OwnAt, int[] Words)> Portals(byte[] logic, string name)
    {
        var file = YearOfTheDragonLogicFile.Parse(logic, name);
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        List<(int, int, int, int[])> list = [];
        for (int i = 0; i < file.ObjectCount; i++)
        {
            int r = objectsAt + 8 + i * YotdAreaObject.RecordBytes;
            if (BinaryPrimitives.ReadUInt16LittleEndian(logic.AsSpan(r + 0x36)) != PortalClass) continue;
            int own = I32(logic, r);
            if (own <= ownAt || own + 4 * OwnWords > ownAt + ownLength) continue;
            list.Add((i, r, own, [.. Enumerable.Range(0, OwnWords).Select(k => I32(logic, own + 4 * k))]));
        }
        return list;
    }

    /// <summary>The main area's doorways into its sub-areas (its portals standing in the main area), by the sub-area they
    /// lead to.</summary>
    public static IReadOnlyList<YotdSubDoor> Doors(byte[] mainLogic, string name) =>
        [.. Portals(mainLogic, name).Where(p => p.Words[WOwn] == 0 && p.Words[WTo] > 0).OrderBy(p => p.Words[WTo]).Select(p =>
            new YotdSubDoor(p.Index, p.Words[WTo], new(I32(mainLogic, p.RecordAt + 0x0C) / 16f, I32(mainLogic, p.RecordAt + 0x10) / 16f, I32(mainLogic, p.RecordAt + 0x14) / 16f),
                mainLogic[p.RecordAt + 0x46], p.Words))];

    /// <summary>The condition a doorway into sub-area <paramref name="area"/> keeps (the map's need for that way: a friend's
    /// level's first egg, or what a Moneybags payment gives), as the record byte the door code reads; <see cref="NoGate"/>.</summary>
    public static int GateOf(YearOfTheDragonLevel level, int area, LogicMap? map = null)
    {
        map ??= LogicMap.Load("yotd");
        string key = Key(level);
        var way = map.Connections.FirstOrDefault(c => c.From == key + ".main" && c.To == $"{key}.sub{area}");
        if (way?.Needs is not LogicCount { Items.Count: 1 } need) return NoGate;
        string item = need.Items[0];
        if (item.EndsWith("_first_egg", StringComparison.Ordinal))
        {
            string friend = item[..^"_first_egg".Length];
            return YearOfTheDragonLevels.All.FirstOrDefault(l => Key(l) == friend) is { } f ? FriendGate | f.Index : NoGate;
        }
        var cost = map.Costs.FirstOrDefault(c => c.Gives.ContainsKey(item));
        return cost != null && MoneybagsRows.TryGetValue(cost.Id, out int row) ? PaidGate | row : NoGate;
    }

    /// <summary>A gate's condition in words.</summary>
    public static string GateWords(int gate) => gate == NoGate ? "open" : (gate & 0xC0) == FriendGate
        ? $"opens once {YearOfTheDragonLevels.All[gate & 0x3F].Name}'s first egg is in"
        : $"opens once Moneybags is paid ({MoneybagsRows.First(r => r.Value == (gate & 0x3F)).Key.Split('.')[0]})";

    /// <summary>How far each place a random level keeps stands from the others and from Spyro's start
    /// (<see cref="Spyro2Homeworlds.PlacesFor"/>), for a level's sub-area doorways; for a homeworld its doorways' places
    /// (<see cref="RandomLevelResult.Doorways"/>).</summary>
    public static IReadOnlyList<DoorwaySpot> Places(YearOfTheDragonLevel level, RandomLevelResult made)
    {
        int count = YearOfTheDragonAreas.SubAreaCount(level);
        if (YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Homeworld || count == 0) return made.Doorways;
        var places = Spyro2Homeworlds.PlacesFor(made, count);
        if (places.Count < count)
        {
            // This frame is only 172 wide. On a smaller island require clear
            // floor out to the longest return, with a walk back from that point.
            var floor = new Spyro2ScatterFloor(BlankGround.SurveyTriangles(made.Scene));
            var walk = floor.Survey(made.Scene.Spawn, requireReturn: true);
            bool Reached(float x, float y, float z) => floor.Under(new(x, y, z), 24, 24) is { } c && walk.Reached(c);
            var island = Spyro2Homeworlds.PlacesFor(made, count, ArriveFar, Spyro2Homeworlds.PlacesApart, Reached, ArriveFar);
            if (island.Count > places.Count) places = island;
        }
        return [.. places.Select(s => s with { Face = s.Face ?? made.DoorwayMaterial, Side = s.Side ?? made.DoorwayMaterial })];
    }

    /// <summary>One doorway as planned on the new ground (scene units, before the turn into place): its door, the place's
    /// opening (bottom middle on the floor), the way Spyro walks in, the opening's half width, how far in front he comes
    /// back out, how high over the floor the trigger box and the record stand, its condition.</summary>
    internal sealed record Plan(YotdSubDoor Door, Vector3f Opening, int In, float HalfWide, float Arrive, float BoxAbove, float ArriveAbove, int Gate);

    // Give Spyro room to approach a prize, collect it and turn back without retriggering
    // either box. Also keep the landing clear when the game puts him outside both boxes.
    internal static bool InApproach(IReadOnlyList<int[]>? doors, Vector3f at, float room)
    {
        if (doors == null) return false;
        foreach (var row in doors)
        {
            if (row.Length < 17 || Math.Abs(at.Z - row[3] / 16f) > 176) continue;
            float x = at.X - row[1] / 16f, y = at.Y - row[2] / 16f;
            if (x * x + y * y < (room + 80) * (room + 80) || NearMusicPause(row, at, room)) return true;
            x = at.X - row[5] / 16f; y = at.Y - row[6] / 16f;
            var (sin, cos) = MathF.SinCos(row[10] * (MathF.Tau / 256));
            if (MathF.Abs(x * cos - y * sin) <= row[8] / 16f + room &&
                MathF.Abs(x * sin + y * cos) <= row[9] / 16f + room) return true;
        }
        return false;
    }

    /// <summary>Whether the doorway's enlarged return box can pause speech during an approach to this point.</summary>
    internal static bool NearMusicPause(int[] row, Vector3f at, float approachRoom)
    {
        if (row.Length < 17) return false;
        float x = at.X - row[11] / 16f, y = at.Y - row[12] / 16f;
        var (sin, cos) = MathF.SinCos(row[16] * (MathF.Tau / 256));
        // The portal update tests its second box with 1,024 extra world units on each side.
        float padding = 64 + approachRoom;
        return MathF.Abs(x * cos - y * sin) <= row[14] / 16f + padding
            && MathF.Abs(x * sin + y * cos) <= row[15] / 16f + padding;
    }

    /// <summary>The scene with a frame at each place (in order of the doors) round an open opening (Spyro walks through it
    /// into the trigger box: no doorway collision, unlike a homeworld's), and the plan of each doorway.</summary>
    internal static (SceneDocument Scene, List<Plan> Plans) WithFrames(SceneDocument scene, YearOfTheDragonLevel level, YearOfTheDragonAreaData data, IReadOnlyList<YotdSubDoor> doors, IReadOnlyList<DoorwaySpot> spots, LogicMap? map = null)
    {
        List<AuthoredSurface> added = [];
        List<Plan> plans = [];
        for (int i = 0; i < doors.Count; i++)
        {
            var door = doors[i];
            var spot = spots[i];
            var shape = DoorwayShapes.GableGate;
            var material = spot.Face ?? scene.Surfaces.FirstOrDefault(f => f.Material != null)?.Material;
            int k = 0;
            foreach (var f in DoorwayShapes.Frame(shape, 1, spot.Position, spot.Heading))
                added.Add(new AuthoredSurface($"yotd-sub{door.Area}-frame{k++}", f.Corners, f.Shade, f.Part == DoorwayFramePart.Face ? material : spot.Side ?? material));
            float half = (float)Math.Clamp(shape.Opening.Max(p => Math.Abs(p.U)), 48, 128);
            var box = door.Box;
            float boxFloor = YearOfTheDragonHomeworlds.FloorBelow(data, box) ?? box.Z;
            float recordFloor = YearOfTheDragonHomeworlds.FloorBelow(data, door.Record) ?? door.Record.Z;
            float dx = door.Record.X - box.X, dy = door.Record.Y - box.Y;
            float arrive = Math.Clamp(MathF.Sqrt(dx * dx + dy * dy), ArriveNear, ArriveFar);
            plans.Add(new(door, spot.Position, spot.Heading & 0xFF, half, arrive, Math.Clamp(box.Z - boxFloor, 0, 64), Math.Clamp(door.Record.Z - recordFloor, 0, 40), GateOf(level, door.Area, map)));
        }
        return (scene with { Surfaces = [.. scene.Surfaces, .. added] }, plans);
    }

    /// <summary>The people and things that stand at each old doorway (within <see cref="AttachRadius"/> of its trigger box or
    /// of where Spyro comes back out, not gems, gem holders, eggs, creatures, the start or other portals; unseen helpers
    /// too: the friends' door openers, cameras), with their places and headings carried to the doorway's new place as one
    /// piece (scene units before the turn into place).</summary>
    internal static Dictionary<int, (Vector3f At, int Heading, int Area)> Attached(YearOfTheDragonAreaData data, IReadOnlyList<Plan> plans)
    {
        var anchors = plans.Select(p =>
        {
            var box = p.Door.Box;
            float floor = YearOfTheDragonHomeworlds.FloorBelow(data, box) ?? box.Z;
            int oldOut = (int)Math.Round(Math.Atan2(p.Door.Record.Y - box.Y, p.Door.Record.X - box.X) * 128 / Math.PI) & 0xFF;
            return (Plan: p, A: new YearOfTheDragonHomeworlds.Anchor(box with { Z = floor }, floor, oldOut, p.Opening, p.Opening.Z, (p.In + 128) & 0xFF));
        }).ToList();
        Dictionary<int, (Vector3f, int, int)> result = [];
        foreach (var o in data.Objects)
        {
            if (o.Class == PortalClass || YearOfTheDragonNewGroundObjects.Role(o) is "start" or "gem" or "container" or "egg" or "enemy" or "fodder") continue;
            var near = anchors.Select(a =>
            {
                float d1 = Flat(o.Position, a.Plan.Door.Box), d2 = Flat(o.Position, a.Plan.Door.Record);
                return (a.A, a.Plan.Door.Area, D: MathF.Min(d1, d2));
            }).Where(a => a.D <= AttachRadius && MathF.Abs(o.Position.Z - a.A.OldFloor) <= AttachHeight).OrderBy(a => a.D).FirstOrDefault();
            if (near.A is null) continue;
            result[o.Index] = (near.A.Map(o.Position), near.A.MapHeading(o.Heading), near.Area);
        }
        return result;
    }

    private static float Flat(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Keep the people attached to a gate beside it on the new floor even when its old offset ends over a drop.</summary>
    internal static void StandAttachedPeople(Spyro2ScatterFloor floor, Vector3f start, IReadOnlyList<int[]> doors,
        IReadOnlyDictionary<int, int> attached, Dictionary<int, (Vector3f At, int Heading)> places, string level)
    {
        var survey = floor.Survey(start, requireReturn: true);
        foreach (var (index, area) in attached)
        {
            var (old, heading) = places[index];
            // A reachable attendant may still start a conversation before the player
            // can move. Keep automatic greetings out of the arrival and return paths.
            var row = doors.First(d => d[0] == area);
            var opening = new Vector3f(row[5] / 16f, row[6] / 16f, row[7] / 16f);
            var exit = new Vector3f(row[1] / 16f, row[2] / 16f, row[3] / 16f);
            bool ArrivalClear(Vector3f at) => Flat(at, start) >= 344 && Flat(at, exit) >= 180;
            if (ArrivalClear(old) && floor.Under(old, 16, 32) is { } current && survey.Reached(current) && floor.Openness(current, 1) > 0)
                continue;
            float run = Flat(opening, exit);
            if (run < 1) throw new InvalidDataException($"{level}: the approach to doorway {area} has no length.");
            float outwardX = (exit.X - opening.X) / run, outwardY = (exit.Y - opening.Y) / run;
            var others = places.Where(p => p.Key != index).Select(p => p.Value.At).ToList();
            var found = survey.Order.Select(c => (Cell: c, At: floor.Point(c)))
                .Where(p => MathF.Abs(p.At.Z - exit.Z) <= 64 && Flat(p.At, opening) <= AttachRadius + ArriveFar
                    && (p.At.X - opening.X) * outwardX + (p.At.Y - opening.Y) * outwardY >= BoxDepth + Spyro2ScatterFloor.Cell
                    && ArrivalClear(p.At) && others.All(o => MathF.Abs(o.Z - p.At.Z) > 64 || Flat(p.At, o) >= 64)
                    && floor.Openness(p.Cell, 1) > 0)
                .OrderByDescending(p => YearOfTheDragonNewGroundObjects.Flat(floor, p.Cell))
                .ThenBy(p => Flat(old, p.At)).Select(p => (Vector3f?)p.At).FirstOrDefault();
            if (found is not { } at)
                throw new InvalidDataException($"{level}: no reachable floor beside the doorway to sub-area {area} for the person who stands there.");
            places[index] = (at, heading);
        }
    }

    /// <summary>The doorways' rows for <see cref="YotdNewGround.SubDoors"/> (world units): [sub-area, record x, y, z, record
    /// heading, box x, y, z, box half length, half width, turn, second box x, y, z, half length, half width, turn, reach,
    /// condition], the plan turned into place by <paramref name="toWorld"/> (a scene point to the level's, editor units) and
    /// <paramref name="turn"/> (added to headings), on the compiled floor (<paramref name="floorBelow"/>). Refused when there
    /// is no floor in front of an opening for Spyro to come back out onto.</summary>
    internal static List<int[]> Rows(IReadOnlyList<Plan> plans, Func<Vector3f, Vector3f> toWorld, int turn, Func<float, float, float, Vector3f?> floorBelow, string name)
    {
        static int W(float v) => (int)MathF.Round(v * 16);
        List<int[]> rows = [];
        foreach (var p in plans)
        {
            var at = toWorld(p.Opening);
            int into = (p.In + turn) & 0xFF, outward = (into + 128) & 0xFF;
            double a = outward / 256.0 * Math.PI * 2;
            float cx = (float)Math.Cos(a), cy = (float)Math.Sin(a);
            Vector3f? arrive = null;
            foreach (float d in new[] { p.Arrive, ArriveNear, 120f })
            {
                if (floorBelow(at.X + d * cx, at.Y + d * cy, at.Z + 48) is not { } f || MathF.Abs(f.Z - at.Z) > 64) continue;
                arrive = new(MathF.Round(at.X + d * cx), MathF.Round(at.Y + d * cy), f.Z + p.ArriveAbove);
                break;
            }
            if (arrive is not { } back)
                throw new InvalidDataException($"{name}: there is no floor in front of the doorway into sub-area {p.Door.Area} for Spyro to come back out onto. Make it again (another seed).");
            var w = p.Door.Words;
            // The trigger box: in the opening, its length along the way in (turned so: the game turns Spyro's offset by the
            // box's turn), as wide as the opening; the second box in front of it, square, as large as the game's.
            int boxTurn = (256 - into) & 0xFF;
            int backHalf = Math.Max(w[WBackLong], w[WBackWide]);
            rows.Add([p.Door.Area, W(back.X), W(back.Y), W(back.Z), outward,
                W(at.X), W(at.Y), W(at.Z + p.BoxAbove), W(BoxDepth), W(p.HalfWide), boxTurn,
                W(at.X + BackOut * cx), W(at.Y + BackOut * cy), W(at.Z + p.BoxAbove), backHalf, backHalf, boxTurn,
                Math.Max(w[WReach], LeastReach), p.Gate]);
        }
        return rows;
    }

    /// <summary>Writes the doorways' rows into an area's object file (in place: the record's place and heading, the own data
    /// words; in the main area the condition byte too), for every copy of a main-area portal into each row's sub-area.
    /// Returns how many copies changed.</summary>
    public static int Patch(byte[] logic, string name, IReadOnlyList<int[]> rows, bool main)
    {
        int changed = 0;
        foreach (var (_, recordAt, ownAt, words) in Portals(logic, name))
        {
            if (words[WOwn] != 0) continue;
            if (rows.FirstOrDefault(r => r[0] == words[WTo]) is not { } row) continue;
            if (row.Length != 19) throw new InvalidDataException($"{name}'s sub-area doorways are not laid out as the editor writes them.");
            W32(logic, recordAt + 0x0C, row[1]); W32(logic, recordAt + 0x10, row[2]); W32(logic, recordAt + 0x14, row[3]);
            logic[recordAt + 0x46] = (byte)(row[4] & 0xFF);
            int[] put = [row[5], row[6], row[7], row[8], row[9], row[10], row[11], row[12], row[13], row[14], row[15], row[16]];
            for (int k = 0; k < put.Length; k++) W32(logic, ownAt + 4 * k, put[k]);
            W32(logic, ownAt + 4 * WReach, row[17]);
            if (main) logic[recordAt + GateByte] = (byte)row[18];
            changed++;
        }
        return changed;
    }
}
