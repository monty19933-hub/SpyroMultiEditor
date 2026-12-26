using Spyro.Editor.Core.Generation;

internal static partial class PlacesLab
{
    /// <summary><c>--places-deals &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;ignored&gt; [seeds]</c>: the places dealt to every look, without making the levels: how often each comes up,
    /// how many games a level mixes, how near the look they are.</summary>
    public static int Deals(string[] a)
    {
        var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!; var looks = RandomLevelCases.Looks()!;
        var themes = LevelThemes.All.Concat(looks.Spyro2).Concat(looks.Yotd).DistinctBy(t => t.Key).ToList();
        // (Kind:first-last[:size]: what Random Level Here deals these seeds, look and places, one line each.)
        if (a.Length > 7 && a[7].Split(':') is { Length: >= 2 } asked)
        {
            var range = asked[1].Split('-'); var kind = Enum.Parse<LevelStyle>(asked[0]); var size = asked.Length > 2 ? Enum.Parse<LevelSize>(asked[2]) : LevelSize.Medium;
            for (int seed = int.Parse(range[0]); seed <= int.Parse(range[^1]); seed++)
            {
                var options = new RandomLevelOptions { Seed = seed, Style = kind, Size = size, Places = PlacesMix.Many, SceneryFrom = SceneryFrom.AllGames };
                if (PlaceDealer.Main(options, library, themes, kind, true) is not { } main) { Console.WriteLine($"{kind} {seed}: none"); continue; }
                var deal = PlaceDealer.Deal(options with { Theme = main.Look.Key, MainPlace = main.Place.Id }, library, main.Look, kind, true, RandomLevelGenerator.TextureBudget, 0)!;
                Console.WriteLine($"{kind} {seed} ({main.Look.Key}): {string.Join(", ", deal.Places.Select(p => $"{p.Name} [{p.LevelName}] {p.Radius:0}{(p.Openings.Count > 1 ? "+" : "")}"))}; {deal.Places.Sum(p => p.Faces.Count)} faces, {deal.Places.SelectMany(p => p.Pictures).Distinct().Count()} pictures");
            }
            return 0;
        }
        int seeds = a.Length > 7 ? int.Parse(a[7]) : 6, levels = 0, none = 0; var times = library.Places.ToDictionary(p => p.Id, _ => 0); var games = new int[4]; var counts = new int[9]; double apart = 0; int all = 0;
        foreach (var size in new[] { LevelSize.Small, LevelSize.Medium, LevelSize.Large }) foreach (var theme in themes) for (int seed = 1; seed <= seeds; seed++)
        {
            levels++;
            var deal = PlaceDealer.Deal(new() { Seed = seed * 7919L + levels, Size = size, Places = PlacesMix.Many, SceneryFrom = SceneryFrom.AllGames }, library, theme, LevelStyle.Valley, true, 50, 0);
            if (deal == null) { none++; continue; }
            games[deal.Places.Select(p => p.Game).Distinct().Count()]++; counts[deal.Places.Count]++;
            foreach (var p in deal.Places) { times[p.Id]++; apart += PlaceDealer.Apart(p, library, theme); all++; }
        }
        Console.WriteLine($"{levels} levels, {none} without; by games 1/2/3: {games[1]}/{games[2]}/{games[3]}; by places 1..6: {string.Join("/", counts.Skip(1).Take(6))}; {apart / Math.Max(1, all):0.0} from the look on average");
        var most = times.OrderByDescending(t => t.Value).ToList();
        Console.WriteLine("most: " + string.Join(", ", most.Take(12).Select(t => $"{t.Key} {100.0 * t.Value / levels:0}%")));
        Console.WriteLine("least: " + string.Join(", ", most.TakeLast(14).Select(t => $"{t.Key} {100.0 * t.Value / levels:0.0}%")));
        return 0;
    }

