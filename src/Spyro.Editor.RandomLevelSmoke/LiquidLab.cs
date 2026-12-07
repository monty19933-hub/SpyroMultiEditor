using System.Collections.Concurrent;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The liquid study (2026-11-24, the owner: "If its water, it should be only a water type, same with swamp, lava,
/// etc."): <c>--liquid-rate &lt;repo&gt; &lt;out.tsv&gt; &lt;tab&gt; &lt;seeds&gt; [looks]</c>. Random levels of every kind as a tab makes
/// them: <c>s1</c> (Spyro the Dragon; RANDOM_DISC: the original disc's spare texture slots for the other games' pictures),
/// <c>s2:&lt;level&gt;</c> (Random Level Here in a Spyro 2 level, compiled; RANDOM_SPYRO2_DISC, RANDOM_DISC for Spyro the
/// Dragon's pictures) or <c>yotd:&lt;level&gt;</c> (in a Year of the Dragon level, compiled; RANDOM_YOTD_DISC). Of their liquid
/// faces (water, lava, ooze), by area: the share drawn with a texture that is no liquid (<see cref="TextureNature.LiquidOf(ThemeTexture?)"/>,
/// the hosted level's own measured liquids), and with a liquid of another kind; of a liquid's banks and beds (walls down
/// to it, a lake's floor) the share drawn with a built texture (Spyro the Dragon's tab). LIQUID_RULE=off: as test build 21
/// made them (<see cref="TextureNature.LiquidRuleOff"/>).</summary>
internal static class LiquidLab
{
    public static int Rate(string repo, string output, string tab, int seeds, string? looksChoice)
    {
        var catalog = LevelCatalog.Load(repo);
        var source = RandomLevelCases.LookSource();
        var scenery = RandomLevelCases.Scenery();
        var looks = RandomLevelCases.Looks();
        LookGames? games = looksChoice is null or "-" or "each" ? null : Enum.Parse<LookGames>(looksChoice);
        bool off = Environment.GetEnvironmentVariable("LIQUID_RULE") == "off";
        string? s1Disc = Environment.GetEnvironmentVariable("RANDOM_DISC") is { Length: > 0 } d ? d : null;
        PictureCarriers? carriers = tab == "s1" && s1Disc != null
            ? new([.. Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(new Spyro.Editor.Core.Universal.UniversalSourceLibrary(s1Disc, catalog), catalog, catalog.Levels.Select(l => l.Key), s1Disc).Select(c => (c.Wad, c.Id))],
                Path.Combine(Path.GetTempPath(), "liquid-rate-pictures"))
            : null;
        // A hosted tab: the level, its liquid grounds, and how its ground is compiled (as the app does).
        Spyro2Disc? s2 = null; Spyro2Level? s2Level = null; YearOfTheDragonDisc? y3 = null; YearOfTheDragonLevel? y3Level = null;
        IReadOnlyList<Spyro2Ground>? grounds = null;
        if (tab.StartsWith("s2:", StringComparison.Ordinal))
        {
            s2 = new Spyro2Disc(Environment.GetEnvironmentVariable("RANDOM_SPYRO2_DISC") ?? throw new InvalidOperationException("RANDOM_SPYRO2_DISC: the Spyro 2 disc."));
            Spyro2Levels.Read(s2);
            s2Level = Spyro2Levels.Find(tab[3..]);
            grounds = Spyro2TerrainMap.Read(s2, s2Level).Grounds;
        }
        else if (tab.StartsWith("yotd:", StringComparison.Ordinal))
        {
            y3 = new YearOfTheDragonDisc(Environment.GetEnvironmentVariable("RANDOM_YOTD_DISC") ?? throw new InvalidOperationException("RANDOM_YOTD_DISC: the Year of the Dragon disc."));
            YearOfTheDragonLevels.Read(y3);
            y3Level = YearOfTheDragonLevels.Find(tab[5..]);
            var entry = YearOfTheDragonLevels.ReadEntry(y3, y3Level);
            grounds = YearOfTheDragonTerrainCompiler.Grounds(y3Level, entry, YearOfTheDragonTerrainCompiler.Terrain(y3Level, entry));
        }
        RandomLevelOptions Shape(RandomLevelOptions o)
        {
            if (grounds == null) return o;
            bool swim = grounds.Contains(Spyro2Ground.Water), sink = grounds.Contains(Spyro2Ground.Sink) || grounds.Contains(Spyro2Ground.DeadlySink), hot = grounds.Contains(Spyro2Ground.Hot);
            if (!swim && !sink && !hot) o = o with { Hazards = false, Rivers = false, Liquid = o.Liquid ?? SurfaceRole.Water };
            else if (!swim && !sink) o = o with { Liquid = SurfaceRole.Lava };
            else if (o.Liquid == null) o = o with { Liquid = swim ? SurfaceRole.Water : SurfaceRole.Goo };
            else if (o.Liquid == SurfaceRole.Lava && !hot || o.Liquid == SurfaceRole.Goo && !sink) o = o with { Liquid = SurfaceRole.Water };
            if (!swim) o = o with { Swimming = false };
            return s2Level != null ? o with { ForGame = SceneryGame.Spyro2, HostLevel = s2Level.Name, Doorways = Spyro2Homeworlds.Places(s2Level) }
                : YearOfTheDragonTerrainCompiler.ForPlayer(o, y3Level!) with { ForGame = SceneryGame.Spyro2, SceneryHome = SceneryGame.YearOfTheDragon, HostLevel = null, Doorways = YearOfTheDragonHomeworlds.Places(y3Level!) };
        }
        var rows = new List<string> { "tab\tkind\tseed\tlook\tlook game\tliquid\tnot liquid\twrong kind\tbanks\tbuilt banks\tliquid faces\tnot liquid faces\twrong kind faces\tnotes" };
        double liquid = 0, solid = 0, wrong = 0, banks = 0, builtBanks = 0; int faces = 0, solidFaces = 0, wrongFaces = 0;
        int levels = 0, levelsBad = 0;
        var why = new ConcurrentDictionary<string, double>();
        var byKind = new SortedDictionary<string, (double Liquid, double Solid, double Wrong)>();
        // A hosted level's compile is slow and reads the disc: one at a time; Spyro the Dragon's tab in parallel.
        var options = new ParallelOptions { MaxDegreeOfParallelism = tab == "s1" ? Environment.ProcessorCount : 2 };
        // [looks] "each": every look of the three games in turn, in kinds with water, lava and ooze (each seed another
        // liquid, so every look's three are drawn); else the look the seed picks from those games.
        bool each = looksChoice == "each";
        var eachLooks = each ? (looks ?? RandomLevelLooks.Spyro1Only).AllThree : [];
        var styles = each ? [LevelStyle.Valley, LevelStyle.Islands, LevelStyle.Castle, LevelStyle.Swamp, LevelStyle.Badlands, LevelStyle.Ruins] : Enum.GetValues<LevelStyle>();
        // (LIQUID_STYLES=Ruins,Castle: only those kinds.)
        if (Environment.GetEnvironmentVariable("LIQUID_STYLES") is { Length: > 0 } only) styles = [.. only.Split(',').Select(Enum.Parse<LevelStyle>)];
        foreach (var style in styles)
        {
            var bag = new ConcurrentBag<(long Seed, string Row, double L, double S, double W, double B, double BB, bool Bad, int N, int NS, int NW)>();
            int runs = each ? seeds * eachLooks.Count : seeds;
            Parallel.For(1, runs + 1, options, run =>
            {
                TextureNature.LiquidRuleOff = off;
                long seed = each ? 1 + (run - 1) % seeds : run;
                try
                {
                    var o = RandomLevelCases.TextureAndPathChoices(new RandomLevelOptions
                    {
                        Seed = seed, Style = style, Size = LevelSize.Medium, Looks = games, Kinds = null, SceneryFrom = RandomLevelCases.SceneryFromEnvironment(),
                        ForGame = tab == "s1" ? SceneryGame.SpyroTheDragon : SceneryGame.Spyro2,
                    });
                    if (each)
                        o = o with { Theme = eachLooks[(run - 1) / seeds].Key, Hazards = true, Rivers = style is not LevelStyle.Islands, Liquid = (seed % 3) switch { 1 => SurfaceRole.Water, 2 => SurfaceRole.Lava, _ => SurfaceRole.Goo } };
                    o = Shape(o);
                    var r = RandomLevelGenerator.Generate(o, catalog, carriers, compile: false, source: source, scenery: scenery, looks: looks);
                    if (Environment.GetEnvironmentVariable("LIQUID_DEBUG") == "1")
                        Console.WriteLine($"{style} {seed}: liquid asked {o.Liquid} swim {o.Swimming} hazards {o.Hazards}; faces " + string.Join(", ", r.FaceLiquids.Where(f => f.Wanted != null).GroupBy(f => f.Wanted).Select(g => $"{g.Key} {g.Count()}"))
                            + "; kinds " + string.Join(", ", r.Scene.Surfaces.Where(f => f.Kind != null).GroupBy(f => f.Kind).Select(g => $"{g.Key} {g.Count()}")));
                    // Each liquid face: what it is, what its texture is (hosted: what the compile gave it).
                    var shown = new Dictionary<int, SurfaceRole?>();
                    string note = "";
                    if (s2 != null)
                    {
                        var c = Spyro2TerrainCompiler.Compile(s2, s2Level!, r.Scene, new Spyro2TerrainCompileOptions
                        {
                            MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = Spyro2WaterRule.Swim, Name = "liquid study",
                            MaterialPicture = Spyro2TerrainCompiler.Pictures(s1Disc),
                            Doorways = r.Doorways.Count > 0 ? Spyro2Homeworlds.PlacesFor(r, Spyro2Homeworlds.Places(s2Level!)) : null,
                        });
                        foreach (var l in c.Report.Liquids) shown[l.Face] = l.Brought ? (l.Face < r.FaceLiquids.Count ? r.FaceLiquids[l.Face].Shown : null) : l.Shown;
                        note = string.Join(" | ", c.Report.Notes.Where(n => n.Contains("look like its", StringComparison.Ordinal) || Environment.GetEnvironmentVariable("LIQUID_NOTES") == "1"));
                    }
                    else if (y3 != null)
                    {
                        var c = YearOfTheDragonTerrainCompiler.Compile(y3, y3Level!, r.Scene, new YotdTerrainCompileOptions
                        {
                            MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = seed, Name = "liquid study", Doorways = YearOfTheDragonSubDoorways.Places(y3Level!, r),
                        });
                        foreach (var l in c.Report.Liquids) shown[l.Face] = l.Shown;
                        note = string.Join(" | ", c.Report.Notes.Where(n => n.Contains("look like its", StringComparison.Ordinal)));
                    }
                    double l0 = 0, s0 = 0, w0 = 0; int n0 = 0, ns0 = 0, nw0 = 0;
                    var liquidCorners = new HashSet<(float, float, float)>();
                    for (int k = 0; k < r.FaceLiquids.Count && k < r.Scene.Surfaces.Count; k++)
                    {
                        if (r.FaceLiquids[k].Wanted is not { } wanted) continue;
                        double area = SceneryCutter.Area(r.Scene.Surfaces[k].Vertices);
                        foreach (var v in r.Scene.Surfaces[k].Vertices) liquidCorners.Add((v.X, v.Y, v.Z));
                        var got = s2 != null || y3 != null ? shown.GetValueOrDefault(k) : r.FaceLiquids[k].Shown;
                        l0 += area; n0++;
                        if (got == null) { s0 += area; ns0++; why[$"{style} not liquid: {wanted} {(k < r.FaceTextures.Count ? r.FaceTextures[k].Texture : "?")} ({r.Report.Theme})"] = why.GetValueOrDefault($"{style} not liquid: {wanted} {(k < r.FaceTextures.Count ? r.FaceTextures[k].Texture : "?")} ({r.Report.Theme})") + area; }
                        else if (got != wanted) { w0 += area; nw0++; why[$"{style} wrong kind: {wanted} as {got} ({r.Report.Theme})"] = why.GetValueOrDefault($"{style} wrong kind: {wanted} as {got} ({r.Report.Theme})") + area; }
                    }
                    // Banks (walls whose foot is a liquid's edge) and beds, with a built texture (Spyro the Dragon's tab).
                    double b0 = 0, bb0 = 0;
                    if (tab == "s1")
                        for (int k = 0; k < r.Faces.Count && k < r.Scene.Surfaces.Count && k < r.FaceTextures.Count; k++)
                        {
                            if (k < r.FaceLiquids.Count && r.FaceLiquids[k].Wanted != null) continue;
                            var v = r.Scene.Surfaces[k].Vertices;
                            // (A bridge's sides, a house's or a rampart's walls standing in the water, a castle's outer wall where water
                            // meets it, are built as they should be.)
                            bool bank = r.Faces[k].Wall && r.Faces[k].Zone is not ("bridge" or "house" or "rampart" or "enclosure") && r.Faces[k].Role != SurfaceRole.Wood
                                && v.Count(p => liquidCorners.Contains((p.X, p.Y, p.Z))) >= 2 || r.Faces[k].Zone == "bed";
                            if (!bank || r.FaceTextures[k].Texture is not { } key) continue;
                            double area = SceneryCutter.Area(v);
                            b0 += area;
                            if (TextureNature.IsBuilt(key)) { bb0 += area; string bk = $"{style} built bank: {r.Faces[k].Role} {key} zone {r.Faces[k].Zone} seed {seed} ({r.Report.Theme})"; why[bk] = why.GetValueOrDefault(bk) + area; }
                        }
                    bag.Add((run, $"{tab}\t{style}\t{seed}\t{r.Report.Theme}\t{r.Report.LookGame}\t{l0:0}\t{s0:0}\t{w0:0}\t{b0:0}\t{bb0:0}\t{n0}\t{ns0}\t{nw0}\t{note}", l0, s0, w0, b0, bb0, s0 + w0 + bb0 > 0, n0, ns0, nw0));
                }
                catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException) { Console.WriteLine($"{style} {seed}: {e.Message}"); }
                finally { TextureNature.LiquidRuleOff = false; }
            });
            foreach (var x in bag.OrderBy(b => b.Seed))
            {
                rows.Add(x.Row);
                liquid += x.L; solid += x.S; wrong += x.W; banks += x.B; builtBanks += x.BB; levels++; if (x.Bad) levelsBad++;
                faces += x.N; solidFaces += x.NS; wrongFaces += x.NW;
                var was = byKind.GetValueOrDefault(style.ToString());
                byKind[style.ToString()] = (was.Liquid + x.L, was.Solid + x.S, was.Wrong + x.W);
            }
        }
        File.WriteAllLines(output, rows);
        foreach (var (key, area) in why.OrderByDescending(w => w.Value).Take(40)) Console.WriteLine($"  {key}: {area:0}");
        foreach (var (kind, v) in byKind)
            Console.WriteLine($"{kind,-12} liquid {v.Liquid,10:0}   not a liquid {(v.Liquid > 0 ? v.Solid / v.Liquid : 0),6:P1}   wrong kind {(v.Liquid > 0 ? v.Wrong / v.Liquid : 0),6:P1}");
        Console.WriteLine($"LIQUID_RATE {tab} {(off ? "rule off" : "rule on")} {levels} levels: liquid faces drawn with a texture that is no liquid {(liquid > 0 ? solid / liquid : 0):P2} of their area, " +
            $"with another kind's liquid {(liquid > 0 ? wrong / liquid : 0):P2} (faces: {solidFaces} and {wrongFaces} of {faces}); banks and beds built {(banks > 0 ? builtBanks / banks : 0):P2}; levels with any {levelsBad} -> {output}");
        return 0;
    }
}
