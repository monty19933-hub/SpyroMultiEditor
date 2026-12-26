using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro 2's homeworlds (Summer Forest, Autumn Plains, Winter Tundra) on a new ground, measured in the emulator and
/// the USA executable (2026-11-22); the same engine as Year of the Dragon's (<see cref="YearOfTheDragonHomeworlds"/>):
/// <list type="bullet">
/// <item>a doorway to a level is the homeworld's ground kind of type 6 whose parameter is the doorway's record in the doorway
/// table (the ground file's block after the sky: [length][count][68-byte records: five outline points, x, y, z world words,
/// bottom, up, apex, down, bottom; the offset of the destination's sky drawn through it; the level's id in the high half of
/// the last word]); walking into it, 0x80019928 keeps where Spyro reappears coming back (behind the apex, 0x8006B2B8) and
/// loads the level; a doorway object (class 1034, its own data the level's index) stands in the opening and closes it until
/// its level is open (state 1), with the people who open it (Moneybags at a doorway he sells) beside it;</item>
/// <item>leaving a level (Exit Level, or its end), Spyro walks out to the level's RETURN PLACE in the executable: slot byte
/// 0x80064A34 + level index (255: none), place 0x80064A54 + 8 x slot (x, y, z as 16-bit quarters of world units, read
/// unsigned, then a 12-bit heading); the bosses' (Crush's Dungeon, Gulp's Overlook) are there too: Spyro comes back by
/// the boss's door (class 1045 with its own doorway object);</item>
/// <item>a saved game is loaded in a homeworld at one of nine LOAD PLACES (0x80064B3C + 8 x n, the same layout; n = byte
/// 0x80064B1C + the level index the game was saved after: Summer Forest's start, its far half, Crush's door; Autumn
/// Plains' three; Winter Tundra's start);</item>
/// <item>the star pads (class 571, each with a doorway object naming the other homeworld) carry Spyro between homeworlds
/// by pad number (their own data), pad to pad.</item>
/// </list>
/// A homeworld's new ground (<see cref="Spyro2TerrainCompiler"/> with the random level's doorway places) gets every doorway
/// in a frame of the random level's stonework, the doorway table rewritten to the new openings (kept where the game's own
/// lay in memory: the game draws the destination's sky from it while the level loads over the homeworld), the doorway
/// objects and the people and gates beside each doorway moved with it as one piece, the boss's door at a place of its own,
/// and the return and load places moved with them (<see cref="Executable"/>, written by Create BIN). All three tables lie
/// in the executable's data; Spyro 2 checks none of its code.</summary>
public static class Spyro2Homeworlds
{
    public const uint SlotTable = 0x80064A34, PlaceTable = 0x80064A54, LoadSlotTable = 0x80064B1C, LoadPlaceTable = 0x80064B3C;
    public const int Slots = 25, LoadPlaces = 9;
    private const uint LoadAddress = 0x80010000;
    private const int ExeHeader = 0x800;

    /// <summary>The doorway object (its own data: the level's index; state 1 closed), the boss's door, the star pad.</summary>
    public const int DoorwayObject = 1034, BossDoor = 1045, StarPad = 571;

    /// <summary>Executable offset of a RAM address.</summary>
    public static int Offset(uint address) => (int)(address - LoadAddress) + ExeHeader;

    /// <summary>The boss's door on a new ground (the game's own is a piece of the old ground: a door in a wall that opens in
    /// its scene, and a hole or hallway behind it). The boss's trigger (class 1045, each homeworld's code) is asked instead
    /// for the condition the door opened on, and stands where the boss's name stands (its doorway object); the scene is
    /// kept, the drop or hallway skipped ("skip and open on the same condition"): Spyro walks into the boss's place and the
    /// boss's level loads.
    /// <list type="bullet">
    /// <item>Summer Forest and Autumn Plains: the trigger loads the boss (0x8001A290) when Spyro is within 2,048 world units
    /// across (0x8001BF6C) and BELOW it (the drop); the height test becomes the flag the keeper's scene sets (Elora with six
    /// talismans, 0x800646E6; with fourteen, 0x800646EA).</item>
    /// <item>Winter Tundra: the trigger watches a fixed box of the old ground (the hallway behind Ripto's door: x 58,000-61,000,
    /// y over 117,000, z over 45,000 world units) and then fades to Ripto (0x80019230); the box becomes the door's own
    /// test, forty orbs (0x8006702C, 0x80076954), and Spyro within 2,048 units of the trigger.</item>
    /// </list>
    /// Per homeworld: where the words go, the release's words there (the game's own, known by length and hash only) and the
    /// new ground's.</summary>
    public static readonly IReadOnlyDictionary<int, BossTrigger> BossTriggers = new Dictionary<int, BossTrigger>
    {
        [0] = Drop(0x80076FD8, 0x8007BC68, 0x800646E6, new RetailBytes(36, 0x585A0031FA6EADE3UL)),
        [9] = Drop(0x80077140, 0x8007AFDC, 0x800646EA, new RetailBytes(36, 0x082FFA090B410AFAUL)),
        [21] = new(0x80076190,
            new RetailBytes(80, 0x8768D50A08550E10UL),
            [0x3C020000u | (OrbCount + 0x8000 >> 16), 0x8C420000u | (OrbCount & 0xFFFF), 0, 0x28420000u | RiptoOrbs, Branch(5, 0x800761A0, 0x800761E0),
             0x3C058007, 0x24A59FF0, 0x0C000000u | (0x8001BF6C >> 2 & 0x03FFFFFF), 0x26A4000C, 0x28420800, Branch(4, 0x800761B8, 0x800761E0), 0x240E0001, 0xA2AE0049,
             0, 0, 0, 0, 0, 0, 0]),
    };
    /// <summary>The orbs Ripto's door asks for (Winter Tundra's own test, 0x80076954).</summary>
    public const int RiptoOrbs = 40;
    public const uint OrbCount = 0x8006702C, BossLoad = 0x8001A290;

