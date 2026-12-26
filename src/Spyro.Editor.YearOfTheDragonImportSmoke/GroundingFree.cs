using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Grounding;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Objects always stand on the floor on the Year of the Dragon tab (2026-11-28), checked without the disc: made-up
/// grounds of hills, a bank and a terrace (many seeds) compiled into the synthetic Sunny Villa (<see cref="RandomFree"/>)
/// with its objects placed afresh by the new ground; its gems rest on the floor as the game's do (they were put 16 units
/// over it: the old code fails); Spyro the Dragon's and Spyro 2's objects brought in where the level's own stood (a
/// Tin Soldier's middle is at his head); checked against the games' resting heights and stood by
/// <see cref="YotdGrounding"/>: none outside the tolerance after, the same each time.</summary>
static class GroundingFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static readonly YearOfTheDragonLevel Villa = YearOfTheDragonLevels.All[1];

    static SceneDocument Hills(int seed)
    {
        var rnd = new Random(seed);
        double ax = rnd.NextDouble() * 6, ay = rnd.NextDouble() * 6;
        float Z(float x, float y) => 100 + (float)(40 * Math.Sin(x / 300.0 + ax) * Math.Cos(y / 260.0 + ay)) + 150 * Math.Clamp((x - 3400) / 300f, 0, 1);
        List<AuthoredSurface> faces = [];
        int n = 0;
        for (float x = 2000; x < 4000; x += 100)
            for (float y = 2000; y < 4000; y += 100)
                faces.Add(new AuthoredSurface($"f{n++}", [new(x, y, MathF.Round(Z(x, y))), new(x + 100, y, MathF.Round(Z(x + 100, y))), new(x + 100, y + 100, MathF.Round(Z(x + 100, y + 100))), new(x, y + 100, MathF.Round(Z(x, y + 100)))],
                    new ColorRgba(90, 160, 60), new AuthoredMaterial(11, 3)));
        return SceneDocument.New("HILLS") with { Surfaces = faces, Spawn = new Vector3f(2150, 2150, Z(2150, 2150) + 25), Heading = 32 };
    }

    /// <summary>A meadow with a pit in it that Spyro can drop into and not climb out of.</summary>
    static SceneDocument Pit()
    {
        List<AuthoredSurface> faces = [];
        for (int x = 2000; x < 4000; x += 100)
            for (int y = 2000; y < 4000; y += 100)
            {
                float z = x is >= 3000 and < 3600 && y is >= 2600 and < 3200 ? 200 : 500;
                faces.Add(new AuthoredSurface($"p{x}-{y}", [new(x, y, z), new(x + 100, y, z), new(x + 100, y + 100, z), new(x, y + 100, z)], new ColorRgba(90, 160, 60), new AuthoredMaterial(11, 3)));
            }
        return SceneDocument.New("PIT") with { Surfaces = faces, Spawn = new Vector3f(2150, 2150, 525), Heading = 32 };
    }

    /// <summary>Create BIN refuses a generated level with a gem Spyro can't come back from. Standing the objects on the floor
    /// must not leave or put one there: Random Game said "made" and Create BIN then stopped (Sunny Villa, seed 18).</summary>
    static void WayBack(byte[] entry, YearOfTheDragonArea area, YearOfTheDragonAreaData release)
    {
        var r = YearOfTheDragonTerrainCompiler.Compile(Villa, entry, Pit(), new YotdTerrainCompileOptions { Seed = 1, Name = "pit" }, null, fallHeight: 100);
        var written = YearOfTheDragonAreaData.Parse(area, YearOfTheDragonTerrainCompiler.Write(Villa, entry, r.Ground));
        var floor = GroundFloor.From(written.Collision, written.GroundKinds);
        r.Ground.CheckCompletion = true;
        // (The compiler sets the ground down where the level has room.)
        Vector3f On(float x, float y) => new(x + r.Start.X - 2150, y + r.Start.Y - 2150, floor.Floor(x + r.Start.X - 2150, y + r.Start.Y - 2150, r.Start.Z + 60, 0, 2000)!.Value.Z);
        float meadow = On(2150, 2150).Z, pit = On(3300, 2900).Z;
        Check(meadow - pit is > 250 and < 350, $"the pit lies {meadow - pit:0} under the meadow");
        Vector3f[] Stood(bool wayBack)
        {
            var edits = new YotdAreaEdits { Level = Villa.Index, Area = 0, AreaName = area.Name, NewGround = r.Ground };
            foreach (var o in release.Objects) edits.Remove(o.Index);
            var gem = edits.AddForeign("spyro1:green-gem", On(3300, 2900), 0);
            var chest = edits.AddForeign(YearOfTheDragonSupercharge.MetalChestKind, On(3300, 3000), 0);
            YotdGrounding.Ground(area, release, edits, floor, reach: YotdGrounding.Reach(written, r.Start, wayBack: wayBack));
            return [gem.Position, chest.Position];
        }
        var before = Stood(false); var after = Stood(true);
        Check(before[0].Z < pit + 60 && after[0].Z > meadow - 20, $"a gem at the bottom of a pit with no way out stands up on the meadow ({before[0].Z - pit:0} over the pit's floor before, {after[0].Z - pit:0} now)");
        Check(after[1].Z < pit + 60, "a metal chest at a supercharge track's foot stays at its foot (its track is its way)");
    }

    /// <summary>What a new ground puts on a floor point stands over it as the game has its kind (2026-12-23): a giant snowball, an
    /// octopus and a chest's key by their middle (they were half in the ground), swimmers on their feet, and the fairies and the
    /// mosquitoes in the air (Gabrielle knelt on the floor of Frozen Altars' new ground).</summary>
    static void Middles(byte[] entry, YearOfTheDragonArea area)
    {
        (int Class, float Over, string What)[] kinds = [(0x04A, 80, "a giant snowball"), (0x02D, 32, "an octopus"), (0x0D4, 16, "a chest's key"), (0x168, 33.5f, "a rhynoc in flippers"),
            (0x181, 64, "Gabrielle the ice fairy"), (0x184, 32, "a fairy of Charmed Ridge"), (0x015, 34.6f, "a mosquito"), (0x001, 0, "a gem")];
        foreach (var k in kinds)
            Check(Math.Abs(ObjectRest.OverFloor(RestGame.Yotd, k.Class) - k.Over) <= 1.5f, $"{k.What} stands {k.Over} over the floor ({ObjectRest.OverFloor(RestGame.Yotd, k.Class):0.0})");
        Check(new[] { 0x015, 0x181, 0x184 }.All(c => ObjectRest.Find(RestGame.Yotd, c) is { Hovers: true }) && ObjectRest.Find(RestGame.Yotd, 43) is { Hovers: false },
            "the fairies and the mosquitoes fly though they are in one or two levels only; a rhynoc on a raft does not");
        // On new grounds: the level's gems and gem holders made into each of these kinds in turn.
        var release = YearOfTheDragonAreaData.Parse(area, entry);
        int records = YearOfTheDragonTalkGround.RecordsAt(entry, area), next = 0;
        var swapped = release.Objects.Where(o => YearOfTheDragonNewGroundObjects.Role(o) is "gem" or "container").ToList();
        var stood = new HashSet<int>();
        for (int seed = 1; seed <= 6; seed++)
        {
            byte[] made = [.. entry];
            var wanted = new Dictionary<int, (int Class, float Over, string What)>();
            foreach (var o in swapped)
            {
                var k = wanted[o.Index] = kinds[next++ % (kinds.Length - 1)];
                BinaryPrimitives.WriteUInt16LittleEndian(made.AsSpan(records + o.Index * YotdAreaObject.RecordBytes + 0x36), (ushort)k.Class);
            }
            var r = YearOfTheDragonTerrainCompiler.Compile(Villa, made, Hills(seed), new YotdTerrainCompileOptions { Seed = seed, Name = "hills" }, null, fallHeight: 300);
            var written = YearOfTheDragonAreaData.Parse(area, YearOfTheDragonTerrainCompiler.Write(Villa, made, r.Ground));
            var floor = GroundFloor.From(written.Collision, written.GroundKinds);
            foreach (var p in r.Placed.Where(p => wanted.ContainsKey(p.Index)))
            {
                var k = wanted[p.Index];
                float over = p.Position.Z - (floor.Floor(p.Position.X, p.Position.Y, p.Position.Z, 8, 400)?.Z ?? float.NaN);
                Check(p.Class == k.Class && Math.Abs(over - k.Over) <= 3, $"on a new ground {k.What} stands {k.Over} over the floor, not {over:0.0} (seed {seed})");
                stood.Add(k.Class);
            }
        }
        Check(stood.Count == kinds.Length - 1, $"each of the {kinds.Length - 1} kinds was placed on a new ground ({stood.Count})");
    }

    public static int Run()
    {
        byte[] entry = RandomFree.Level();
        Middles(entry, new YearOfTheDragonArea(Villa, 0));
        var area = new YearOfTheDragonArea(Villa, 0);
        var release = YearOfTheDragonAreaData.Parse(area, entry);
        var foreign = YearOfTheDragonForeign.Kinds.Where(k => k.Role is YotdForeignRole.Enemy or YotdForeignRole.Fodder or YotdForeignRole.Holder).ToList();
        int levels = 0, judged = 0, before = 0, after = 0, gems = 0, gemsOn = 0, brought = 0, outBefore = 0, outAfter = 0;
        string? first = null;
        for (int seed = 1; seed <= 12; seed++)
        {
            var r = YearOfTheDragonTerrainCompiler.Compile(Villa, entry, Hills(seed), new YotdTerrainCompileOptions { Seed = seed, Name = "hills" }, null, fallHeight: 300);
            var written = YearOfTheDragonAreaData.Parse(area, YearOfTheDragonTerrainCompiler.Write(Villa, entry, r.Ground));
            var floor = GroundFloor.From(written.Collision, written.GroundKinds);
            var edits = new YotdAreaEdits { Level = Villa.Index, Area = 0, AreaName = area.Name };
            r.ApplyTo(edits);
            // The new ground's gems, as placed: on the floor (the game's gems rest on it).
            foreach (var p in r.Placed.Where(p => p.Role == "gem"))
            {
                gems++;
                if (ObjectGrounding.Check(floor, p.Position, 0, 10, 16) is var c && float.IsFinite(c.Off) && Math.Abs(c.Off) < 8) gemsOn++;
            }
            // Other games' creatures and holders where Random objects with all three games puts them: on the floor.
            var spots = r.Placed.Where(p => p.Role is "gem" or "container" or "fodder" or "egg").ToList();
            for (int i = 0; i < 6 && spots.Count > 0; i++)
            {
                var kind = foreign[(seed * 7 + i * 3) % foreign.Count];
                var near = spots[(seed + i * 5) % spots.Count].Position;
                float x = near.X + 40 * ((i % 3) - 1), y = near.Y + 40;
                if (floor.Floor(x, y, near.Z + 40, 0, 400) is not { } g) continue;
                edits.AddForeign(kind.Key, new Vector3f(x, y, MathF.Round(g.Z)), 0);
                brought++;
            }
            // A gem holder of Spyro the Dragon's left out past the ground's edge, for Spyro to reach.
            edits.AddForeign("spyro1:chest", new Vector3f(9000, 9000, 400), 0);
            var reach = YotdGrounding.Reach(written, r.Start);
            var json = YotdEdits.FromJson(new YotdEdits { Areas = [edits] }.ToJson()).Areas[0];
            var was = YotdGrounding.Ground(area, release, edits, floor, check: true, reach: reach);
            var stood = YotdGrounding.Ground(area, release, edits, floor, reach: reach);
            var now = YotdGrounding.Ground(area, release, edits, floor, check: true, reach: reach);
            var twice = YotdGrounding.Ground(area, release, json, floor, reach: reach);
            outBefore += was.Count(GroundVerdict.OutOfBounds); outAfter += now.Count(GroundVerdict.OutOfBounds, after: true);
            levels++; judged += was.Checked; before += was.WrongBefore; after += now.WrongAfter;
            first ??= was.Words();
            Check(stood.Objects.Select(o => o.Position).SequenceEqual(twice.Objects.Select(o => o.Position)), $"Year of the Dragon grounding: the same ground is stood the same way each time (seed {seed})");
            var third = YotdGrounding.Ground(area, release, edits, floor, reach: reach);
            foreach (var o in third.Objects.Where(o => o.Changed)) Console.WriteLine($"  changed again (seed {seed}): {o.Object.Name} {o.Before.Verdict} off {o.Before.Off:0.00} {o.Object.Position} -> {o.Position}");
            Check(third.Changed == 0, $"Year of the Dragon grounding: standing it again changes nothing (seed {seed})");
            foreach (var w in now.Wrong.Take(3)) Console.WriteLine($"  still wrong (seed {seed}): {w.Object.Name} {w.After.Verdict} rise {w.After.Rise:0.0} r {w.Object.Radius:0} h {w.Object.Height:0} shift {w.Object.MaxShift} at {w.Position}");
        }
        Console.WriteLine($"Year of the Dragon grounding: {levels} made-up grounds, {judged} objects ({brought} of the other games), gems on the floor as placed {gemsOn}/{gems}: {before} not standing right before the pass, {after} after");
        Check(gems > 0 && gemsOn == gems, $"Year of the Dragon grounding: the new ground's gems are placed on the floor, not 16 units over it ({gemsOn} of {gems}; the old code put them over it)");
        Check(before > 0 && first is { } words && !words.Contains("0x"), $"Year of the Dragon grounding: before the pass, objects of the other games stand outside the tolerance ({before}), said in plain words");
        Check(after == 0, $"Year of the Dragon grounding: after the pass no object stands outside the tolerance ({after})");
        Console.WriteLine($"Year of the Dragon grounding: out of Spyro's reach {outBefore} before, {outAfter} after");
        Check(outBefore >= levels && outAfter == 0, $"Year of the Dragon grounding: a chest past the ground's edge is brought to floor Spyro reaches ({outBefore} out before, {outAfter} after)");
        WayBack(entry, area, release);
        // The floor is read from the ground alone, which is only written with its thief and his egg on their course.
        var chased = new YotdAreaEdits { NewGround = new YotdNewGround { ThiefChases = [new(3, 4, 1, new(100, 200, 50), new(300, 200, 50), 0, [], [])] } };
        chased.Move(3, new(100, 200, 50)); chased.Move(4, new(300, 200, 50)); chased.Move(5, new(500, 200, 50)); chased.Remove(6);
        var alone = YotdGrounding.GroundAlone(chased);
        Check(alone.NewGround == chased.NewGround && alone.Objects.Select(o => o.Index).Order().SequenceEqual([3, 4]) && alone.Find(4)?.Position == new Vector3f(300, 200, 50) && chased.Objects.Count == 4,
            "Year of the Dragon grounding: a ground with an egg thief is read with him and his egg on their course, and nothing else that was placed");
        Console.WriteLine($"YOTD_GROUNDING_FREE_OK checks={checks}");
        return 0;
    }
}
