using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Textures do only the jobs they are for (2026-11-29, the owner: "a texture that only has one purpose to it, like
/// the dragon eye or a side of a building, being used to create mountainsides, or terrain"), without a disc: the role
/// table (the textures the owner saw on the hills are one-purpose; every look's job has a texture for it); a measured look
/// takes for each job only a texture that is for it; a look's texture not for its job gives way to one that is; Spyro the
/// Dragon's tab draws no terrain face with a texture not for its job, over every look and kind (the old code did, the
/// counts are kept); made-up looks of the other games with an eye on the ground and a window on the walls; another game's
/// level matches each face with its own texture for the job; the same seed the same level, and the rule off as before
/// (<see cref="TextureRoles.RuleOff"/>).</summary>
internal static class TextureRoleCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check, string temp)
    {
        var guard = Directory.CreateTempSubdirectory("study-report-");
        try
        {
            string input = Path.Combine(guard.FullName, "fixture.bin");
            string report = Path.Combine(guard.FullName, "once.tsv");
            bool invalidName = false, refused = false;
            try { StudyReport.Write(input, ["unsafe"]); } catch (ArgumentException) { invalidName = true; }
            StudyReport.Write(report, ["first"]);
            try { StudyReport.Write(report, ["second"]); } catch (IOException) { refused = true; }
            check(invalidName && !File.Exists(input), "reports refuse disc filenames");
            check(refused && File.ReadAllLines(report).SequenceEqual(["first"]), "reports leave existing destinations intact");
        }
        finally { guard.Delete(true); }
        Table(check);
        Measured(check);
        Spyro1Tab(catalog, check);
        MadeUp(catalog, temp, check);
        Hosted(check);
        HostedLevels(catalog, check);
    }

    /// <summary>Terrain faces drawn with a texture not for their job, of all terrain faces, and of them one-purpose.</summary>
    internal static (int Terrain, int Wrong, int OnePurpose) Count(RandomLevelResult r)
    {
        int n = 0, wrong = 0, one = 0;
        for (int k = 0; k < r.FaceJobs.Count && k < r.Scene.Surfaces.Count; k++)
        {
            var (job, texture, natural) = r.FaceJobs[k];
            if (job is not { } j || !TextureRoles.IsTerrainJob(j) || r.Scene.Surfaces[k].Kind != null || texture == null) continue;
            n++;
            var role = TextureRoles.RoleOf(texture);
            if (role == TextureRole.Unknown || TextureRoles.For(j, natural).Contains(role) || j is SurfaceRole.Path or SurfaceRole.Paving && TextureRoles.IsWalkedStone(texture)) continue;
            wrong++;
            if (TextureRoles.IsOnePurpose(role)) one++;
        }
        return (n, wrong, one);
    }

    private static void Table(Action<bool, string> check)
    {
        // The pictures the owner saw on hills and mountainsides, and their kind.
        (string Key, TextureRole Role)[] seen =
        [
            ("yotd:spidertown:14", TextureRole.Piece), ("spyro2:breezeharbor:50", TextureRole.Feature), ("darkpassage:31", TextureRole.Feature),
            ("yotd:midnightmountainhome:55", TextureRole.Feature), ("yotd:desertruins:58", TextureRole.Feature), ("spyro2:shadyoasis:41", TextureRole.Feature),
            ("yotd:enchantedtowers:63", TextureRole.Feature), ("yotd:eveninglakehome:52", TextureRole.Feature), ("spyro2:idolsprings:74", TextureRole.Trim),
            ("yotd:sunnyvilla:54", TextureRole.Piece), ("yotd:sunnyvilla:84", TextureRole.Piece), ("artisans:21", TextureRole.Feature), ("spyro2:roboticafarms:68", TextureRole.Feature),
        ];
        var off = seen.Where(s => TextureRoles.RoleOf(s.Key) != s.Role).Select(s => $"{s.Key} {TextureRoles.RoleOf(s.Key)}").ToList();
        check(off.Count == 0 && seen.All(s => TextureRoles.IsOnePurpose(TextureRoles.RoleOf(s.Key))),
            $"roles: the eyes, emblems, windows, doors, arches and trims seen on random hills are one-purpose in the table ({string.Join(", ", off)})");
        check(TextureRoles.RoleOf("artisans:39") == TextureRole.Ground && TextureRoles.RoleOf("artisans:61") == TextureRole.Rock && TextureRoles.RoleOf("yotd:sunnyvilla:82") == TextureRole.Wall
            && TextureRoles.RoleOf("yotd:sunnyvilla:45") == TextureRole.Path && TextureRoles.RoleOf("artisans:22") == TextureRole.Roof && TextureRoles.RoleOf("yotd:lostfleet:44") == TextureRole.Wood
            && TextureRoles.RoleOf("spyro2:glimmer:8") == TextureRole.Ground && TextureRoles.RoleOf("spyro2:glimmer:9") == TextureRole.Rock,
            "roles: grass is ground, rock rock, stone blocks a wall, flagstones a path, tiles a roof, planks wood");
        // (A texture the natural/built review called built is a path or a wall, never natural.)
        check(TextureRoles.RoleOf("stonehill:19") == TextureRole.Wall && TextureNature.IsBuilt("yotd:sunnyvilla:66") && TextureRoles.RoleOf("nosuchlevel:3") == TextureRole.Unknown
            && TextureRoles.RoleOf("spyro2:glimmer:999") == TextureRole.Unknown, "roles: reviewed built textures are built; a texture the table does not hold is unknown");
        // Every job of every Spyro the Dragon look can be drawn with a texture for it (its own, or one standing in).
        var missing = new List<string>();
        foreach (var look in LevelThemes.All)
            foreach (var job in look.Textures.Keys.Where(TextureRoles.IsTerrainJob))
                if (TextureRoles.Instead(look, job, new ColorRgba(128, 128, 128), null) == null) missing.Add($"{look.Key} {job}");
        check(missing.Count == 0, $"roles: every job has a texture for it to stand in ({string.Join(", ", missing.Take(5))})");
    }

    private static Spyro2LookTexture T(int id, int floor = 0, int wall = 0, int ceiling = 0, byte shade = 120) =>
        new(id, new ColorRgba(shade, shade, shade), [.. Enumerable.Range(0, 6).Select(k => new ColorRgba((byte)(70 + 14 * k), (byte)(70 + 14 * k), (byte)(70 + 14 * k)))],
            floor, wall, ceiling, 0, 0, 0, false);

    private static void Measured(Action<bool, string> check)
    {
        // Spider Town as its level measures: the two lit eyes (texture 14) cover most of its floor in this made-up count,
        // its stone blocks (5) most of its walls, an arch trim (6) the rest; grass (13) and flagstones (4) too.
        Spyro2LookTexture[] town = [T(14, floor: 900), T(13, floor: 500), T(4, floor: 400), T(6, wall: 900), T(5, wall: 800), T(7, wall: 300)];
        var before = Spyro2Looks.RolesOf(town)!;
        var after = Spyro2Looks.RolesOf(town, id => TextureRoles.RoleOf("yotd:spidertown", id))!;
        check(before[SurfaceRole.Ground] == 14 && before[SurfaceRole.Cliff] == 6, "roles: before, the biggest floor (the eyes) was the ground and the biggest wall (a trim) the rock");
        check(after[SurfaceRole.Ground] == 13 && after[SurfaceRole.Path] == 4 && after[SurfaceRole.Brick] == 5 && after.Values.All(id => id is not (14 or 6 or 7)),
            $"roles: with roles the grass is the ground, the flagstones the path, the stone blocks the walls; the eyes and trims none ({string.Join(" ", after.Select(a => $"{a.Key}={a.Value}"))})");
        check(after[SurfaceRole.Cliff] == 5, "roles: a level without natural rock gives its walls for the castle's rock (its natural faces take natural rock elsewhere)");
        // No roles known: as before.
        check(Spyro2Looks.RolesOf(town, _ => TextureRole.Unknown)!.SequenceEqual(before), "roles: a level the table does not hold is measured as before");
    }

    private static void Spyro1Tab(LevelCatalog catalog, Action<bool, string> check)
    {
        RandomLevelResult Make(RandomLevelOptions o, bool off)
        {
            TextureRoles.RuleOff = off;
            try { return RandomLevelGenerator.Generate(o, catalog, null, compile: false); }
            finally { TextureRoles.RuleOff = false; }
        }
        // Every Spyro the Dragon look in two kinds of level, with houses (roofs, walls) and bridges (planks).
        int terrain = 0, wrong = 0, wrongBefore = 0, oneBefore = 0;
        var styles = new[] { LevelStyle.Valley, LevelStyle.Castle, LevelStyle.Canyon, LevelStyle.Islands, LevelStyle.Caverns };
        for (int i = 0; i < LevelThemes.All.Count; i++)
            for (int s = 0; s < 2; s++)
            {
                var o = new RandomLevelOptions { Seed = 300 + 7 * i + s, Style = styles[(i + s) % styles.Length], Size = LevelSize.Small, Theme = LevelThemes.All[i].Key };
                var (n, w, _) = Count(Make(o, false));
                var (_, wb, ob) = Count(Make(o, true));
                terrain += n; wrong += w; wrongBefore += wb; oneBefore += ob;
            }
        check(terrain > 0 && wrong == 0, $"roles: Spyro the Dragon's tab, every look: no terrain face drawn with a texture not for its job ({wrong} of {terrain})");
        check(wrongBefore > 0 && oneBefore > 0, $"roles: before the rule {wrongBefore} faces were (one-purpose {oneBefore}: Dark Passage's red emblem on its ground, arches on castle walls)");
        // The same seed the same level; the rule off as before (no job on the faces).
        var o1 = new RandomLevelOptions { Seed = 777, Style = LevelStyle.Castle, Size = LevelSize.Small, Theme = "darkpassage" };
        var a = Make(o1, false); var b = Make(o1, false); var old = Make(o1, true);
        check(a.Scene.Fingerprint() == b.Scene.Fingerprint(), "roles: the same seed makes the same level");
        check(a.Scene.Surfaces.Any(f => f.Job != null) && old.Scene.Surfaces.All(f => f.Job == null && !f.NaturalJob) && a.Scene.Fingerprint() != old.Scene.Fingerprint(),
            "roles: the faces carry their job for another game's level to match; the rule off leaves the level as before");
    }

    private static void MadeUp(LevelCatalog catalog, string temp, Action<bool, string> check)
    {
        Directory.CreateDirectory(temp);
        static ColorRgba C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        string Picture(string game, int index, int id, ColorRgba c)
        {
            string path = Path.Combine(temp, $"{game}-{index:00}-{id:000}.png");
            if (!File.Exists(path))
                TerrainTexturePngWriter.WriteRgbaAsync(path, 64, 64, [.. Enumerable.Range(0, 64 * 64).Select(i => new Rgba32((byte)Math.Min(255, c.R + i % 5), c.G, c.B, 255))]).GetAwaiter().GetResult();
            return path;
        }
        Spyro2LookTexture P(int id, ColorRgba c, int floor = 0, int wall = 0, int ceiling = 0) =>
            new(id, c, [.. Enumerable.Range(0, 6).Select(k => C(70 + 14 * k, 70 + 14 * k, 70 + 14 * k))], floor, wall, ceiling, 0, 0, 0, false);
        LevelTheme Make(int index, string name, bool yotd, bool roles, params Spyro2LookTexture[] textures)
        {
            string key = yotd ? RandomLevelLooks.YotdKeyFor(name) : RandomLevelLooks.KeyFor(name);
            var level = new Spyro2LookLevel(index, name, (yotd ? 97 : 15) + 2 * index, Spyro2Looks.RolesOf(textures, roles ? id => TextureRoles.RoleOf(key, id) : null)!, textures,
                C(80, 120, 200), C(60, 100, 230), C(140, 170, 240), C(100, 120, 160), SurfaceRole.Water);
            string game = yotd ? "s3" : "s2";
            return yotd ? RandomLevelLooks.YotdTheme(level, id => Picture(game, index, id, level.Texture(id)!.Average), null)
                : RandomLevelLooks.Theme(level, id => Picture(game, index, id, level.Texture(id)!.Average), null);
        }
        // Breeze Harbor with its two lit eyes (50) the biggest floor and Spider Town with its eyes (14) and an arch trim (6);
        // Sunny Villa with window pieces (54, 55) as its walls. Measured as the old code measured them, and with roles.
        RandomLevelLooks Looks(bool roles) => new(
            [Make(14, "Breeze Harbor", false, roles, P(50, C(60, 90, 100), floor: 900), P(52, C(70, 100, 110), floor: 600), P(16, C(110, 100, 120), wall: 800), P(45, C(150, 150, 140), wall: 500))],
            [Make(20, "Spider Town", true, roles, P(14, C(190, 160, 90), floor: 900), P(13, C(90, 150, 60), floor: 500), P(4, C(200, 190, 160), floor: 400), P(6, C(190, 180, 150), wall: 900), P(5, C(180, 170, 140), wall: 800)),
             Make(1, "Sunny Villa", true, roles, P(46, C(40, 150, 120), floor: 900), P(45, C(140, 90, 60), floor: 500), P(54, C(200, 170, 60), wall: 900), P(55, C(190, 160, 60), wall: 800), P(82, C(110, 110, 120), wall: 700))]);
        var before = Looks(false); var after = Looks(true);
        int n = 0, wrong = 0, wrongBefore = 0;
        foreach (var key in new[] { "spyro2:breezeharbor", "yotd:spidertown", "yotd:sunnyvilla" })
            foreach (var style in new[] { LevelStyle.Valley, LevelStyle.Castle, LevelStyle.Canyon })
            {
                // (On Spyro 2's tab: the looks' own pictures, which a Spyro the Dragon level carries only with the disc's slots.)
                var o = new RandomLevelOptions { Seed = 41 + (int)style, Style = style, Size = LevelSize.Small, Theme = key, ForGame = SceneryGame.Spyro2 };
                TextureRoles.RuleOff = true;
                try { wrongBefore += Count(RandomLevelGenerator.Generate(o, catalog, null, compile: false, looks: before)).Wrong; }
                finally { TextureRoles.RuleOff = false; }
                var (t, w, _) = Count(RandomLevelGenerator.Generate(o, catalog, null, compile: false, looks: after));
                n += t; wrong += w;
            }
        check(wrongBefore > 0, $"roles: the other games' looks measured as before drew {wrongBefore} terrain faces with eyes, windows and trims");
        check(n > 0 && wrong == 0, $"roles: measured with roles and fixed, those looks draw none ({wrong} of {n})");
        // A look whose texture for a job is not for it: the look's own texture that is, else one of a look like it.
        var town = before.Find("yotd:spidertown")!;
        var fixedUp = TextureRoles.Fix(town, before, out var changed);
        check(changed.Contains(SurfaceRole.Ground) && fixedUp.Textures[SurfaceRole.Ground].Id == 13 && changed.All(j => TextureRoles.Fits(j, false, fixedUp.Textures[j])),
            $"roles: a look whose ground is its eyes takes its own grass instead ({string.Join(" ", changed)})");
        var artisans = TextureRoles.Fix(LevelThemes.Artisans, null, out var none);
        check(none.Count == 1 && none[0] == SurfaceRole.Brick && TextureRoles.RoleOf(artisans.Textures[SurfaceRole.Brick]) == TextureRole.Wall,
            $"roles: Artisans gives way only for its castle walls (its arch picture) ({string.Join(" ", none)})");
    }

    private static void Hosted(Action<bool, string> check)
    {
        // A host level's textures: grass, a lit eye, natural rock, a window piece, stone blocks (all grey-green, the eye and
        // the window nearest the faces' colours).
        var roles = new[] { TextureRole.Ground, TextureRole.Feature, TextureRole.Rock, TextureRole.Piece, TextureRole.Wall };
        Spyro2TerrainCompiler.TextureMatch Host(TextureRole[]? r) => new(-1,
            [(60f, 140f, 60f), (150f, 150f, 90f), (120f, 110f, 100f), (170f, 160f, 120f), (100f, 100f, 110f)],
            [true, true, true, true, true], [[100, 0, 0], [30, 0, 0], [0, 80, 0], [0, 30, 0], [0, 60, 0]], [null, null, null, null, null], r);
        int index = 0;
        Spyro2TerrainCompiler.Face Face(ColorRgba colour, AuthoredMaterial material, bool wall, SurfaceRole job, bool natural)
        {
            float x = 200 * index++;
            Vector3f[] p = wall ? [new(x, 0, 0), new(x + 100, 0, 0), new(x + 100, 0, 100), new(x, 0, 100)] : [new(x, 0, 0), new(x + 100, 0, 0), new(x + 100, 100, 0), new(x, 100, 0)];
            return new(index - 1, p, [colour, colour, colour, colour], [colour, colour, colour, colour], material, colour, null, false, false, false, null) { Job = job, NaturalJob = natural };
        }
        static ColorRgba C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        var ground = new AuthoredMaterial(999, 1); var cliff = new AuthoredMaterial(999, 2); var castle = new AuthoredMaterial(999, 3);
        List<Spyro2TerrainCompiler.Face> faces =
        [
            .. Enumerable.Range(0, 4).Select(_ => Face(C(150, 150, 95), ground, false, SurfaceRole.Ground, true)),
            .. Enumerable.Range(0, 4).Select(_ => Face(C(168, 158, 118), cliff, true, SurfaceRole.Cliff, true)),
            .. Enumerable.Range(0, 3).Select(_ => Face(C(168, 158, 118), castle, true, SurfaceRole.Brick, false)),
        ];
        var now = Host(roles).Assign(faces, null);
        TextureRoles.RuleOff = true;
        Dictionary<Spyro2TerrainCompiler.Face, int> old;
        try { old = Host(roles).Assign(faces, null); }
        finally { TextureRoles.RuleOff = false; }
        check(faces.Take(4).All(f => now[f] == 0) && faces.Skip(4).Take(4).All(f => now[f] == 2) && faces.Skip(8).All(f => now[f] == 4),
            $"roles: another game's level gives the ground its grass, the cliffs its rock and the castle walls its stone blocks ({string.Join(",", faces.Select(f => now[f]))})");
        check(faces.Take(4).All(f => old[f] == 1) && faces.Skip(4).Take(4).All(f => old[f] == 3),
            "roles: before the rule the ground took the lit eye and the cliffs the window piece, nearest in colour");
        // A castle's wall cannot become an untextured slope's fallback.
        var noRock = Host([TextureRole.Ground, TextureRole.Feature, TextureRole.Wall, TextureRole.Piece, TextureRole.Wall]).Assign(faces, null);
        check(faces.Skip(4).Take(4).All(f => noRock[f] == 0), "natural cliffs take grass in a host without rock");
        bool rejected = false;
        try { Host([TextureRole.Path, TextureRole.Feature, TextureRole.Wall, TextureRole.Piece, TextureRole.Wall]).Assign(faces, null); }
        catch (InvalidDataException e) when (e.Message.Contains("natural landscape")) { rejected = true; }
        check(rejected, "walls and ornaments alone cannot cover a mountain");
        var unknown = Host(null).Assign(faces, null);
        check(faces.All(f => unknown[f] == old[f]), "roles: a level the table does not hold is matched as before");
        var report = Host(roles).RoleFaces(now);
        check(report.Count == faces.Count && report.All(r => !r.Brought && r.Shown is TextureRole.Ground or TextureRole.Rock or TextureRole.Wall), "roles: the compile reports each face's texture role");
    }
    /// <summary>Random levels of every Spyro the Dragon look matched into a made-up level of another game (as Year of the
    /// Dragon's tab matches every face, and Spyro 2's when its texture memory is full): its textures grass, a lit eye,
    /// rock, a window piece, stone blocks, flagstones, a trim and roof tiles, the one-purpose ones nearest many faces'
    /// colours.</summary>
    private static void HostedLevels(LevelCatalog catalog, Action<bool, string> check)
    {
        TextureRole[] roles = [TextureRole.Ground, TextureRole.Feature, TextureRole.Rock, TextureRole.Piece, TextureRole.Wall, TextureRole.Path, TextureRole.Trim, TextureRole.Roof];
        (float, float, float)[] colours = [(70f, 130f, 60f), (150f, 120f, 80f), (120f, 110f, 100f), (110f, 140f, 90f), (140f, 140f, 150f), (170f, 150f, 120f), (90f, 100f, 130f), (160f, 90f, 70f)];
        Spyro2TerrainCompiler.TextureMatch Host() => new(-1, colours, roles.Select(_ => true), [[50, 0, 0], [40, 10, 0], [0, 60, 0], [5, 40, 0], [0, 50, 5], [60, 0, 0], [0, 40, 0], [10, 30, 0]],
            roles.Select(_ => (SurfaceRole?)null), roles);
        int faces = 0, wrong = 0, wrongBefore = 0;
        for (int i = 0; i < LevelThemes.All.Count; i++)
        {
            var o = new RandomLevelOptions { Seed = 500 + i, Style = i % 2 == 0 ? LevelStyle.Castle : LevelStyle.Valley, Size = LevelSize.Small, Theme = LevelThemes.All[i].Key };
            foreach (bool off in new[] { true, false })
            {
                TextureRoles.RuleOff = off;
                try
                {
                    var r = RandomLevelGenerator.Generate(o, catalog, null, compile: false);
                    var list = Spyro2TerrainCompiler.Faces(r.Scene, "made-up level", []);
                    var got = Host().Assign(list, null);
                    foreach (var f in list)
                    {
                        if (f.Index >= r.FaceJobs.Count || r.FaceJobs[f.Index].Job is not { } job || !TextureRoles.IsTerrainJob(job) || f.Kind != null) continue;
                        var role = roles[got[f]];
                        bool fits = TextureRoles.For(job, r.FaceJobs[f.Index].Natural).Contains(role) || TextureRoles.HostedLast(job).Contains(role);
                        if (off) { if (!fits) wrongBefore++; }
                        else { faces++; if (!fits) wrong++; }
                    }
                }
                finally { TextureRoles.RuleOff = false; }
            }
        }
        check(wrongBefore > 0, $"roles: matched into another game's level as before, {wrongBefore} terrain faces took its eye, window, trim or roof");
        check(faces > 0 && wrong == 0, $"roles: now each face takes the level's own texture for its job, over every look ({wrong} of {faces} not)");
    }
}