    /// <summary><c>--places-game &lt;cache&gt; &lt;seed&gt; [size] [mix]</c>: a whole Random Game on each tab, every level's places dealt as the windows deal them
    /// (none twice, each level its share), without making the levels: how many each has, first to last.</summary>
    public static int Game(string[] a)
    {
        var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!; var looks = RandomLevelCases.Looks()!; long seed = long.Parse(a[2]);
        LevelSize? size = a.Length > 3 ? Enum.Parse<LevelSize>(a[3]) : null;
        var game = new RandomGameOptions { Seed = seed, Looks = LookGames.AllGames, Kinds = LookGames.AllGames, Places = a.Length > 4 ? Enum.Parse<PlacesMix>(a[4]) : PlacesMix.Many, Size = size };
        Console.WriteLine($"{library.Places.Count} places");
        void One(string tab, List<(int Id, string Name, RandomLevelOptions Options)> levels, Func<int, RandomLevelOptions, RandomLevelOptions> host)
        {
            var dealt = RandomGameDeal.Deal(game, [.. levels.Select(l => (l.Id, l.Options))], looks).ToDictionary(d => d.Place);
            var made = new List<RandomGameMade>(); var open = levels.Where(l => l.Options.Doorways == 0).Select(l => l.Id).ToList(); var counts = new List<string>(); var alone = new List<int>();
            foreach (var (id, name, plain) in levels)
            {
                var options = host(id, dealt.TryGetValue(id, out var d) ? d.Options : plain); var (kind, look) = RandomLevelGenerator.KindAndLook(options, looks);
                var deal = PlaceDealer.Deal(RandomGameOptions.Without(options, made, id, open), library, look, kind, true, RandomLevelGenerator.TextureBudget, 0);
                alone.Add(PlaceDealer.Deal(options, library, look, kind, true, RandomLevelGenerator.TextureBudget, 0)?.Places.Count ?? 0);
                // PLACES_MADE=<tab>: that tab's levels are made too (their ground, not their objects), so that the share is of what they end up with.
                if (Environment.GetEnvironmentVariable("PLACES_MADE") == tab && plain.Doorways == 0)
                {
                    var asked = RandomGameOptions.Without(options, made, id, open); if (Environment.GetEnvironmentVariable("PLACES_LAYOUT") == "0") asked = asked with { Layout = null };
                    var clock = System.Diagnostics.Stopwatch.StartNew(); RandomLevelResult? result = null; string trouble = "";
                    try { result = RandomLevelGenerator.Generate(asked, Spyro.Editor.Core.Levels.LevelCatalog.Load(Environment.GetEnvironmentVariable("PLACES_REPO")!), new PictureCarriers([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.Combine(Path.GetTempPath(), "places-made")), source: RandomLevelCases.LookSource(), scenery: library, looks: looks); }
                    catch (InvalidDataException e) { trouble = e.Message; }
                    // PLACES_COMPARE=1: by the rule before (the game goes on with that), then the very same level asked for by the rule now.
                    if (Environment.GetEnvironmentVariable("PLACES_COMPARE") == "1" && result != null)
                    {
                        RandomLevelResult now = result; PlaceDealer.SilentRuleOff = true;
                        try { result = RandomLevelGenerator.Generate(asked, Spyro.Editor.Core.Levels.LevelCatalog.Load(Environment.GetEnvironmentVariable("PLACES_REPO")!), new PictureCarriers([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.Combine(Path.GetTempPath(), "places-made")), source: RandomLevelCases.LookSource(), scenery: library, looks: looks); }
                        finally { PlaceDealer.SilentRuleOff = false; }
                        Console.WriteLine($"COMPARE {tab} {name}: {result.Report.Places.Count} places before, {now.Report.Places.Count} now, {(result.Scene.Fingerprint() == now.Scene.Fingerprint() ? "THE SAME LEVEL" : "another level")}");
                    }
                    // PLACES_SAVE=<folder>: the levels as scene files, for the scripts that measure them.
                    if (result != null && Environment.GetEnvironmentVariable("PLACES_SAVE") is { Length: > 0 } folder) File.WriteAllBytes(Path.Combine(folder, $"{tab}-{seed}-{id}.scene.json"), result.Scene.Serialize());
                    var got = result?.Report.Places.Select(p => p.Id).ToList() ?? [];
                    Console.WriteLine($"MADE {name} ({kind}, layout {asked.Layout ?? "free"}, {asked.Size}): asked {deal?.Places.Count ?? 0}, got {got.Count} in {clock.Elapsed.TotalSeconds:0} s; {string.Join(", ", got)} {trouble}{string.Join(" ", result?.Report.Notes.Where(n => n.Contains("own places")) ?? [])}");
                    made.Add(new() { LevelId = id, Place = name, Places = got }); counts.Add($"{name} {got.Count}"); continue;
                }
                made.Add(new() { LevelId = id, Place = name, Places = deal?.Places.Select(p => p.Id).ToList() });
                counts.Add($"{name} ({kind}, {options.Size}) {deal?.Places.Count ?? 0}{(plain.Doorways > 0 ? " homeworld" : "")}");
            }
            var all = made.SelectMany(m => m.Places ?? []).ToList(); var each = made.Where(m => open.Contains(m.LevelId)).Select(m => m.Places?.Count ?? 0).ToList();
            Console.WriteLine($"GAME {tab}: {open.Count} levels that can have places: {string.Join(" ", each)}; {all.Count} places, {all.Count - all.Distinct().Count()} twice, {each.Count(c => c == 0)} levels without; without sharing each asks for {string.Join(" ", alone.Where((_, k) => open.Contains(levels[k].Id)))}");
            Console.WriteLine("  " + string.Join("; ", counts));
        }
        One("spyro1", [.. RandomGamePlanner.Make(game).Levels.Select(l => (l.LevelId, l.Slot.Name, l.Level))], (_, o) => o);
        var second = Spyro.Editor.Core.Spyro2.Spyro2Levels.All;
        One("spyro2", [.. second.Where(l => l.Kind == Spyro.Editor.Core.Spyro2.Spyro2LevelKind.Level).Select(l => (l.Index, l.Name, RandomGamePlanner.Spyro2LevelOptions(game, l.Index)))],
            (id, o) => o with { ForGame = SceneryGame.Spyro2, HostLevel = second[id].Name });
        One("yotd", [.. Spyro.Editor.Core.YearOfTheDragon.YotdRandomGame.Plan(new() { Game = game, NewGrounds = true, EverythingNew = true }).Where(p => p.Way == Spyro.Editor.Core.YearOfTheDragon.YotdRandomGameWay.NewGround).Select(p => (p.Level.Index, p.Level.Name, p.Ground))],
            (_, o) => o with { ForGame = SceneryGame.Spyro2, SceneryHome = SceneryGame.YearOfTheDragon });
        return 0;
    }
}
