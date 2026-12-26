using Spyro.Editor.Core.Grounding;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Spyro2ScatterSmoke;

/// <summary>Objects always stand on the floor on the Spyro 2 tab (2026-11-28), checked without the disc: made-up levels
/// of hills, slopes and a terrace (many seeds), their gems, holders, a creature and sheep (whose middle is half their
/// height over their feet) arranged by Random objects, and Spyro the Dragon's objects brought in as Random objects with
/// both games brings them (on the floor: a Tin Soldier's middle is at his head), and a placed talisman; checked against
/// the games' resting heights, then stood by <see cref="Spyro2Grounding"/>: objects outside the tolerance before (the
/// old code), none after, nothing else changed, the same each time.</summary>
internal static class Grounding
{
    private static int checks;
    private static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }

    /// <summary>A hilly ground of small triangles (the collision's packing wants them under 255 units): rolling hills, a
    /// 25° bank up to a terrace, rounded knolls.</summary>
    private static List<Synthetic.Tri> Hills(int seed)
    {
        var rnd = new Random(seed);
        double ax = rnd.NextDouble() * 6, ay = rnd.NextDouble() * 6, k = 0.7 + rnd.NextDouble() * 0.6;
        float Z(float x, float y)
        {
            float z = 300 + (float)(48 * k * Math.Sin(x / 380.0 + ax) * Math.Cos(y / 310.0 + ay));
            // A bank rising 160 units over 340 to a terrace on the far side.
            float t = Math.Clamp((x - 2300) / 340f, 0, 1);
            return z + 160 * t;
        }
        List<Synthetic.Tri> tris = [];
        const float step = 100;
        for (float x = 0; x < 3200; x += step)
            for (float y = 0; y < 3200; y += step)
            {
                Vector3f P(float px, float py) => new(px, py, MathF.Round(Z(px, py)));
                var (a, b, c, d) = (P(x, y), P(x + step, y), P(x + step, y + step), P(x, y + step));
                tris.Add(new(a, c, b)); tris.Add(new(a, d, c));
            }
        return tris;
    }

    /// <summary>Kinds whose record is their middle and that stood nowhere over plain floor in their own level (Crystal Glacier's bugs
    /// on the ice, Zephyr's birds in the air) were put on a new ground with their middle at the floor, half in it (2026-12-23).</summary>
    private static void Middles(Spyro2Level level)
    {
        foreach (var (cls, over, what) in new[] { (80, 32f, "Crystal Glacier's bug"), (192, 32f, "Zephyr's bird"), (175, 28f, "Sunny Beach's worker with a rake"), (559, 13f, "Glimmer's little red creature"), (208, 0f, "a gem balloon"), (1, 0f, "a gem") })
            Check(Math.Abs(ObjectRest.OverFloor(RestGame.Spyro2, cls) - over) <= 1, $"Spyro 2 grounding: {what} stands {over} over the floor ({ObjectRest.OverFloor(RestGame.Spyro2, cls):0.0})");
        var ground = Hills(3);
        var floor = new GroundFloor(ground.Select(t => (t.A, t.B, t.C, GroundSurface.Plain)));
        float At(float x, float y) => floor.Floor(x, y, 2000, 0, 4000)!.Value.Z;
        List<Synthetic.Obj> objects = [];
        for (int i = 0; i < 6; i++) { float x = 900 + i * 90, y = 800; objects.Add(new(i % 2 == 0 ? 80 : 192, new(x, y, At(x, y) + 125))); }
        var data = Spyro2LevelData.Parse(level, Synthetic.Entry(ground, objects, new Vector3f(300, 300, At(300, 300) + Spyro2TerrainCompiler.SpyroHeight)));
        var edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name };
        Spyro2Scatter.Arrange(level, data, data, edits, new Spyro2ScatterOptions { Seed = 7 }).ApplyTo(edits);
        var put = data.Objects.Select(o => (o.Class, At: edits.Find(o.Index)?.Position)).Where(o => o.At is not null).ToList();
        Check(put.Count == 6 && put.All(o => Math.Abs(o.At!.Value.Z - At(o.At.Value.X, o.At.Value.Y) - 32) <= 3),
            $"Spyro 2 grounding: placed afresh they stand on the floor, not in it ({string.Join(", ", put.Select(o => $"{o.Class}: {o.At!.Value.Z - At(o.At.Value.X, o.At.Value.Y):0}"))})");
        var high = Spyro2LevelData.Parse(level, Synthetic.Entry(ground, [new(192, new(900, 800, At(900, 800) + 1500))], new Vector3f(300, 300, At(300, 300) + 22)));
        Check(Math.Abs(new Spyro2OldGround(high).Height(high.Objects[0]) - 32) <= 1, "Spyro 2 grounding: one whose old height is no use comes to the new ground at its kind's height");
    }

    public static int Run()
    {
        var level = Spyro2Levels.Find("Glimmer");
        Middles(level);
        int levels = 0, before = 0, after = 0, judged = 0, brought = 0, changedOwn = 0, outBefore = 0, outAfter = 0, rockBefore = 0, rockAfter = 0;
        string? first = null;
        for (int seed = 1; seed <= 12; seed++)
        {
            var ground = Hills(seed);
            var floor = new GroundFloor(ground.Select(t => (t.A, t.B, t.C, GroundSurface.Plain)));
            float At(float x, float y) => floor.Floor(x, y, 2000, 0, 4000)!.Value.Z;
            List<Synthetic.Obj> objects = [];
            var rnd = new Random(seed * 31);
            // The level's own objects, on the floor near where Spyro starts (Random objects moves them).
            for (int i = 0; i < 40; i++) { float x = 400 + i % 8 * 60, y = 400 + i / 8 * 60; objects.Add(new(1, new(x, y, At(x, y)), 1)); }
            for (int i = 0; i < 6; i++) { float x = 900 + i * 70, y = 500; objects.Add(new(200 + i % 2, new(x, y, At(x, y)), 2)); }
            for (int i = 0; i < 4; i++) { float x = 900 + i * 90, y = 800; objects.Add(new(57, new(x, y, At(x, y)))); }
            for (int i = 0; i < 4; i++) { float x = 900 + i * 90, y = 1000; objects.Add(new(300, new(x, y, At(x, y) + 16))); }
            var start = new Vector3f(300, 300, At(300, 300) + Spyro2TerrainCompiler.SpyroHeight);
            var data = Spyro2LevelData.Parse(level, Synthetic.Entry(ground, objects, start));
            var edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name };
            Spyro2Scatter.Arrange(level, data, data, edits, new Spyro2ScatterOptions { Seed = seed }).ApplyTo(edits);
            // Spyro the Dragon's objects as Random objects with both games brings them: at the floor where they stand in.
            var from = edits.FromSpyro1 ??= new Spyro2Spyro1Edits();
            foreach (var (cls, x, y) in new[] { (0xCB, 1500f, 1500f), (0xA5, 1800f, 1400f), (0x1C, 2000f, 2100f), (0xC2, 1700f, 1900f) })
            { from.Add(cls, "stonehill", new(x, y, MathF.Round(At(x, y))), 0); brought++; }
            // A talisman put in the floor (Spyro2Rewards stands its foot TalismanLift over it).
            Spyro2Objectives.Add(from, Spyro2ObjectiveKind.Talisman, "", new(1600, 2600, MathF.Round(At(1600, 2600)) - 10), 0);
            // Spyro the Dragon's dragon and a Year of the Dragon egg put inside the rock under the level (as Add Object's
            // place beside the start found the rock's underside in Summer Forest, 2026-11-29), for Spyro to collect.
            var dragon = Spyro2Objectives.Add(from, Spyro2ObjectiveKind.Dragon, "stonehill", new(700, 1700, MathF.Round(At(700, 1700)) - 300), 0);
            var egg = Spyro2Objectives.Add(from, Spyro2ObjectiveKind.YotdEgg, "stonehill", new(1100, 1700, MathF.Round(At(1100, 1700)) - 260), 0);
            var placedBefore = edits.Objects.Where(o => o.Position != null).ToDictionary(o => o.Index, o => o.Position!.Value);
            // A gem left out past the level's edge (as the compiler once heaped objects at the edge), for Spyro to reach.
            from.Add(0x53, "stonehill", new(3600, 1600, 300), 0);
            var reach = GroundReach.From(Spyro2ScatterFloor.From(data), start);
            var was = Spyro2Grounding.Ground(level, data, edits, floor, check: true, reach: reach);
            // (The two are known by where they were put.)
            rockBefore += was.Objects.Count(o => o.Before.Verdict == GroundVerdict.OutOfBounds && (o.Position.X, o.Position.Y) is (700, 1700) or (1100, 1700));
            var json = Spyro2Edits.FromJson(new Spyro2Edits { Levels = [edits] }.ToJson()).Levels[0];
            var stood = Spyro2Grounding.Ground(level, data, edits, floor, reach: reach);
            var now = Spyro2Grounding.Ground(level, data, edits, floor, check: true, reach: reach);
            foreach (var o in new[] { dragon, egg })
            {
                var q = edits.FromSpyro1!.Objects.First(x => x.Id == o.Id).Position;
                bool reached = q.Z > At(q.X, q.Y) - 2 && reach.Near(new(q.X, q.Y, At(q.X, q.Y)), 64, 28);
                if (!reached) rockAfter++;
                Check(reached, $"Spyro 2 grounding: the {(o.Class == Spyro2Objectives.EggId ? "egg" : "dragon")} put in the rock under the level stands on floor Spyro reaches (seed {seed}, at {q})");
            }
            var twice = Spyro2Grounding.Ground(level, data, json, floor, reach: reach);
            outBefore += was.Count(GroundVerdict.OutOfBounds); outAfter += now.Count(GroundVerdict.OutOfBounds, after: true);
            levels++; judged += was.Checked; before += was.WrongBefore; after += now.WrongAfter;
            first ??= was.Words();
            Check(stood.Objects.Select(o => o.Position).SequenceEqual(twice.Objects.Select(o => o.Position)), $"Spyro 2 grounding: the same level is stood the same way each time (seed {seed})");
            Check(Spyro2Grounding.Ground(level, data, edits, floor, reach: reach).Changed == 0, $"Spyro 2 grounding: standing it again changes nothing (seed {seed})");
            // The level's own objects not placed afresh are not touched (none of the release's own were edited apart from the arranged ones).
            changedOwn += data.Objects.Count(o => edits.Find(o.Index)?.Position is { } p && !placedBefore.ContainsKey(o.Index));
            foreach (var w in now.Wrong.Take(3)) Console.WriteLine($"  still wrong (seed {seed}): {w.Object.Name} {w.After.Verdict} at {w.Position}");
            var tin = edits.FromSpyro1!.Objects.First(o => o.Class == 0xCB);
            Check(tin.Position.Z - At(tin.Position.X, tin.Position.Y) > 45, $"Spyro 2 grounding: Spyro the Dragon's Tin Soldier stands with his feet on the floor, his middle {tin.Position.Z - At(tin.Position.X, tin.Position.Y):0} over it (seed {seed})");
            var talisman = edits.FromSpyro1.Objects.First(o => o.Class == Spyro2Objectives.TalismanId);
            Check(Math.Abs(talisman.Position.Z - At(talisman.Position.X, talisman.Position.Y) - Spyro2Rewards.TalismanLift) <= 1, $"Spyro 2 grounding: the talisman floats {Spyro2Rewards.TalismanLift} over the floor (seed {seed})");
        }
        Console.WriteLine($"Spyro 2 grounding: {levels} made-up levels, {judged} objects ({brought} of Spyro the Dragon): {before} not standing right before, {after} after");
        Check(before > 0 && first is { } words && words.Contains("ground") && !words.Contains("0x"), $"Spyro 2 grounding: as arranged and brought before the pass, objects stand outside the tolerance ({before}; the old code fails), said in plain words");
        Check(after == 0, $"Spyro 2 grounding: after the pass no object stands outside the tolerance ({after})");
        Console.WriteLine($"Spyro 2 grounding: out of Spyro's reach {outBefore} before, {outAfter} after");
        Check(outBefore >= levels && outAfter == 0, $"Spyro 2 grounding: a gem past the level's edge is brought to floor Spyro reaches ({outBefore} out before, {outAfter} after)");
        Check(changedOwn == 0, "Spyro 2 grounding: the level's own objects that were not placed afresh keep their places");
        Console.WriteLine($"Spyro 2 grounding: other games' dragons and eggs in the rock under the level: {rockBefore} out of reach before, {rockAfter} after");
        Check(rockBefore == 2 * levels && rockAfter == 0, $"Spyro 2 grounding: other games' dragons and eggs put in the rock under the level are judged out of Spyro's reach ({rockBefore}) and stood where he reaches ({rockAfter} left)");
        SourceWiring();
        Console.WriteLine($"SPYRO2_GROUNDING_FREE_OK checks={checks}");
        return 0;
    }

    /// <summary>The paths that add other games' dragons and eggs on the Spyro 2 tab run the grounding pass on what they add
    /// (read from the editor's sources; the beta before 2026-11-29 fails each: Add Object's objectives were never stood,
    /// Random objects' and Random Game's were added after its pass), and a Random Game stands everything at its end.</summary>
    private static void SourceWiring()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "spyro-level-catalog.json"))) root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("spyro-level-catalog.json");
        string Read(params string[] parts) => File.ReadAllText(Path.Combine([root, "src", .. parts]));
        string objectives = Read("Spyro.Editor.App", "Views", "MainWindow.Spyro2Objectives.cs");
        string Body(string text, string head)
        {
            int at = text.IndexOf(head, StringComparison.Ordinal);
            if (at < 0) return "";
            int next = text.IndexOf("\n    internal ", at + head.Length, StringComparison.Ordinal) is int n && n > 0 ? n : text.Length;
            int next2 = text.IndexOf("\n    private ", at + head.Length, StringComparison.Ordinal) is int m && m > 0 ? m : text.Length;
            return text[at..Math.Min(next, next2)];
        }
        string add = Body(objectives, "internal async Task AddSpyro2ObjectiveAsync(");
        int added = add.IndexOf("Spyro2Objectives.Add(", StringComparison.Ordinal), stood = add.IndexOf("GroundSpyro2(level, id => id == $\"spyro1:{added.Id}\")", StringComparison.Ordinal);
        Check(added > 0 && stood > added, "Add Object's dragon or egg is stood on floor Spyro reaches once added (MainWindow.Spyro2Objectives.cs)");
        string spread = Body(objectives, "private async Task<(string Words, int Dragons, int Eggs)> SpreadSpyro2ObjectivesCountedAsync(");
        int placed = spread.LastIndexOf("o.Random = true;", StringComparison.Ordinal), ground = spread.IndexOf("GroundSpyro2(level, ids.Contains)", StringComparison.Ordinal);
        Check(placed > 0 && ground > placed, "Random objects' and Random Game's dragons and eggs are stood once spread (they come after Random objects' own pass)");
        string game = Read("Spyro.Editor.App", "Views", "MainWindow.RandomGame.Spyro2.cs");
        // (The extra homeworld is applied before the levels are made: its places are made with them.)
        int extra = game.IndexOf("ApplySpyro2ExtraHomeworldAsked()", StringComparison.Ordinal), stand = game.IndexOf("await StandSpyro2GameAsync(request.Only)", StringComparison.Ordinal);
        Check(extra > 0 && stand > extra, "a Spyro 2 Random Game stands everything it placed at its end, after the power-ups, fly-ins and the extra homeworld");
    }
}
