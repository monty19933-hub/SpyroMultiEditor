using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

/// <summary>Lab (never part of the gate): the texture coherence measure (<see cref="TextureCoherence"/>) over the games' own
/// levels and over many random levels, written as tab-separated rows for the owner's tables.
/// <list type="bullet">
/// <item><c>--coherence-real &lt;editor-cache&gt; &lt;repo&gt; &lt;out.tsv&gt;</c>: every Spyro the Dragon level in the cache (its faces,
/// its textures' pictures from the cache), every Spyro 2 and Year of the Dragon look level (their measured textures:
/// what each covers, its picture's average and the level's own paint for it).</item>
/// <item><c>--coherence &lt;repo&gt; &lt;out.tsv&gt; &lt;tab: s1|s2:&lt;host&gt;|yotd&gt; &lt;kinds,..|all&gt; &lt;first seed&gt; &lt;seeds&gt; [looks: LookGames|-]</c>:
/// random levels of each kind (Medium) made as the tab makes them, with RANDOM_LOOK_CACHE (looks' levels, the scenery
/// library, Spyro 2's and Year of the Dragon's looks) and RANDOM_DISC (texture slots for the other games' pictures);
/// RANDOM_TEXTURES=matching|anything and RANDOM_PATHS=usual|always|never choose those.</item>
/// </list></summary>
internal static class CoherenceLab
{
    private const string Header = "game\tlevel\tkind\tseed\tlook\tscore\tsources\tgames\tspread\todd\tfamilies\ttop sources\tfaces\ttextures\troute";

    public static int Real(string cache, string repo, string output)
    {
        var catalog = LevelCatalog.Load(repo);
        var rows = new List<string> { Header };
        foreach (var level in catalog.Levels)
        {
            string overlay = Path.Combine(cache, level.Key + "-runtime-scene-editor-overlay.json");
            if (!File.Exists(overlay)) continue;
            var source = LevelPropSource.FromGeometry(level.Key, Spyro.Editor.Core.Scene.GeometryOverlayLoader.LoadFirstCandidate(overlay));
            var averages = new Dictionary<int, ColorRgba?>();
            ColorRgba? AverageOf(int id)
            {
                if (averages.TryGetValue(id, out var known)) return known;
                string png = Path.Combine(cache, "terrain-textures", level.Key, $"{level.Key}-texture-{id:000}-close.png");
                // (As the scenery library and the looks take a Spyro the Dragon texture's colour: measured, else its picture.)
                ColorRgba? a = LevelDna.Average(level.Key, id);
                if (a == null && File.Exists(png)) a = SceneryLibrary.AverageOf(Spyro.Editor.Core.Editing.PngRgbaImage.ReadResizedRgba(png, 16, 16).ToArray());
                return averages[id] = a;
            }
            var swatches = new List<TextureSwatch>();
            // Its water (Spyro the Dragon draws it as a texture like any other): a texture lying flat over most of its area,
            // drawn blue.
            var water = source.Faces.GroupBy(f => f.TextureId).Where(g =>
            {
                double all = g.Sum(f => SceneryCutter.Area(f.Corners)), flat = g.Where(f => Math.Abs(SceneryCutter.Up(f.Corners, false)) > 0.95).Sum(f => SceneryCutter.Area(f.Corners));
                if (AverageOf(g.Key) is not { } a || all <= 0 || flat < 0.8 * all) return false;
                var (hue, chroma, _) = TextureCoherence.Hcl(TextureCoherence.Drawn(a, TextureCoherence.Mean(g.SelectMany(f => f.Near))));
                return hue is > 200 and < 310 && chroma > 20;
            }).Select(g => g.Key).ToHashSet();
            foreach (var f in source.Faces)
                if (AverageOf(f.TextureId) is { } a)
                    swatches.Add(new("s1:" + level.Key, SceneryGame.SpyroTheDragon, "level", SceneryCutter.Area(f.Corners), TextureCoherence.Drawn(a, TextureCoherence.Mean(f.Near)), water.Contains(f.TextureId)));
            if (swatches.Count == 0) continue;
            var score = TextureCoherence.Measure(swatches);
            if (Environment.GetEnvironmentVariable("COHERENCE_DEBUG") == level.Key)
                foreach (var g in source.Faces.GroupBy(f => f.TextureId).OrderByDescending(g => g.Sum(f => SceneryCutter.Area(f.Corners))))
                    Console.WriteLine($"{level.Key} t{g.Key}: area {g.Sum(f => SceneryCutter.Area(f.Corners)):0} avg {AverageOf(g.Key)} paint {TextureCoherence.Mean(g.SelectMany(f => f.Near))}");
            rows.Add(Row("Spyro the Dragon", level.DisplayName, "-", "-", "-", score, swatches.Count, swatches.Select(s => s.Drawn).Distinct().Count(), "-"));
        }
        foreach (var (game, looks) in new (string, IReadOnlyList<Spyro2LookLevel>?)[]
        {
            ("Spyro 2", Spyro2Looks.Load(Spyro2Looks.FolderIn(cache))?.Levels),
            ("Year of the Dragon", YearOfTheDragonLooks.Load(YearOfTheDragonLooks.FolderIn(cache))?.Levels),
        })
            foreach (var level in looks ?? [])
            {
                var g = game == "Spyro 2" ? SceneryGame.Spyro2 : SceneryGame.YearOfTheDragon;
                var swatches = new List<TextureSwatch>();
                foreach (var t in level.Textures)
                {
                    var drawn = TextureCoherence.Drawn(t.Average, TextureCoherence.Mean(t.Ramp));
                    swatches.Add(new(level.Name, g, "level", 16.0 * (t.Floor + t.Wall + t.Ceiling), drawn));
                    swatches.Add(new(level.Name, g, "liquid", 16.0 * (t.Water + t.Hot + t.Sink), drawn, Liquid: true));
                }
                var score = TextureCoherence.Measure(swatches);
                rows.Add(Row(game, level.Name, "-", "-", "-", score, 0, level.Textures.Count, "-"));
            }
        File.WriteAllLines(output, rows);
        Console.WriteLine($"COHERENCE_REAL {rows.Count - 1} levels -> {output}");
        return 0;
    }

