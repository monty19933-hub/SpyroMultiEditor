using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Real places (whole rooms of the games' levels in a random level) on a made-up one, no disc: a walled court whose only
/// way out is a gate with a roof, in a level that goes on outside it.</summary>
internal static class PlaceCases
{
    private const string Host = "Glimmer";
    private const int Index = 1;

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        string temp = Path.Combine(Path.GetTempPath(), "spyro-places-" + Guid.NewGuid().ToString("N"));
        try { Run(catalog, check, temp); }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }

    private static int Texture(params TextureRole[] roles) => Enumerable.Range(0, 128).First(t => roles.Contains(TextureRoles.RoleOf("spyro2:glimmer", t)));

    /// <summary>The level: a court of 960 by 960 with walls 260 high, a gate 240 wide and 120 deep in its far wall (under a roof of
    /// two slopes), and open land beyond it.</summary>
    private static PlaceLevel Court(int ground, int wall, int roof)
    {
        var faces = new List<CutFace>(); var grey = new ColorRgba(128, 128, 128);
        void Quad(Vector3f a, Vector3f b, Vector3f c, Vector3f d, (double X, double Y, double Z) looks, int texture)
        {
            var face = new CutFace([a, b, c, d], texture, [grey, grey, grey, grey], false, false, true) { Order = texture == ground ? 2 : 0 };
            var (x, y, z) = PlaceCutter.Front(face, 1);
            if (x * looks.X + y * looks.Y + z * looks.Z < 0) face = face with { Corners = [d, c, b, a] };
            faces.Add(face);
        }
        void Floor(float x0, float y0, float x1, float y1)
        {
            for (float x = x0; x < x1; x += 120) for (float y = y0; y < y1; y += 120) Quad(new(x + 120, y + 120, 0), new(x, y + 120, 0), new(x, y, 0), new(x + 120, y, 0), (0, 0, 1), ground);
        }
        void Wall(float x0, float y0, float x1, float y1, float lo, float hi, double nx, double ny)
        {
            int n = (int)Math.Round(Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) / 120);
            for (int k = 0; k < n; k++)
            {
                float ax = x0 + (x1 - x0) * k / n, ay = y0 + (y1 - y0) * k / n, bx = x0 + (x1 - x0) * (k + 1) / n, by = y0 + (y1 - y0) * (k + 1) / n;
                Quad(new(ax, ay, lo), new(bx, by, lo), new(bx, by, hi), new(ax, ay, hi), (nx, ny, 0), wall);
            }
        }
        Floor(0, 0, 960, 960); Floor(360, 960, 600, 1080); Floor(-240, 1080, 1200, 2280);
        Wall(0, 0, 960, 0, 0, 260, 0, 1); Wall(0, 0, 0, 960, 0, 260, 1, 0); Wall(960, 0, 960, 960, 0, 260, -1, 0);
        Wall(0, 960, 360, 960, 0, 260, 0, -1); Wall(600, 960, 960, 960, 0, 260, 0, -1);
        // The gate: its sides, what is over the way, its front on both sides.
        Wall(360, 960, 360, 1080, 0, 170, 1, 0); Wall(600, 960, 600, 1080, 0, 170, -1, 0);
        Wall(360, 960, 600, 960, 170, 260, 0, -1); Wall(360, 1080, 600, 1080, 170, 260, 0, 1);
        Wall(-240, 1080, 360, 1080, 0, 260, 0, 1); Wall(600, 1080, 1200, 1080, 0, 260, 0, 1);
        for (float x = 360; x < 600; x += 120)
        {
            Quad(new(x, 960, 170), new(x + 120, 960, 170), new(x + 120, 1080, 170), new(x, 1080, 170), (0, 0, -1), wall);
            Quad(new(x, 960, 260), new(x + 120, 960, 260), new(x + 120, 1020, 330), new(x, 1020, 330), (0, -1, 1), roof);
            Quad(new(x, 1080, 260), new(x + 120, 1080, 260), new(x + 120, 1020, 330), new(x, 1020, 330), (0, 1, 1), roof);
        }
        Rgba32[] Pixels(int t) => [.. Enumerable.Range(0, 64 * 64).Select(i => t == ground ? new Rgba32(60, (byte)(120 + i % 8), 50, 255) : t == roof ? new Rgba32((byte)(180 + i % 8), 60, 40, 255) : new Rgba32(150, 140, (byte)(120 + i % 8), 255))];
        return new() { Game = SceneryGame.Spyro2, Level = Host, Name = Host, Index = Index, Entry = 17, Faces = faces, UpSign = 1, Usable = t => t == ground || t == wall || t == roof, Pixels = Pixels };
    }

    private static void Run(LevelCatalog catalog, Action<bool, string> check, string temp)
    {
        int ground = Texture(TextureRole.Ground), wall = Texture(TextureRole.Wall, TextureRole.Trim, TextureRole.Piece), roof = Texture(TextureRole.Roof, TextureRole.Wood, TextureRole.Feature);
        var level = Court(ground, wall, roof);
        var def = new PlaceDefinition(SceneryGame.Spyro2, Host, "test court", [(480, 480, 0)]);
        // The library lists the wall's picture (of a piece it left out) and has no file of it.
        string folder = Path.Combine(temp, "library");
        string File_(int t) => $"{SceneryLibrary.PictureFolder}/s2-{Index:00}-{t:000}.png";
        new SceneryLibrary { Spyro2Levels = [Host], Pictures = [new($"s2:{Index}:{wall}", SceneryGame.Spyro2, Host, 17, wall, new(150, 140, 124)) { File = File_(wall) }] }.Save(folder);
        var library = SceneryLibrary.Load(folder)!;
        var pictures = new SceneryLibrary.PicturesOf(library);
        var find = new PlaceFinder(level); List<string> said = [];
        var cut = PlaceCutter.Cut(find, def, said.Add);
        var place = cut == null ? null : PlaceCutter.Make(find, def, cut, t => pictures.Of(level, t), t => SceneryLibrary.PicturesOf.Average(level, t), said.Add);
        check(place != null, $"places: the court is cut out ({string.Join("; ", said)})");
        if (place == null) return;
        check(place.Openings.Count == 1 && Math.Abs(place.Openings[0].Width - 240) < 40 && place.Openings[0].Dy > 0.9, $"places: its one way out is the gate ({string.Join("; ", place.Openings.Select(o => $"{o.Width:0} wide, looking {o.Dx:0.0},{o.Dy:0.0}"))})");
        check(place.Floor.Length > 600 && place.Floor.All(p => Math.Abs(p.At.Z) < 1), $"places: its whole floor is floor ({place.Floor.Length} points)");
        double Up(SceneryFace f) => SceneryCutter.Up(f.Corners, f.FrontReversed);
        int slopes = place.Faces.Count(f => f.Corners.Max(c => c.Z) > 320 && Up(f) is > 0.2 and < 0.98);
        check(slopes >= 4, $"places: the gate comes with both slopes of its roof ({slopes} of 4 faces)");
        check(new[] { ground, wall, roof }.All(t => File.Exists(Path.Combine(folder, File_(t)))), "places: every picture of a place has its file, one the library lists and never wrote too");

        var full = pictures.Library();
        PlaceStore.Save(folder, [(SceneryGame.Spyro2, Host)], full, [place]);
        var loaded = SceneryLibrary.Load(folder)!; var back = loaded.Places.FirstOrDefault();
        check(loaded.WithoutFiles().Count == 0 && back != null, "places: in a library as made, every picture a piece or place shows is there");
        check(back != null && back.Faces.Count == place.Faces.Count && back.Rim.SequenceEqual(place.Rim) && back.Openings.Count == 1 && back.Floor.Length == place.Floor.Length
            && back.Faces.Zip(place.Faces).All(p => loaded.Pictures[p.First.Picture].Key == full.Pictures[p.Second.Picture].Key && p.First.Corners.SequenceEqual(p.Second.Corners)), "places: kept in the library's folder and read back whole");
        if (back == null) return;

        // Ground that ran out into rock or snow at an opening goes on as plain ground there, and nowhere else.
        int plain = back.Faces.Where(f => Up(f) > 0.9 && f.Picture >= 0).GroupBy(f => f.Picture).MaxBy(g => g.Count())!.Key, edge = back.Pictures.First(p => p != plain); var mouth = back.Openings[0].Middle;
        bool At(SceneryFace f) => f.Corners.Any(c => Math.Abs(c.Y - mouth.Y) < 25 && Math.Abs(c.X - mouth.X) < 130);   // (on the line of the gate)
        double Away(SceneryFace f) => f.Corners.Min(c => Math.Sqrt((c.X - mouth.X) * (c.X - mouth.X) + (c.Y - mouth.Y) * (c.Y - mouth.Y)));
        var banded = new RealPlace
        {
            Id = "test", Name = "test", Game = back.Game, Level = back.Level, LevelName = back.LevelName, Rim = back.Rim, Openings = back.Openings, Through = back.Through, Floor = back.Floor, Radius = back.Radius,
            Roles = new Dictionary<int, TextureRole>(back.Roles) { [plain] = TextureRole.Ground, [edge] = TextureRole.Unknown }, Thumbs = back.Thumbs, Averages = back.Averages,
            Faces = [.. back.Faces.Select(f => f.Picture == plain && Up(f) > 0.9 && (At(f) || Away(f) > 700) ? f with { Picture = edge } : f)],
        };
        (int Gate, int Far) Bands(IReadOnlyList<SceneryFace> of) => (of.Count(f => f.Picture == edge && Up(f) > 0.9 && At(f)), of.Count(f => f.Picture == edge && Up(f) > 0.9 && Away(f) > 700));
        var (bands, left) = (Bands(banded.Faces), Bands(PlaceMouth.Faces(banded, [0])));
        check(bands.Gate > 0 && bands.Far > 0 && left == (0, bands.Far) && Bands(PlaceMouth.Faces(banded, [])) == bands, $"places: no band of another ground across a way in ({bands.Gate} faces of it at the gate, {left.Gate} once a way comes there; {left.Far} of {bands.Far} elsewhere kept)");

        // Too many pictures: the two most alike become one, and what was painted with the other keeps its colour.
        byte[] Plain(byte r, byte g, byte b) => [.. Enumerable.Range(0, 64).SelectMany(_ => new[] { r, g, b })];
        int[] own = [.. place.Pictures.Order()]; int extra = 9000;
        var alike = new RealPlace
        {
            Id = "test", Name = "test", Game = place.Game, Level = place.Level, LevelName = place.LevelName, Rim = place.Rim, Openings = place.Openings, Through = place.Through, Floor = place.Floor, Radius = place.Radius, Roles = place.Roles,
            Faces = [.. place.Faces.Select((f, k) => Up(f) > 0.9 && k % 9 == 0 ? f with { Picture = extra } : f)],
            Thumbs = new Dictionary<int, byte[]>(place.Thumbs) { [extra] = Plain(80, 130, 60) }, Averages = new Dictionary<int, ColorRgba>(place.Averages) { [extra] = new(80, 130, 60) },
        };
        var few = new PlaceDeal([alike]).Folded(own.Length, out double lost);
        var was = alike.Faces.Select((f, k) => (f, k)).First(p => p.f.Picture == extra); var now = few.Places[0].Faces[was.k];
        var before = TextureCoherence.Drawn(new(80, 130, 60), was.f.Paint[0]); var after = TextureCoherence.Drawn(place.Averages[now.Picture], now.Paint[0]);
        check(few.Pictures == own.Length && !few.Places[0].Pictures.Contains(extra) && loaded != null && place.Roles[now.Picture] == TextureRole.Ground, "places: too many pictures: the grass most like another grass gives way, no wall does");
        check(Math.Abs(before.R - after.R) < 8 && Math.Abs(before.G - after.G) < 8 && Math.Abs(before.B - after.B) < 8 && lost is > 0 and < 0.1, $"places: its colour stays ({before} was, {after} is; {100 * lost:0.0}% changed)");

        // A wall that leans over the room holds him, on all three tabs: it is stored reversed from the side it is seen from, as an upright one is.
        static bool Holds((Vector3f A, Vector3f B, Vector3f C) t, double x, double y) =>
            ((t.B.Y - t.A.Y) * (double)(t.C.Z - t.A.Z) - (t.B.Z - t.A.Z) * (double)(t.C.Y - t.A.Y)) * x + ((t.B.Z - t.A.Z) * (double)(t.C.X - t.A.X) - (t.B.X - t.A.X) * (double)(t.C.Z - t.A.Z)) * y < 0;
        Vector3f[][] walls = [[new(0, 0, 0), new(0, 100, 0), new(0, 100, 100)], [new(0, 0, 0), new(0, 100, 0), new(-12, 100, 100)], [new(0, 0, 0), new(0, 100, 0), new(12, 100, 100)], [new(0, 0, 0), new(0, 100, 0), new(40, 100, 100)], [new(0, 0, 0), new(0, 100, 0), new(100, 100, 100)], [new(0, 0, 0), new(0, 100, 0), new(150, 100, 100)]];
        int Held() => walls.Count(w => Holds(Spyro.Editor.Core.Exporting.NativeAuthoredMesh.CollisionWinding(w[0], w[1], w[2]), 1, 0)) + walls.Count(w => Holds(Spyro.Editor.Core.Spyro2.Spyro2TerrainCompiler.NativeWinding(w[0], w[1], w[2]), 1, 0));
        Spyro.Editor.Core.Exporting.NativeAuthoredMesh.LeanRuleOff = true; int heldBefore; try { heldBefore = Held(); } finally { Spyro.Editor.Core.Exporting.NativeAuthoredMesh.LeanRuleOff = false; }
        Vector3f[] under = [new(0, 0, 0), new(0, 100, 0), new(250, 100, 100)], cap = walls[4];
        bool stays = !Spyro.Editor.Core.Exporting.NativeAuthoredMesh.LeansOver(under[0], under[1], under[2]) && !Spyro.Editor.Core.Exporting.NativeAuthoredMesh.LeansOver(cap[0], cap[1], cap[2], true);
        check(Held() == 12 && heldBefore == 4 && stays, $"places: a wall leaning over the room, up to 60 degrees, holds Spyro ({Held()} of 12 walls; by the rule before {heldBefore}); flatter undersides and turned two-sided faces {(stays ? "stay" : "CHANGED")}");

        // Joined gate to gate.
        var other = new RealPlace
        {
            Id = place.Id + " b", Name = place.Name, Game = place.Game, Level = place.Level, LevelName = place.LevelName, Rim = place.Rim, Openings = place.Openings, Through = place.Through, Floor = place.Floor, Radius = place.Radius, Roles = place.Roles,
            Faces = place.Faces, Thumbs = place.Thumbs, Averages = place.Averages,
        };
        var joint = PlaceJoin.Of(place, 0, other, 0, false, false);
        check(joint is { Parts.Count: 2 } && joint.Floor.Length >= 2 * place.Floor.Length && joint.Openings.Count == 0 && joint.Faces.Count > 2 * place.Faces.Count,
            $"places: two courts join gate to gate, with a passage between ({(joint == null ? "no joint" : $"{joint.Faces.Count} faces, {joint.Openings.Count} openings")})");

        var plainly = PlaceJoin.Of(banded, 0, banded, 0, false, false); int across = plainly?.Faces.Count(f => f.Picture == edge && Up(f) > 0.9) ?? -1;
        check(across == 2 * bands.Far, $"places: nor across the passage between two joined places ({across} faces of another ground in it, {2 * bands.Far} of them elsewhere)");

        // A level of it, and the same level without.
        var carriers = new PictureCarriers([.. Enumerable.Range(0, 60).Select(k => (10 + 2 * (k % 30), 100 + k))], Path.Combine(temp, "pictures"));
        var options = new RandomLevelOptions { Seed = 3, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "artisans" };
        var none = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, scenery: loaded);
        var bare = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, scenery: library);
        check(none.Report.Places.Count == 0 && none.Scene.Fingerprint() == bare.Scene.Fingerprint(), "places: none asked for: the level is what it always was");
        var made = RandomLevelGenerator.Generate(options with { GivenPlaces = new([back]) }, catalog, carriers, compile: false, scenery: loaded);
        var met = PlaceBlend.Last; PlaceBlend.RuleOff = true;
        try { RandomLevelGenerator.Generate(options with { GivenPlaces = new([back]) }, catalog, carriers, compile: false, scenery: loaded); } finally { PlaceBlend.RuleOff = false; }
        var apart = PlaceBlend.Last;
        check(apart.Corners > 0 && apart.After == apart.Before && apart.After > 2, $"places: by the rule before, grass and path beside the court end at a line ({apart.Corners} shared corners, {apart.After:0.0} apart)");
        check(met.Corners > 0 && met.After < met.Before / 2, $"places: grass and path beside the court have one colour where they meet ({met.Corners} shared corners, {met.Before:0.0} apart before, {met.After:0.0} now)");
        // Two courts with one opening each leave nowhere to go on: one of them gives way, or it is told; never made land without a word.
        RealPlace Shut(string id) => new()
        {
            Id = id, Name = id, Game = back.Game, Level = back.Level, LevelName = back.LevelName, Look = back.Look, Kind = back.Kind, At = back.At, Rim = back.Rim, Openings = [back.Openings[0]], Through = [], Floor = back.Floor,
            Radius = back.Radius, Roles = back.Roles, Thumbs = back.Thumbs, Averages = back.Averages, Faces = back.Faces,
        };
        RandomLevelResult TwoShut() => RandomLevelGenerator.Generate(options with { GivenPlaces = new([Shut("shut a"), Shut("shut b")]) }, catalog, carriers, compile: false, scenery: loaded);
        PlaceDealer.SilentRuleOff = true; RandomLevelResult shutBefore; try { shutBefore = TwoShut(); } finally { PlaceDealer.SilentRuleOff = false; }
        var shutNow = TwoShut(); bool ShutTold(RandomLevelResult r) => r.Report.Notes.Any(n => n.Contains("own places could not be joined", StringComparison.Ordinal));
        check(shutBefore.Report.Places.Count == 0 && !ShutTold(shutBefore) && (shutNow.Report.Places.Count > 0 || ShutTold(shutNow)), $"places: two dead ends do not go together: by the rule before {shutBefore.Report.Places.Count} stand and nothing is told; now {shutNow.Report.Places.Count} stand{(ShutTold(shutNow) ? ", and it is told" : "")}");
        const string without = "could not have their own pictures";
        check(made.Report.Places.Count == 1 && made.Report.Places[0].Id == place.Id && made.Report.Unreached == 0 && made.Report.NoWayBack == 0, $"places: a level stands round the court, every floor reached both ways ({made.Report.Summary})");
        check(!made.Report.Notes.Any(n => n.Contains(without, StringComparison.Ordinal)) && made.Pictures.Count(p => p.Path.Contains($"-spyro2-17-", StringComparison.Ordinal)) >= 2, "places: the court shows its own pictures");
        var again = RandomLevelGenerator.Generate(options with { GivenPlaces = new([back]) }, catalog, carriers, compile: false, scenery: loaded);
        check(again.Scene.Fingerprint() == made.Scene.Fingerprint(), "places: the same seed makes the same level");
        File.Delete(Path.Combine(folder, File_(wall)));
        var worse = RandomLevelGenerator.Generate(options with { GivenPlaces = new([back]) }, catalog, carriers, compile: false, scenery: loaded);
        check(worse.Report.Notes.Any(n => n.Contains(without, StringComparison.Ordinal)), "places: a picture that is not there is told, not passed over");
        check(loaded.WithoutFiles().SequenceEqual([place.Id]), "places: the library knows which place lost a picture");
        check(SceneryLibrary.Load(folder)!.Places.Count == 0, "places: a place without one of its pictures is not offered");
        // The other two tabs: the compiler finds the nearest colour there, and the report says so.
        var hosted = RandomLevelGenerator.Generate(options with { GivenPlaces = new([back]), ForGame = SceneryGame.Spyro2, HostLevel = "Colossus" }, catalog, compile: false, scenery: loaded);
        check(hosted.Report.Notes.Any(n => n.Contains(without, StringComparison.Ordinal)), "places: told on the Spyro 2 tab as well");
        // A Random Game takes no place twice, and its levels share them: the last has as many as the first.
        Rgba32[] painted = [.. Enumerable.Range(0, 64 * 64).Select(i => new Rgba32(150, 140, (byte)(120 + i % 8), 255))];
        TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(folder, File_(wall)), 64, 64, painted).GetAwaiter().GetResult();
        RealPlace Named(RealPlace p, string id, string from, int more = 0) => new()
        {
            Id = id, Name = id, Game = p.Game, Level = from, LevelName = from, Look = p.Look, Kind = p.Kind, At = p.At, Rim = p.Rim, Openings = p.Openings, Through = p.Through, Floor = p.Floor, Radius = p.Radius,
            Roles = p.Roles.ToDictionary(r => r.Key + more, r => r.Value), Thumbs = p.Thumbs.ToDictionary(t => t.Key + more, t => t.Value), Averages = p.Averages.ToDictionary(t => t.Key + more, t => t.Value),
            Faces = [.. p.Faces.Select(f => f.Picture < 0 ? f : f with { Picture = f.Picture + more })],
        };
        var town = Enumerable.Range(0, 9).Select(k => Named(back, $"court {k}", $"Level {k}")).ToList();
        PlaceStore.Save(folder, [(SceneryGame.Spyro2, Host)], full, town);
        var many = SceneryLibrary.Load(folder)!; var game = new List<RandomGameMade>(); int[] levels = [11, 12, 13, 14, 15];
        foreach (int id in levels)
        {
            var asked = RandomGameOptions.Without(options with { Seed = id, Places = PlacesMix.Many, Looks = null }, game, id, levels);
            var got = PlaceDealer.Deal(asked, many, LevelThemes.Find("artisans")!, LevelStyle.Valley, true, RandomLevelGenerator.TextureBudget, 0);
            game.Add(new() { LevelId = id, Name = $"LEVEL {id}", Places = got?.Places.Select(p => p.Id).ToList(), Told = RandomGameTold.Of(asked) });
        }
        var each = game.Select(m => m.Places?.Count ?? 0).ToList(); var used = game.SelectMany(m => m.Places ?? []).ToList();
        check(used.Count == used.Distinct().Count() && each.Min() >= 1 && each.Max() - each.Min() <= 1, $"places: nine places over a game's five levels, none twice, none without ({string.Join(" ", each)})");
        // Any level of the game made again the same way has the places it had (it was told of all the others' and took other ones);
        // from another seed, or by a game of an older version, it keeps off all the others'. The game's file holds what it was told.
        var recorded = RandomGameRecord.FromJson(new RandomGameRecord { Host = "yotd", Seed = 1, Made = game }.ToJson())!.Made;
        var askedAgain = levels.Select(id => (Id: id, Asked: RandomGameOptions.Without(options with { Seed = id, Places = PlacesMix.Many, Looks = null }, recorded, id, levels))).ToList();
        var redealt = askedAgain.Select(a => PlaceDealer.Deal(a.Asked, many, LevelThemes.Find("artisans")!, LevelStyle.Valley, true, RandomLevelGenerator.TextureBudget, 0)?.Places.Select(p => p.Id).ToList()).ToList();
        check(redealt.Zip(game).All(p => (p.First ?? []).SequenceEqual(p.Second.Places ?? [])) && askedAgain.All(a => (a.Asked.NotNames ?? new HashSet<string>()).SetEquals(levels.Where(l => l < a.Id).Select(l => $"LEVEL {l}"))),
            $"places: each level made again the same way has the same places and may have the same name ({string.Join(" ", redealt.Select(p => p?.Count ?? 0))})");
        var anotherWay = RandomGameOptions.Without(options with { Seed = 99, Places = PlacesMix.Many }, recorded, 12, levels);
        var older = RandomGameOptions.Without(options with { Seed = 12, Places = PlacesMix.Many }, recorded.Select(m => m with { Told = null }), 12, levels);
        check(new[] { anotherWay, older }.All(o => o.PlaceShare == 1 && o.NotNames!.Count == 4 && recorded.Where(m => m.LevelId != 12).SelectMany(m => m.Places ?? []).All(o.NotPlaces!.Contains)),
            "places: made again another way it keeps off every other level's places and names");
        check(RandomGameOptions.Without(options, [new() { LevelId = 12 }], 12, levels) == options, "places: a game without places asks for its levels as before");

        // No two levels of a game with the same name (seed 612230442's Spyro 2 game had two of TWILIGHT COVE); the level is the same but for it.
        var alone = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, scenery: loaded);
        var told = RandomGameOptions.Without(options, [new() { LevelId = 11, Name = alone.Scene.Name }, new() { LevelId = 12, Name = "OWN NAME" }], 12, levels);
        var renamed = RandomLevelGenerator.Generate(told, catalog, carriers, compile: false, scenery: loaded);
        check(told.NotNames?.SetEquals([alone.Scene.Name]) == true && renamed.Scene.Name != alone.Scene.Name && RandomLevelGenerator.IsLevelName(renamed.Scene.Name) && renamed.Report.Summary.StartsWith(renamed.Scene.Name, StringComparison.Ordinal),
            $"names: {alone.Scene.Name} is in the game already, so this one is {renamed.Scene.Name}");
        check(renamed.Scene.Surfaces.Count == alone.Scene.Surfaces.Count && renamed.Scene.Surfaces.Zip(alone.Scene.Surfaces).All(p => p.First.Vertices.SequenceEqual(p.Second.Vertices) && Equals(p.First.Material, p.Second.Material))
            && renamed.Scene.Spawn == alone.Scene.Spawn && RandomLevelGenerator.Generate(told with { Name = alone.Scene.Name }, catalog, carriers, compile: false, scenery: loaded).Scene.Name == alone.Scene.Name,
            "names: nothing else about the level changes, and a name typed by hand stays");

        // A place more or fewer in the library changes only the levels that have it; a level's second room may come, never a third.
        List<string> Dealt(List<RealPlace> of, long seed) { string f = Path.Combine(temp, "some"); if (Directory.Exists(f)) Directory.Delete(f, true); CopyAll(folder, f); PlaceStore.Save(f, [(SceneryGame.Spyro2, Host)], full, of);
            return PlaceDealer.Deal(options with { Seed = seed, Places = PlacesMix.Many, Size = LevelSize.Medium }, SceneryLibrary.Load(f), LevelThemes.Find("artisans")!, LevelStyle.Valley, true, RandomLevelGenerator.TextureBudget, 0)?.Places.Select(p => p.Id).ToList() ?? []; }
        int kept = 0, tries = 0;
        for (int seed = 21; seed < 26; seed++)
        {
            var had = Dealt(town, seed); var spare = town.First(p => !had.Contains(p.Id));
            tries++; if (had.Count > 1 && had.SequenceEqual(Dealt([.. town.Where(p => p != spare)], seed))) kept++;
        }
        check(kept == tries, $"places: a place taken out of the library changes no level that did not have it ({kept} of {tries})");
        // (With a way through, so that no dead end's limit counts.)
        RealPlace Through(string id, string from) { var p = Named(back, id, from); return new()
        {
            Id = p.Id, Name = p.Name, Game = p.Game, Level = p.Level, LevelName = p.LevelName, Look = p.Look, Kind = p.Kind, At = p.At, Rim = p.Rim, Openings = [p.Openings[0], p.Openings[0]], Through = [[true, true], [true, true]],
            Floor = p.Floor, Radius = p.Radius, Roles = p.Roles, Thumbs = p.Thumbs, Averages = p.Averages, Faces = p.Faces,
        }; }
        var kin = Dealt([Through("a1", "Level A"), Through("a2", "Level A"), Through("a3", "Level A"), Through("b1", "Level B")], 21);
        check(kin.Count == 3 && kin.Contains("b1") && Dealt([Through("a1", "Level A"), Through("a2", "Level A")], 21).Count == 1, $"places: two rooms of a level at most, and only beside another level's ({string.Join(", ", kin)})");

        // The order the library was made in does not matter: its places and pictures the other way round, the same level.
        string turned = Path.Combine(temp, "turned"); CopyAll(folder, turned);
        var backwards = full.Pictures.Reverse().ToList(); var place2 = Enumerable.Range(0, full.Pictures.Count).ToDictionary(k => k, k => full.Pictures.Count - 1 - k);
        RealPlace Turned(RealPlace p) { var q = Named(p, p.Id, p.LevelName); return new()
        {
            Id = q.Id, Name = q.Name, Game = q.Game, Level = q.Level, LevelName = q.LevelName, Look = q.Look, Kind = q.Kind, At = q.At, Rim = q.Rim, Openings = q.Openings, Through = q.Through, Floor = q.Floor, Radius = q.Radius,
            Roles = q.Roles.ToDictionary(r => place2[r.Key], r => r.Value), Thumbs = q.Thumbs.ToDictionary(t => place2[t.Key], t => t.Value), Averages = q.Averages.ToDictionary(t => place2[t.Key], t => t.Value),
            Faces = [.. q.Faces.Select(f => f.Picture < 0 ? f : f with { Picture = place2[f.Picture] })],
        }; }
        PlaceStore.Save(turned, [(SceneryGame.Spyro2, Host)], new SceneryLibrary { Pictures = backwards }, [.. town.AsEnumerable().Reverse().Select(Turned)]);
        byte[] Kept(string of) => File.ReadAllBytes(Path.Combine(of, PlaceStore.FileName));
        check(Kept(folder).SequenceEqual(Kept(turned)), "places: cut in another order, the library's file is the same");
        var wanted = options with { Seed = 5, Places = PlacesMix.Many };
        var one = RandomLevelGenerator.Generate(wanted, catalog, carriers, compile: false, scenery: many);
        var two = RandomLevelGenerator.Generate(wanted, catalog, carriers, compile: false, scenery: SceneryLibrary.Load(turned));
        check(one.Report.Places.Count > 0 && one.Report.Places.Select(p => p.Id).SequenceEqual(two.Report.Places.Select(p => p.Id)) && one.Scene.Fingerprint() == two.Scene.Fingerprint(),
            $"places: a library made in another order makes the same level ({string.Join(", ", one.Report.Places.Select(p => p.Id))})");
        // (Its floors are taken for farther than they are, so that what stands on them is painted over them: as its own level has it.)
        int Farther(IEnumerable<SceneryFace> of) => of.Count(f => Up(f) > 0.9 && f.Corners.Max(c => c.Z) < 20 && f.Order == 2); bool Flat(AuthoredSurface q) => SceneryCutter.Up(q.Vertices, q.FrontReversed) > 0.9 && q.Group == null;
        int farTold = one.Report.Places.Sum(q => Farther(many!.Places.First(m => m.Id == q.Id).Faces)), farKept = one.Scene.Surfaces.Count(q => Flat(q) && q.Order >= 2), farMade = one.Scene.Surfaces.Count(q => Flat(q) && q.Order == 1);
        check(Farther(place.Faces) > 60 && Farther(back.Faces) == Farther(place.Faces) && farKept >= farTold * 0.8 && farTold > 0 && farMade > 100,
            $"places: a floor keeps how much farther the game takes it for ({Farther(back.Faces)} of {Farther(place.Faces)} read back; {farKept} of {farTold} in a level, {farMade} of its made ground)");
        check(PlaceGaps.Last.Climbing == 0, $"places: no mended ground climbs in it ({PlaceGaps.Last.Laid} squares)");
        PlaceGapCases.Run(check);
        PlaceTrapCases.Run(check);
    }

    private static void CopyAll(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        { string at = Path.Combine(to, Path.GetRelativePath(from, file)); Directory.CreateDirectory(Path.GetDirectoryName(at)!); File.Copy(file, at); }
    }
}
