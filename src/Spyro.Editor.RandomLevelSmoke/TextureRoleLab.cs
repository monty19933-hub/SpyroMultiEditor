using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The texture role study (2026-11-29, the owner: "a texture that only has one purpose to it, like the dragon eye
/// or a side of a building, being used to create mountainsides"): <c>--texture-study &lt;out&gt;</c> writes every Spyro 2 and
/// Year of the Dragon level's ground as its faces (texture, corners, whether Spyro touches it, its ground) and every
/// texture's picture (64 x 64 PNG), so the study tool (outputs/TextureRoles-20261129/scripts/roles.py) can measure what
/// each texture is for: how many faces use it, whether it tiles (faces of the same texture side by side), which way its
/// faces look, which textures it always stands beside, and its picture. RANDOM_SPYRO2_DISC, RANDOM_YOTD_DISC.</summary>
internal static class TextureRoleLab
{
    public static int Study(string output)
    {
        Directory.CreateDirectory(Path.Combine(output, "pics"));
        int levels = 0;
        if (Environment.GetEnvironmentVariable("RANDOM_SPYRO2_DISC") is { Length: > 0 } s2Path)
        {
            var disc = new Spyro2Disc(s2Path);
            Spyro2Levels.Read(disc);
            foreach (var level in Spyro2Levels.All)
            {
                try
                {
                    var data = Spyro2LevelData.Parse(level, Spyro2Levels.ReadEntry(disc, level));
                    Write(output, RandomLevelLooks.KeyFor(level.Name), level.Name, level.Kind.ToString(), data.Textures, data.Sectors, data.Collision, data.GroundKinds,
                        t => Spyro2Looks.PictureFor(data, t, SurfaceRole.Water), t => data.Textures[t].SeeThrough);
                    levels++;
                }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { Console.WriteLine($"{level.Name}: {e.Message}"); }
            }
        }
        if (Environment.GetEnvironmentVariable("RANDOM_YOTD_DISC") is { Length: > 0 } y3Path)
        {
            var disc = new YearOfTheDragonDisc(y3Path);
            YearOfTheDragonLevels.Read(disc);
            foreach (var level in YearOfTheDragonLevels.All)
            {
                try
                {
                    var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(disc, level));
                    Write(output, RandomLevelLooks.YotdKeyFor(level.Name), level.Name, level.Kind.ToString(), data.Textures, data.Sectors, data.Collision, data.GroundKinds,
                        t => YearOfTheDragonLooks.PictureFor(data, t, SurfaceRole.Water), t => data.Textures[t].SeeThrough);
                    levels++;
                }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { Console.WriteLine($"{level.Name}: {e.Message}"); }
            }
        }
        Console.WriteLine($"TEXTURE_STUDY {levels} levels -> {output}");
        return 0;
    }

    private static void Write(string output, string key, string name, string kind, IReadOnlyList<YotdTerrainTexture> textures, IReadOnlyList<YotdSector> sectors,
        IReadOnlyList<YotdCollisionTriangle> collision, IReadOnlyList<YotdGroundKind> groundKinds, Func<int, Rgba32[]> picture, Func<int, bool> seeThrough)
    {
        var (pieces, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(sectors);
        // Whether Spyro touches each face, and its ground (as Spyro2Looks measures a look).
        var byXY = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < pieces.Count; i++)
            foreach (var p in pieces[i].Points)
            {
                var k = ((int)p.X, (int)p.Y);
                if (!byXY.TryGetValue(k, out var list)) byXY[k] = list = [];
                if (list.Count == 0 || list[^1] != i) list.Add(i);
            }
        bool Has(YearOfTheDragonLevelImport.Piece p, Vector3f v) => p.Points.Any(q => q.X == v.X && q.Y == v.Y && Math.Abs(q.Z - v.Z) <= 1);
        var touched = new bool[pieces.Count];
        var ground = new char[pieces.Count];
        foreach (var t in collision)
        {
            if (!byXY.TryGetValue(((int)t.A.X, (int)t.A.Y), out var list)) continue;
            char g = t.Water ? 'w' : t.Kind != 0x3F && t.Kind < groundKinds.Count ? groundKinds[t.Kind].Type switch { 0 => 's', 1 => 'h', _ => '-' } : '-';
            foreach (int i in list)
                if (Has(pieces[i], t.A) && Has(pieces[i], t.B) && Has(pieces[i], t.C))
                {
                    touched[i] = true;
                    if (g != '-') ground[i] = g;
                }
        }
        var sb = new StringBuilder();
        sb.Append("{\"key\":").Append(JsonSerializer.Serialize(key)).Append(",\"name\":").Append(JsonSerializer.Serialize(name)).Append(",\"kind\":\"").Append(kind)
            .Append("\",\"textures\":").Append(textures.Count).Append(",\"see\":[")
            .Append(string.Join(",", Enumerable.Range(0, textures.Count).Where(seeThrough))).Append("],\"faces\":[");
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (i > 0) sb.Append(',');
            sb.Append('[').Append(p.Texture).Append(',').Append(touched[i] ? 1 : 0).Append(",\"").Append(ground[i] == '\0' ? '-' : ground[i]).Append("\",")
                .Append(p.TwoSided ? 1 : 0).Append(',').Append(p.FrontReversed ? 1 : 0);
            foreach (var q in p.Points) sb.Append(',').Append((int)q.X).Append(',').Append((int)q.Y).Append(',').Append((int)q.Z);
            sb.Append(']');
        }
        sb.Append("]}");
        string slug = key.Replace(':', '-');
        File.WriteAllText(Path.Combine(output, slug + ".json"), sb.ToString());
        for (int t = 0; t < textures.Count; t++)
        {
            try { TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(output, "pics", $"{slug}-{t:000}.png"), 64, 64, picture(t)).GetAwaiter().GetResult(); }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        }
        Console.WriteLine($"{key}: {pieces.Count} faces, {textures.Count} textures");
    }
    /// <summary><c>--role-rate &lt;repo&gt; &lt;out.tsv&gt; &lt;tab&gt; &lt;seeds&gt; [looks|each]</c>: random levels as a tab makes them (<c>s1</c>;
    /// <c>s2:&lt;level&gt;</c> compiled into a Spyro 2 level, RANDOM_SPYRO2_DISC; <c>yotd:&lt;level&gt;</c> into a Year of the Dragon
    /// level, RANDOM_YOTD_DISC; RANDOM_DISC Spyro the Dragon's spare slots and pictures) of every kind, or whole Random Games
    /// (<c>rg-s1</c>, <c>rg-s2</c> everything new, <c>rg-yotd</c>: every level of each seed's game, in its own place, all three
    /// games' looks and kinds). Of their terrain faces (ground, paths, banks, cliffs, hills, walls, roofs, planks: every face
    /// with a job but liquids and made trees), the ones drawn with a texture not for their job (<see cref="TextureRoles.For"/>;
    /// on another game's level, its own stand-ins where it has none, <see cref="TextureRoles.HostedLast"/>, are counted
    /// apart) and, of those, a one-purpose texture (a trim, a door, a window, an emblem, an eye, a piece of a picture).
    /// "each": every look of the three games in turn. ROLE_RULE=off: as levels were made before 2026-11-29 (with a looks
    /// cache measured so: RANDOM_LOOK_CACHE).</summary>
    public static int Rate(string repo, string output, string tab, int seeds, string? looksChoice)
    {
        StudyReport.RequirePath(output);
        var catalog = LevelCatalog.Load(repo);
        var source = RandomLevelCases.LookSource();
        var scenery = RandomLevelCases.Scenery();
        var looks = RandomLevelCases.Looks();
        bool off = Environment.GetEnvironmentVariable("ROLE_RULE") == "off";
        LookGames? games = looksChoice is null or "-" or "each" ? null : Enum.Parse<LookGames>(looksChoice);
        string? s1Disc = Environment.GetEnvironmentVariable("RANDOM_DISC") is { Length: > 0 } d ? d : null;
        bool s1Tab = tab is "s1" or "rg-s1";
        PictureCarriers? carriers = s1Tab && s1Disc != null
            ? new([.. Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(new Spyro.Editor.Core.Universal.UniversalSourceLibrary(s1Disc, catalog), catalog, catalog.Levels.Select(l => l.Key), s1Disc).Select(c => (c.Wad, c.Id))],
                Path.Combine(Path.GetTempPath(), "role-rate-pictures"))
            : null;
        Spyro2Disc? s2 = null; YearOfTheDragonDisc? y3 = null;
        if (tab.StartsWith("s2:", StringComparison.Ordinal) || tab == "rg-s2")
        {
            s2 = new Spyro2Disc(Environment.GetEnvironmentVariable("RANDOM_SPYRO2_DISC") ?? throw new InvalidOperationException("RANDOM_SPYRO2_DISC: the Spyro 2 disc."));
            Spyro2Levels.Read(s2);
        }
        else if (tab.StartsWith("yotd:", StringComparison.Ordinal) || tab == "rg-yotd")
        {
            y3 = new YearOfTheDragonDisc(Environment.GetEnvironmentVariable("RANDOM_YOTD_DISC") ?? throw new InvalidOperationException("RANDOM_YOTD_DISC: the Year of the Dragon disc."));
            YearOfTheDragonLevels.Read(y3);
        }
        var groundsOf = new ConcurrentDictionary<string, IReadOnlyList<Spyro2Ground>>();
        IReadOnlyList<Spyro2Ground> Grounds(Spyro2Level? a, YearOfTheDragonLevel? b) => groundsOf.GetOrAdd(a?.Name ?? b!.Name, _ =>
        {
            if (a != null) return Spyro2TerrainMap.Read(s2!, a).Grounds;
            var entry = YearOfTheDragonLevels.ReadEntry(y3!, b!);
            return YearOfTheDragonTerrainCompiler.Grounds(b!, entry, YearOfTheDragonTerrainCompiler.Terrain(b!, entry));
        });
        RandomLevelOptions Shape(RandomLevelOptions o, Spyro2Level? a, YearOfTheDragonLevel? b)
        {
            if (a == null && b == null) return o;
            var grounds = Grounds(a, b);
            bool swim = grounds.Contains(Spyro2Ground.Water), sink = grounds.Contains(Spyro2Ground.Sink) || grounds.Contains(Spyro2Ground.DeadlySink), hot = grounds.Contains(Spyro2Ground.Hot);
            if (!swim && !sink && !hot) o = o with { Hazards = false, Rivers = false, Liquid = o.Liquid ?? SurfaceRole.Water };
            else if (!swim && !sink) o = o with { Liquid = SurfaceRole.Lava };
            else if (o.Liquid == null) o = o with { Liquid = swim ? SurfaceRole.Water : SurfaceRole.Goo };
            if (!swim) o = o with { Swimming = false };
            return a != null ? o with { ForGame = SceneryGame.Spyro2, HostLevel = a.Name, Doorways = Spyro2Homeworlds.Places(a) }
                : YearOfTheDragonTerrainCompiler.ForPlayer(o, b!) with { ForGame = SceneryGame.Spyro2, SceneryHome = SceneryGame.YearOfTheDragon, HostLevel = null, Doorways = YearOfTheDragonHomeworlds.Places(b!) };
        }
        // What to make: (what, options, Spyro 2 host, Year of the Dragon host).
        var items = new List<(string What, RandomLevelOptions Options, Spyro2Level? S2, YearOfTheDragonLevel? Y3)>();
        if (tab.StartsWith("rg-", StringComparison.Ordinal))
        {
            var lookChoice = games ?? LookGames.AllGames;
            for (long seed = 1; seed <= seeds; seed++)
            {
                var game = new RandomGameOptions { Seed = seed, Looks = lookChoice, Kinds = LookGames.AllGames };
                IReadOnlyList<(int Place, RandomLevelOptions Options)> places = tab switch
                {
                    "rg-s1" => [.. RandomGamePlanner.Make(game).Levels.Select(l => (l.Slot.LevelId, l.Level))],
                    "rg-s2" => [.. Spyro2Levels.All.Where(l => l.Kind is Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld).Select(l => (l.Index, RandomGamePlanner.Spyro2LevelOptions(game, l.Index)))],
                    _ => [.. YotdRandomGame.Plan(new YotdRandomGameOptions { Game = game }).Where(p => p.Way == YotdRandomGameWay.NewGround).Select(p => (p.Level.Index, p.Ground))],
                };
                foreach (var dealt in RandomGameDeal.Deal(game, places, looks ?? RandomLevelLooks.Spyro1Only))
                {
                    var s2Level = tab == "rg-s2" ? Spyro2Levels.All[dealt.Place] : null;
                    var y3Level = tab == "rg-yotd" ? YearOfTheDragonLevels.All.First(l => l.Index == dealt.Place) : null;
                    items.Add(($"game {seed} {s2Level?.Name ?? y3Level?.Name ?? dealt.Place.ToString()}", dealt.Options with { SceneryFrom = RandomLevelCases.SceneryFromEnvironment() }, s2Level, y3Level));
                }
            }
        }
        else
        {
            var s2Level = tab.StartsWith("s2:", StringComparison.Ordinal) ? Spyro2Levels.Find(tab[3..]) : null;
            var y3Level = tab.StartsWith("yotd:", StringComparison.Ordinal) ? YearOfTheDragonLevels.Find(tab[5..]) : null;
            bool each = looksChoice == "each";
            var eachLooks = each ? (looks ?? RandomLevelLooks.Spyro1Only).AllThree : [];
            var styles = Enum.GetValues<LevelStyle>();
            if (Environment.GetEnvironmentVariable("ROLE_STYLES") is { Length: > 0 } only) styles = [.. only.Split(',').Select(Enum.Parse<LevelStyle>)];
            int runs = (each ? eachLooks.Count : styles.Length) * seeds;
            for (int run = 0; run < runs; run++)
            {
                long seed = 1 + run % seeds;
                var style = each ? styles[(run / seeds) % styles.Length] : styles[run / seeds];
                var o = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium, Looks = games, SceneryFrom = RandomLevelCases.SceneryFromEnvironment() };
                if (each) o = o with { Theme = eachLooks[run / seeds].Key };
                items.Add(($"{style} {seed}", o, s2Level, y3Level));
            }
        }
        var rows = new List<string> { "tab\twhat\tkind\tlook\tlook game\tterrain faces\twrong role\tone-purpose\thost stand-ins\tunknown" };
        var why = new ConcurrentDictionary<string, int>();
        long all = 0, wrong = 0, single = 0, stand = 0, unknown = 0; int levels = 0, bad = 0;
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = s1Tab ? Math.Max(1, Environment.ProcessorCount - 2) : 2 };
        var bag = new ConcurrentBag<(int Run, string Row, long A, long W, long S, long H, long U)>();
        Parallel.For(0, items.Count, parallel, run =>
        {
            TextureRoles.RuleOff = off;
            var (what, options, s2Level, y3Level) = items[run];
            try
            {
                var o = RandomLevelCases.TextureAndPathChoices(options with { ForGame = s1Tab ? SceneryGame.SpyroTheDragon : SceneryGame.Spyro2 });
                o = Shape(o, s2Level, y3Level);
                var r = RandomLevelGenerator.Generate(o, catalog, carriers, compile: false, source: source, scenery: scenery, looks: looks);
                // What each face shows: the generator's texture, or on another game's level the one the compile gave it.
                var shown = new Dictionary<int, (TextureRole Role, bool Hosted)>();
                var hostKey = new Dictionary<int, string>();
                string? host = s2Level != null ? RandomLevelLooks.KeyFor(s2Level.Name) : y3Level != null ? RandomLevelLooks.YotdKeyFor(y3Level.Name) : null;
                if (s2Level != null)
                {
                    var c = Spyro2TerrainCompiler.Compile(s2!, s2Level, r.Scene, new Spyro2TerrainCompileOptions
                    {
                        MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = Spyro2WaterRule.Swim, Name = "role study",
                        MaterialPicture = Spyro2TerrainCompiler.Pictures(s1Disc),
                        Doorways = r.Doorways.Count > 0 ? Spyro2Homeworlds.PlacesFor(r, Spyro2Homeworlds.Places(s2Level)) : null,
                    });
                    foreach (var f in c.Report.Roles) if (!f.Brought) { shown[f.Face] = (f.Shown, true); hostKey[f.Face] = $"{host}:{f.Texture}"; }
                }
                else if (y3Level != null)
                {
                    var c = YearOfTheDragonTerrainCompiler.Compile(y3!, y3Level, r.Scene, new YotdTerrainCompileOptions
                    {
                        MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = o.Seed, Name = "role study", Doorways = YearOfTheDragonSubDoorways.Places(y3Level, r),
                    });
                    foreach (var f in c.Report.Roles) { shown[f.Face] = (f.Shown, true); hostKey[f.Face] = $"{host}:{f.Texture}"; }
                }
                long a = 0, w = 0, s = 0, h = 0, u = 0;
                for (int k = 0; k < r.FaceJobs.Count && k < r.Scene.Surfaces.Count; k++)
                {
                    var (job, texture, natural) = r.FaceJobs[k];
                    if (job is not { } j || !TextureRoles.IsTerrainJob(j) || r.Scene.Surfaces[k].Kind != null) continue;
                    var (role, hosted) = shown.TryGetValue(k, out var got) ? got : (TextureRoles.RoleOf(texture), false);
                    a++;
                    if (role == TextureRole.Unknown) { u++; continue; }
                    if (TextureRoles.For(j, natural).Contains(role) || !hosted && j is SurfaceRole.Path or SurfaceRole.Paving && TextureRoles.IsWalkedStone(texture)) continue;
                    if (hosted && TextureRoles.HostedLast(j).Contains(role)) { h++; continue; }
                    w++;
                    if (TextureRoles.IsOnePurpose(role) || role is TextureRole.Edge or TextureRole.Liquid) s++;
                    why.AddOrUpdate($"{(natural ? "natural " : "")}{j} as {role}{(hosted ? " (host " + (s2Level?.Name ?? y3Level?.Name) + ")" : " " + texture)} [{r.Report.Theme}]", 1, (_, n) => n + 1);
                }
                // (ROLE_DUMP=<folder>: each level's faces as the study renderer reads them, with the texture each shows.)
                if (Environment.GetEnvironmentVariable("ROLE_DUMP") is { Length: > 0 } dumps)
                {
                    Directory.CreateDirectory(dumps);
                    var faces = r.Scene.Surfaces.Select((f, k) => new
                    {
                        w = k < r.PlayFloor.Count && r.PlayFloor[k] ? 1 : 0, z = k < r.Faces.Count ? r.Faces[k].Zone : "doorway", g = k < r.Faces.Count ? r.Faces[k].Group : null,
                        p = f.Vertices.Select(v => new[] { v.X, v.Y, v.Z }).ToArray(), c = (f.NearColors ?? []).Select(c => new[] { (int)c.R, c.G, c.B }).ToArray(),
                        t = hostKey.GetValueOrDefault(k) ?? (k < r.FaceJobs.Count ? r.FaceJobs[k].Texture : null), x = (string?)null,
                        j = k < r.FaceJobs.Count ? r.FaceJobs[k].Job?.ToString() : null, k = f.Kind?.Type,
                    });
                    var spawn = r.Scene.Spawn;
                    File.WriteAllText(Path.Combine(dumps, $"{what.Replace(' ', '-')}{(off ? "-before" : "")}.json"), JsonSerializer.Serialize(new
                    {
                        name = r.Report.Theme, spawn = new[] { spawn.X, spawn.Y, spawn.Z }, heading = r.Scene.Heading, shape = "", theme = r.Report.Theme, style = r.Report.Style.ToString(),
                        faces, objects = Array.Empty<object>(),
                    }));
                }
                bag.Add((run, $"{tab}\t{what}\t{r.Report.Style}\t{r.Report.Theme}\t{r.Report.LookGame}\t{a}\t{w}\t{s}\t{h}\t{u}", a, w, s, h, u));
            }
            catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException) { Console.WriteLine($"{what}: {e.Message}"); }
            finally { TextureRoles.RuleOff = false; }
        });
        foreach (var x in bag.OrderBy(b => b.Run))
        {
            rows.Add(x.Row);
            all += x.A; wrong += x.W; single += x.S; stand += x.H; unknown += x.U; levels++; if (x.W > 0) bad++;
        }
        StudyReport.Write(output, rows);
        foreach (var (what, n) in why.OrderByDescending(w => w.Value).Take(20)) Console.WriteLine($"  {n,6} {what}");
        Console.WriteLine($"ROLE_RATE {tab} {(off ? "rule off" : "rule on")} {levels} levels: terrain faces {all}, drawn with a texture not for their job {wrong} " +
            $"({(all > 0 ? 100.0 * wrong / all : 0):0.00}%), of them one-purpose {single}; host stand-ins {stand}; unknown {unknown}; levels with any {bad} -> {output}");
        return 0;
    }
}
