using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Spyro2CompilerSmoke;

/// <summary>Random homeworlds in Spyro 2 without a disc (--homeworlds-free): the executable's return and load places read,
/// written and refused as the game keeps them (16-bit quarters read unsigned, 12-bit headings), only those tables changed;
/// level ids, slots, doorway counts and bosses; the doorway table read and rewritten in place; outlines' ways out and the
/// rigid carry of a doorway's people; what moves with a doorway; star pads with their doorway objects; and a synthetic
/// homeworld compiled with a doorway place: the doorway's own ground kind in the opening, its record rewritten to the new
/// opening (the table kept where the game's lay), Glimmer's return place and the load places on the new floor.</summary>
internal static class Homeworlds
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    private static void Refused(Action action, string contains, string what)
    {
        try { action(); }
        catch (InvalidDataException e)
        {
            Check(e.Message.Contains(contains, StringComparison.Ordinal), $"{what}: refused as '{contains}' (said: {e.Message})");
            return;
        }
        Check(false, what + ": refused");
    }

    public static int Run()
    {
        try
        {
            Tables();
            Table();
            Geometry();
            BossDoors();
            Compile();
            Console.WriteLine($"SPYRO2_HOMEWORLDS_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED: " + e.Message + (e.Message.StartsWith("check failed", StringComparison.Ordinal) ? "" : "\n" + e.StackTrace));
            return 1;
        }
    }

    private static readonly byte[] Slots = [255, 0, 1, 2, 3, 4, 5, 6, 7, 255, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 255, 19, 20, 21, 22, 23, 24, 255];
    private static readonly byte[] LoadSlots = [0, 0, 0, 0, 1, 1, 1, 1, 2, 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 5, 6, 6, 6, 6, 7, 7, 7, 8];

    /// <summary>An executable as long as the release's tables need, with the release's slot tables and Glimmer's return
    /// place (slot 0) where the synthetic homeworld's doorway's old one is (in front of it, facing out +x).</summary>
    internal static byte[] Exe()
    {
        byte[] exe = new byte[Spyro2Homeworlds.Offset(Spyro2Homeworlds.LoadPlaceTable) + 8 * Spyro2Homeworlds.LoadPlaces + 64];
        Slots.CopyTo(exe, Spyro2Homeworlds.Offset(Spyro2Homeworlds.SlotTable));
        LoadSlots.CopyTo(exe, Spyro2Homeworlds.Offset(Spyro2Homeworlds.LoadSlotTable));
        int at = Spyro2Homeworlds.Offset(Spyro2Homeworlds.PlaceTable);
        // (1300, 1000, 525) editor units = x4 in quarters of world units; heading 0 (facing out, +x).
        BinaryPrimitives.WriteUInt16LittleEndian(exe.AsSpan(at), 1300 * 4); BinaryPrimitives.WriteUInt16LittleEndian(exe.AsSpan(at + 2), 1000 * 4);
        BinaryPrimitives.WriteUInt16LittleEndian(exe.AsSpan(at + 4), 525 * 4); BinaryPrimitives.WriteInt16LittleEndian(exe.AsSpan(at + 6), 0);
        return exe;
    }

    /// <summary>The boss's door on a new ground (Spyro2Homeworlds.BossDoorOverlay): the trigger's height test becomes the
    /// door's condition (Elora's flag in Summer Forest and Autumn Plains, forty orbs in Winter Tundra), only where the code is
    /// the release's; done twice it is the same; other levels' code untouched.</summary>
    private static void BossDoors()
    {
        // The release's words are the game's own (the editor knows them by length and hash only), so without the disc this
        // checks the new ground's words, done twice and refused elsewhere; the source checks rewrite the real code.
        foreach (var (level, trigger) in Spyro2Homeworlds.BossTriggers)
        {
            var home = Spyro2Levels.All[level];
            uint at = trigger.At;
            int off = (int)(at - Spyro2Overlay.Base);
            Check(trigger.Patched.Length * 4 == trigger.Release.Length, $"{home.Name}: the boss's trigger is rewritten in place");
            byte[] done = new byte[off + trigger.Release.Length + 64];
            for (int k = 0; k < trigger.Patched.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(done.AsSpan(off + 4 * k), trigger.Patched[k]);
            uint W(byte[] b, int k) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(off + 4 * k));
            if (level == 21)
                Check(W(done, 1) == (0x8C420000u | (Spyro2Homeworlds.OrbCount & 0xFFFF)) && (W(done, 3) & 0xFFFF) == Spyro2Homeworlds.RiptoOrbs && W(done, 7) == (0x0C000000u | (0x8001BF6Cu >> 2 & 0x03FFFFFFu)),
                    $"{home.Name}: Ripto's hallway box becomes forty orbs and Spyro within 2,048 units of the trigger (then the game's own fade to Ripto)");
            else
                Check(W(done, 0) >> 16 == 0x3C02 && W(done, 1) >> 16 == 0x8442 && W(done, 8) == (0x0C000000u | (Spyro2Homeworlds.BossLoad >> 2 & 0x03FFFFFFu)), $"{home.Name}: asks for the keeper's flag (Elora's scene sets it), the boss's load call kept");
            Check(ReferenceEquals(Spyro2Homeworlds.BossDoorOverlay(home, done), done), $"{home.Name}: done twice, the same");
            byte[] other = (byte[])done.Clone(); other[off + 4] ^= 1;
            Refused(() => Spyro2Homeworlds.BossDoorOverlay(home, other), "is not the release's", $"{home.Name}: code that is not the release's");
        }
        byte[] glimmer = new byte[0x20000];
        Check(ReferenceEquals(Spyro2Homeworlds.BossDoorOverlay(L("Glimmer"), glimmer), glimmer), "a level that is no homeworld keeps its code");
    }

    private static Spyro2Level L(string name) => Spyro2Levels.Find(name);
    private static float Dist(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

    private static void Tables()
    {
        // Levels, slots, counts and bosses as the release has them.
        Check(Spyro2Homeworlds.SlotOf(L("Glimmer")) == 0 && Spyro2Homeworlds.SlotOf(L("Crush's Dungeon")) == 7 && Spyro2Homeworlds.SlotOf(L("Gulp's Overlook")) == 18 && Spyro2Homeworlds.SlotOf(L("Dragon Shores")) == 24,
            "slots: Glimmer 0, Crush 7, Gulp 18, Dragon Shores 24");
        Check(Spyro2Homeworlds.SlotOf(L("Summer Forest")) is null && Spyro2Homeworlds.SlotOf(L("Ripto's Arena")) is null, "slots: none for a homeworld or Ripto's Arena");
        Check(Spyro2Homeworlds.IndexOfId(11) == 1 && Spyro2Homeworlds.IndexOfId(25) == 7 && Spyro2Homeworlds.IndexOfId(65) == 27 && Spyro2Homeworlds.IndexOfId(99) is null && Spyro2Homeworlds.LevelIds.Count == Spyro2Levels.Count,
            "level ids: Glimmer 11, Ocean Speedway 25, Dragon Shores 65, one per level");
        Check(Spyro2Homeworlds.DoorwayCount(L("Summer Forest")) == 7 && Spyro2Homeworlds.DoorwayCount(L("Autumn Plains")) == 10 && Spyro2Homeworlds.DoorwayCount(L("Winter Tundra")) == 6 && Spyro2Homeworlds.DoorwayCount(L("Glimmer")) == 0,
            "doorways: Summer Forest 7, Autumn Plains 10, Winter Tundra 6, a level none");
        Check(Spyro2Homeworlds.Places(L("Summer Forest")) == 8 && Spyro2Homeworlds.Places(L("Autumn Plains")) == 11 && Spyro2Homeworlds.Places(L("Idol Springs")) == 0, "places: a doorway each and the boss's door");
        Check(Spyro2Homeworlds.Takes(L("Winter Tundra")) && !Spyro2Homeworlds.Takes(L("Dragon Shores")) && !Spyro2Homeworlds.Takes(L("Glimmer")), "the three homeworlds take a random ground with doorways; Dragon Shores and levels don't");
        Check(Spyro2Homeworlds.BossOf(L("Summer Forest"))?.Name == "Crush's Dungeon" && Spyro2Homeworlds.BossOf(L("Autumn Plains"))?.Name == "Gulp's Overlook" && Spyro2Homeworlds.BossOf(L("Winter Tundra"))?.Name == "Ripto's Arena",
            "bosses: Crush, Gulp, Ripto");
        Check(Spyro2Homeworlds.LoadPlacesOf(L("Summer Forest")).SequenceEqual([0, 1, 2]) && Spyro2Homeworlds.LoadPlacesOf(L("Autumn Plains")).SequenceEqual([3, 4, 5]) && Spyro2Homeworlds.LoadPlacesOf(L("Winter Tundra")).SequenceEqual([6, 7, 8]),
            "load places: three per homeworld");

        // Read and written as the game keeps them.
        byte[] exe = Exe();
        Check(Spyro2Homeworlds.ReturnOf(exe, L("Glimmer")) is var (at, h) && at == new Vector3f(1300, 1000, 525) && h == 0, "Glimmer's return place read (quarters of world units)");
        Spyro2Homeworlds.Write(exe, [0, 2, 12000 * 16, 3000 * 16, 640 * 16, 3536]);
        Check(Spyro2Homeworlds.ReturnOf(exe, L("Idol Springs")) is var (idol, ih) && idol == new Vector3f(12000, 3000, 640) && ih == 3536, "a return place past 8,191 units written and read back unsigned, its 12-bit heading");
        Spyro2Homeworlds.Write(exe, [1, 4, 500 * 16, 600 * 16, 700 * 16, 4095 + 4096]);
        Check(Spyro2Homeworlds.LoadPlaceOf(exe, 4) is var (lp, lh) && lp == new Vector3f(500, 600, 700) && lh == 4095, "a load place written (heading kept to 12 bits)");
        Refused(() => Spyro2Homeworlds.Write(exe, [0, 0, 0, 0, 0, 0]), "names a level without one", "a homeworld has no return place");
        Refused(() => Spyro2Homeworlds.Write(exe, [0, 1, -64, 0, 0, 0]), "outside the game's space", "a place below 0");
        Refused(() => Spyro2Homeworlds.Write(exe, [0, 1, 16384 * 16, 0, 0, 0]), "outside the game's space", "a place past 16,383 units");
        Refused(() => Spyro2Homeworlds.Write(exe, [2, 1, 0, 0, 0, 0]), "not laid out", "a row of another kind");
        Refused(() => Spyro2Homeworlds.Write(exe, [1, 9, 0, 0, 0, 0]), "not one of the game's", "a tenth load place");
        byte[] other = Exe(); other[Spyro2Homeworlds.Offset(Spyro2Homeworlds.SlotTable) + 3] = 9;
        Refused(() => Spyro2Homeworlds.ReturnOf(other, L("Glimmer")), "differ from the USA release", "another version's slots");

        // Create BIN: only the two tables change; no new homeworld ground, the same executable.
        byte[] release = Exe();
        var edits = new Spyro2Edits();
        Check(ReferenceEquals(Spyro2Homeworlds.Executable(release, edits), release), "Create BIN: no homeworld ground, the executable as it is");
        edits.For(L("Summer Forest")).NewGround = new Spyro2NewGround { Level = 0, Sectors = [1], Returns = [[0, 1, 2000 * 16, 2100 * 16, 600 * 16, 1024], [1, 0, 2200 * 16, 2300 * 16, 610 * 16, 2048]] };
        byte[] built = Spyro2Homeworlds.Executable(release, edits);
        int places = Spyro2Homeworlds.Offset(Spyro2Homeworlds.PlaceTable), loads = Spyro2Homeworlds.Offset(Spyro2Homeworlds.LoadPlaceTable);
        var changed = Enumerable.Range(0, built.Length).Where(i => built[i] != release[i]).ToList();
        Check(changed.Count > 0 && changed.All(i => i >= places && i < places + 8 * Spyro2Homeworlds.Slots || i >= loads && i < loads + 8 * Spyro2Homeworlds.LoadPlaces),
            "Create BIN: only the return and load places change");
        Check(Spyro2Homeworlds.ReturnOf(built, L("Glimmer"))!.Value.At == new Vector3f(2000, 2100, 600) && Spyro2Homeworlds.LoadPlaceOf(built, 0).At == new Vector3f(2200, 2300, 610), "Create BIN: the new ground's places written");
    }

    /// <summary>A ground file's rest: the sky block, the doorway table (two records), the destination skies' bytes.</summary>
    private static byte[] Rest()
    {
        var b = new List<byte>();
        void I(int v) { var x = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(x, v); b.AddRange(x); }
        I(12); I(0x00302010); I(0);
        I(8 + 2 * 68 + 8); I(2);
        for (int r = 0; r < 2; r++)
        {
            for (int k = 0; k < 15; k++) I((1000 + 100 * r + k) * 16);
            I(8 + 2 * 68); I((12 + r) << 16 | 0x20);
        }
        I(0x11223344); I(0x55667788);
        I(0x0A0B0C0D);
        return [.. b];
    }

    private static void Table()
    {
        byte[] rest = Rest();
        Check(Spyro2Homeworlds.PortalTable(rest) == (12, 2), "the doorway table after the sky: where, how many");
        Check(Spyro2Homeworlds.PortalLevel(rest, 0) == 12 && Spyro2Homeworlds.PortalLevel(rest, 1) == 13, "each record's level id");
        Check(Spyro2Homeworlds.PortalOutline(rest, 1)[2] == new Vector3f(1106, 1107, 1108), "a record's outline in editor units");
        int[] row = [1, .. Enumerable.Range(0, 15).Select(k => (2000 + k) * 16)];
        byte[] after = Spyro2Homeworlds.RestFor(rest, [row]);
        Check(after.Length == rest.Length && Spyro2Homeworlds.PortalOutline(after, 1)[0] == new Vector3f(2000, 2001, 2002) && Spyro2Homeworlds.PortalOutline(after, 0)[0] == new Vector3f(1000, 1001, 1002),
            "rewritten: the named record's outline only, the table where it was");
        Check(Spyro2Homeworlds.PortalLevel(after, 1) == 13 && after.AsSpan(12 + 8 + 68 + 60, 4).SequenceEqual(rest.AsSpan(12 + 8 + 68 + 60, 4)) && after.AsSpan(after.Length - 12).SequenceEqual(rest.AsSpan(rest.Length - 12)),
            "rewritten: the destination, its sky's offset and the skies after the table kept");
        Check(ReferenceEquals(Spyro2Homeworlds.RestFor(rest, null), rest), "no doorways: the rest as stored");
        Refused(() => Spyro2Homeworlds.RestFor(rest, [[2, .. row[1..]]]), "not laid out", "a record the table hasn't");
        Check(Spyro2Homeworlds.PortalTable([.. rest.Take(12), 4, 0, 0, 0]) is null, "no table after the sky: none");
    }

    private static void Geometry()
    {
        foreach (int heading in new[] { 0, 37, 64, 128, 200 })
        {
            var outline = DoorwayShapes.OutlineInLevel(DoorwayShapes.GableGate, 1, new Vector3f(500, 500, 100), heading).Select(p => new Vector3f((float)p.X, (float)p.Y, (float)p.Z)).ToList();
            int way = Spyro2Homeworlds.OutOf(outline);
            Check(Math.Abs(((way - ((heading + 128) & 0xFF)) + 128 & 0xFF) - 128) <= 1, $"the way out of a doorway walked into at {heading} is the way back ({way})");
            Check(Dist(Spyro2Homeworlds.BottomOf(outline), new Vector3f(500, 500, 100)) < 0.5f, "an outline's bottom middle");
        }
        // A doorway's piece carried rigidly: old bottom (100, 100, 50) out +x, new (1000, 2000, 300) out +y.
        var a = new Spyro2Homeworlds.Anchor(new(100, 100, 50), 0, new(1000, 2000, 300), 64);
        Check(Dist(a.Map(new(300, 100, 80)), new(1000, 2200, 330)) < 0.01f, "a point 200 out in front stays 200 out in front, as high over the floor");
        Check(Dist(a.Map(new(100, 150, 50)), new(950, 2000, 300)) < 0.01f, "a point beside it turns with it");
        Check(a.MapHeading(250) == 58 && a.MapHeading12(4000) == (4000 + 1024) % 4096, "headings turn with it (bytes and 12-bit)");
        // What moves with a doorway: its doorway object, the boss's door, people; not gems, holders, creatures, pads, helpers.
        Check(Spyro2Homeworlds.Attaches(Spyro2Homeworlds.DoorwayObject) && Spyro2Homeworlds.Attaches(Spyro2Homeworlds.BossDoor) && Spyro2Homeworlds.Attaches(119) && Spyro2Homeworlds.Attaches(365),
            "doorway objects, boss doors, Moneybags and Elora move with a doorway");
        Check(!Spyro2Homeworlds.Attaches(1) && !Spyro2Homeworlds.Attaches(200) && !Spyro2Homeworlds.Attaches(300) && !Spyro2Homeworlds.Attaches(Spyro2Homeworlds.StarPad) && !Spyro2Homeworlds.Attaches(3),
            "gems, baskets, sheep, star pads and Spyro's marker don't");
        static Spyro2Object O(int index, int cls, float x, float y, float z) => new(index, cls, new(x, y, z), 0, new byte[Spyro2Object.RecordBytes]);
        var stacks = Spyro2Homeworlds.Stacks([O(0, Spyro2Homeworlds.StarPad, 100, 100, 0), O(1, Spyro2Homeworlds.DoorwayObject, 100, 100, 61), O(2, 1, 100, 110, 10), O(3, 119, 500, 500, 0)], new HashSet<int>());
        Check(stacks.Count == 1 && stacks[1] == 0, "a star pad's doorway object goes with the pad (a gem beside it doesn't)");
        Check(Spyro2Homeworlds.Stacks([O(0, Spyro2Homeworlds.StarPad, 100, 100, 0), O(1, Spyro2Homeworlds.DoorwayObject, 100, 100, 61)], new HashSet<int> { 1 }).Count == 0, "an object with a place of its own is not stacked");
    }

    private static void Compile()
    {
        // A synthetic homeworld (Summer Forest's index; one doorway of kind 6, record 0 leading to Glimmer, at x 1100 facing +x).
        byte[] entry = Synthetic.Entry(door: true), exe = Exe();
        var level = L("Summer Forest");
        var data = Spyro2LevelData.Parse(level, entry);
        var file = Spyro2TerrainFile.Parse(Synthetic.Terrain(entry), "Synthetic");
        var doors = Spyro2Homeworlds.Doorways(data, file);
        Check(doors.Count == 1 && doors[0].Param == 0 && doors[0].Record == 0 && doors[0].Outline.Count == 5 && Spyro2Homeworlds.OutOf(doors[0].Outline) == 0, "the homeworld's doorway: kind 6, record 0 by its number, facing out +x");
        var scene = Free.Scene();
        // No doorway places: refused when the homeworld's doorways need more than the level kept.
        Refused(() => Spyro2TerrainCompiler.Compile(level, entry, scene, new Spyro2TerrainCompileOptions { Doorways = [] }, 400_000, null, exe), "has 1 doorways", "a homeworld without doorway places");
        Refused(() => Spyro2TerrainCompiler.Compile(level, entry, scene, new Spyro2TerrainCompileOptions { Doorways = [new(new(1320, 1300, 500), 64, false)] }, 400_000, null, null), "need the game's executable", "doorways without the executable");
        var spot = new DoorwaySpot(new(1320, 1300, 500), 64, false);
        var r = Spyro2TerrainCompiler.Compile(level, entry, scene, new Spyro2TerrainCompileOptions { Doorways = [spot] }, 400_000, null, exe);
        var g = r.Ground;
        Check(g.Portals is { Count: 1 } && g.Portals[0][0] == 0 && g.Portals[0].Length == 16, "the doorway's record gets the new opening");
        var opening = Enumerable.Range(0, 5).Select(k => new Vector3f(g.Portals![0][1 + 3 * k] / 16f, g.Portals[0][2 + 3 * k] / 16f, g.Portals[0][3 + 3 * k] / 16f)).ToList();
        var foot = Spyro2Homeworlds.BottomOf(opening);
        Check(MathF.Abs(foot.X - spot.Position.X) < 1 && MathF.Abs(foot.Z - spot.Position.Z) < 1 && Spyro2Homeworlds.OutOf(opening) == ((64 + 128) & 0xFF), "the new opening stands at the doorway place, its way out back the way Spyro walked in");
        // (The games paint a face by how far its middle is: where the sky and the frame covered one another, its edge had steps.)
        var frame = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonTerrainCompiler.WithDoorways(scene with { Surfaces = [], CollisionFaces = null }, doors, [spot]).Scene.Surfaces.SelectMany(s => s.Vertices).ToList();
        Check(frame.Count > 0 && foot.Y > spot.Position.Y + 8 && foot.Y <= frame.Max(v => v.Y) + 0.5f, $"the sky in it stands on the far side of the frame ({foot.Y - spot.Position.Y:0} units behind its middle)");
        Check(opening.Where(v => v.Z > foot.Z + 4).All(v => frame.Any(f => MathF.Abs(f.X - v.X) <= 2 && MathF.Abs(f.Y - v.Y) <= 1 && MathF.Abs(f.Z - v.Z) <= 2)), "and ends where the frame's inner sides end");
        // Its opening is the doorway's own ground kind (0xC0 | kind 0) in the new collision, upright at the place.
        var built = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(file, g), "Synthetic");
        var col = built.Collision;
        var doorTris = Enumerable.Range(0, col.Count).Where(i => col.KindByte(i) == 0xC0).Select(col.Triangle).ToList();
        Check(doorTris.Count >= 3 && doorTris.All(t => MathF.Abs(t.A.Y - 1300) < 2 && MathF.Abs(t.B.Y - 1300) < 2 && MathF.Abs(t.C.Y - 1300) < 2), "the opening's triangles carry the doorway's kind, upright across the place");
        // Each in both turns (owner, 2026-12-22: Spyro was turned right round as he jumped in). A triangle meets him from one side
        // only; taken once he was past the opening, the game sent him back the way he came.
        static float Way((Vector3f A, Vector3f B, Vector3f C) t) => (t.B.Z - t.A.Z) * (t.C.X - t.A.X) - (t.B.X - t.A.X) * (t.C.Z - t.A.Z);
        static float Area((Vector3f A, Vector3f B, Vector3f C) t) => MathF.Abs(Way(t));
        Check(doorTris.Where(t => Way((t.A, t.B, t.C)) > 0).Sum(t => Area((t.A, t.B, t.C))) is > 0 and var front && doorTris.Where(t => Way((t.A, t.B, t.C)) < 0).Sum(t => Area((t.A, t.B, t.C))) == front,
            "the opening takes Spyro from either side, before he is through it");
        // At every heading, whatever the rounding of its corners does: as much of it stored facing one side as the other.
        List<int> oneSided = [];
        for (int heading = 0; heading < 256; heading++)
        {
            var (withDoor, _) = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonTerrainCompiler.WithDoorways(scene with { Surfaces = [], CollisionFaces = null }, doors, [new(new(1320, 1300, 500), heading, false)]);
            var stored = Spyro2TerrainCompiler.Collision([], withDoor.CollisionFaces, [], k => (0xC0, false), "test", []).Collision;
            double c = Math.Cos(heading * Math.PI / 128), s = Math.Sin(heading * Math.PI / 128), front2 = 0, back2 = 0;
            for (int i = 0; i < stored.Count; i++)
            {
                var t = stored.Triangle(i);
                double nx = (t.B.Y - t.A.Y) * (t.C.Z - t.A.Z) - (t.B.Z - t.A.Z) * (t.C.Y - t.A.Y), ny = (t.B.Z - t.A.Z) * (t.C.X - t.A.X) - (t.B.X - t.A.X) * (t.C.Z - t.A.Z);
                double way = nx * c + ny * s;
                if (way > 0) front2 += way; else back2 -= way;
            }
            if (front2 < 8000 || Math.Abs(front2 - back2) > 1) oneSided.Add(heading);
        }
        Check(oneSided.Count == 0, $"a doorway takes Spyro from either side at every heading (one-sided at {string.Join(", ", oneSided)})");
        // The table stays where the game's lay (the collision padded) and holds the new outline.
        int own = file.Build().Length - file.Rest.Length, now = Spyro2TerrainCompiler.Build(file, g).Length - built.Rest.Length;
        Check(now >= own && Spyro2Homeworlds.PortalTable(built.Rest) is { Count: 1 } && Spyro2Homeworlds.PortalOutline(built.Rest, 0)[2] == opening[2], "the doorway table no nearer the file's start than the game's, with the new outline");
        // Glimmer's return place on the new floor in front of the doorway, and Summer Forest's three load places.
        var ret = g.Returns?.SingleOrDefault(x => x[0] == 0 && x[1] == 1);
        Check(ret is not null && ret[3] / 16f < 1300 && ret[4] / 16f is > 500 and < 540, $"Glimmer's return place on the floor in front of its doorway ({ret?[2] / 16}, {ret?[3] / 16}, {ret?[4] / 16})");
        Check(g.Returns!.Count(x => x[0] == 1) == 3 && g.Returns.Where(x => x[0] == 1).All(x => x[4] / 16f is > 500 and < 540), "the three load places on the new floor");
        Check(r.Report.Notes.Any(n => n.Contains("doorways stand in the random level", StringComparison.Ordinal)), "the report says the doorways stand in the random level");
        // Without doorway places a homeworld's new ground is made as before (no doorways, said so).
        var plain = Spyro2TerrainCompiler.Compile(level, entry, scene, new Spyro2TerrainCompileOptions(), 400_000, null, exe);
        Check(plain.Ground.Portals is null && plain.Ground.Returns is null && plain.Report.Notes.Any(n => n.Contains("the new ground has none", StringComparison.Ordinal)), "no doorway places: none, said so");
    }
}
