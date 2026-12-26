using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Random levels hosted in Year of the Dragon, on a synthetic level laid out as the game's (no disc): the ground
/// file split and rebuilt byte for byte; the refusals (speedways, bosses, Sparx's and the friends' levels, the
/// bonus level, Icy Peak, collision kept in the model file); the kinds of liquid ground and Spyro's swimming pieces; a scene
/// compiled into the level (sectors, collision with the level's kinds, the textures it already has, the fall height and the
/// world's origin respected, the start on open floor with room behind it, turned and moved to the level's own start); the
/// main area's objects placed afresh (gems, holders, eggs, creatures with their homes; unseen helpers kept; the same seed the
/// same places); the entry written (only the ground file and the main area's animations change, sub-areas and models kept);
/// the edits file with the new ground; the memory and size refusals; a level that keeps its collision in its model file
/// (Seashell Shore's layout): read from there, rebuilt byte for byte, and a new ground's collision written back there with
/// the models after it and their registrations moved.</summary>
static class RandomFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    static bool Refused(Action a, string words)
    {
        try { a(); return false; }
        catch (InvalidDataException e)
        {
            if (!e.Message.Contains(words, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"refused with other words: {e.Message} (wanted: {words})");
            return true;
        }
    }

    static readonly YearOfTheDragonLevel Villa = YearOfTheDragonLevels.All[1];

    /// <summary>People on a new ground stand on a flat spot (2026-11-30): a made-up ground rising all round the start at
    /// a gentle slope (one in five, walked up), with five flat terraces let into it; four Moneybags placed there stand on
    /// terraces (before, most stood on the slope: the grounding pass moves people only a step).</summary>
    static void MoneybagsFlat()
    {
        var start = new Vector3f(400, 1600, 110);
        (float X, float Y)[] terraces = [(1500, 1600), (2300, 900), (2300, 2300), (1500, 2700), (1500, 500)];
        float Z(float x, float y)
        {
            foreach (var (tx, ty) in terraces)
                if (MathF.Abs(x - tx) <= 128 && MathF.Abs(y - ty) <= 128) return MathF.Round(100 + 0.2f * MathF.Max(0, MathF.Sqrt((tx - start.X) * (tx - start.X) + (ty - start.Y) * (ty - start.Y)) - 300));
            return 100 + 0.2f * MathF.Max(0, MathF.Sqrt((x - start.X) * (x - start.X) + (y - start.Y) * (y - start.Y)) - 300);
        }
        var tris = new List<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)>();
        for (float x = 0; x < 3200; x += 32)
            for (float y = 0; y < 3200; y += 32)
            {
                // (Each cell at its middle's height round a terrace, so a terrace's floor is flat to its edge.)
                bool flat = terraces.Any(t => MathF.Abs(x + 16 - t.X) <= 128 && MathF.Abs(y + 16 - t.Y) <= 128);
                Vector3f P(float px, float py) => new(px, py, flat ? Z(x + 16, y + 16) : Z(px, py));
                var (a, b, c, d) = (P(x, y), P(x + 32, y), P(x + 32, y + 32), P(x, y + 32));
                tris.Add((a, c, b, Spyro2ScatterFloor.Ground.Plain)); tris.Add((a, d, c, Spyro2ScatterFloor.Ground.Plain));
            }
        var floor = new Spyro2ScatterFloor(tris);
        YotdAreaObject[] people = [.. Enumerable.Range(0, 4).Select(i => new YotdAreaObject(i, 0x0C6, new(1, 2, 3), 0, 0, 0))];
        int OnFlat(bool on)
        {
            Spyro.Editor.Core.Generation.LevelFeel.Off = !on;
            try
            {
                var placed = YearOfTheDragonNewGroundObjects.Place(people, floor, start, 0, 11, "test", []);
                return placed.Count(p => floor.Under(p.Position with { Z = p.Position.Z + 8 }, 8, 24) is { } u && YearOfTheDragonNewGroundObjects.Flat(floor, u));
            }
            finally { Spyro.Editor.Core.Generation.LevelFeel.Off = false; }
        }
        int now = OnFlat(true), before = OnFlat(false);
        Check(YearOfTheDragonNewGroundObjects.Role(people[0]) == "character" && now == people.Length && before < people.Length,
            $"people (Moneybags) on a new ground stand on flat spots, not on its slopes ({now} of {people.Length}; {before} before)");
    }

    /// <summary>A ground too small for its eggs' own areas and its creatures keeps both: the creatures stand first, the eggs come
    /// after them (Sgt. Byrd's Base and Crystal Islands lost their new ground so on 2026-12-23).</summary>
    private static void RoomForGuards()
    {
        const int Side = 1800;
        var small = new Spyro2ScatterFloor([
            (new(0, 0, 100), new(Side, Side, 100), new(Side, 0, 100), Spyro2ScatterFloor.Ground.Plain),
            (new(0, 0, 100), new(0, Side, 100), new(Side, Side, 100), Spyro2ScatterFloor.Ground.Plain)]);
        var start = new Vector3f(140, 140, 124);
        // An egg every 320 units: no place is 240 away from all of them, many are 160 away.
        List<Vector3f> eggs = [.. from x in Enumerable.Range(0, 6) from y in Enumerable.Range(0, 6) select new Vector3f(100 + 320 * x, 100 + 320 * y, 100)];
        YotdAreaObject[] foes = [.. Enumerable.Range(0, 3).Select(i => new YotdAreaObject(i, 0x0FD, new(4000 + 700 * i, 4000, 0), 0, 0, 0))];
        float Nearest(IEnumerable<YotdPlacement> all) => all.Min(p => eggs.Min(e => MathF.Sqrt((p.Position.X - e.X) * (p.Position.X - e.X) + (p.Position.Y - e.Y) * (p.Position.Y - e.Y))));
        List<string> notes = [];
        int later = 0;
        var given = YearOfTheDragonNewGroundObjects.Place(foes, small, start, 32, 5, "small", notes, rewards: eggs);
        Check(given.Count == 3 && Nearest(given) is >= 159 and < 240 && notes.Count == 1, $"eggs that lie already: the creatures of a small ground stand as near as 160, and the level keeps its ground ({Nearest(given):0})");
        notes.Clear();
        var free = YearOfTheDragonNewGroundObjects.Place(foes, small, start, 32, 5, "small", notes, rewards: eggs, rewardsLater: () => later++);
        Check(free.Count == 3 && later == 1 && notes.Count == 1, "eggs that don't lie yet are laid after the creatures");
        // More creatures than fit 160 apart: they stand as close as other things do, and none by the start.
        YotdAreaObject[] many = [.. Enumerable.Range(0, 70).Select(i => new YotdAreaObject(i, 0x0FD, new(4000 + 700 * i, 4000, 0), 0, 0, 0))];
        var crowd = YearOfTheDragonNewGroundObjects.Place(many, small, start, 32, 5, "small", []);
        Check(crowd.Count == 70 && crowd.All(p => Dist(p.Position, start) >= 300 && crowd.All(q => q.Index == p.Index || Dist(p.Position, q.Position) >= 71)), "a crowded small ground keeps its creatures, closer together");
        // And its other things (a level's own are never left out): closer to their neighbours before the level would lose its ground.
        YotdAreaObject[] things = [.. Enumerable.Range(0, 210).Select(i => new YotdAreaObject(i, i < 30 ? 0x0FD : 0x2FF, new(4000 + 700 * i, 4000, 0), 0, 0, 0))];
        var packed = YearOfTheDragonNewGroundObjects.Place(things, small, start, 32, 5, "small", []);
        Check(packed.Count == 210 && packed.All(p => Dist(p.Position, start) >= 300 && packed.All(q => q.Index == p.Index || Dist(p.Position, q.Position) >= 43)), "a crowded small ground keeps the level's other things, closer together");
        notes.Clear();
        var wide = YearOfTheDragonNewGroundObjects.Place(foes, small, start, 32, 5, "small", notes, rewards: [eggs[^1]], rewardsLater: () => later++);
        Check(wide.Count == 3 && later == 1 && notes.Count == 0 && wide.All(p => Dist(p.Position, eggs[^1]) >= 239), "a ground with room keeps the eggs' own areas");
        static float Dist(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }

    public static int Run()
    {
        byte[] entry = Level();
        Terrain(entry);
        Refusals(entry);
        var result = Compiled(entry);
        Written(entry, result);
        EditsFile(result);
        Limits(entry);
        ModelCollision(entry);
        ReadOnlyDisc();
        HurtWater(entry);
        SinkDeathFree.Run(Check);
        MoneybagsFlat();
        var tiny = new Spyro2ScatterFloor([
            (new(0, 0, 100), new(512, 512, 100), new(512, 0, 100), Spyro2ScatterFloor.Ground.Plain),
            (new(0, 0, 100), new(0, 512, 100), new(512, 512, 100), Spyro2ScatterFloor.Ground.Plain)]);
        Check(Refused(() => YearOfTheDragonNewGroundObjects.Place([new(0, 0x0FD, default, 0, 0, 0)], tiny,
            new(256, 256, 124), 0, 9, "tiny", []), "safe place"), "a cramped walk cannot put a rhynoc on the start");
        Check(Refused(() => YearOfTheDragonNewGroundObjects.Place([new(0, 1, default, 0, 0, 1)], tiny,
            new(256, 256, 124), 0, 12, "full", [], reserved: tiny.Survey(new(256, 256, 124)).Order.Select(tiny.Point)),
            "safe place"), "full floor never stacks a gem on a reserved site");
        RoomForGuards();
        Console.WriteLine($"YOTD_RANDOM_FREE_OK checks={checks}");
        return 0;
    }

    /// <summary>The synthetic Sunny Villa of the write-side checks with a ground file laid out as the game's: its textures,
    /// sectors and ground kinds, the empty animation block, three words, a collision block (a floor at height 300 by the
    /// first sector), its sky; a count in the main area's animation block 3.</summary>
    internal static byte[] Level()
    {
        byte[] entry = WriteFree.Level(Villa, 2);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, Villa.Name);
        byte[] old = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        int at = 0;
        List<byte[]> blocks = [];
        for (int k = 0; k < 3; k++) { int length = I32(old, at); blocks.Add(old.AsSpan(at, length).ToArray()); at += length; }
        _ = YearOfTheDragonLevelData.FindCollision(old, at, out int collisionAt, out int collisionLength);
        byte[] sky = old.AsSpan(collisionAt + collisionLength).ToArray();
        var floor = SceneDocument.New("FLOOR") with
        {
            Surfaces = [new AuthoredSurface("a", [new(900, 1900, 300), new(1400, 1900, 300), new(1400, 2400, 300), new(900, 2400, 300)], new ColorRgba(128, 128, 128), null)],
        };
        var faces = Spyro2TerrainCompiler.Faces(floor, "test", []);
        var (collision, _) = Spyro2TerrainCompiler.Collision(faces, null, Spyro2TerrainCompiler.Sectors(faces), _ => (Spyro2Collision.NoKind, false), "test", []);
        byte[] animation = new byte[0x1C];
        BinaryPrimitives.WriteInt32LittleEndian(animation, 0x1C); BinaryPrimitives.WriteInt32LittleEndian(animation.AsSpan(4), 0x10);
        BinaryPrimitives.WriteInt32LittleEndian(animation.AsSpan(8), 0x14); BinaryPrimitives.WriteInt32LittleEndian(animation.AsSpan(16), 0x00405060);
        byte[] words = new byte[12];
        BinaryPrimitives.WriteInt32LittleEndian(words, 0x200);
        byte[] terrain = [.. blocks[0], .. blocks[1], .. blocks[2], .. animation, .. words, .. collision.Build(), .. sky];
        // The main area's object file: a count in its block 3 (sector animations).
        byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        int block = YearOfTheDragonLogicFile.HeaderBytes;
        for (int k = 0; k < 3; k++) block += I32(logic, block);
        BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(block + 4), 1);
        return YearOfTheDragonLevelWriter.Relayout(entry, subs, new Dictionary<int, byte[]> { [1] = terrain, [3] = logic }, Villa.Name);
    }

    static void Terrain(byte[] entry)
    {
        var file = YearOfTheDragonTerrainCompiler.Terrain(Villa, entry);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, Villa.Name);
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        Check(file.Build().AsSpan().SequenceEqual(terrain), "the ground file splits into its parts and rebuilds byte for byte");
        Check(file.Sectors.Count == 2 && file.Kinds.Count == 1 && file.Collision.Count >= 2 && file.Words.Length == 12 && file.Rest.Length > 16,
            $"its parts: two sectors, one ground kind, the floor's collision, three words, the sky after them ({file.Sectors.Count}, {file.Kinds.Count}, {file.Collision.Count}, {file.Rest.Length})");
        var grounds = YearOfTheDragonTerrainCompiler.Grounds(Villa, entry, file);
        Check(grounds.Contains(Spyro2Ground.DeadlySink) && !grounds.Contains(Spyro2Ground.Water), "its liquids: a deadly sinking ground, no water to swim in");
        Check(YearOfTheDragonTerrainCompiler.SpyroPieces(entry).Count == 0, "no pieces of Spyro in its model slot 0 (so no swimming)");
        byte[] pieces = (byte[])entry.Clone();
        int slot = I32(pieces, YearOfTheDragonAreaData.RegistrationOffsets), p = slot;
        foreach (int id in new[] { 19, 40, 41, 42, 43, 44 }) { BinaryPrimitives.WriteInt32LittleEndian(pieces.AsSpan(p), id); BinaryPrimitives.WriteInt32LittleEndian(pieces.AsSpan(p + 4), 4); p += 12; }
        BinaryPrimitives.WriteInt32LittleEndian(pieces.AsSpan(p), -1);
        Check(YearOfTheDragonTerrainCompiler.SpyroPieces(pieces).SequenceEqual([19, 40, 41, 42, 43, 44]), "Spyro's pieces read from slot 0 ([id][length][data] until -1)");
        Check(YearOfTheDragonTerrainCompiler.SwimPieces.All(YearOfTheDragonTerrainCompiler.SpyroPieces(pieces).Contains), "his swimming moves are pieces 40-44");
        // A level keeping its collision in the model file: an empty 4-byte block after the three words.
        int wordsAt = file.TextureBlock.Length + file.SectorBlock.Length + file.KindBlock.Length + file.AnimationBlock.Length;
        byte[] elsewhere = [.. terrain.AsSpan(0, wordsAt + 12).ToArray(), 4, 0, 0, 0, .. new byte[64]];
        Check(Refused(() => YearOfTheDragonTerrainFile.Parse(elsewhere, "Lost Fleet"), "keeps its collision in its model file"), "a ground file whose collision is in the model file is refused in words without its model file");
        Check(Refused(() => YearOfTheDragonTerrainFile.Parse(elsewhere, "Lost Fleet", new byte[64]), "model file is not laid out"), "and with a model file that holds no collision");
    }

    static void Refusals(byte[] entry)
    {
        string? Why(int level) => YearOfTheDragonTerrainCompiler.Refusal(YearOfTheDragonLevels.All[level]);
        Check(Why(0) == null && Why(27) == null && Why(5)!.Contains("speedway") && Why(7)!.Contains("boss") && Why(8)!.Contains("Sparx") && Why(36)!.Contains("bonus"),
            "homeworlds take a new ground (since 2026-11-22: the return places move with their doorways); speedways, bosses', Sparx's and the bonus level are refused in words");
        int can = Enumerable.Range(0, YearOfTheDragonLevels.Count).Count(i => Why(i) == null);
        Check(can == 23 && Why(10) == null && Why(4) == null && Why(31) == null && Why(6) == null && Why(24) == null && YearOfTheDragonTerrainCompiler.Refusal(Villa, entry) == null,
            $"the sixteen ordinary levels (Icy Peak and the six that keep their collision with their models included), three friends' levels and the four homeworlds can take one ({can})");
        Check(Why(33)!.Contains("could not be tested"), "Agent 9's Lab is refused, saying why (it could not be tested in the emulator)");
        Check(YearOfTheDragonTerrainCompiler.DoorwayCount(YearOfTheDragonLevels.All[0]) == 6 && YearOfTheDragonTerrainCompiler.DoorwayCount(YearOfTheDragonLevels.All[27]) == 7
            && YearOfTheDragonTerrainCompiler.DoorwayCount(Villa) == 0, "a homeworld's random level is made with a place for each of its doorways (Midnight Mountain seven)");
        var options = new Spyro.Editor.Core.Generation.RandomLevelOptions { Seed = 3, Glides = true, ChargePaths = true, Swimming = true };
        var sheila = YearOfTheDragonTerrainCompiler.ForPlayer(options, YearOfTheDragonLevels.All[6]);
        Check(sheila.Glides == false && sheila.ChargePaths == false && sheila.Swimming == false && YearOfTheDragonTerrainCompiler.ForPlayer(options, Villa) == options
            && YearOfTheDragonTerrainCompiler.FriendClass(YearOfTheDragonLevels.All[24]) == 0x00F && YearOfTheDragonTerrainCompiler.FriendClass(Villa) == null,
            "a friend's level is made without glides, charge ramps or swimming (Spyro's moves); Spyro's levels as asked");
    }

    /// <summary>Hurt water (2026-11-29): Spyro the Dragon's deadly water (every liquid of its levels) costs a life in a Year
    /// of the Dragon level: the level's own deadly sinking ground where it has it, else no collision there and the main
    /// area's fall height just under it, written into the executable's table after the code the game checks.</summary>
    static void HurtWater(byte[] entry)
    {
        // The synthetic Sunny Villa without its deadly sinking ground (its one kind made another type: 9).
        byte[] plain = (byte[])entry.Clone();
        var subs = YearOfTheDragonAreaData.Subfiles(plain, Villa.Name);
        byte[] pattern = [24, 0, 0, 0, 1, 0, 0, 0, 8, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0];
        int at = plain.AsSpan(subs[1].Offset, subs[1].Size).IndexOf(pattern);
        Check(at >= 0, "hurt water: the synthetic level's kind block (one deadly sinking kind) is found");
        plain[subs[1].Offset + at + 12] = 9;
        Check(YearOfTheDragonTerrainCompiler.Terrain(Villa, plain).Kinds is [{ Type: 9 }], "hurt water: ... and made a level without liquid ground");
        // Spyro the Dragon's deadly water in a corner of the ground (as Spyro2CrossoverScenes.FromSpyro1 gives it).
        var scene = Ground() with { Surfaces = [.. Ground().Surfaces.Select(f => f.Kind != null ? f with { Kind = AuthoredSurfaceKind.DeadlyWater } : f)] };
        var pool = scene.Surfaces.Single(f => f.Kind != null).Vertices;
        // Spyro's sinking (2026-11-29, YearOfTheDragonSinkDeath): the level is given deadly sinking ground for the pool, after its
        // own kind; no fall height.
        var sunk = YearOfTheDragonTerrainCompiler.Compile(Villa, plain, scene, new YotdTerrainCompileOptions { Seed = 7 }, null, fallHeight: 300);
        var sunkCol = Spyro2Collision.Read(sunk.Ground.Collision, 0, "test");
        Check(sunk.Ground.Kinds is [[9, ..], [0, 1, 0]] && sunk.Ground.FallHeight is null && Enumerable.Range(0, sunkCol.Count).Any(i => sunkCol.KindByte(i) == (0xC0 | 1)),
            "drowning: a level without deadly sinking ground is given it after its own kind (the pool is that ground; no fall height)");
        Check(sunk.Report.Notes.Any(n => n.Contains("sinks under the surface", StringComparison.Ordinal)) && YearOfTheDragonSinkDeath.Wanted(sunk.Ground),
            "drowning: the report says Spyro sinks and loses a life there; Create BIN gives the level the sinking");
        var subsBuilt = YearOfTheDragonAreaData.Subfiles(YearOfTheDragonTerrainCompiler.Write(Villa, plain, sunk.Ground), Villa.Name);
        Check(YearOfTheDragonTerrainCompiler.Terrain(Villa, YearOfTheDragonTerrainCompiler.Write(Villa, plain, sunk.Ground)).Kinds is [{ Type: 9 }, { Type: 0, Parameters: [1, 0] }] && subsBuilt[1].Size > 0,
            "drowning: the level's ground file is written with the added kind");
        Check(YotdEdits.FromJson(Edits(sunk).ToJson()).Find(1, 0)?.NewGround?.Kinds is [[9, ..], [0, 1, 0]], "drowning: the added kind is kept in the edits file");
        // As in the morning of 2026-11-29 (SinkEverywhere off): no collision there and a fall height under it.
        var r = YearOfTheDragonTerrainCompiler.Compile(Villa, plain, scene, new YotdTerrainCompileOptions { Seed = 7, SinkEverywhere = false }, null, fallHeight: 300);
        var col = Spyro2Collision.Read(r.Ground.Collision, 0, "test");
        float px = pool.Average(v => v.X), py = pool.Average(v => v.Y);
        var turned = r.Report.Turns == 0 ? (X: px + r.Report.Shifted.X, Y: py + r.Report.Shifted.Y) : ((float X, float Y)?)null;
        bool Over((float X, float Y) p) => Enumerable.Range(0, col.Count).Any(i =>
        {
            var (a, b, c, _) = col.Triangle(i);
            float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (d == 0) return false;
            float u = ((b.Y - c.Y) * (p.X - c.X) + (c.X - b.X) * (p.Y - c.Y)) / d, v = ((c.Y - a.Y) * (p.X - c.X) + (a.X - c.X) * (p.Y - c.Y)) / d;
            return u >= -1e-4f && v >= -1e-4f && u + v <= 1 + 1e-4f;
        });
        Check(col.Count == r.Report.Triangles && col.Kinds.Length == 0 && r.Ground.FallHeight is int fall && fall > 0 && fall <= (100 + r.Report.Lifted - 48) * 16,
            $"hurt water: in a level without deadly sinking ground the deadly pool has no collision kind, and the area's fall height lies just under it ({r.Ground.FallHeight / 16f:0.#})");
        if (turned is { } t) Check(!Over(t), "hurt water: nothing under the deadly pool's middle (Spyro falls into it)");
        Check(r.Report.Notes.Any(n => n.Contains("cost Spyro a life", StringComparison.Ordinal)), "hurt water: the report says Spyro loses a life in it");
        var old = YearOfTheDragonTerrainCompiler.Compile(Villa, plain, scene, new YotdTerrainCompileOptions { Seed = 7, KeepDeadly = false }, null, fallHeight: 300);
        Check(old.Ground.Kinds is null && sunk.Report.Triangles == old.Report.Triangles, "drowning: the pool keeps its collision (as plain ground had it), now deadly sinking ground");
        Check(old.Ground.FallHeight is null && old.Report.Triangles > r.Report.Triangles, "hurt water: the old way the deadly pool was plain ground (what this fixes)");
        // Create BIN writes the fall height into the executable's table (main-area word of the level), after the checked code.
        byte[] exe = new byte[(int)(YearOfTheDragonTerrainCompiler.FallHeightTable - 0x80010000 + 0x800) + 16 * YearOfTheDragonLevels.Count];
        BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan((int)(YearOfTheDragonTerrainCompiler.FallHeightTable - 0x80010000 + 0x800) + 16 + 4), 1234);
        var edits = new YotdEdits();
        r.ApplyTo(edits.For(new YearOfTheDragonArea(Villa, 0)));
        byte[] written = YearOfTheDragonTerrainCompiler.FallHeights(exe, edits);
        Check(MathF.Abs(YearOfTheDragonTerrainCompiler.FallHeight(written, Villa) - r.Ground.FallHeight!.Value / 16f) < 0.1f && YearOfTheDragonTerrainCompiler.FallHeight(written, Villa, 1) == 1234 / 16f
            && YearOfTheDragonTerrainCompiler.FallHeight(exe, Villa) == 0 && YearOfTheDragonTerrainCompiler.FallHeightTable > YearOfTheDragonSongs.ChecksummedCodeEnd,
            "hurt water: Create BIN writes the main area's fall height (the sub-areas' kept), after the code the game checks");
        Check(ReferenceEquals(YearOfTheDragonTerrainCompiler.FallHeights(exe, new YotdEdits()), exe), "hurt water: without such a ground the executable is the same");
        Check(YotdEdits.FromJson(edits.ToJson()).Find(1, 0)?.NewGround?.FallHeight == r.Ground.FallHeight, "hurt water: the fall height is kept in the edits file");
    }

    static YotdEdits Edits(YotdTerrainCompileResult r)
    {
        var e = new YotdEdits();
        r.ApplyTo(e.For(new YearOfTheDragonArea(Villa, 0)));
        return e;
    }

    /// <summary>A ground: a 1,600-unit square of 200-unit floor tiles at height 100 with a wall on its west side and a pool
    /// of water in a corner, Spyro's spawn by the wall facing it.</summary>
    static SceneDocument Ground()
    {
        List<AuthoredSurface> faces = [];
        int n = 0;
        for (int x = 0; x < 8; x++)
            for (int y = 0; y < 8; y++)
            {
                float x0 = 2000 + 200 * x, y0 = 2000 + 200 * y;
                var face = new AuthoredSurface($"f{n++}", [new(x0, y0, 100), new(x0 + 200, y0, 100), new(x0 + 200, y0 + 200, 100), new(x0, y0 + 200, 100)],
                    new ColorRgba(90, 160, 60), new AuthoredMaterial(11, 3));
                faces.Add(x == 7 && y == 7 ? face with { Kind = AuthoredSurfaceKind.Water } : face);
            }
        faces.Add(new AuthoredSurface("wall", [new(2000, 2000, 100), new(2000, 3600, 100), new(2000, 3600, 400), new(2000, 2000, 400)], new ColorRgba(120, 100, 80), null));
        return SceneDocument.New("TEST GROUND") with { Surfaces = faces, Spawn = new Vector3f(2040, 2800, 125), Heading = 128 };
    }

    static YotdTerrainCompileResult Compiled(byte[] entry)
    {
        var options = new YotdTerrainCompileOptions { Seed = 7, Name = "a test ground" };
        var r = YearOfTheDragonTerrainCompiler.Compile(Villa, entry, Ground(), options, null, fallHeight: 300);
        var again = YearOfTheDragonTerrainCompiler.Compile(Villa, entry, Ground(), options, null, fallHeight: 300);
        Check(r.Report.Faces == 65 && r.Report.Sectors >= 1 && r.Ground.Faces == 65 && r.Ground.Sectors.Length > 0 && r.Ground.Collision.Length > 0,
            "the scene's 65 faces compile into sectors and collision");
        var subs = YearOfTheDragonAreaData.Subfiles(entry, Villa.Name);
        Check(r.Ground.Against == Convert.ToHexStringLower(SHA256.HashData(entry.AsSpan(subs[1].Offset, subs[1].Size))) && r.Ground.Level == 1,
            "the new ground names the ground file it was made against");
        Check(r.Report.Lifted >= 300 + YearOfTheDragonTerrainCompiler.FallMargin - 100 && r.Start.Z > 300 + YearOfTheDragonTerrainCompiler.FallMargin,
            $"the ground is raised over the level's fall height (raised {r.Report.Lifted}, start at {r.Start.Z:0})");
        var col = Spyro2Collision.Read(r.Ground.Collision, 0, "test");
        Check(Enumerable.Range(0, col.Count).All(i => col.Triangle(i).A.X >= YearOfTheDragonTerrainCompiler.NearOrigin && col.Triangle(i).A.Y >= YearOfTheDragonTerrainCompiler.NearOrigin),
            "and kept clear of the world's origin");
        bool water = Enumerable.Range(0, col.Count).Any(i => col.Triangle(i).Water);
        Check(!water && Enumerable.Range(0, col.Count).Count(i => col.KindByte(i) == (0xC0 | 0)) == 2 && !r.Report.Notes.Any(n => n.Contains("plain ground")),
            "a level without swimming water or a (not deadly) sinking ground makes the pool deadly sinking ground: never ground to walk on (2026-12-24), never swimming water");
        var deadly = Ground() with { Surfaces = [.. Ground().Surfaces.Select(f => f.Kind != null ? f with { Kind = AuthoredSurfaceKind.DeadlyWater } : f)] };
        var d = YearOfTheDragonTerrainCompiler.Compile(Villa, entry, deadly, new YotdTerrainCompileOptions { Seed = 7 }, null, fallHeight: 300);
        var dc = Spyro2Collision.Read(d.Ground.Collision, 0, "test");
        Check(dc.Kinds.Any(k => k == (0xC0 | 0)), "deadly water becomes the level's own deadly sinking ground (its kind 0)");
        // The start: open floor away from the wall, facing along the floor (room behind it for the camera).
        float wallX = 2000 + r.Report.Shifted.X;
        Check(r.Start.X - wallX >= 6 * 32 || r.Report.Turns != 0, $"Spyro starts on open floor, not against the wall ({r.Start})");
        Check(r.Start.X == again.Start.X && r.Start.Y == again.Start.Y && r.Placed.Select(p => p.Position).SequenceEqual(again.Placed.Select(p => p.Position)),
            "the same seed gives the same start and places");
        var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), entry);
        Check(MathF.Abs(r.Start.X - data.Start.X) + MathF.Abs(r.Start.Y - data.Start.Y) < 400, $"it lies where the level starts Spyro ({r.Start} by {data.Start})");
        // Objects: gems, the vase, the egg and the frog placed; the unseen helper kept.
        var eggSpot = r.Placed.Single(p => p.Role == "egg").Position;
        var basketSpot = r.Placed.Single(p => p.Role == "container").Position;
        float dxHatch = eggSpot.X - basketSpot.X, dyHatch = eggSpot.Y - basketSpot.Y;
        Check(dxHatch * dxHatch + dyHatch * dyHatch >= 240 * 240, "a vase stays outside the egg camera orbit");
        var roles = r.Placed.ToDictionary(p => p.Index, p => p.Role);
        Check(roles.Count == 5 && roles[0] == "gem" && roles[1] == "container" && roles[3] == "fodder" && roles[4] == "gem" && roles[5] == "egg" && !roles.ContainsKey(2),
            "the gems, the vase, the frog and the egg are placed afresh; the unseen helper (0x3F3) stays");
        float floorZ = 100 + r.Report.Lifted;
        Check(r.Placed.All(p => p.Position.Z >= floorZ - 1 && p.Position.Z <= floorZ + 17), "each stands on the new floor (gems a little over it)");
        Check(r.Placed.Where(p => p.Role != "gem").All(p => r.Placed.Where(q => q != p).All(q => MathF.Abs(q.Position.X - p.Position.X) + MathF.Abs(q.Position.Y - p.Position.Y) > 30)),
            "they stand apart");
        Check(r.Placed.Single(p => p.Role == "fodder").PlacesFollow && !r.Placed.Single(p => p.Role == "container").PlacesFollow, "creatures take their homes along; holders don't need to");
        // A friend's own level: the friend stands 104 units ahead of the start, facing the same way.
        var file = YearOfTheDragonTerrainCompiler.Terrain(Villa, entry);
        var floor = YearOfTheDragonNewGroundObjects.FloorOf(Spyro2Collision.Read(r.Ground.Collision, 0, "t"), file.Kinds);
        var friends = YearOfTheDragonNewGroundObjects.Place([new YotdAreaObject(0, 0x039, new(1, 2, 3), 0, 0, 0), new YotdAreaObject(1, 0x110, new(1, 2, 3), 0, 0, 0)],
            floor, r.Start, r.Heading, 7, "test", [], 0x039);
        var her = friends.Single(p => p.Class == 0x039);
        float ahead = MathF.Sqrt((her.Position.X - r.Start.X) * (her.Position.X - r.Start.X) + (her.Position.Y - r.Start.Y) * (her.Position.Y - r.Start.Y));
        Check(MathF.Abs(ahead - YearOfTheDragonNewGroundObjects.FriendAhead) < 2 && her.Heading == r.Heading && MathF.Abs(her.Position.Z - (r.Start.Z - Spyro2TerrainCompiler.SpyroHeight)) < 2
            && friends.Single(p => p.Class == 0x110).Position != her.Position, "in a friend's level the friend stands on the floor 104 units ahead of the start, facing its way; other people are placed as before");
        Check(YearOfTheDragonNewGroundObjects.Role(new YotdAreaObject(0, 0x3F3, default, 0, 0, 0) { Remembered = true }) == "other"
            && YearOfTheDragonNewGroundObjects.Role(new YotdAreaObject(0, YearOfTheDragonAreaData.StartClass, default, 0, 0, 0)) == "start",
            "an unseen kind the game remembers is placed like a prop; the start marker goes to the start");
        return r;
    }

    static void Written(byte[] entry, YotdTerrainCompileResult r)
    {
        byte[] written = YearOfTheDragonTerrainCompiler.Write(Villa, entry, r.Ground);
        var main = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), written);
        var file = YearOfTheDragonTerrainCompiler.Terrain(Villa, written);
        var before = YearOfTheDragonTerrainCompiler.Terrain(Villa, entry);
        Check(main.Sectors.Sum(s => s.NearFaces.Count) == 65 && file.Collision.Count == Spyro2Collision.Read(r.Ground.Collision, 0, "t").Count,
            "the written level reads back with the new ground's faces and collision");
        Check(file.TextureBlock.AsSpan().SequenceEqual(before.TextureBlock) && file.KindBlock.AsSpan().SequenceEqual(before.KindBlock) && file.Rest.AsSpan().SequenceEqual(before.Rest)
            && file.Words.AsSpan().SequenceEqual(before.Words), "its textures, kinds, three words and sky are kept");
        Check(I32(file.AnimationBlock, 12) == 0 && file.AnimationBlock.Length == 0x1C && I32(file.AnimationBlock, 16) == 0x00405060, "no sector is animated (block 3 emptied, its colour word kept)");
        var subs = YearOfTheDragonAreaData.Subfiles(written, Villa.Name);
        byte[] logic = written.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        int block = YearOfTheDragonLogicFile.HeaderBytes;
        for (int k = 0; k < 3; k++) block += I32(logic, block);
        Check(I32(logic, block + 4) == 0, "the main area's animations of its old sectors are stopped (their counts 0)");
        var oldSubs = YearOfTheDragonAreaData.Subfiles(entry, Villa.Name);
        bool same = true;
        for (int k = 4; k <= 7; k++) same &= written.AsSpan(subs[k].Offset, subs[k].Size).SequenceEqual(entry.AsSpan(oldSubs[k].Offset, oldSubs[k].Size));
        Check(same && subs[2].Size == oldSubs[2].Size, "the sub-areas' files and the models are kept byte for byte");
        Check(YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), written).FindModel(0x001) != null, "the model registrations follow the model file");
        Check(Refused(() => YearOfTheDragonTerrainCompiler.Write(Villa, written, r.Ground), "another version"), "a ground made against another version of the level is refused");
        Check(Refused(() => YearOfTheDragonTerrainCompiler.Write(YearOfTheDragonLevels.All[2], entry, r.Ground), "made for Sunny Villa"), "a ground made for another level is refused");

        // The objects written: placed afresh, the frog's home moved with it, the gems still adding up.
        var edits = new YotdEdits();
        var mainEdits = edits.For(new YearOfTheDragonArea(Villa, 0));
        r.ApplyTo(mainEdits);
        var w = YearOfTheDragonLevelWriter.Apply(Villa, written, edits.OfLevel(1), null);
        Check(w.Gems == w.ReleaseGems, "the level's gems add up as before");
        var o = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), w.Entry);
        var frog = r.Placed.Single(p => p.Role == "fodder");
        Check(o.Objects[3].Position == frog.Position && MathF.Abs(o.Start.X - r.Start.X) + MathF.Abs(o.Start.Y - r.Start.Y) + MathF.Abs(o.Start.Z - r.Start.Z) < 0.2f, "the objects and Spyro's start are where the new ground put them");
        byte[] newLogic = w.Entry.AsSpan(YearOfTheDragonAreaData.Subfiles(w.Entry, Villa.Name)[3].Offset).ToArray();
        var lf = YearOfTheDragonLogicFile.Parse(w.Entry.AsSpan(YearOfTheDragonAreaData.Subfiles(w.Entry, Villa.Name)[3].Offset, YearOfTheDragonAreaData.Subfiles(w.Entry, Villa.Name)[3].Size).ToArray(), "t");
        var (objectsAt, _) = lf.Block(YearOfTheDragonLogicFile.ObjectBlock);
        int own = I32(newLogic, objectsAt + 8 + 3 * 0x58 + 0) - 0;
        Check(I32(newLogic, own) == (int)(frog.Position.X * 16) && I32(newLogic, own + 4) == (int)(frog.Position.Y * 16), "the frog's home (in its own data) moved with it");
        Check(I32(newLogic, own + 16) == (int)(frog.Position.X * 16) + 100 && I32(newLogic, own + 20) == (int)(frog.Position.Y * 16), "and its path's point too, by as much");
        var sub = new YotdEdits().For(new YearOfTheDragonArea(Villa, 1));
        sub.NewGround = r.Ground;
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, written, [sub], null), "keeps its own ground"), "a sub-area can't take a new ground");
    }

    static void EditsFile(YotdTerrainCompileResult r)
    {
        var edits = new YotdEdits();
        var main = edits.For(new YearOfTheDragonArea(Villa, 0));
        r.ApplyTo(main);
        var back = YotdEdits.FromJson(edits.ToJson()).Find(1, 0)!;
        Check(back.NewGround is { } g && g.Sectors.AsSpan().SequenceEqual(r.Ground.Sectors) && g.Collision.AsSpan().SequenceEqual(r.Ground.Collision) && g.Against == r.Ground.Against
            && back.Objects.Count(c => c.PlacesFollow == true) == r.Placed.Count(p => p.PlacesFollow), "the edits file keeps the new ground and which objects take their places along");
        Check(!main.IsEmpty && new YotdAreaEdits { Level = 1, NewGround = r.Ground }.IsEmpty == false, "an area with only a new ground counts as edited");
        Check(Refused(() => r.ApplyTo(new YotdEdits().For(new YearOfTheDragonArea(YearOfTheDragonLevels.All[2], 0))), "made for Sunny Villa"), "a ground is put only into the level it was made for");
    }

    /// <summary>The synthetic level laid out as Seashell Shore's: the ground file's collision replaced by an empty 4-byte
    /// block, the model file [picture offset][block A][block B][-2][collision][models][picture record], the registrations
    /// moved with the models.</summary>
    internal static byte[] ModelLevel(byte[] entry)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, Villa.Name);
        var file = YearOfTheDragonTerrainCompiler.Terrain(Villa, entry);
        byte[] ground = [.. file.TextureBlock, .. file.SectorBlock, .. file.KindBlock, .. file.AnimationBlock, .. file.Words, 4, 0, 0, 0, .. file.Rest];
        byte[] old = entry.AsSpan(subs[2].Offset, subs[2].Size).ToArray();
        byte[] a = new byte[8], b = [4, 0, 0, 0];
        BinaryPrimitives.WriteInt32LittleEndian(a, 8); BinaryPrimitives.WriteInt32LittleEndian(a.AsSpan(4), 0x0BADF00D);
        int prefix = 4 + a.Length + b.Length + 4 + file.CollisionBlock.Length;
        byte[] picture = new byte[20];
        byte[] models = [0, 0, 0, 0, .. a, .. b, 0xFE, 0xFF, 0xFF, 0xFF, .. file.CollisionBlock, .. old, .. picture];
        BinaryPrimitives.WriteInt32LittleEndian(models, prefix + old.Length);
        byte[] r = YearOfTheDragonLevelWriter.Relayout(entry, subs, new Dictionary<int, byte[]> { [1] = ground, [2] = models }, Villa.Name);
        var placed = YearOfTheDragonAreaData.Subfiles(r, Villa.Name);
        for (int i = 0; i < YearOfTheDragonAreaData.Registrations; i++)
        {
            int at = YearOfTheDragonAreaData.RegistrationOffsets + 4 * i, o = I32(entry, at);
            if (o >= subs[2].Offset && o <= subs[2].Offset + subs[2].Size) BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(at), o - subs[2].Offset + prefix + placed[2].Offset);
        }
        return r;
    }

    static void ModelCollision(byte[] plain)
    {
        byte[] entry = ModelLevel(plain);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, Villa.Name);
        byte[] ground = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), models = entry.AsSpan(subs[2].Offset, subs[2].Size).ToArray();
        var file = YearOfTheDragonTerrainCompiler.Terrain(Villa, entry);
        var plainFile = YearOfTheDragonTerrainCompiler.Terrain(Villa, plain);
        Check(file.CollisionInModels && file.ModelCollisionAt == 4 + 8 + 4 + 4 && file.CollisionBlock.AsSpan().SequenceEqual(plainFile.CollisionBlock) && file.Rest.AsSpan().SequenceEqual(plainFile.Rest),
            "a ground file with an empty collision block reads its collision from the model file, after the -2 that follows its first two blocks");
        var same = file.BuildModels(new YotdNewGround { Collision = file.CollisionBlock })!;
        Check(file.Build().AsSpan().SequenceEqual(ground) && file.VisibilityBytes == 8 && same.Length == models.Length - 4 && I32(same, 4) == 4
            && same.AsSpan(8).SequenceEqual(models.AsSpan(12)) && I32(same, 0) == I32(models, 0) - 4,
            "the ground file rebuilds byte for byte; the model file's block A (the old sectors' visibility) is emptied for a new ground, the rest as stored");
        Check(YearOfTheDragonTerrainCompiler.Refusal(Villa, entry) == null && YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), entry).Collision.Count == plainFile.Collision.Count,
            "such a level can take a new ground (its own collision reads as before)");
        var r = YearOfTheDragonTerrainCompiler.Compile(Villa, entry, Ground(), new YotdTerrainCompileOptions { Seed = 7 }, null, fallHeight: 300);
        Check(r.Report.Notes.Any(n => n.Contains("keeps its collision with its models")), "the report says where its collision goes");
        byte[] written = YearOfTheDragonTerrainCompiler.Write(Villa, entry, r.Ground);
        var ws = YearOfTheDragonAreaData.Subfiles(written, Villa.Name);
        byte[] newGround = written.AsSpan(ws[1].Offset, ws[1].Size).ToArray(), newModels = written.AsSpan(ws[2].Offset, ws[2].Size).ToArray();
        var back = YearOfTheDragonTerrainCompiler.Terrain(Villa, written);
        int shift = r.Ground.Collision.Length - file.CollisionBlock.Length - 4;
        Check(back.CollisionInModels && back.CollisionBlock.AsSpan().SequenceEqual(r.Ground.Collision) && back.SectorBlock.AsSpan().SequenceEqual(r.Ground.Sectors),
            "the new ground's sectors go in the ground file and its collision in the model file, where the level keeps it");
        Check(I32(newGround, back.TextureBlock.Length + back.SectorBlock.Length + back.KindBlock.Length + back.AnimationBlock.Length + 12) == 4,
            "the ground file keeps its empty collision block");
        Check(newModels.Length == models.Length + shift && I32(newModels, 0) == I32(models, 0) + shift && newModels.AsSpan(file.ModelCollisionEnd + shift).SequenceEqual(models.AsSpan(file.ModelCollisionEnd))
            && I32(newModels, 4) == 4 && newModels.AsSpan(8, file.ModelCollisionAt - 12).SequenceEqual(models.AsSpan(12, file.ModelCollisionAt - 12)),
            $"the models after it move by the change in size ({shift:+#;-#;0} bytes: the collision, and block A emptied), the picture's offset with them, block B and the -2 kept");
        var oldModel = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), entry).FindModel(0x001)!;
        var newModel = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), written).FindModel(0x001);
        Check(newModel != null && newModel.Offset == oldModel.Offset + shift && newModels.AsSpan(newModel.Offset, newModel.Length).SequenceEqual(models.AsSpan(oldModel.Offset, oldModel.Length)),
            "the registrations name the same models where they moved to");
        Check(YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), written).Collision.Count == Spyro2Collision.Read(r.Ground.Collision, 0, "t").Count,
            "the level reads back with the new collision");
        Check(YearOfTheDragonSpyroPieces(written).SequenceEqual(YearOfTheDragonSpyroPieces(entry)), "Spyro's own pieces (model slot 0) are still found");
    }

    static IReadOnlyList<int> YearOfTheDragonSpyroPieces(byte[] entry) => YearOfTheDragonTerrainCompiler.SpyroPieces(entry);

    /// <summary>Create BIN's working copy of a read-only disc image (both games' exports): writable, the source untouched.</summary>
    static void ReadOnlyDisc()
    {
        string folder = Directory.CreateTempSubdirectory("yotd-readonly-").FullName;
        try
        {
            string source = Path.Combine(folder, "disc.bin"), copy = Path.Combine(folder, "disc.bin.part");
            File.WriteAllBytes(source, [1, 2, 3, 4]);
            new FileInfo(source).IsReadOnly = true;
            Spyro.Editor.Core.Exporting.DiscImageCopy.WritableCopy(source, copy);
            using (var fs = new FileStream(copy, FileMode.Open, FileAccess.ReadWrite)) { fs.WriteByte(9); }
            Check(new FileInfo(source).IsReadOnly && !new FileInfo(copy).IsReadOnly && File.ReadAllBytes(copy).SequenceEqual(new byte[] { 9, 2, 3, 4 }) && File.ReadAllBytes(source).SequenceEqual(new byte[] { 1, 2, 3, 4 }),
                "a read-only disc image's working copy can be written (Spyro 2's and Year of the Dragon's Create BIN); the image keeps its mode and bytes");
            new FileInfo(copy).IsReadOnly = true;
            Spyro.Editor.Core.Exporting.DiscImageCopy.WritableCopy(source, copy);
            Check(!new FileInfo(copy).IsReadOnly && File.ReadAllBytes(copy).SequenceEqual(new byte[] { 1, 2, 3, 4 }), "a read-only copy left by an earlier try is replaced");
        }
        finally
        {
            foreach (var f in Directory.GetFiles(folder)) new FileInfo(f).IsReadOnly = false;
            Directory.Delete(folder, true);
        }
    }

    static void Limits(byte[] entry)
    {
        Check(Refused(() => YearOfTheDragonTerrainCompiler.Compile(Villa, entry, Ground(), new(), memoryRoom: 0), "no memory"), "a ground the level has no memory for is refused");
        Check(Refused(() => YearOfTheDragonTerrainCompiler.Compile(YearOfTheDragonLevels.All[5], entry, Ground(), new(), null), "speedway"), "a speedway is refused before anything is made");
        // A homeworld's doorways: frames round openings that are the doorway (its number), each opening's middle and the way
        // Spyro faces coming back out (opposite the way he walks in).
        // The game's own doorway (Sunrise Spring's to Sunny Villa): a 128-wide gable, 89 up the sides, 144 to the apex.
        Vector3f[] own = [new(1568, 3023, 1225), new(1568, 3023, 1314), new(1620, 3059, 1369), new(1673, 3096, 1314), new(1673, 3096, 1225)];
        var doors = new List<YotdDoorway> { new(0, 3, new(0, 0, 0), 0, 100, 0, own), new(1, 4, new(0, 0, 0), 0, 100, -1, []) };
        var spots = new List<Spyro.Editor.Core.Generation.DoorwaySpot> { new(new(2400, 2400, 100), 64, true), new(new(3000, 2400, 100), 0, false) };
        var (withDoors, openings) = YearOfTheDragonTerrainCompiler.WithDoorways(Ground(), doors, spots);
        var opening = withDoors.CollisionFaces!.Where(f => f.Kind is { Type: 6 }).ToList();
        Check(opening.Count == 12 && opening.Count(f => f.Kind!.Param2 == 0) == 6 && opening.Count(f => f.Kind!.Param2 == 1) == 6 && !withDoors.Surfaces.Any(f => f.Kind is { Type: 6 })
            && withDoors.Surfaces.Count(f => f.Id.StartsWith("yotd-door0-frame", StringComparison.Ordinal)) > 4,
            "each doorway is a frame round an unseen opening that is the doorway, by its number (the game draws the destination's sky there)");
        static float Way(AuthoredCollisionFace f) => (f.Vertices[1].Z - f.Vertices[0].Z) * (f.Vertices[2].X - f.Vertices[0].X) - (f.Vertices[1].X - f.Vertices[0].X) * (f.Vertices[2].Z - f.Vertices[0].Z);
        Check(opening.Where(f => f.Kind!.Param2 == 0).Count(f => Way(f) > 0) == 3 && opening.Where(f => f.Kind!.Param2 == 0).Count(f => Way(f) < 0) == 3,
            "a doorway's opening takes Spyro from either side, before he is through it (each triangle in both turns)");
        var o0 = openings[0].Outline;
        Check(openings[0].Heading == 192 && openings[1].Heading == 128 && openings[0].At.X == 2400 && openings[0].At.Z > 100
            && o0.Count == 5 && MathF.Abs(o0[4].X - o0[0].X - 128) <= 2 && o0[0].Y == 2400 && MathF.Abs(o0[2].Z - 100 - 144) <= 1 && MathF.Abs(o0[1].Z - 100 - 89) <= 1,
            "each doorway's opening is its own size, in the game's order (bottom right first, seen walking in), its marker in it facing out");
        // The doorway table: the record's outline rewritten where the doorway now stands, every other byte kept.
        var file = YearOfTheDragonTerrainCompiler.Terrain(Villa, entry);
        byte[] table = new byte[8 + 68 * 2];
        BinaryPrimitives.WriteInt32LittleEndian(table, table.Length); BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(4), 2);
        for (int k = 0; k < 15; k++) BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(8 + 4 * k), 1000 + k);
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(8 + 64), 0x000B0000);
        int sky = I32(file.Rest, 0);
        byte[] rest = [.. file.Rest.AsSpan(0, sky), .. table, .. file.Rest.AsSpan(sky)];
        byte[] terrain = [.. file.TextureBlock, .. file.SectorBlock, .. file.KindBlock, .. file.AnimationBlock, .. file.Words, .. file.CollisionBlock, .. rest];
        var home = YearOfTheDragonTerrainFile.Parse(terrain, "test");
        Check(home.PortalTable() == (sky, 2) && home.PortalOutline(0)[0].X == 1000 / 16f, "a homeworld's doorway table is found after its sky");
        var g = new YotdNewGround { Sectors = file.SectorBlock, Collision = file.CollisionBlock, Portals = [[1, .. Enumerable.Range(0, 15).Select(k => 5000 + k)]] };
        byte[] built = home.Build(g);
        var back = YearOfTheDragonTerrainFile.Parse(built, "test");
        Check(back.PortalOutline(1)[0].X == 5000 / 16f && back.PortalOutline(0)[0].X == 1000 / 16f && I32(back.Rest, sky + 8 + 64) == 0x000B0000 && built.Length == terrain.Length,
            "a new ground's doorway outlines are written into the table, its other records, pictures and levels kept");
        // More faces than the release's largest main area.
        List<AuthoredSurface> many = [];
        for (int i = 0; i < YearOfTheDragonTerrainCompiler.MaxFaces + 1; i++)
        {
            float x = 300 + 12 * (i % 100), y = 300 + 12 * (i / 100);
            many.Add(new AuthoredSurface($"m{i}", [new(x, y, 500), new(x + 10, y, 500), new(x + 10, y + 10, 500), new(x, y + 10, 500)], new ColorRgba(100, 100, 100), null));
        }
        var big = SceneDocument.New("BIG") with { Surfaces = many, Spawn = new Vector3f(800, 600, 520) };
        Check(Refused(() => YearOfTheDragonTerrainCompiler.Compile(Villa, entry, big, new(), null), "Year of the Dragon's"), "more faces or pieces than the game's largest level are refused");
        var bad = new YotdNewGround { Level = 1, Against = "00", Sectors = [1], Collision = [1] };
        Check(Refused(() => YearOfTheDragonTerrainCompiler.Write(Villa, entry, bad), "another version"), "a damaged or stale ground in the edits is refused, not written");
    }
}
