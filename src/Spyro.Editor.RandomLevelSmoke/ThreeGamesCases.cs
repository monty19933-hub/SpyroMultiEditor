using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>All three games in every randomizer choice, and natural hills against built walls (2026-11-24), without a disc:
/// Year of the Dragon's kinds of level (made, each its own; picked among; all three games' kinds each as likely), "all three
/// games" looks each as likely (made-up Spyro 2 and Year of the Dragon looks), a Random Game's levels dealt fairly over the
/// games with no look twice (<see cref="RandomGameDeal"/>), and the natural-slope rule (<see cref="TextureNature"/>): no
/// natural landform drawn with a built texture, a castle's hills rock and ground, levels in looks it does not touch made as
/// before.</summary>
internal static class ThreeGamesCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        OpeningCases.Test(check);
        Kinds(catalog, check);
        Shares(check);
        Deal(catalog, check);
        SourceRhythm(check);
        SavedCampaignSourceOrder(check);
        RerollPreservesDeal(check);
        Natural(catalog, check);
    }

    private static void Kinds(LevelCatalog catalog, Action<bool, string> check)
    {
        check(LevelKinds.Yotd.SequenceEqual([LevelStyle.Mountain, LevelStyle.Swamp, LevelStyle.Ruins]) && LevelKinds.Yotd.All(k => LevelKinds.GameOf(k) == SceneryGame.YearOfTheDragon && LevelKinds.HasOwnRules(k) && !LevelKinds.IsSpyro2(k)),
            "three games' kinds: Year of the Dragon has kinds of its own (a mountain, a swamp, ruins)");
        check(LevelKinds.Base(LevelStyle.Mountain) == LevelStyle.Canyon && LevelKinds.Base(LevelStyle.Swamp) == LevelStyle.Valley && LevelKinds.Base(LevelStyle.Ruins) == LevelStyle.Castle
            && LevelKinds.Yotd.All(k => LevelKinds.Layouts(k) is { Count: > 0 } && LevelKinds.RouteShares(k).Sum(s => s.Weight) > 0 && LevelKinds.YotdLevels(k).Count >= 3),
            "three games' kinds: each Year of the Dragon kind is built like a Spyro the Dragon kind, with its own layouts, ways and measured levels");
        check(LevelKinds.Surprises.Contains(LookGames.YearOfTheDragon) && LevelKinds.Surprises.Contains(LookGames.AllGames) && LevelKinds.Surprises.Take(3).SequenceEqual([null, LookGames.Spyro2, LookGames.BothGames]),
            "three games' kinds: Year of the Dragon's and all three games' kinds can be left to the seed (the first choices where they were)");
        // Made, each its own: a mountain climbs higher than a canyon, a swamp is wet, ruins are walled yards on the ground.
        List<RandomLevelResult> Make(LevelStyle style) =>
            [.. new long[] { 3, 7, 11 }.Select(seed => RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Small }, catalog, compile: false))];
        var mountain = Make(LevelStyle.Mountain); var canyon = Make(LevelStyle.Canyon); var swamp = Make(LevelStyle.Swamp); var ruins = Make(LevelStyle.Ruins);
        static double Median(IEnumerable<double> v) { var s = v.Order().ToList(); return s[s.Count / 2]; }
        check(mountain.All(r => r.Report.Style == LevelStyle.Mountain && r.Report.Summary.Contains("a mountain climbed in terraces", StringComparison.Ordinal))
            && Median(mountain.Select(r => (double)r.Report.HeightSpan)) > Median(canyon.Select(r => (double)r.Report.HeightSpan)),
            $"three games' kinds: a mountain climbs higher than a canyon (height spans {string.Join("/", mountain.Select(r => r.Report.HeightSpan))} against {string.Join("/", canyon.Select(r => r.Report.HeightSpan))})");
        // (The water within the play floor's bounds, as the games' levels' water is measured within their collision.)
        double Wet(RandomLevelResult r)
        {
            double water = 0, floor = 0;
            var played = Enumerable.Range(0, Math.Min(r.PlayFloor.Count, r.Scene.Surfaces.Count)).Where(k => r.PlayFloor[k]).SelectMany(k => r.Scene.Surfaces[k].Vertices).ToList();
            float x0 = played.Min(v => v.X), x1 = played.Max(v => v.X), y0 = played.Min(v => v.Y), y1 = played.Max(v => v.Y);
            for (int k = 0; k < r.Faces.Count && k < r.Scene.Surfaces.Count; k++)
            {
                if (r.Faces[k].Wall) continue;
                var v = r.Scene.Surfaces[k].Vertices;
                float cx = v.Average(p => p.X), cy = v.Average(p => p.Y);
                if (cx < x0 || cx > x1 || cy < y0 || cy > y1) continue;
                double a = Spyro.Editor.Core.Generation.SceneryCutter.Area(v);
                if (r.Faces[k].Role is SurfaceRole.Water or SurfaceRole.Goo or SurfaceRole.Lava) water += a; else if (k < r.PlayFloor.Count && r.PlayFloor[k]) floor += a;
            }
            return water / Math.Max(1, water + floor);
        }
        check(swamp.All(r => r.Report.Style == LevelStyle.Swamp && r.Report.Summary.Contains("a swamp", StringComparison.Ordinal)) && Median(swamp.Select(Wet)) is >= 0.11 and <= 0.5 && Median(swamp.Select(Wet)) > Median(canyon.Select(Wet)),
            $"three games' kinds: a swamp is laced with water (water {string.Join("/", swamp.Select(r => Wet(r).ToString("P0")))} of its floor)");
        // (Its rooms' floors the ground; a paved way across them is its paving.)
        check(ruins.All(r => r.Report.Style == LevelStyle.Ruins && r.Report.Summary.Contains("the ruins of an old town", StringComparison.Ordinal)
                && r.Faces.Any(f => f.Wall && f.Role == SurfaceRole.Brick) && r.Faces.Count(f => f.Zone == "room" && !f.Wall && f.Role == SurfaceRole.Ground) > r.Faces.Count(f => f.Zone == "room" && !f.Wall && f.Role == SurfaceRole.Paving)),
            "three games' kinds: ruins are walled yards whose floors are the ground (sand), not a castle's paving");
        // Left to the seed: one game's kinds, or all three games', each game as likely as the others.
        var all = Enumerable.Range(1, 900).Select(s => RandomLevelGenerator.KindAndLook(new RandomLevelOptions { Seed = s, Kinds = LookGames.AllGames }, null).Kind).ToList();
        var yotd = Enumerable.Range(1, 300).Select(s => RandomLevelGenerator.KindAndLook(new RandomLevelOptions { Seed = s, Kinds = LookGames.YearOfTheDragon }, null).Kind).ToList();
        string Shares(IEnumerable<LevelStyle> kinds) => string.Join(", ", kinds.GroupBy(LevelKinds.GameOf).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));
        check(new[] { SceneryGame.SpyroTheDragon, SceneryGame.Spyro2, SceneryGame.YearOfTheDragon }.All(g => all.Count(k => LevelKinds.GameOf(k) == g) is >= 252 and <= 351),
            $"three games' kinds: all three games' kinds, each game a third ({Shares(all)} of 900)");
        check(yotd.All(LevelKinds.IsYotd) && LevelKinds.Yotd.All(k => yotd.Count(x => x == k) >= 75), $"three games' kinds: Year of the Dragon's kinds only, each of its three ({Shares(yotd)})");
        var both = Enumerable.Range(1, 60).Select(s => RandomLevelGenerator.KindAndLook(new RandomLevelOptions { Seed = s, Kinds = LookGames.BothGames }, null).Kind).ToList();
        check(both.All(k => !LevelKinds.IsYotd(k)), "three games' kinds: both games' kinds stay Spyro the Dragon's and Spyro 2's");
    }

    /// <summary>Made-up looks of Spyro 2's and Year of the Dragon's levels (their measured names, pictures that need not
    /// exist): enough of each game for a game's deal.</summary>
    internal static RandomLevelLooks MadeUpLooks(int perGame = 6)
    {
        static ColorRgba C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        static Spyro2LookTexture T(int id, ColorRgba avg, int floor = 0, int wall = 0) => new(id, avg, [.. Enumerable.Range(0, 6).Select(k => C(60 + 20 * k, 60 + 20 * k, 60 + 20 * k))], floor, wall, 0, 0, 0, 0, false);
        LevelTheme Make(int index, string name, bool yotd)
        {
            List<Spyro2LookTexture> textures = [T(3, C(80 + index * 7, 140, 70), floor: 500_000), T(5, C(170, 150, 120), floor: 200_000), T(12, C(150, 140, 130), wall: 240_000), T(14, C(120, 110, 100), wall: 90_000)];
            var level = new Spyro2LookLevel(index, name, 90 + index, Spyro2Looks.RolesOf(textures)!, textures, C(50, 140, 250), C(60, 100, 230), C(140, 170, 240), C(100, 120, 160), SurfaceRole.Water);
            return yotd ? RandomLevelLooks.YotdTheme(level, id => $"made-up-{index}-{id}.png", null) : RandomLevelLooks.Theme(level, id => $"made-up-{index}-{id}.png", null);
        }
        string[] s2 = ["Glimmer", "Idol Springs", "Colossus", "Hurricos", "Skelos Badlands", "Crystal Glacier", "Zephyr", "Scorch", "Cloud Temples"];
        string[] s3 = ["Sunny Villa", "Sheila's Alp", "Spooky Swamp", "Desert Ruins", "Icy Peak", "Lost Fleet", "Haunted Tomb", "Bamboo Terrace", "Cloud Spires"];
        return new([.. s2.Take(perGame).Select((n, i) => Make(i + 1, n, false))], [.. s3.Take(perGame).Select((n, i) => Make(i + 1, n, true))]);
    }

    private static void Shares(Action<bool, string> check)
    {
        var looks = MadeUpLooks();
        var all = Enumerable.Range(1, 900).Select(s => RandomLevelGenerator.KindAndLook(new RandomLevelOptions { Seed = s, Looks = LookGames.AllGames }, looks).Look.Game).ToList();
        check(new[] { SceneryGame.SpyroTheDragon, SceneryGame.Spyro2, SceneryGame.YearOfTheDragon }.All(g => all.Count(x => x == g) is >= 252 and <= 351),
            $"three games' looks: all three games' looks, each game a third ({string.Join(", ", all.GroupBy(g => g).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"))} of 900)");
        var plain = Enumerable.Range(1, 100).Select(s => RandomLevelGenerator.KindAndLook(new RandomLevelOptions { Seed = s }, looks).Look).ToList();
        check(plain.All(t => t.Game == SceneryGame.SpyroTheDragon), "three games' looks: Spyro the Dragon's looks (as before) stay its own");
    }

    private static void Deal(LevelCatalog catalog, Action<bool, string> check)
    {
        var looks = MadeUpLooks();
        // A Spyro 2 game's eighteen levels, as its tab's Random Game asks for them.
        IReadOnlyList<(int, RandomLevelOptions)> Levels(RandomGameOptions o) =>
            [.. Spyro2Levels.All.Where(l => l.Kind == Spyro2LevelKind.Level).Select(l => (l.Index, RandomGamePlanner.Spyro2LevelOptions(o, l.Index)))];
        bool fair = true, distinct = true, kindsFair = true, kindsSpread = true, same = true;
        var lookGames = new Dictionary<SceneryGame, int>();
        for (long seed = 1; seed <= 120; seed++)
        {
            var o = new RandomGameOptions { Seed = seed, Looks = LookGames.AllGames, Kinds = LookGames.AllGames };
            var dealt = RandomGameDeal.Deal(o, Levels(o), looks);
            var picked = dealt.Select(d => RandomLevelGenerator.KindAndLook(d.Options, looks)).ToList();
            foreach (var g in picked.GroupBy(p => p.Look.Game)) lookGames[g.Key] = lookGames.GetValueOrDefault(g.Key) + g.Count();
            fair &= picked.GroupBy(p => p.Look.Game).Count() == 3 && picked.GroupBy(p => p.Look.Game).All(g => g.Count() == 6);
            distinct &= picked.Select(p => p.Look.Key).Distinct().Count() == picked.Count;
            kindsFair &= picked.GroupBy(p => LevelKinds.GameOf(p.Kind)).All(g => g.Count() == 6);
            // No kind twice in a game before each of its game's kinds has come once.
            kindsSpread &= picked.GroupBy(p => LevelKinds.GameOf(p.Kind)).All(g => g.Select(p => p.Kind).Distinct().Count() == Math.Min(g.Count(), LevelKinds.Of(g.Key).Count));
            same &= RandomGameDeal.Deal(o, Levels(o), looks).Select(d => d.Options).SequenceEqual(dealt.Select(d => d.Options)) && dealt.All(d => d.SongGame == looks.Find(d.Options.Theme)!.Game);
        }
        check(fair, $"Random Game deal: all three games' looks, six levels each in a game of eighteen ({string.Join(", ", lookGames.OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Value}"))} over 120 games)");
        check(distinct, "Random Game deal: no look twice in a game");
        check(kindsFair && kindsSpread, "Random Game deal: all three games' kinds, six levels each, no kind twice before its game's others");
        check(same, "Random Game deal: the same seed and choices deal the same game; each level's song from its look's game");
        // One game's looks: spread over all of them, none more than once more than another.
        CampaignLookCases.Run(looks, check, 24);
        var y = RandomGameDeal.Deal(new RandomGameOptions { Seed = 5, Looks = LookGames.YearOfTheDragon }, Levels(new RandomGameOptions { Seed = 5 }), looks).Select(d => d.Options.Theme!).ToList();
        check(y.All(RandomLevelLooks.IsYotdKey) && y.GroupBy(t => t).Max(g => g.Count()) - y.GroupBy(t => t).Min(g => g.Count()) <= 1 && y.Distinct().Count() == looks.Yotd.Count,
            $"Random Game deal: Year of the Dragon's looks, each as often as the others ({string.Join(", ", y.GroupBy(t => t).Select(g => $"{g.Key} {g.Count()}"))})");
        // As before: Spyro the Dragon's kinds and looks are each level's own seed's; a homeworld keeps its seed's kind; a
        // look asked for by name stays.
        var asBefore = new RandomGameOptions { Seed = 9 };
        check(RandomGameDeal.Deal(asBefore, Levels(asBefore), looks).Select(d => d.Options with { Layout = null }).SequenceEqual(Levels(asBefore).Select(l => l.Item2)),
            "Random Game deal: default kinds and looks still come from each level's own seed");
        var s1 = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4, Kinds = LookGames.AllGames, Looks = LookGames.BothGames, Levels = [10, 11, 12, 13] });
        var s1Dealt = RandomGameDeal.Deal(s1.Options, [.. s1.Levels.Select(l => (l.LevelId, l.Level))], looks);
        check(s1Dealt.First(d => d.Place == 10).Options.Style == null && s1Dealt.Where(d => d.Place != 10).All(d => d.Options.Style != null)
            && s1Dealt.All(d => d.Options.Theme is { } t && !RandomLevelLooks.IsYotdKey(t)),
            "Random Game deal: a homeworld keeps its own seed's kind; both games' looks never Year of the Dragon's");

        var valleys = Enumerable.Range(1, 6).Select(i => (i, new RandomLevelOptions { Style = LevelStyle.Valley, Seed = i })).ToList();
        var campaign = RandomGameDeal.Deal(asBefore, valleys, looks);
        var shapes = campaign.Select(l => l.Options.Layout).ToList();
        check(shapes.Count(s => s is "field" or "arena" or "hub" or "courts") == 2
            && shapes.Count(s => s is "journey" or "loop" or "gorge" or "web") == 2
            && shapes.Count(s => s is "climb" or "terraces" or "plateaus") == 2,
            "Random Game deal: a campaign of six valleys has open areas, connected routes and climbs");
        check(shapes[0] is "field" or "arena" or "hub" or "courts" && shapes.Distinct().Count() == 6,
            "Random Game deal: the first level opens up and the three layout families each offer different shapes");

        static int Family(string? layout) => layout switch
        {
            "field" or "arena" or "hub" or "courts" => 0,
            "journey" or "loop" or "gorge" or "web" => 1,
            "climb" or "terraces" or "plateaus" => 2,
            _ => throw new InvalidOperationException($"Unexpected campaign layout {layout}."),
        };
        var rhythms = Enumerable.Range(1, 48).Select(seed =>
            RandomGameDeal.Deal(asBefore with { Seed = seed }, valleys, looks)
                .Select(l => Family(l.Options.Layout)).ToArray()).ToArray();
        int rhythmCount = rhythms.Select(rhythm => string.Join(",", rhythm)).Distinct().Count();
        check(rhythms.All(rhythm => rhythm[0] == 0 && rhythm[2] != rhythm[3]
                && !rhythm.Take(3).SequenceEqual(rhythm.Skip(3))) && rhythmCount >= 4,
            $"Random Game deal: the opening stays open and neighbouring stretches change their layout order ({rhythmCount} rhythms in 48 seeds)");
        check(campaign.SequenceEqual(RandomGameDeal.Deal(asBefore, [.. valleys.AsEnumerable().Reverse()], looks)),
            "Random Game deal: layout allocation is independent of the selected levels' input order");
        // Caverns can use three open shapes and three connected shapes. Courts
        // and loops belong to the families too, so a campaign can have to skip one.
        var caverns = Enumerable.Range(1, 9).Select(i =>
            (i, new RandomLevelOptions { Style = LevelStyle.Caverns, Seed = i })).ToList();
        bool freshCompatibleLayouts = Enumerable.Range(1, 48).All(seed =>
        {
            var layouts = RandomGameDeal.Deal(asBefore with { Seed = seed }, caverns, looks)
                .Select(l => l.Options.Layout).ToArray();
            return layouts.Chunk(3).All(group => group.Select(Family).Distinct().Count() == 3)
                && layouts.Where(layout => Family(layout) == 2).All(layout => layout == "plateaus")
                && layouts.Where(layout => Family(layout) == 0).Distinct().Count() == 3
                && layouts.Where(layout => Family(layout) == 1).Distinct().Count() == 3;
        });
        check(freshCompatibleLayouts, "Random Game deal: a fallback uses all compatible cavern shapes before repeating one");

        var constrained = new[] { LevelStyle.Lagoon, LevelStyle.Mountain, LevelStyle.Swamp,
            LevelStyle.Mountain, LevelStyle.Lagoon, LevelStyle.Swamp }
            .Select((style, i) => (i, new RandomLevelOptions { Style = style, Seed = i + 1 })).ToList();
        static bool UsesThreeFamilies(IEnumerable<string?> layouts) => layouts.Chunk(3).All(group =>
            group.Count(layout => layout == "arena") == 1
            && group.Count(layout => layout is "climb" or "terraces") == 1
            && group.Count(layout => layout is "journey" or "gorge" or "web" or "loop") == 1);

        var pacedTerrain = Enumerable.Range(1, 48).All(seed =>
            UsesThreeFamilies(RandomGameDeal.Deal(asBefore with { Seed = seed }, constrained, looks).Select(l => l.Options.Layout)));
        check(pacedTerrain, "Random Game deal: every three mixed levels use a clearing, a climb and a connected route when the terrain allows");

        var reports = RandomGameDeal.Deal(asBefore, constrained, looks).Select(l =>
            RandomLevelGenerator.Generate(l.Options with { Size = LevelSize.Small }, catalog, compile: false).Report).ToArray();
        check(UsesThreeFamilies(reports.Select(r => r.Layout))
            && reports.All(r => r.RequiredFloors > 0 && r.Unreached == 0 && r.NoWayBack == 0),
            $"Random Game deal: built layouts {string.Join(", ", reports.Select(r => r.Layout))} have reachable floors and a way back");

        var withLocks = valleys.Select(l => l.i switch
        {
            1 => (l.i, l.Item2 with { Layout = "gorge" }),
            2 => (l.i, l.Item2 with { Doorways = 5 }),
            _ => l,
        }).ToList();
        var locked = RandomGameDeal.Deal(asBefore, withLocks, looks);
        check(locked[0].Options.Layout == "gorge" && locked[1].Options.Layout == null
            && RandomGameDeal.Deal(asBefore, [valleys[0]], looks)[0].Options.Layout == null,
            "Random Game deal: a chosen layout, a homeworld and a lone level keep their existing layout rules");
        var first = Levels(asBefore);
        var turn = asBefore with { Turns = new Dictionary<int, int> { [first[0].Item1] = 1 } };
        check(RandomGameDeal.Deal(asBefore, first, looks).Skip(1).SequenceEqual(RandomGameDeal.Deal(turn, Levels(turn), looks).Skip(1)),
            "Random Game deal: remaking one place does not change any other place's layout");
    }

    private static (string Name, Func<RandomGameOptions, (int Place, RandomLevelOptions Options)[]> Levels)[] CampaignLevels() =>
    [
        ("Spyro the Dragon", o => [.. RandomGamePlanner.Make(o).Levels.Select(l => (l.LevelId, l.Level))]),
        ("Spyro 2", o => [.. Spyro2Levels.All.Where(l => l.Kind is Spyro2LevelKind.Homeworld or Spyro2LevelKind.Level)
            .Select(l => (l.Index, RandomGamePlanner.Spyro2LevelOptions(o, l.Index)))]),
        ("Year of the Dragon", o => [.. YearOfTheDragonLevels.All.Where(l => l.Kind is YearOfTheDragonLevelKind.Homeworld or YearOfTheDragonLevelKind.Level)
            .Select(l => (l.Index, YotdRandomGame.GroundOptions(o, l.Index)))]),
    ];

    private static void SourceRhythm(Action<bool, string> check)
    {
        var looks = MadeUpLooks();
        var hosts = CampaignLevels();
        foreach (var (name, levels) in hosts)
        {
            bool paced = true;
            foreach (var choice in new[] { LookGames.BothGames, LookGames.Mixed, LookGames.AllGames, LookGames.MixedAll })
            {
                int games = LevelKinds.GamesOf(choice).Count;
                bool Shares(IEnumerable<SceneryGame> values) => values.Chunk(games)
                    .All(group => group.Distinct().Count() == group.Length);
                for (long seed = 1; seed <= 24; seed++)
                {
                    var campaign = new RandomGameOptions { Seed = seed, Looks = choice, Kinds = choice };
                    var places = levels(campaign);
                    var openKinds = places.Where(p => p.Options.Style == null && p.Options.Doorways == 0).Select(p => p.Place).ToHashSet();
                    var dealt = RandomGameDeal.Deal(campaign, places, looks);
                    paced &= Shares(dealt.Select(d => looks.Find(d.Options.Theme)!.Game))
                        && Shares(dealt.Where(d => openKinds.Contains(d.Place)).Select(d => LevelKinds.GameOf(d.Options.Style!.Value)));
                }
            }
            check(paced, $"Random Game deal: {name} rotates through selected source games early and throughout the campaign");
        }
    }

    private static void SavedCampaignSourceOrder(Action<bool, string> check)
    {
        const string oldRecord = """
            {"schema":1,"seed":11,"looks":"mixedAll","kinds":"allGames","levels":[1,2,3]}
            """;
        var options = new RandomGameOptions { Seed = 11, Looks = LookGames.MixedAll, Kinds = LookGames.AllGames };
        check(RandomGameRecord.FromJson(oldRecord)?.Options() is { SpreadSourceGames: false, MatchCampaignLooks: false }
            && YotdRandomGameRecord.FromJson(oldRecord)?.Options().Game is { SpreadSourceGames: false, MatchCampaignLooks: false },
            "Random Game deal: earlier saves use their original shuffled source order");
        check(new[] { "spyro1", "spyro2" }.All(host => RandomGameRecord.FromJson(RandomGameRecord.From(options, host).ToJson())
                ?.Options() is { SpreadSourceGames: true, MatchCampaignLooks: true })
            && YotdRandomGameRecord.FromJson(YotdRandomGameRecord.From(new YotdRandomGameOptions { Game = options }).ToJson())
                ?.Options().Game is { SpreadSourceGames: true, MatchCampaignLooks: true },
            "Random Game deal: all three editors save the campaign source order for future remakes");
    }

    private static void RerollPreservesDeal(Action<bool, string> check)
    {
        var hosts = CampaignLevels();
        var looks = MadeUpLooks();
        foreach (var (name, levels) in hosts)
        {
            string? mismatch = null;
            foreach (var lookGames in new[] { LookGames.AllGames, LookGames.MixedAll })
            for (int seed = 1; seed <= 24 && mismatch is null; seed++)
            {
                var game = new RandomGameOptions { Seed = seed, Looks = lookGames };
                var original = RandomGameDeal.Deal(game, levels(game), looks);
                foreach (int place in original.Take(3).Select(level => level.Place))
                {
                    var again = game with { Turns = new Dictionary<int, int> { [place] = 2 } };
                    var rerolled = RandomGameDeal.Deal(again, levels(again), looks);
                    if (!original.Zip(rerolled).All(pair => pair.First.Place == pair.Second.Place
                        && pair.First.Options.Theme == pair.Second.Options.Theme && pair.First.SongGame == pair.Second.SongGame
                        && (pair.First.Place == place ? pair.First.Options.Seed != pair.Second.Options.Seed
                            : (pair.First.Options.Seed, pair.First.Options.Style, pair.First.Options.Layout)
                            == (pair.Second.Options.Seed, pair.Second.Options.Style, pair.Second.Options.Layout))))
                    {
                        mismatch = $"seed {seed}, {lookGames}, rerolled place {place}";
                        break;
                    }
                }
            }
            check(mismatch is null, $"Random Game deal: {name} rerolls preserve assigned looks and music, and other places' layouts" +
                (mismatch is null ? "" : $" ({mismatch})"));
        }
    }

    /// <summary>The face check of a level made before the natural-hills rule and with it (null: the same faces at the same
    /// corners, and every face drawn otherwise a natural landform's or one of its job's folded together; else what differs).</summary>
    internal static string? SameButNatural(RandomLevelResult before, RandomLevelResult now)
    {
        var a = before.Scene.Surfaces; var b = now.Scene.Surfaces;
        if (a.Count != b.Count) return $"{a.Count} faces before, {b.Count} now";
        int changed = 0, unnatural = 0;
        for (int k = 0; k < a.Count; k++)
        {
            if (!a[k].Vertices.SequenceEqual(b[k].Vertices)) return $"face {k} moved";
            bool same = Equals(a[k].Material?.SourceWadEntry, b[k].Material?.SourceWadEntry) && Equals(a[k].Material?.TextureId, b[k].Material?.TextureId) && a[k].Material?.Image == b[k].Material?.Image;
            if (same) continue;
            changed++;
            bool natural = k < now.FaceTextures.Count && now.FaceTextures[k].Natural || k < now.Faces.Count && (now.Faces[k].Role is SurfaceRole.Ground or SurfaceRole.GroundAlt) && now.Faces[k].Zone != "room";
            if (!natural && !(k < before.Faces.Count && k < now.Faces.Count && before.Faces[k].Role == now.Faces[k].Role)) unnatural++;
        }
        return unnatural == 0 ? null : $"{unnatural} of {changed} faces drawn otherwise are not natural landforms'";
    }

    private static void Natural(LevelCatalog catalog, Action<bool, string> check)
    {
        // Looks whose own rock is built (Dark Hollow's stone blocks, Lofty Castle's bricks and arches, Haunted Towers'):
        // castles, temple towns, ruins and valleys with hills.
        var cases = new (LevelStyle Style, string Look, long Seed)[]
        {
            (LevelStyle.Castle, "loftycastle", 2), (LevelStyle.Castle, "hauntedtowers", 5), (LevelStyle.TempleTown, "townsquare", 3), (LevelStyle.Ruins, "dreamweavers", 4),
            (LevelStyle.Valley, "darkhollow", 6), (LevelStyle.Mountain, "darkpassage", 8), (LevelStyle.Castle, "artisans", 9),
        };
        double natural = 0, built = 0, builtBefore = 0, castleHills = 0;
        bool hillsNatural = true;
        foreach (var (style, look, seed) in cases)
        {
            var options = new RandomLevelOptions { Seed = seed, Style = style, Theme = look, Size = LevelSize.Small, Layout = "arena" };
            var r = RandomLevelGenerator.Generate(options, catalog, compile: false);
            TextureNature.RuleOff = true;
            RandomLevelResult before;
            try { before = RandomLevelGenerator.Generate(options, catalog, compile: false); }
            finally { TextureNature.RuleOff = false; }
            (double N, double B) Measure(RandomLevelResult x)
            {
                double n = 0, b = 0;
                for (int k = 0; k < x.FaceTextures.Count && k < x.Faces.Count; k++)
                {
                    var (texture, isNatural) = x.FaceTextures[k];
                    if (!isNatural || texture == null || !x.Faces[k].Wall && x.Faces[k].Zone == "rise") continue;
                    double a = Spyro.Editor.Core.Generation.SceneryCutter.Area(x.Scene.Surfaces[k].Vertices);
                    n += a;
                    if (TextureNature.IsBuilt(texture))
                    {
                        b += a;
                        if (x == r && b == a) Console.WriteLine($"natural mismatch {style} {look} {x.Faces[k].Zone} {x.Faces[k].Role} {texture} wall={x.Faces[k].Wall}");
                    }
                }
                return (n, b);
            }
            var (n1, b1) = Measure(r); var (_, b0) = Measure(before);
            natural += n1; built += b1; builtBefore += b0;
            if (LevelKinds.Base(style) == LevelStyle.Castle)
            {
                var hills = r.Faces.Where(f => f.Zone is "mound" or "mound top" or "terrace" or "summit" or "dell" or "islet").ToList();
                castleHills += hills.Count;
                hillsNatural &= hills.All(f => f.Wall ? f.Role is not (SurfaceRole.Brick or SurfaceRole.Roof) : f.Role is not (SurfaceRole.Paving or SurfaceRole.Brick));
            }
        }
        check(natural > 0 && built == 0 && builtBefore > 0,
            $"natural hills: no natural landform (bank, cliff, hill, mound, hollow) drawn with a built texture ({built:0} of {natural:0}; {builtBefore:0} before the rule)");
        check(castleHills > 0 && hillsNatural, $"natural hills: a castle's, a temple town's and ruins' hills and mounds are rock and ground, not their walls' stonework or paving ({castleHills} faces)");
        // A look the rule does not touch: the same level as before it.
        foreach (var (style, look, seed) in new (LevelStyle, string, long)[] { (LevelStyle.Valley, "artisans", 3), (LevelStyle.Islands, "twilightharbor", 4), (LevelStyle.Canyon, "drycanyon", 5) })
        {
            var options = new RandomLevelOptions { Seed = seed, Style = style, Theme = look, Size = LevelSize.Small };
            // (As made before 2026-11-28 too: TrueSpyro's lower land, start and clumps move faces; TrueSpyroCases checks those.
            // And before 2026-11-29: the role rule gives Artisans' castle walls another texture; TextureRoleCases checks it.)
            string now;
            TrueSpyro.Off = true; TextureRoles.RuleOff = true;
            try { now = RandomLevelGenerator.Generate(options, catalog, compile: false).Scene.Fingerprint(); }
            finally { TrueSpyro.Off = false; TextureRoles.RuleOff = false; }
            TextureNature.RuleOff = true;
            try { check(RandomLevelGenerator.Generate(options, catalog, compile: false).Scene.Fingerprint() == now, $"natural hills: {style} {seed} in {look}'s look (its rock natural) is the level it was before the rule"); }
            finally { TextureNature.RuleOff = false; }
        }
        check(!TextureNature.IsBuilt(LevelThemes.Artisans.Textures[SurfaceRole.Cliff]) && TextureNature.IsBuilt(LevelThemes.LoftyCastle.Textures[SurfaceRole.Cliff])
            && TextureNature.IsBuilt(LevelThemes.LoftyCastle.Textures[SurfaceRole.Brick]) && !TextureNature.IsBuilt(LevelThemes.Artisans.Textures[SurfaceRole.Water]),
            "natural hills: the reviewed table (Artisans' rock natural; Lofty Castle's rock and walls built; liquids not)");
        var dark = TextureNature.WithNatural(LevelThemes.DarkHollow);
        check(TextureNature.NaturalFor(LevelThemes.DarkHollow, SurfaceRole.Cliff) == SurfaceRole.NaturalRock && !TextureNature.IsBuilt(dark.Textures[SurfaceRole.NaturalRock])
            && TextureNature.NaturalFor(LevelThemes.LoftyCastle, SurfaceRole.Cliff) == SurfaceRole.Rock && TextureNature.NaturalFor(LevelThemes.Artisans, SurfaceRole.Cliff) == SurfaceRole.Cliff,
            "natural hills: a built rock takes the look's own natural rock (Lofty Castle's), else the Spyro the Dragon look's nearest natural one (Dark Hollow)");
    }
}