    /// <summary>A boss trigger's words: where they go, the release's, the new ground's.</summary>
    public sealed record BossTrigger(uint At, RetailBytes Release, uint[] Patched);

    /// <summary>Summer Forest's and Autumn Plains' drop (the release's nine words: Spyro's height against the trigger's, a
    /// branch to the loop's end, then the boss's load call, kept); asking for the flag instead.</summary>
    private static BossTrigger Drop(uint at, uint skip, uint flag, RetailBytes release) => new(at, release,
        [0x3C020000u | (flag + 0x8000 >> 16), 0x84420000u | (flag & 0xFFFF), 0, Branch(4, at + 12, skip), 0, 0, 0, 0, 0x0C000000u | (BossLoad >> 2 & 0x03FFFFFF)]);

    private static uint Branch(uint op, uint at, uint target) => (op << 26) | (2u << 21) | ((target - (at + 4)) >> 2 & 0xFFFF);

    /// <summary>A homeworld's code with its boss's trigger asking for the door's condition (<see cref="BossTriggers"/>; for
    /// a homeworld on a new ground). The same array for any other level, or when it is done already.</summary>
    public static byte[] BossDoorOverlay(Spyro2Level level, byte[] overlay)
    {
        if (!BossTriggers.TryGetValue(level.Index, out var t)) return overlay;
        int off = (int)(t.At - Spyro2Overlay.Base);
        uint Word(byte[] b, int k) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(off + 4 * k));
        var (release, patched) = (t.Release, t.Patched);
        if (overlay.Length < off + release.Length) throw new InvalidDataException($"{level.Name}'s code is not the release's where its boss's door is.");
        if (Enumerable.Range(0, patched.Length).All(k => Word(overlay, k) == patched[k])) return overlay;
        if (!release.MatchesAt(overlay, off))
            throw new InvalidDataException($"{level.Name}'s code is not the release's where its boss's door is: the editor can't open {BossOf(level)?.Name}'s door on its new ground.");
        byte[] result = (byte[])overlay.Clone();
        for (int k = 0; k < patched.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(off + 4 * k), patched[k]);
        return result;
    }

    /// <summary>The release's return slots by level index (255: none).</summary>
    private static readonly byte[] ReleaseSlots = [255, 0, 1, 2, 3, 4, 5, 6, 7, 255, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 255, 19, 20, 21, 22, 23, 24, 255];
    /// <summary>The release's load places by level index.</summary>
    private static readonly byte[] ReleaseLoadSlots = [0, 0, 0, 0, 1, 1, 1, 1, 2, 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 5, 6, 6, 6, 6, 7, 7, 7, 8];

    /// <summary>The game's level ids (as the doorway records name them) by level index.</summary>
    public static readonly IReadOnlyList<int> LevelIds = [10, 11, 12, 13, 21, 22, 23, 25, 26, 30, 31, 32, 33, 34, 35, 41, 42, 43, 44, 45, 46, 50, 51, 52, 55, 61, 62, 65, 66];

    /// <summary>A level id as a level index (null: none).</summary>
    public static int? IndexOfId(int id) => LevelIds.ToList().IndexOf(id) is var i and >= 0 ? i : null;

    /// <summary>A level's slot among the return places (null: none: the homeworlds, Ripto's Arena).</summary>
    public static int? SlotOf(Spyro2Level level) => level.Index < ReleaseSlots.Length && ReleaseSlots[level.Index] != 255 ? ReleaseSlots[level.Index] : null;

    /// <summary>The homeworlds whose new ground keeps its doorways (Dragon Shores, the bonus level, is not one).</summary>
    public static bool Takes(Spyro2Level level) => level.Kind == Spyro2LevelKind.Homeworld && DoorwayCount(level) > 0;

    /// <summary>The release's doorways to levels per homeworld (ground kinds of type 6): Summer Forest 7, Autumn Plains 10,
    /// Winter Tundra 6; 0 elsewhere.</summary>
    public static int DoorwayCount(Spyro2Level level) => level.Kind != Spyro2LevelKind.Homeworld ? 0 : level.TemplateIndex switch { 0 => 7, 9 => 10, 21 => 6, _ => 0 };

    /// <summary>The homeworld's boss (whose door stands in it: Crush's Dungeon, Gulp's Overlook, Ripto's Arena), or null.</summary>
    public static Spyro2Level? BossOf(Spyro2Level home) => home.Kind != Spyro2LevelKind.Homeworld ? null : home.Index switch { 0 => Spyro2Levels.All[8], 9 => Spyro2Levels.All[20], 21 => Spyro2Levels.All[28], _ => null };

    /// <summary>The levels behind a homeworld's doorways, in the doorways' order (the levels after it in the game's, but for
    /// Winter Tundra, whose fifth doorway leads to its speedway), for
    /// <see cref="RandomLevelOptions.DoorwayLooks"/>; null for other levels and the extra homeworld, whose levels are the player's.</summary>
    public static string? Behind(Spyro2Level level) => level.IsExtraPlace || DoorwayCount(level) is not (var n and > 0) ? null
        : DoorwayStyles.Behind((level.Index == 21 ? [22, 23, 25, 26, 24, 27] : Enumerable.Range(level.Index + 1, n)).Select(i => (i, RandomLevelLooks.KeyFor(Spyro2Levels.All[i].Name))));

    /// <summary>The places a homeworld's random level keeps (<see cref="RandomLevelOptions.Doorways"/>): one per doorway (in
    /// their order) and one for the boss's door; 0 for other levels.</summary>
    public static int Places(Spyro2Level level) => DoorwayCount(level) is var n and > 0 ? n + 1 : 0;

    /// <summary>Objects that stand this near a doorway's bottom middle (or the boss's door), across, and within
    /// <see cref="AttachHeight"/> of its floor move with it as one piece (its doorway object; Moneybags at the doorway he
    /// opens; Elora or Hunter beside it).</summary>
    public const float AttachRadius = 360, AttachHeight = 420;
    /// <summary>The people this near the boss's door (across) go with it: the one who keeps the way to the boss.</summary>
    public const float BossKeeperRadius = 520;

    /// <summary>How high over the floor Spyro stands where he walks out to (the release's: 22-25 units).</summary>
    public const float WalkOutLow = 16, WalkOutHigh = 32;

    /// <summary>Where a return place goes when the game's own, carried with its doorway, has no floor under it on the new
    /// ground: this far straight out in front of the doorway (the release's lie 160-250 in front).</summary>
    public const float FrontDistance = 170;

    /// <summary>A level's return place (editor units) and the game's heading for it (0-4095), from the executable.</summary>
    public static (Vector3f At, int Heading)? ReturnOf(byte[] exe, Spyro2Level level)
    {
        Check(exe);
        return SlotOf(level) is int slot ? Place(exe, Offset(PlaceTable) + 8 * slot) : null;
    }

    /// <summary>A load place (n 0-8, editor units, heading 0-4095).</summary>
    public static (Vector3f At, int Heading) LoadPlaceOf(byte[] exe, int n)
    {
        Check(exe);
        if (n is < 0 or >= LoadPlaces) throw new ArgumentOutOfRangeException(nameof(n));
        return Place(exe, Offset(LoadPlaceTable) + 8 * n);
    }

    private static (Vector3f At, int Heading) Place(byte[] exe, int at) =>
        (new(BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(at)) / 4f, BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(at + 2)) / 4f, BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(at + 4)) / 4f),
            BinaryPrimitives.ReadInt16LittleEndian(exe.AsSpan(at + 6)));

    /// <summary>The load places of a homeworld's levels (the places a saved game starts at in it).</summary>
    public static IReadOnlyList<int> LoadPlacesOf(Spyro2Level home) =>
        [.. Spyro2Levels.All.Where(l => string.Equals(l.Homeworld, Spyro2Levels.All[home.TemplateIndex].Homeworld, StringComparison.Ordinal) && l.Index < ReleaseLoadSlots.Length).Select(l => (int)ReleaseLoadSlots[l.Index]).Distinct().Order()];

    /// <summary>Refuses an executable whose tables are not the release's (another version of the game).</summary>
    public static void Check(byte[] exe)
    {
        if (exe.Length < Offset(LoadPlaceTable) + 8 * LoadPlaces) throw new InvalidDataException("The Spyro 2 executable is too short.");
        if (!exe.AsSpan(Offset(SlotTable), ReleaseSlots.Length).SequenceEqual(ReleaseSlots) || !exe.AsSpan(Offset(LoadSlotTable), ReleaseLoadSlots.Length).SequenceEqual(ReleaseLoadSlots))
            throw new InvalidDataException("This Spyro 2 executable's homeworld places differ from the USA release.");
    }

    // ---- the doorway table (the ground file's block after the sky) ----

    public const int PortalRecordBytes = 68;

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    /// <summary>Where the doorway table lies in a ground file's rest (the blocks after the collision: the sky, then the
    /// table) and its count, or null.</summary>
    public static (int At, int Count)? PortalTable(byte[] rest)
    {
        if (rest.Length < 8) return null;
        int sky = I32(rest, 0);
        if (sky < 4 || sky % 4 != 0 || (long)sky + 8 > rest.Length) return null;
        int length = I32(rest, sky), count = I32(rest, sky + 4);
        if (count is < 1 or > 16 || length < 8 + PortalRecordBytes * count || (long)sky + length > rest.Length) return null;
        return (sky, count);
    }

    /// <summary>The level id a doorway record leads to.</summary>
    public static int PortalLevel(byte[] rest, int record)
    {
        var (at, count) = PortalTable(rest) ?? throw new InvalidDataException("The level has no doorway table.");
        if (record < 0 || record >= count) throw new ArgumentOutOfRangeException(nameof(record));
        return I32(rest, at + 8 + PortalRecordBytes * record + 64) >> 16;
    }

    /// <summary>A doorway record's five outline points (editor units).</summary>
    public static IReadOnlyList<Vector3f> PortalOutline(byte[] rest, int record)
    {
        var (at, count) = PortalTable(rest) ?? throw new InvalidDataException("The level has no doorway table.");
        if (record < 0 || record >= count) throw new ArgumentOutOfRangeException(nameof(record));
        int r = at + 8 + PortalRecordBytes * record;
        return [.. Enumerable.Range(0, 5).Select(k => new Vector3f(I32(rest, r + 12 * k) / 16f, I32(rest, r + 12 * k + 4) / 16f, I32(rest, r + 12 * k + 8) / 16f))];
    }

    /// <summary>The rest with a new ground's doorway outlines (<see cref="Spyro2NewGround.Portals"/>: [record, 15 world
    /// words]) written into the doorway table; the same array when there are none.</summary>
    public static byte[] RestFor(byte[] rest, IReadOnlyList<int[]>? portals)
    {
        if (portals is not { Count: > 0 }) return rest;
        var (at, count) = PortalTable(rest) ?? throw new InvalidDataException("The new ground has doorways but the level has no doorway table.");
        byte[] r = (byte[])rest.Clone();
        foreach (var p in portals)
        {
            if (p.Length != 16 || p[0] < 0 || p[0] >= count) throw new InvalidDataException("A new ground's doorway is not laid out as the game's.");
            for (int k = 0; k < 15; k++) BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(at + 8 + PortalRecordBytes * p[0] + 4 * k), p[1 + k]);
        }
        return r;
    }

    /// <summary>A homeworld's doorways as its ground has them, by number (the kind's parameter = its record, the game's way:
    /// 0x8002AD94 passes the parameter to 0x80019928, which reads that record).</summary>
    public static IReadOnlyList<YotdDoorway> Doorways(Spyro2LevelData data, Spyro2TerrainFile file)
    {
        var table = PortalTable(file.Rest);
        var records = table is { } t ? Enumerable.Range(0, t.Count).Select(r => PortalOutline(file.Rest, r)).ToList() : [];
        List<YotdDoorway> list = [];
        for (int k = 0; k < data.GroundKinds.Count; k++)
        {
            var kind = data.GroundKinds[k];
            if (kind.Type != 6 || kind.Parameters.Count == 0) continue;
            var tris = data.Collision.Where(c => c.Kind == k).ToList();
            if (tris.Count == 0) continue;
            var c = tris.SelectMany(x => new[] { x.A, x.B, x.C }).ToList();
            var centre = new Vector3f(c.Average(v => v.X), c.Average(v => v.Y), c.Average(v => v.Z));
            int record = kind.Parameters[0] >= 0 && kind.Parameters[0] < records.Count ? kind.Parameters[0] : -1;
            list.Add(new(kind.Parameters[0], k, centre, c.Min(v => v.Z), c.Max(v => v.Z), record, record >= 0 ? records[record] : []));
        }
        return [.. list.OrderBy(d => d.Param)];
    }

    /// <summary>The way out of an outline (0-255: the side Spyro comes back out on: (last - first) x up).</summary>
    public static int OutOf(IReadOnlyList<Vector3f> outline)
    {
        float vx = outline[^1].X - outline[0].X, vy = outline[^1].Y - outline[0].Y;
        return (int)Math.Round(Math.Atan2(-vx, vy) * 128 / Math.PI) & 0xFF;
    }

    /// <summary>An outline's bottom middle (on its floor).</summary>
    public static Vector3f BottomOf(IReadOnlyList<Vector3f> outline) =>
        new((outline[0].X + outline[^1].X) / 2, (outline[0].Y + outline[^1].Y) / 2, MathF.Min(outline[0].Z, outline[^1].Z));

    /// <summary>The level's doorway objects (class 1034) by the level index their own data names.</summary>
    public static Dictionary<int, Spyro2Object> DoorwayObjects(Spyro2LevelData data, byte[] logic)
    {
        Dictionary<int, Spyro2Object> found = [];
        foreach (var o in data.Objects.Where(o => o.Class == DoorwayObject && !o.Removed))
        {
            int own = (int)o.PropertiesOffset;
            if (own <= 0 || own + 4 > logic.Length) continue;
            int level = I32(logic, own);
            // The star pads' doorway objects name a homeworld; a homeworld's own doorway and boss objects name its levels.
            if (level is > 0 and < Spyro2Levels.Count && Spyro2Levels.All[level].Kind != Spyro2LevelKind.Homeworld && !found.ContainsKey(level)) found[level] = o;
        }
        return found;
    }

    /// <summary>One of a homeworld's fixed places on its old ground and where it stands on the new: its bottom middle, its
    /// floor, the way out (0-255). <see cref="Map"/> carries a point near it to the new ground as one rigid piece.</summary>
    public sealed record Anchor(Vector3f OldAt, int OldOut, Vector3f NewAt, int NewOut)
    {
        public int Turn => (NewOut - OldOut) & 0xFF;
        public Vector3f Map(Vector3f p)
        {
            double a = Turn / 256.0 * Math.PI * 2, c = Math.Cos(a), s = Math.Sin(a);
            double x = p.X - OldAt.X, y = p.Y - OldAt.Y;
            return new((float)(NewAt.X + x * c - y * s), (float)(NewAt.Y + x * s + y * c), p.Z - OldAt.Z + NewAt.Z);
        }
        public int MapHeading(int heading) => (heading + Turn) & 0xFF;
        /// <summary>A 12-bit heading (0-4095) turned as the anchor.</summary>
        public int MapHeading12(int heading) => (heading + Turn * 16) & 0xFFF;
    }

    /// <summary>A place the game keeps in its executable for the new ground (scene units): a return place (the level index,
    /// <see cref="IsLoad"/> false) or a load place (its number). <see cref="Front"/>: where it goes when its own spot has no
    /// floor on the new ground (straight out in front of its doorway; the start for a load place).</summary>
    public sealed record ExePlace(int Number, bool IsLoad, Vector3f At, int Heading, float Above, Vector3f Front, int FrontHeading);

    /// <summary>A homeworld's fixed places moved onto a new ground: each doorway (from its old record's outline to its new
    /// opening, <paramref name="openings"/> by doorway number) and the boss's door (its doorway object's place, to
    /// <paramref name="bossSpot"/>, else beside Spyro's start); the objects that stand at them (doorway objects, the
    /// people and gates beside them: not gems, creatures or unseen helpers) with their new places and headings; the
    /// return places of the doorways' levels and of the boss, and the homeworld's load places.</summary>
    public static (Dictionary<int, (Vector3f At, int Heading)> Attached, List<ExePlace> Places, List<string> Notes) Anchors(
        Spyro2Level home, Spyro2LevelData data, byte[] logic, byte[] exe, IReadOnlyList<YotdDoorway> doors,
        IReadOnlyDictionary<int, (Vector3f At, int Heading, IReadOnlyList<Vector3f> Outline)> openings, DoorwaySpot? bossSpot, Vector3f start, int startHeading, Spyro2TerrainFile file)
    {
        List<(Anchor A, int Level, bool Boss)> anchors = [];
        List<ExePlace> places = [];
        List<string> notes = [];
        Dictionary<int, (Vector3f, int)> attached = [];
        var doorObjects = DoorwayObjects(data, logic);
        foreach (var door in doors)
        {
            if (door.Record < 0 || door.Outline.Count != 5 || !openings.TryGetValue(door.Param, out var open)) continue;
            int id = PortalLevel(file.Rest, door.Record);
            if (IndexOfId(id) is not int index) throw new InvalidDataException($"{home.Name}'s doorway {door.Param} leads to a level the editor doesn't know (id {id}).");
            var level = Spyro2Levels.All[index];
            var a = new Anchor(BottomOf(door.Outline), OutOf(door.Outline), BottomOf(open.Outline), OutOf(open.Outline));
            anchors.Add((a, index, false));
            if (ReturnOf(exe, level) is var (target, heading))
            {
                float above = Math.Clamp(target.Z - (FloorBelow(data, target) ?? a.OldAt.Z), WalkOutLow, WalkOutHigh);
                double way = a.NewOut / 128.0 * Math.PI;
                var front = new Vector3f(a.NewAt.X + FrontDistance * (float)Math.Cos(way), a.NewAt.Y + FrontDistance * (float)Math.Sin(way), a.NewAt.Z + above);
                places.Add(new(index, false, a.Map(target), a.MapHeading12(heading), above, front, a.MapHeading12(heading)));
            }
        }
        // The boss's door: its doorway object (naming the boss's level) and the door (class 1045), at a place of its own.
        if (BossOf(home) is { } boss && doorObjects.TryGetValue(boss.Index, out var bossObject))
        {
            // Its floor: the ground round it (Crush's and Gulp's doors stand over a pit their lid sits in).
            var oldFloor = FloorAround(data, bossObject.Position) ?? FloorBelow(data, bossObject.Position) ?? bossObject.Position.Z;
            var (spotAt, spotOut) = bossSpot is { } s ? (s.Position, (s.Heading + 128) & 0xFF) : (start, startHeading & 0xFF);
            var a = new Anchor(bossObject.Position with { Z = oldFloor }, bossObject.Heading & 0xFF, spotAt, spotOut);
            anchors.Add((a, boss.Index, true));
            // The trigger stands under the boss's name (its doorway object): on a new ground the code asks it for the door's
            // condition, not a drop (BossDoorOverlay), so it must stand where Spyro walks in (Winter Tundra's own lies 589
            // units from Ripto's name).
            foreach (var o in data.Objects.Where(o => o.Class == BossDoor && !o.Removed)) attached[o.Index] = (a.Map(bossObject.Position), a.MapHeading(o.Heading));
            // The one who keeps the way to the boss until Spyro has the homeworld's talismans (Elora: her code reads them;
            // Summer Forest's stands 380 units out on the way to Crush's door) goes with the door.
            foreach (var o in data.Objects.Where(o => !o.Removed && Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Npc && o.Class != 119))
                if (MathF.Sqrt((o.Position.X - a.OldAt.X) * (o.Position.X - a.OldAt.X) + (o.Position.Y - a.OldAt.Y) * (o.Position.Y - a.OldAt.Y)) <= BossKeeperRadius && MathF.Abs(o.Position.Z - a.OldAt.Z) <= AttachHeight)
                    attached[o.Index] = (a.Map(o.Position), a.MapHeading(o.Heading));
            if (ReturnOf(exe, boss) is var (target, heading))
            {
                float above = Math.Clamp(target.Z - (FloorBelow(data, target) ?? oldFloor), WalkOutLow, WalkOutHigh);
                double way = spotOut / 128.0 * Math.PI;
                var front = new Vector3f(spotAt.X + 2 * FrontDistance * (float)Math.Cos(way), spotAt.Y + 2 * FrontDistance * (float)Math.Sin(way), spotAt.Z + above);
                places.Add(new(boss.Index, false, a.Map(target), a.MapHeading12(heading), above, front, a.MapHeading12(heading)));
            }
        }
        // The people and gates at each doorway (and the boss's door) move with it.
        foreach (var obj in data.Objects)
        {
            if (obj.Removed || attached.ContainsKey(obj.Index) || !Attaches(obj.Class)) continue;
            var near = anchors.Select(x => x.A).Where(x => obj.Position.Z - x.OldAt.Z is >= -64 and <= AttachHeight)
                .Select(x => (A: x, D: MathF.Sqrt((obj.Position.X - x.OldAt.X) * (obj.Position.X - x.OldAt.X) + (obj.Position.Y - x.OldAt.Y) * (obj.Position.Y - x.OldAt.Y))))
                .Where(x => x.D <= AttachRadius).OrderBy(x => x.D).FirstOrDefault();
            if (near.A is null) continue;
            attached[obj.Index] = (near.A.Map(obj.Position), near.A.MapHeading(obj.Heading));
        }
        // Every doorway object of a level goes with its doorway (some stand farther from it than the others).
        foreach (var (level, o) in doorObjects)
            if (!attached.ContainsKey(o.Index) && anchors.FirstOrDefault(x => x.Level == level) is { A: not null } own)
                attached[o.Index] = (own.A.Map(o.Position), own.A.MapHeading(o.Heading));
        // Where a saved game starts in the homeworld: by the doorway or door it lay by, else at the new start.
        foreach (int n in LoadPlacesOf(home))
        {
            var (at, heading) = LoadPlaceOf(exe, n);
            var near = anchors.Select(x => x.A).MinBy(x => (x.OldAt.X - at.X) * (x.OldAt.X - at.X) + (x.OldAt.Y - at.Y) * (x.OldAt.Y - at.Y));
            float above = Math.Clamp(at.Z - (FloorBelow(data, at) ?? at.Z - 24), WalkOutLow, WalkOutHigh);
            var startAt = start with { Z = start.Z - Spyro2TerrainCompiler.SpyroHeight + above };
            if (near is not null && MathF.Sqrt((near.OldAt.X - at.X) * (near.OldAt.X - at.X) + (near.OldAt.Y - at.Y) * (near.OldAt.Y - at.Y)) <= 700)
                places.Add(new(n, true, near.Map(at), near.MapHeading12(heading), above, startAt, (startHeading & 0xFF) * 16));
            else places.Add(new(n, true, startAt, (startHeading & 0xFF) * 16, above, startAt, (startHeading & 0xFF) * 16));
        }
        if (attached.Count > 0) notes.Add($"{attached.Count} of {home.Name}'s doorway gates, people and doors that stand at its doorways (or its boss's door) moved with them.");
        return (attached, places, notes);
    }

    /// <summary>Ripto's banner beside his generals' doors.</summary>
    private const int RiptoBanner = 205;

    /// <summary>Whether an object at a doorway moves with it: not gems, gem holders, creatures or the unseen helpers.</summary>
    public static bool Attaches(int cls)
    {
        if (cls == DoorwayObject || cls == BossDoor) return true;
        if (Spyro2TerrainCompiler.Helpers.Contains(cls) || Spyro2OldThings.Zones.Contains(cls) || cls == 1 || cls == StarPad) return false;
        // (Buttons on the walls, water plants and fish near a doorway were the old ground's, not the doorway's.)
        if (Spyro2OldThings.Built.Contains(cls) && cls != RiptoBanner || Spyro2OldThings.Water.Contains(cls)) return false;
        var role = Spyro2Scatter.Role(cls);
        if (role != Spyro2ScatterRole.Fixed) return false;
        return Spyro2Classes.Find(cls).Category is Spyro2ClassCategory.Npc or Spyro2ClassCategory.Portal or Spyro2ClassCategory.Other && !Spyro2Classes.IsGemHolder(cls);
    }

    /// <summary>The old ground's floor under a point (its highest collision under it, at most 64 over it), or null.</summary>
    public static float? FloorBelow(Spyro2LevelData data, Vector3f p)
    {
        float? best = null;
        foreach (var t in data.Collision)
        {
            var (a, b, c) = (t.A, t.B, t.C);
            float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (MathF.Abs(d) < 1e-3f) continue;
            float u = ((b.Y - c.Y) * (p.X - c.X) + (c.X - b.X) * (p.Y - c.Y)) / d, v = ((c.Y - a.Y) * (p.X - c.X) + (a.X - c.X) * (p.Y - c.Y)) / d, w = 1 - u - v;
            if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue;
            float z = u * a.Z + v * b.Z + w * c.Z;
            if (z > p.Z + 64) continue;
            if (best is null || z > best) best = z;
        }
        return best;
    }

    /// <summary>The old ground's floor round a point (out to 110-150 units, at most 16 over it: the commonest of the highest
    /// floors there), or null.</summary>
    public static float? FloorAround(Spyro2LevelData data, Vector3f p)
    {
        List<float> found = [];
        foreach (float r in new[] { 110f, 150f })
            for (int k = 0; k < 8; k++)
            {
                var q = new Vector3f(p.X + r * MathF.Cos(k * MathF.PI / 4), p.Y + r * MathF.Sin(k * MathF.PI / 4), p.Z - 48);
                if (FloorBelow(data, q) is float z) found.Add(MathF.Round(z));
            }
        return found.Count == 0 ? null : found.GroupBy(z => z).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key;
    }

    /// <summary>Objects at one spot (a star pad and the doorway object over it): the first leads and the others keep their
    /// places beside it. Returns follower → leader.</summary>
    public static Dictionary<int, int> Stacks(IReadOnlyList<Spyro2Object> objects, IReadOnlySet<int> fixedPlaces)
    {
        Dictionary<int, int> follows = [];
        foreach (var pad in objects.Where(o => o.Class == StarPad && !o.Removed && !fixedPlaces.Contains(o.Index)))
            foreach (var other in objects)
            {
                if (other.Index == pad.Index || other.Removed || fixedPlaces.Contains(other.Index) || follows.ContainsKey(other.Index) || other.Class == 1) continue;
                float dx = other.Position.X - pad.Position.X, dy = other.Position.Y - pad.Position.Y, dz = other.Position.Z - pad.Position.Z;
                if (dx * dx + dy * dy <= 40 * 40 && dz is >= -8 and <= 128) follows[other.Index] = pad.Index;
            }
        return follows;
    }

    /// <summary>How far the people who talk when Spyro comes near (Moneybags, Elora, Hunter) stand from where he arrives in
    /// a homeworld and comes back out of its doorways (the release's nearest stands 300 from a return place).</summary>
    public const float TalkClear = 360;

    /// <summary>The place where Spyro comes back out of a doorway on a new ground: the first of these with floor he can walk on from,
    /// and back to: the game's own place carried with the doorway; else straight out in front of it, nearer or farther; else a little
    /// to one side. (A doorway's steps, a boulder or a pond beside it may lie where the game's own was.) Null: none of them.</summary>
    /// <param name="front">The point <see cref="FrontDistance"/> out in front of the doorway.</param>
    /// <param name="way">The way out of the doorway, radians.</param>
    public static (Vector3f At, bool Own)? Reached(Vector3f own, Vector3f front, double way, Func<Vector3f, bool> walks)
    {
        if (walks(own)) return (own, true);
        var (sin, cos) = Math.SinCos(way);
        foreach (int aside in new[] { 0, 60, -60, 110, -110 })
            foreach (int farther in new[] { 0, 40, 80, 120, 160, -40, 220 })
            {
                var p = new Vector3f((float)(front.X + farther * cos - aside * sin), (float)(front.Y + farther * sin + aside * cos), front.Z);
                if (walks(p)) return (p, false);
            }
        return null;
    }

    /// <summary>Where Spyro appears in a homeworld (its return and load places, editor units) from a new ground's places.</summary>
    public static IReadOnlyList<Vector3f> Arrivals(IReadOnlyList<int[]>? returns) => [.. (returns ?? []).Select(r => new Vector3f(r[2] / 16f, r[3] / 16f, r[4] / 16f))];

    /// <summary>A person carried with a doorway, stood on the new floor: at the carried place, or (no floor there) the
    /// nearest of five steps towards the doorway's <paramref name="front"/> that has one; turned to face the front when
    /// the floor ends within 100 units in front of them (they talk to Spyro when he comes up in front). Null: no floor on
    /// the way.</summary>
    public static (Vector3f At, int Heading)? Settle(Vector3f at, int heading, Vector3f front, Func<float, float, float, float?> floorBelow)
    {
        for (int k = 0; k <= 5; k++)
        {
            float t = k / 5f, x = at.X + (front.X - at.X) * t, y = at.Y + (front.Y - at.Y) * t, z = at.Z + (front.Z - at.Z) * t;
            if (floorBelow(x, y, z + 96) is not float f || f < z - 160) continue;
            double a = heading / 128.0 * Math.PI;
            int h = heading;
            if (floorBelow(x + 100 * (float)Math.Cos(a), y + 100 * (float)Math.Sin(a), f + 64) is not float g || MathF.Abs(g - f) > 40)
                h = (int)Math.Round(Math.Atan2(front.Y - y, front.X - x) * 128 / Math.PI) & 0xFF;
            return (new Vector3f(MathF.Round(x), MathF.Round(y), MathF.Round(f)), h);
        }
        return null;
    }

    /// <summary>Whether a point lies at least <see cref="TalkClear"/> from the start and every arrival place.</summary>
    public static bool ClearOfArrivals(Vector3f p, Vector3f start, IReadOnlyList<int[]>? returns) =>
        Arrivals(returns).Append(start).All(a => (a.X - p.X) * (a.X - p.X) + (a.Y - p.Y) * (a.Y - p.Y) >= TalkClear * TalkClear);

    // ---- doorway places ----

    /// <summary>Doorway places stand at least this far apart (editor units), and this far from Spyro's start.</summary>
    public const float PlacesApart = 480, FromStart = 400;
    /// <summary>A doorway place's floor is level (within <see cref="Level"/> units) and open over it out to this far round.</summary>
    public const float PlaceClear = 220, Level = 20, Headroom = 320;

    /// <summary>The doorway places for a homeworld's random level: the generator's (<see cref="RandomLevelResult.Doorways"/>,
    /// one to a room), and when it kept fewer than <paramref name="wanted"/> (Spyro 2's homeworlds have 6-10 doorways and
    /// its portals stand free on open ground), more on the level's own play floor: level, open to the sky and clear all
    /// round, as far from the others as the floor allows. The generator's farthest place stays last (the boss's door).</summary>
    public static IReadOnlyList<DoorwaySpot> PlacesFor(RandomLevelResult made, int wanted) => PlacesFor(made, wanted, PlaceClear, PlacesApart);

    /// <summary><see cref="PlacesFor(RandomLevelResult, int)"/> with a place's clear floor round it
    /// (<paramref name="clear"/>, editor units) and how far apart places stand (<paramref name="apart"/>) given.</summary>
    /// <remarks>(2026-11-30) <paramref name="reached"/>: whether Spyro reaches a point (x, y, floor height) from his start (null:
    /// the play floor says so); <paramref name="front"/> &gt; 0: the place's front (that far towards the start, where Spyro
    /// comes back out of a sub-area doorway) is reached floor too.</remarks>
    public static IReadOnlyList<DoorwaySpot> PlacesFor(RandomLevelResult made, int wanted, float clear, float apart, Func<float, float, float, bool>? reached = null, float front = 0)
    {
        var spots = made.Doorways.ToList();
        if (wanted <= 0 || spots.Count >= wanted) return spots;
        var scene = made.Scene;
        DoorwaySpot? last = spots.Count > 0 ? spots[^1] : null;
        if (last is not null) spots.RemoveAt(spots.Count - 1);
        // The play floor's level faces as triangles; every face's box for the headroom.
        const int cell = 128;
        Dictionary<(int, int), List<(Vector3f A, Vector3f B, Vector3f C)>> floor = [];
        Dictionary<(int, int), List<(float X0, float Y0, float Z0, float X1, float Y1, float Z1)>> boxes = [];
        static (int, int) Key(float x, float y) => ((int)MathF.Floor(x / cell), (int)MathF.Floor(y / cell));
        for (int k = 0; k < scene.Surfaces.Count; k++)
        {
            var v = scene.Surfaces[k].Vertices;
            if (v.Length < 3) continue;
            float x0 = v.Min(p => p.X), y0 = v.Min(p => p.Y), z0 = v.Min(p => p.Z), x1 = v.Max(p => p.X), y1 = v.Max(p => p.Y), z1 = v.Max(p => p.Z);
            for (int cx = (int)MathF.Floor(x0 / cell); cx <= (int)MathF.Floor(x1 / cell); cx++)
                for (int cy = (int)MathF.Floor(y0 / cell); cy <= (int)MathF.Floor(y1 / cell); cy++)
                {
                    if (!boxes.TryGetValue((cx, cy), out var bl)) boxes[(cx, cy)] = bl = [];
                    bl.Add((x0, y0, z0, x1, y1, z1));
                }
            if (k >= made.PlayFloor.Count || !made.PlayFloor[k] || z1 - z0 > 0.4f * Math.Max(x1 - x0, y1 - y0) + 2) continue;
            for (int t = 1; t + 1 < v.Length; t++)
                for (int cx = (int)MathF.Floor(x0 / cell); cx <= (int)MathF.Floor(x1 / cell); cx++)
                    for (int cy = (int)MathF.Floor(y0 / cell); cy <= (int)MathF.Floor(y1 / cell); cy++)
                    {
                        if (!floor.TryGetValue((cx, cy), out var fl)) floor[(cx, cy)] = fl = [];
                        fl.Add((v[0], v[t], v[t + 1]));
                    }
        }
        float? FloorAt(float x, float y, float near)
        {
            if (!floor.TryGetValue(Key(x, y), out var list)) return null;
            foreach (var (a, b, c) in list)
            {
                float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                if (MathF.Abs(d) < 1e-3f) continue;
                float u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, w = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d, s = 1 - u - w;
                if (u < -1e-4f || w < -1e-4f || s < -1e-4f) continue;
                float z = u * a.Z + w * b.Z + s * c.Z;
                if (MathF.Abs(z - near) <= Level) return z;
            }
            return null;
        }
        bool Open(float x, float y, float z)
        {
            for (int cx = (int)MathF.Floor((x - clear) / cell); cx <= (int)MathF.Floor((x + clear) / cell); cx++)
                for (int cy = (int)MathF.Floor((y - clear) / cell); cy <= (int)MathF.Floor((y + clear) / cell); cy++)
                    if (boxes.TryGetValue((cx, cy), out var list))
                        foreach (var b in list)
                        {
                            if (b.X1 < x - clear || b.X0 > x + clear || b.Y1 < y - clear || b.Y0 > y + clear) continue;
                            if (b.Z1 <= z + Level + 4 || b.Z0 >= z + Headroom) continue;
                            return false;
                        }
            return true;
        }
        List<Vector3f> taken = [.. spots.Select(s => s.Position)];
        if (last is not null) taken.Add(last.Position);
        var start = scene.Spawn;
        List<Vector3f> candidates = [];
        foreach (var ((cx, cy), list) in floor)
            for (float x = cx * cell + 32; x < (cx + 1) * cell; x += 64)
                for (float y = cy * cell + 32; y < (cy + 1) * cell; y += 64)
                {
                    float? z = null;
                    foreach (var (a, b, c) in list) { if (FloorAt(x, y, a.Z) is float h) { z = h; break; } }
                    if (z is not float zz) continue;
                    bool level = true;
                    for (int ring = 1; ring <= 2 && level; ring++)
                        for (int k = 0; k < 8 && level; k++)
                        {
                            double ang = k * Math.PI / 4;
                            if (FloorAt(x + (float)(ring * clear / 2 * Math.Cos(ang)), y + (float)(ring * clear / 2 * Math.Sin(ang)), zz) is null) level = false;
                        }
                    if (level && front > 0 && reached is not null)
                    {
                        float fx = scene.Spawn.X - x, fy = scene.Spawn.Y - y, fl = MathF.Sqrt(fx * fx + fy * fy);
                        if (fl < 1 || !reached(x + front * fx / fl, y + front * fy / fl, zz) || !reached(x, y, zz)) level = false;
                    }
                    if (level && Open(x, y, zz)) candidates.Add(new(MathF.Round(x), MathF.Round(y), MathF.Round(zz)));
                }
        static float D(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        var template = last ?? spots.FirstOrDefault();
        List<DoorwaySpot> added = [];
        while (spots.Count + added.Count + (last is null ? 0 : 1) < wanted)
        {
            var best = candidates.Where(c => D(c, start) >= FromStart).Select(c => (C: c, Far: taken.Count == 0 ? float.MaxValue : taken.Min(t => D(c, t)))).Where(c => c.Far >= apart)
                .OrderByDescending(c => MathF.Min(c.Far, 1400)).ThenBy(c => D(c.C, start)).Select(c => (Vector3f?)c.C).FirstOrDefault();
            if (best is not Vector3f at) break;
            taken.Add(at);
            // Spyro walks into it away from the start (its front faces the way he comes).
            int heading = (int)Math.Round(Math.Atan2(at.Y - start.Y, at.X - start.X) * 128 / Math.PI) & 0xFF;
            var style = spots.Count + added.Count is var number && number < made.DoorwayLooks.Count ? made.DoorwayLooks[number] : null;
            added.Add(new DoorwaySpot(at, heading, false) { Shape = style?.Shape.Id ?? template?.Shape, Tint = style?.Front, TintSide = style?.Sides, Face = template?.Face, Side = template?.Side, FaceTint = template?.FaceTint, SideTint = template?.SideTint, ClearFront = clear, ClearBehind = clear });
        }
        return [.. spots, .. added, .. last is null ? [] : new[] { last }];
    }

    // ---- Create BIN ----

    /// <summary>The executable with the return and load places of the edits' new homeworld grounds
    /// (<see cref="Spyro2NewGround.Returns"/>); the same array when none have any.</summary>
    public static byte[] Executable(byte[] exe, Spyro2Edits edits)
    {
        // (The extra homeworld's places are its own: the loading code sets them as it loads, Spyro2NewWorld.Swaps.)
        var rows = edits.Levels.Where(l => l.Level < Spyro2Levels.Count && l.NewGround is { Returns.Count: > 0 }).SelectMany(l => l.NewGround!.Returns!).ToList();
        if (rows.Count == 0) return exe;
        Check(exe);
        byte[] result = (byte[])exe.Clone();
        foreach (var r in rows) Write(result, r);
        return result;
    }

    /// <summary>Writes one place (<see cref="Spyro2NewGround.Returns"/>: [kind (0 return, 1 load), level index or load
    /// place, x, y, z world units, heading 0-4095]).</summary>
    public static void Write(byte[] exe, int[] r)
    {
        if (r.Length != 6 || r[0] is not (0 or 1)) throw new InvalidDataException("A homeworld's return place is not laid out as the game's.");
        int at;
        if (r[0] == 0)
        {
            if (r[1] < 0 || r[1] >= Spyro2Levels.Count || SlotOf(Spyro2Levels.All[r[1]]) is not int slot) throw new InvalidDataException("A homeworld's return place names a level without one.");
            at = Offset(PlaceTable) + 8 * slot;
        }
        else
        {
            if (r[1] is < 0 or >= LoadPlaces) throw new InvalidDataException("A homeworld's load place is not one of the game's.");
            at = Offset(LoadPlaceTable) + 8 * r[1];
        }
        for (int k = 0; k < 3; k++)
        {
            int q = (int)Math.Round(r[2 + k] / 4.0);
            if (q is < 0 or > ushort.MaxValue) throw new InvalidDataException("A homeworld's return place lies outside the game's space.");
            BinaryPrimitives.WriteUInt16LittleEndian(exe.AsSpan(at + 2 * k), (ushort)q);
        }
        BinaryPrimitives.WriteInt16LittleEndian(exe.AsSpan(at + 6), (short)(r[5] & 0xFFF));
    }
}