    public static int Ours(string repo, string output, string tab, string kinds, long first, int seeds, string? looksChoice)
    {
        var catalog = LevelCatalog.Load(repo);
        var source = RandomLevelCases.LookSource();
        var scenery = RandomLevelCases.Scenery();
        var looks = RandomLevelCases.Looks();
        PictureCarriers? carriers = null;
        if (tab == "s1" && Environment.GetEnvironmentVariable("RANDOM_DISC") is { Length: > 0 } disc)
            carriers = new([.. Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(new UniversalSourceLibrary(disc, catalog), catalog, catalog.Levels.Select(l => l.Key), disc).Select(c => (c.Wad, c.Id))],
                Path.Combine(Path.GetTempPath(), "coherence-lab-pictures"));
        var styles = kinds == "all" ? Enum.GetValues<LevelStyle>() : [.. kinds.Split(',').Select(Enum.Parse<LevelStyle>)];
        LookGames? games = looksChoice is null or "-" ? null : Enum.Parse<LookGames>(looksChoice);
        var rows = new List<string> { Header };
        foreach (var style in styles)
            for (long seed = first; seed < first + seeds; seed++)
            {
                var options = new RandomLevelOptions
                {
                    Seed = seed, Style = style, Size = LevelSize.Medium, Looks = games, SceneryFrom = RandomLevelCases.SceneryFromEnvironment(),
                    ForGame = tab == "s1" ? SceneryGame.SpyroTheDragon : SceneryGame.Spyro2, HostLevel = tab.StartsWith("s2:", StringComparison.Ordinal) ? tab[3..] : null,
                };
                options = RandomLevelCases.TextureAndPathChoices(options);
                RandomLevelResult r;
                try { r = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, source: source, scenery: scenery, looks: looks); }
                catch (Exception e) when (e is InvalidDataException or InvalidOperationException) { Console.WriteLine($"{style} {seed}: {e.Message}"); continue; }
                var c = r.Report.Coherence!;
                rows.Add(Row(tab, r.Scene.Name, style.ToString(), seed.ToString(), r.Report.Theme, c, r.Report.Faces, r.Report.Materials, r.Report.Route ?? "-"));
                if (Environment.GetEnvironmentVariable("COHERENCE_DEBUG") == $"{style}{seed}")
                    foreach (var g in r.Swatches.GroupBy(w => (w.Source, w.Part, w.Liquid)).OrderByDescending(g => g.Sum(w => w.Area)))
                        Console.WriteLine($"  {g.Key.Source} {g.Key.Part}{(g.Key.Liquid ? " (liquid)" : "")}: {g.Sum(w => w.Area) / r.Swatches.Sum(w => w.Area):P1} {TextureCoherence.Mean(g.Select(w => w.Drawn))}");
                Console.WriteLine($"{style} {seed} {r.Report.Theme}: {c} [{string.Join(", ", c.BySource.Take(5).Select(s => $"{s.Source} {s.Share:P0}"))}] route {r.Report.Route}");
            }
        File.WriteAllLines(output, rows);
        Console.WriteLine($"COHERENCE {rows.Count - 1} levels -> {output}");
        return 0;
    }

    private static string Row(string game, string level, string kind, string seed, string look, TextureCoherenceScore c, int faces, int textures, string route) =>
        string.Join('\t', game, level, kind, seed, look, c.Score, c.Sources, c.Games, c.Spread.ToString("0.0"), c.OddShare.ToString("0.000"), c.Families,
            string.Join(" ", c.BySource.Take(6).Select(s => $"{s.Source}={s.Share:0.00}")), faces, textures, route);
}
