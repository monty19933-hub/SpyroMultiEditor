using System.Text.Json;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Study labs for the three games' share of the randomizer's choices and for natural landforms' textures
/// (RANDOM_LOOK_CACHE: a project's editor-cache with Spyro 2's and Year of the Dragon's looks and the scenery library).
/// <list type="bullet">
/// <item><c>--look-roles &lt;out.json&gt;</c>: every look of the three games and the texture each of its jobs takes (for the
/// natural/built review sheets).</item>
/// <item><c>--three-shares &lt;out.tsv&gt; &lt;seeds&gt;</c>: whose looks and kinds the seed's choices give, level by level and
/// over whole Random Games (each game's levels, how many repeat a look).</item>
/// <item><c>--natural-rate &lt;repo&gt; &lt;out.tsv&gt; &lt;tab&gt; &lt;seeds&gt; [looks]</c>: random levels of every kind; of their natural
/// landforms' faces (banks, cliffs, hills, mounds, hollows, islets), the share drawn with a built texture
/// (<see cref="TextureNature"/>), and the games their real scenery came from.</item>
/// <item><c>--yotd-layout-stats &lt;yotd.bin&gt;</c>: Year of the Dragon's levels' layouts measured from their collision, as
/// Spyro2TerrainSmoke --layout-stats measures Spyro 2's (the Year of the Dragon kinds of level).</item>
/// </list></summary>
internal static class ThreeGamesLab
{
    public static int LookRoles(string output)
    {
        var looks = RandomLevelCases.Looks() ?? RandomLevelLooks.Spyro1Only;
        // (ROLE_FIX=1: each look as a random level takes it, every job's texture one for it: TextureRoles.Fix.)
        bool fix = Environment.GetEnvironmentVariable("ROLE_FIX") == "1";
        var rows = looks.AllThree.Select(t => fix ? TextureRoles.Fix(t, looks, out _) : t).Select(t => new
        {
            key = t.Key, game = t.Game.ToString(), title = t.Title,
            roles = t.Textures.ToDictionary(r => r.Key.ToString(), r => new { level = r.Value.Level, id = r.Value.Id, picture = r.Value.Picture }),
        }).ToList();
        StudyReport.Write(output, [JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true })]);
        Console.WriteLine($"LOOK_ROLES {rows.Count} looks -> {output}");
        return 0;
    }

    private static string GameOf(SceneryGame game) => game switch { SceneryGame.Spyro2 => "S2", SceneryGame.YearOfTheDragon => "YOTD", _ => "S1" };
    private static string KindGame(LevelStyle kind) => LevelKinds.GameOf(kind) switch { SceneryGame.Spyro2 => "S2", SceneryGame.YearOfTheDragon => "YOTD", _ => "S1" };

    /// <summary>Shares of the look and kind games over <paramref name="seeds"/> levels per choice, and over whole Random Games
    /// of each tab (each its own seed), with how many of a game's levels repeat a look already in it.</summary>
    public static int Shares(string output, int seeds)
    {
        var looks = RandomLevelCases.Looks() ?? RandomLevelLooks.Spyro1Only;
        var rows = new List<string> { "what\tchoice\tlevels\tS1\tS2\tYOTD\trepeats" };
        string Row(string what, string choice, IReadOnlyList<(string Game, string Key)> got, int repeats = -1) =>
            $"{what}\t{choice}\t{got.Count}\t{got.Count(g => g.Game == "S1")}\t{got.Count(g => g.Game == "S2")}\t{got.Count(g => g.Game == "YOTD")}\t{(repeats < 0 ? "" : repeats)}";
        // One level at a time: the window's "surprise me" choices.
        foreach (LookGames? games in new LookGames?[] { null, LookGames.BothGames, LookGames.Mixed, LookGames.AllGames, LookGames.MixedAll, LookGames.YearOfTheDragon })
        {
            var got = Enumerable.Range(1, seeds).Select(s => RandomLevelGenerator.KindAndLook(new RandomLevelOptions { Seed = s, Looks = games }, looks).Look).Select(t => (GameOf(t.Game), t.Key)).ToList();
            rows.Add(Row("level look", games?.ToString() ?? "Spyro the Dragon's (default)", got));
        }
        foreach (LookGames? games in KindChoices())
        {
            var got = Enumerable.Range(1, seeds).Select(s => RandomLevelGenerator.KindAndLook(new RandomLevelOptions { Seed = s, Kinds = games }, looks).Kind).Select(k => (KindGame(k), k.ToString())).ToList();
            rows.Add(Row("level kind", games?.ToString() ?? "Spyro the Dragon's (default)", got));
        }
        // Whole games: every level's look and kind as each tab's Random Game makes them.
        foreach (var (tab, places) in new (string, Func<RandomGameOptions, IReadOnlyList<(int Place, RandomLevelOptions Options)>>)[]
        {
            ("Spyro the Dragon game", o => [.. RandomGamePlanner.Make(o).Levels.Select(l => (l.Slot.LevelId, l.Level))]),
            ("Spyro 2 game", o => [.. Enumerable.Range(0, 29).Where(i => Spyro.Editor.Core.Spyro2.Spyro2Levels.All[i].Kind == Spyro.Editor.Core.Spyro2.Spyro2LevelKind.Level).Select(i => (i, RandomGamePlanner.Spyro2LevelOptions(o, i)))]),
            ("Year of the Dragon game", o => [.. YotdRandomGame.Plan(new YotdRandomGameOptions { Game = o }).Where(p => p.Way == YotdRandomGameWay.NewGround).Select(p => (p.Level.Index, p.Ground))]),
        })
            foreach (var (looksChoice, kindsWanted) in new (LookGames?, LookGames?)[] { (LookGames.AllGames, LookGames.AllGames), (LookGames.MixedAll, LookGames.AllGames), (LookGames.BothGames, LookGames.BothGames), (LookGames.YearOfTheDragon, LookGames.BothGames) })
            {
                // (A build without "all three games' kinds": both games' kinds.)
                var kindsChoice = kindsWanted is LookGames.AllGames && !KindChoices().Contains(LookGames.AllGames) ? LookGames.BothGames : kindsWanted;
                List<(string, string)> lookGot = [], kindGot = [];
                int lookRepeats = 0, kindRepeats = 0;
                for (long seed = 1; seed <= seeds; seed++)
                {
                    var options = new RandomGameOptions { Seed = seed, Looks = looksChoice, Kinds = kindsChoice };
                    // (THREE_SHARES_NODEAL=1: each level as its own seed makes it, as before the deal.)
                    var made = Environment.GetEnvironmentVariable("THREE_SHARES_NODEAL") == "1" ? [.. places(options).Select(p => p.Options)] : Dealt(places(options), options, looks);
                    var picked = made.Select(o => RandomLevelGenerator.KindAndLook(o, looks)).ToList();
                    lookGot.AddRange(picked.Select(p => (GameOf(p.Look.Game), p.Look.Key)));
                    kindGot.AddRange(picked.Select(p => (KindGame(p.Kind), p.Kind.ToString())));
                    lookRepeats += picked.Count - picked.Select(p => p.Look.Key).Distinct().Count();
                    kindRepeats += picked.Count - picked.Select(p => p.Kind).Distinct().Count();
                }
                rows.Add(Row(tab + " looks", $"{looksChoice}", lookGot, lookRepeats));
                rows.Add(Row(tab + " kinds", $"{kindsChoice}", kindGot, kindRepeats));
            }
        StudyReport.Write(output, rows);
        foreach (var r in rows) Console.WriteLine(r);
        Console.WriteLine($"THREE_SHARES {rows.Count - 1} rows -> {output}");
        return 0;
    }

    /// <summary>Which "In the style of" choice gives these levels' looks: each Spyro 2 Random Game level's seed (and the look the
    /// owner's log names), against every surprise choice of looks with Spyro 2's kinds (the window's default).</summary>
    public static int Replay(IReadOnlyList<string> seedsAndLooks)
    {
        var looks = RandomLevelCases.Looks() ?? RandomLevelLooks.Spyro1Only;
        foreach (LookGames? kinds in new LookGames?[] { null, LookGames.Spyro2, LookGames.BothGames })
        foreach (LookGames? games in new LookGames?[] { null, LookGames.Spyro2, LookGames.BothGames, LookGames.Mixed, LookGames.YearOfTheDragon, LookGames.AllGames, LookGames.MixedAll })
        {
            int same = 0;
            var got = new List<string>();
            foreach (var item in seedsAndLooks)
            {
                var parts = item.Split('=');
                var look = RandomLevelGenerator.KindAndLook(new RandomLevelOptions { Seed = long.Parse(parts[0]), Looks = games, Kinds = kinds }, looks).Look;
                got.Add(look.Title);
                if (parts.Length > 1 && look.Title.Contains(parts[1], StringComparison.OrdinalIgnoreCase)) same++;
            }
            if (same > 0) Console.WriteLine($"kinds {kinds?.ToString() ?? "Spyro the Dragon's"}, looks {games?.ToString() ?? "Spyro the Dragon's",-16} {same}/{seedsAndLooks.Count} as logged: {string.Join("; ", got)}");
        }
        return 0;
    }

    /// <summary>The kinds choices this build has ("surprise me" among one game's or several games' kinds).</summary>
    private static IReadOnlyList<LookGames?> KindChoices() => LevelKinds.Surprises;

    /// <summary>The levels' options as the Random Game makes them (dealt across the games where this build deals them).</summary>
    private static IReadOnlyList<RandomLevelOptions> Dealt(IReadOnlyList<(int Place, RandomLevelOptions Options)> places, RandomGameOptions game, RandomLevelLooks looks) =>
        RandomGameDeal.Deal(game, places, looks).Select(d => d.Options).ToList();

    /// <summary>Random levels of every kind; the natural landforms' faces drawn with a built texture, by area.</summary>
    public static int NaturalRate(string repo, string output, string tab, int seeds, string? looksChoice)
    {
        StudyReport.RequirePath(output);
        var catalog = LevelCatalog.Load(repo);
        var source = RandomLevelCases.LookSource();
        var scenery = RandomLevelCases.Scenery();
        var looks = RandomLevelCases.Looks();
        LookGames? games = looksChoice is null or "-" ? null : Enum.Parse<LookGames>(looksChoice);
        // RANDOM_DISC: the original disc's spare texture slots, so a Spyro the Dragon level can carry the other games'
        // pictures (their looks' and their scenery's), as the editor does.
        PictureCarriers? carriers = tab == "s1" && Environment.GetEnvironmentVariable("RANDOM_DISC") is { Length: > 0 } disc
            ? new([.. Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(new Spyro.Editor.Core.Universal.UniversalSourceLibrary(disc, catalog), catalog, catalog.Levels.Select(l => l.Key), disc).Select(c => (c.Wad, c.Id))],
                Path.Combine(Path.GetTempPath(), "natural-rate-pictures"))
            : null;
        var rows = new List<string> { "tab\tkind\tseed\tlook\tlook game\tnatural\tbuilt on natural\thill\tbuilt on hill\tscenery S1\tscenery S2\tscenery YOTD" };
        var hills = new HashSet<string> { "mound", "mound top", "terrace", "rise", "summit", "dell", "islet", "stone" };
        double natural = 0, builtNatural = 0, hill = 0, builtHill = 0; int levels = 0, levelsWithBuilt = 0;
        var sceneryGames = new Dictionary<string, int> { ["S1"] = 0, ["S2"] = 0, ["YOTD"] = 0 };
        var byKind = new SortedDictionary<string, (double Natural, double Built, double Hill, double BuiltHill)>();
        var why = new Dictionary<string, double>();
        foreach (var style in Enum.GetValues<LevelStyle>())
        {
            var bag = new System.Collections.Concurrent.ConcurrentBag<(long Seed, RandomLevelResult R)>();
            Parallel.For(1, seeds + 1, seed =>
            {
                var options = new RandomLevelOptions
                {
                    Seed = seed, Style = style, Size = LevelSize.Medium, Looks = games, SceneryFrom = RandomLevelCases.SceneryFromEnvironment(),
                    ForGame = tab == "s1" ? SceneryGame.SpyroTheDragon : SceneryGame.Spyro2, HostLevel = tab.StartsWith("s2:", StringComparison.Ordinal) ? tab[3..] : null,
                };
                options = RandomLevelCases.TextureAndPathChoices(options);
                // (NATURAL_RULE=off: the levels as they were made before the rule, TextureNature.RuleOff.)
                TextureNature.RuleOff = Environment.GetEnvironmentVariable("NATURAL_RULE") == "off";
                try { bag.Add((seed, RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, source: source, scenery: scenery, looks: looks))); }
                catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException) { Console.WriteLine($"{style} {seed}: {e.Message}"); }
                finally { TextureNature.RuleOff = false; }
            });
            foreach (var (seed, r) in bag.OrderBy(b => b.Seed))
            {
                double n = 0, b = 0, h = 0, bh = 0;
                for (int k = 0; k < r.FaceTextures.Count && k < r.Faces.Count && k < r.Scene.Surfaces.Count; k++)
                {
                    var (texture, isNatural) = r.FaceTextures[k];
                    // (A natural landform's faces, not the way up a hill: a road keeps the look's path or paving.)
                    if (!isNatural || texture == null || !r.Faces[k].Wall && r.Faces[k].Zone == "rise") continue;
                    double area = SceneryCutter.Area(r.Scene.Surfaces[k].Vertices);
                    bool built = TextureNature.IsBuilt(texture);
                    n += area; if (built) { b += area; string key = $"{style} {r.Faces[k].Zone} {r.Faces[k].Role} {texture}"; why[key] = why.GetValueOrDefault(key) + area; }
                    if (hills.Contains(r.Faces[k].Zone)) { h += area; if (built) bh += area; }
                }
                natural += n; builtNatural += b; hill += h; builtHill += bh; levels++; if (b > 0) levelsWithBuilt++;
                var kindKey = style.ToString();
                var was = byKind.GetValueOrDefault(kindKey);
                byKind[kindKey] = (was.Natural + n, was.Built + b, was.Hill + h, was.BuiltHill + bh);
                int s1 = 0, s2 = 0, s3 = 0;
                foreach (var (what, count) in r.Report.RealScenery)
                {
                    if (what.EndsWith("(Spyro 2)", StringComparison.Ordinal)) s2 += count;
                    else if (what.EndsWith("(Year of the Dragon)", StringComparison.Ordinal)) s3 += count;
                    else s1 += count;
                }
                sceneryGames["S1"] += s1; sceneryGames["S2"] += s2; sceneryGames["YOTD"] += s3;
                rows.Add($"{tab}\t{style}\t{seed}\t{r.Report.Theme}\t{GameOf(r.Report.LookGame)}\t{n:0}\t{b:0}\t{h:0}\t{bh:0}\t{s1}\t{s2}\t{s3}");
            }
        }
        StudyReport.Write(output, rows);
        if (Environment.GetEnvironmentVariable("NATURAL_DEBUG") == "1")
            foreach (var (key, area) in why.OrderByDescending(w => w.Value).Take(30)) Console.WriteLine($"built on natural: {key} {area:0}");
        foreach (var (kind, v) in byKind)
            Console.WriteLine($"{kind,-12} natural built {(v.Natural > 0 ? v.Built / v.Natural : 0),6:P1}   hills built {(v.Hill > 0 ? v.BuiltHill / v.Hill : 0),6:P1}");
        Console.WriteLine($"NATURAL_RATE {levels} levels: natural faces drawn with a built texture {(natural > 0 ? builtNatural / natural : 0):P1} of their area " +
            $"(hills, mounds, hollows, islets {(hill > 0 ? builtHill / hill : 0):P1}); levels with any {levelsWithBuilt}; scenery S1 {sceneryGames["S1"]} S2 {sceneryGames["S2"]} YOTD {sceneryGames["YOTD"]} -> {output}");
        return 0;
    }

    /// <summary>Year of the Dragon's levels' layouts from their main areas' collision (editor units), as Spyro 2's are
    /// measured: floor area, the shares of it that are water, sinking and burning ground, the floor's height span (2nd to
    /// 98th percentile by area) and how many 32-unit terraces hold 4% of it, walls against floor, how much of its outline's
    /// box the floor fills, the water below the middle floor.</summary>
    public static int YotdLayoutStats(string disc)
    {
        var game = new YearOfTheDragonDisc(disc);
        YearOfTheDragonLevels.Read(game);
        Console.WriteLine("level                  play       floor(k) water% sink% hot%  span terraces walls/floor fill  waterBelowMid");
        foreach (var level in YearOfTheDragonLevels.All)
            try
            {
                var data = YearOfTheDragonAreaData.Read(game, new YearOfTheDragonArea(level, 0));
                double floor = 0, water = 0, sink = 0, hot = 0, walls = 0, wz = 0;
                var heights = new List<(double Z, double A)>();
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                foreach (var t in data.Collision)
                {
                    double ux = t.B.X - t.A.X, uy = t.B.Y - t.A.Y, uz = t.B.Z - t.A.Z, vx = t.C.X - t.A.X, vy = t.C.Y - t.A.Y, vz = t.C.Z - t.A.Z;
                    double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (len <= 0) continue;
                    double area = len / 2, up = Math.Abs(nz) / len, z = (t.A.Z + t.B.Z + t.C.Z) / 3.0;
                    if (up < 0.3) { walls += area; continue; }
                    if (up < 0.75) continue;
                    if (t.Water) { water += area; wz += area * z; continue; }
                    int type = t.Kind >= 0 && t.Kind < data.GroundKinds.Count ? data.GroundKinds[t.Kind].Type : -1;
                    if (type == 0) sink += area; else if (type == 1) hot += area;
                    floor += area; heights.Add((z, area));
                    foreach (var p in new[] { t.A, t.B, t.C }) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
                }
                if (heights.Count == 0) continue;
                heights.Sort((a, b) => a.Z.CompareTo(b.Z));
                double total = floor + water;
                double At(double q) { double run = 0, all = heights.Sum(h => h.A); foreach (var h in heights) { run += h.A; if (run >= q * all) return h.Z; } return heights[^1].Z; }
                int terraces = heights.GroupBy(h => (int)Math.Floor(h.Z / 32)).Count(g => g.Sum(h => h.A) >= 0.04 * floor);
                Console.WriteLine($"{level.Name,-22} {YearOfTheDragonAreas.Play(level),-10} {total / 1000,8:0} {100 * water / total,6:0.0} {100 * sink / total,5:0.0} {100 * hot / total,5:0.0} {At(0.98) - At(0.02),5:0} {terraces,8} {walls / Math.Max(1, floor),11:0.00} {total / ((x1 - x0) * (y1 - y0)),5:0.00} {(water > 0 ? At(0.5) - wz / water : 0),8:0}");
            }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { Console.WriteLine($"{level.Name}: {e.Message}"); }
        return 0;
    }
}
