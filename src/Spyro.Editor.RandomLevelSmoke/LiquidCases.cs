using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Liquids are liquids (2026-11-24, the owner: "If its water, it should be only a water type, same with swamp, lava,
/// etc. It should never pull from other textures like buildings and solid ground."), without a disc: the reviewed and
/// measured liquid textures (<see cref="TextureNature.LiquidOf(ThemeTexture?)"/>); a look whose level's water is a wall's
/// stone takes the nearest liquid of the kind from another look; a level's water, lava and ooze on Spyro the Dragon's tab
/// drawn only with liquids of their own kind, carried or stood in (lava's stand-in was the nearest ground); a castle's ponds
/// banked in rock and lakes bedded in sand and earth; a hosted ground's liquids taking only the level's own liquid of their
/// kind and no other face a liquid (made-up level textures); the same seed the same level, only liquids, banks and beds drawn
/// otherwise (<see cref="TextureNature.LiquidRuleOff"/>: as test build 21 made them).</summary>
internal static class LiquidCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check, string temp)
    {
        Reviewed(check);
        var looks = MadeUpLooks(temp);
        Looks(looks, check);
        Spyro1Tab(catalog, looks, temp, check);
        Banks(catalog, check);
        Hosted(check);
    }

    private static void Reviewed(Action<bool, string> check)
    {
        var kinds = new[] { SurfaceRole.Water, SurfaceRole.Lava, SurfaceRole.Goo };
        check(LevelThemes.All.All(t => kinds.All(k => TextureNature.IsLiquid(t.Textures[k], k))),
            "liquids: every Spyro the Dragon look's water, lava and ooze is that liquid (Artisans' and Stone Hill's water a picture the levels paint blue)");
        check(LevelThemes.All.All(t => t.Textures.Where(r => !TextureNature.IsLiquidJob(r.Key) && r.Key != SurfaceRole.Charge).All(r => TextureNature.LiquidOf(r.Value) == null)),
            "liquids: no Spyro the Dragon look's ground, path, rock, wall, roof, wood or tree is a liquid");
        check(TextureNature.MeasuredLiquid(0, 0, 0, 101_971, 0, 0) == SurfaceRole.Water && TextureNature.MeasuredLiquid(0, 64_884, 77_549, 0, 118_324, 0) == null
            && TextureNature.MeasuredLiquid(0, 23_900, 0, 0, 0, 82_259) == SurfaceRole.Goo && TextureNature.MeasuredLiquid(26_714, 187_398, 0, 1_547, 0, 0) == null
            && TextureNature.MeasuredLiquid(0, 0, 0, 0, 306_730, 0) == SurfaceRole.Lava,
            "liquids: measured, a texture is the liquid most of its area lies on (Idol Springs' water; not Fracture Hills' swirled rock, 45% on lava and the rest its walls and overhangs; Charmed Ridge's stone, 1% on water)");
        check(TextureNature.LiquidOf(new ThemeTexture("spyro2:scorch", 6) { Liquid = SurfaceRole.Goo }) == null && TextureNature.LiquidOf(new ThemeTexture("yotd:desertruins", 8)) == SurfaceRole.Lava
            && TextureNature.LiquidOf(new ThemeTexture("spyro2:glimmer", 30) { Liquid = SurfaceRole.Water }) == SurfaceRole.Water,
            "liquids: the review overrules the measure (Scorch's speckled ground over its sinking sand is no ooze) and names the rest (Desert Ruins' bubbling lava); an unreviewed texture is its measure");
        check(TextureNature.LiquidOf(AuthoredSurfaceKind.SwimWater) == SurfaceRole.Water && TextureNature.LiquidOf(AuthoredSurfaceKind.DeadlyLava) == SurfaceRole.Lava
            && TextureNature.LiquidOf(AuthoredSurfaceKind.Ooze) == SurfaceRole.Goo && TextureNature.LiquidOf(AuthoredSurfaceKind.Supercharge) == null,
            "liquids: a face's ground says which liquid it is (swum and deadly water water; lava; ooze; a supercharge ramp none)");
    }

    /// <summary>Made-up measured levels with pictures: Year of the Dragon's Charmed Ridge, whose only texture on water is a
    /// wall's stone (1% of it) and whose ooze is bubbling blue; Spyro 2's Idol Springs (see-through water) and Magma Cone (lava).</summary>
    internal static RandomLevelLooks MadeUpLooks(string folder)
    {
        Directory.CreateDirectory(folder);
        static ColorRgba C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        static Spyro2LookTexture T(int id, ColorRgba avg, int floor = 0, int wall = 0, int water = 0, int hot = 0, int sink = 0, bool see = false) =>
            new(id, avg, [.. Enumerable.Range(0, 6).Select(k => C(70 + 14 * k, 70 + 14 * k, 70 + 14 * k))], floor, wall, 0, water, hot, sink, see);
        string Picture(string game, int index, int id, ColorRgba c)
        {
            string path = Path.Combine(folder, $"{game}-{index:00}-{id:000}.png");
            if (!File.Exists(path))
                TerrainTexturePngWriter.WriteRgbaAsync(path, 64, 64, [.. Enumerable.Range(0, 64 * 64).Select(i => new Rgba32((byte)Math.Min(255, c.R + i % 7), c.G, c.B, 255))]).GetAwaiter().GetResult();
            return path;
        }
        LevelTheme Make(int index, string name, bool yotd, SurfaceRole liquid, params Spyro2LookTexture[] textures)
        {
            var level = new Spyro2LookLevel(index, name, (yotd ? 97 : 15) + 2 * index, Spyro2Looks.RolesOf(textures)!, textures, C(80, 120, 200), C(60, 100, 230), C(140, 170, 240), C(100, 120, 160), liquid);
            string game = yotd ? "s3" : "s2";
            return yotd ? RandomLevelLooks.YotdTheme(level, id => Picture(game, index, id, level.Texture(id)!.Average), null)
                : RandomLevelLooks.Theme(level, id => Picture(game, index, id, level.Texture(id)!.Average), null);
        }
        var idol = Make(2, "Idol Springs", false, SurfaceRole.Water, T(3, C(96, 150, 70), floor: 500_000), T(12, C(150, 140, 130), wall: 240_000), T(45, C(38, 92, 165), water: 101_971, see: true));
        var magma = Make(17, "Magma Cone", false, SurfaceRole.Lava, T(3, C(110, 90, 70), floor: 500_000), T(12, C(120, 100, 90), wall: 240_000), T(64, C(157, 121, 42), hot: 138_007));
        var charmed = Make(22, "Charmed Ridge", true, SurfaceRole.Goo, T(3, C(90, 140, 80), floor: 500_000), T(12, C(150, 145, 130), wall: 240_000),
            T(54, C(137, 158, 155), floor: 26_714, wall: 187_398, water: 1_547), T(50, C(52, 169, 249), wall: 7_056, sink: 177_947));
        return new([idol, magma], [charmed]);
    }

    private static void Looks(RandomLevelLooks looks, Action<bool, string> check)
    {
        var charmed = looks.Find("yotd:charmedridge")!;
        var standIn = charmed.LiquidStandIns?.GetValueOrDefault(SurfaceRole.Water);
        check(charmed.Textures[SurfaceRole.Water] is { Id: 54 } own && TextureNature.LiquidOf(own) == null && standIn != null && TextureNature.IsLiquid(standIn, SurfaceRole.Water),
            $"liquids: a look whose level's water is a wall's stone (Charmed Ridge's) has another look's water standing by ({(standIn == null ? "none" : TextureNature.KeyOf(standIn))})");
        var fixedUp = TextureNature.WithLiquids(charmed);
        check(new[] { SurfaceRole.Water, SurfaceRole.Lava, SurfaceRole.Goo }.All(k => TextureNature.IsLiquid(fixedUp.Textures[k], k)) && fixedUp.Textures[SurfaceRole.Goo].Id == 50
            && fixedUp.Textures[SurfaceRole.Ground] == charmed.Textures[SurfaceRole.Ground],
            "liquids: with the rule its water, lava and ooze are each a liquid of the kind (its own bubbling ooze kept, its ground as it was)");
        check(LevelThemes.All.All(t => ReferenceEquals(TextureNature.WithLiquids(t), t)) && ReferenceEquals(TextureNature.WithLiquids(looks.Find("spyro2:idolsprings")!), looks.Find("spyro2:idolsprings")),
            "liquids: a look whose liquids are its own liquids is left as it is");
        var mix = looks.Find("mix:yotd:charmedridge+stonehill");
        check(mix != null && TextureNature.IsLiquid(TextureNature.WithLiquids(mix).Textures[SurfaceRole.Water], SurfaceRole.Water), "liquids: a mix with that look's floors has the liquid standing by too");
    }

    private static void Spyro1Tab(LevelCatalog catalog, RandomLevelLooks looks, string temp, Action<bool, string> check)
    {
        (int Liquid, int NotLiquid, int Wrong) Count(RandomLevelResult r)
        {
            int n = 0, bad = 0, wrong = 0;
            foreach (var (wanted, shown) in r.FaceLiquids)
            {
                if (wanted == null) continue;
                n++;
                if (shown == null) bad++; else if (shown != wanted) wrong++;
            }
            return (n, bad, wrong);
        }
        RandomLevelResult Make(RandomLevelOptions o, PictureCarriers? carriers, bool off)
        {
            TextureNature.LiquidRuleOff = off;
            try { return RandomLevelGenerator.Generate(o, catalog, carriers, compile: false, looks: looks); }
            finally { TextureNature.LiquidRuleOff = false; }
        }
        // Spyro the Dragon's looks, each with water, lava or ooze in turn.
        int liquid = 0, bad = 0;
        var kinds = new[] { SurfaceRole.Water, SurfaceRole.Lava, SurfaceRole.Goo };
        for (int i = 0; i < LevelThemes.All.Count; i++)
        {
            var r = Make(new RandomLevelOptions { Seed = 60 + i, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = LevelThemes.All[i].Key, Hazards = true, Rivers = true, Liquid = kinds[i % 3] }, null, false);
            var (n, s, w) = Count(r);
            liquid += n; bad += s + w;
        }
        check(liquid > 0 && bad == 0, $"liquids: Spyro the Dragon's looks draw their water, lava and ooze with liquids of the kind ({bad} of {liquid} faces not)");

        // A look whose level's water is a wall's stone, its pictures carried in spare slots: its water is another look's water.
        var carriers = new PictureCarriers([.. Enumerable.Range(0, 60).Select(k => (12, 100 + k))], Path.Combine(temp, "level"));
        var wet = new RandomLevelOptions { Seed = 7, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "yotd:charmedridge", Hazards = true, Rivers = true, Liquid = SurfaceRole.Water };
        var now = Make(wet, carriers, false);
        var before = Make(wet, carriers, true);
        var (cn, cs, cw) = Count(now);
        var (_, bs, _) = Count(before);
        check(cn > 0 && cs + cw == 0 && bs > 0, $"liquids: Charmed Ridge's look draws its water with water ({cs + cw} of {cn} faces not; {bs} before the rule, its stone)");
        check(SameButLiquid(before, now) is null, $"liquids: the same seed is the same level, only its liquids drawn otherwise ({SameButLiquid(before, now)})");

        // A look's lava a level cannot carry (no spare slots): Spyro the Dragon's lava stands in, not the ground nearest in colour.
        var hot = wet with { Seed = 8, Theme = "spyro2:magmacone", Liquid = SurfaceRole.Lava };
        var lava = Make(hot, null, false);
        var lavaBefore = Make(hot, null, true);
        var (ln, ls, lw) = Count(lava);
        var (_, lbs, _) = Count(lavaBefore);
        check(ln > 0 && ls + lw == 0 && lava.FaceTextures.Any(t => t.Texture == TextureNature.KeyOf(LevelThemes.PlainLava)) && lbs > 0,
            $"liquids: lava a level cannot carry is Spyro the Dragon's lava ({ls + lw} of {ln} faces not; before the rule {lbs} the nearest ground)");
        check(lava.Report.Notes.Any(n => n.Contains("lava", StringComparison.Ordinal) && n.Contains("took Spyro the Dragon's texture nearest in colour instead", StringComparison.Ordinal)),
            "liquids: the summary still says which of the look's textures stood in");
        // The seed's look among all three games (made-up looks), carried and not: no liquid face drawn with anything else.
        int all = 0, off = 0;
        foreach (long seed in new long[] { 21, 22, 23, 24, 25, 26 })
            foreach (var c in new[] { carriers, null })
            {
                var r = Make(new RandomLevelOptions { Seed = seed, Style = LevelStyle.Islands, Size = LevelSize.Small, Looks = LookGames.AllGames, Hazards = true }, c, false);
                var (n, s, w) = Count(r);
                all += n; off += s + w;
            }
        check(all > 0 && off == 0, $"liquids: islands in all three games' looks, carried and not, draw every liquid face with a liquid of its kind ({off} of {all} not)");
    }

    /// <summary>A level made before the liquid rule and with it: null when they have the same faces at the same corners and
    /// every face drawn otherwise is a liquid, or a natural bank or bed; else what differs.</summary>
    internal static string? SameButLiquid(RandomLevelResult before, RandomLevelResult now)
    {
        var a = before.Scene.Surfaces; var b = now.Scene.Surfaces;
        if (a.Count != b.Count) return $"{a.Count} faces before, {b.Count} now";
        int changed = 0, other = 0;
        for (int k = 0; k < a.Count; k++)
        {
            if (!a[k].Vertices.SequenceEqual(b[k].Vertices)) return $"face {k} moved";
            if (Equals(a[k].Material?.SourceWadEntry, b[k].Material?.SourceWadEntry) && Equals(a[k].Material?.TextureId, b[k].Material?.TextureId) && a[k].Material?.Image == b[k].Material?.Image) continue;
            changed++;
            bool liquid = k < now.FaceLiquids.Count && now.FaceLiquids[k].Wanted != null, natural = k < now.FaceTextures.Count && now.FaceTextures[k].Natural;
            if (!liquid && !natural) other++;
        }
        return other == 0 ? null : $"{other} of {changed} faces drawn otherwise are no liquid, bank or bed";
    }

    /// <summary>A castle's ponds lie in rock (their banks natural, not its yards' stonework); a lake's bed is sand and earth,
    /// never a look's paving.</summary>
    private static void Banks(LevelCatalog catalog, Action<bool, string> check)
    {
        RandomLevelResult Make(RandomLevelOptions o, bool off)
        {
            TextureNature.LiquidRuleOff = off;
            try { return RandomLevelGenerator.Generate(o, catalog, compile: false); }
            finally { TextureNature.LiquidRuleOff = false; }
        }
        List<int> BankFaces(RandomLevelResult r)
        {
            var corners = new HashSet<Vector3f>();
            for (int k = 0; k < r.FaceLiquids.Count; k++) if (r.FaceLiquids[k].Wanted != null) foreach (var v in r.Scene.Surfaces[k].Vertices) corners.Add(v);
            return [.. Enumerable.Range(0, Math.Min(r.Faces.Count, r.Scene.Surfaces.Count)).Where(k => r.Faces[k].Wall && r.FaceLiquids[k].Wanted == null
                && r.Faces[k].Zone is not ("bridge" or "house" or "rampart" or "enclosure") && r.Faces[k].Role != SurfaceRole.Wood && r.Scene.Surfaces[k].Vertices.Count(corners.Contains) >= 2)];
        }
        int banks = 0, brick = 0, brickBefore = 0, levels = 0;
        bool same = true;
        foreach (var (look, seed) in new[] { ("hauntedtowers", 3L), ("artisans", 4L), ("loftycastle", 5L), ("townsquare", 6L), ("darkhollow", 7L) })
        {
            var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Castle, Size = LevelSize.Small, Theme = look, Hazards = true, Rivers = true, Liquid = SurfaceRole.Water };
            var now = Make(o, false);
            var before = Make(o, true);
            var nowBanks = BankFaces(now);
            if (nowBanks.Count == 0) continue;
            levels++;
            banks += nowBanks.Count;
            brick += nowBanks.Count(k => now.Faces[k].Role is SurfaceRole.Brick or SurfaceRole.Roof || now.FaceTextures[k].Texture is { } t && TextureNature.IsBuilt(t));
            brickBefore += BankFaces(before).Count(k => before.Faces[k].Role == SurfaceRole.Brick);
            // (A bank of rock is dressed as a cliff, one of brick as a built wall: compared without the dressing.)
            LevelPaint.Off = true;
            try { same &= SameButLiquid(Make(o, true), Make(o, false)) is null; } finally { LevelPaint.Off = false; }
        }
        check(levels >= 3 && banks > 0 && brick == 0 && brickBefore > 0,
            $"liquids: a castle's ponds and rivers are banked in rock, not its stonework ({brick} of {banks} bank faces built in {levels} castles; {brickBefore} brick before the rule)");
        check(same, "liquids: those castles are the same levels, only their banks drawn otherwise");
        // A lake's bed in Town Square's look, whose paths are paving: sand and earth.
        int beds = 0, builtBeds = 0, builtBefore = 0;
        foreach (long seed in new long[] { 11, 12, 13, 14 })
        {
            var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "townsquare", Swimming = true };
            var now = Make(o, false);
            var before = Make(o, true);
            for (int k = 0; k < now.Faces.Count && k < now.FaceTextures.Count; k++)
                if (now.Faces[k].Zone == "bed") { beds++; if (now.FaceTextures[k].Texture is { } t && TextureNature.IsBuilt(t)) builtBeds++; }
            for (int k = 0; k < before.Faces.Count && k < before.FaceTextures.Count; k++)
                if (before.Faces[k].Zone == "bed" && before.FaceTextures[k].Texture is { } t && TextureNature.IsBuilt(t)) builtBefore++;
        }
        check(beds > 0 && builtBeds == 0, $"liquids: a lake's bed is sand, earth and rock, never a look's paving ({builtBeds} of {beds} bed faces built; {builtBefore} before the rule)");
    }

    /// <summary>A hosted ground (Spyro 2's and Year of the Dragon's Random Level Here): a made-up level with a see-through
    /// water, a lava, a teal floor tile nearer the scene's water in colour than the water is, and ground.</summary>
    private static void Hosted(Action<bool, string> check)
    {
        static ColorRgba C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        Spyro2TerrainCompiler.TextureMatch Host(bool measured) => new(-1,
            [(60f, 140f, 60f), (40f, 90f, 160f), (200f, 90f, 30f), (60f, 150f, 150f), (120f, 90f, 60f)],
            [true, false, true, true, true], [[100, 0, 0], [10, 0, 0], [10, 0, 0], [50, 0, 0], [0, 50, 0]],
            measured ? [null, SurfaceRole.Water, SurfaceRole.Lava, null, null] : null);
        int index = 0;
        Spyro2TerrainCompiler.Face Floor(ColorRgba colour, AuthoredMaterial material, AuthoredSurfaceKind? kind)
        {
            float x = 200 * index++;
            Vector3f[] p = [new(x, 0, 0), new(x + 100, 0, 0), new(x + 100, 100, 0), new(x, 100, 0)];
            return new(index - 1, p, [colour, colour, colour, colour], [colour, colour, colour, colour], material, colour, kind, false, false, kind == null && colour.B > 160, null);
        }
        var water = new AuthoredMaterial(999, 1); var lava = new AuthoredMaterial(999, 2); var ground = new AuthoredMaterial(999, 3);
        List<Spyro2TerrainCompiler.Face> faces =
        [
            .. Enumerable.Range(0, 6).Select(_ => Floor(C(50, 130, 170), water, AuthoredSurfaceKind.SwimWater)),
            // (A sea far out: no ground of its own, the shore water's texture.)
            .. Enumerable.Range(0, 4).Select(_ => Floor(C(50, 130, 170), water, null)),
            .. Enumerable.Range(0, 4).Select(_ => Floor(C(190, 80, 40), lava, AuthoredSurfaceKind.Lava)),
            // (Ground painted near the lava's colour.)
            .. Enumerable.Range(0, 5).Select(_ => Floor(C(195, 95, 35), ground, null)),
        ];
        Dictionary<Spyro2TerrainCompiler.Face, int> Assign(bool off, bool measured)
        {
            TextureNature.LiquidRuleOff = off;
            try { return Host(measured).Assign(faces, null); }
            finally { TextureNature.LiquidRuleOff = false; }
        }
        var now = Assign(false, true);
        var before = Assign(true, true);
        check(faces.Take(10).All(f => now[f] == 1) && faces.Skip(10).Take(4).All(f => now[f] == 2),
            $"liquids: a hosted ground's water (and the sea far out) takes the level's own water, see-through as the level draws it, its lava the level's lava ({string.Join(",", faces.Select(f => now[f]))})");
        check(faces.Skip(14).All(f => now[f] is not (1 or 2)), "liquids: no other face of a hosted ground takes a liquid, however near in colour");
        check(faces.Take(6).All(f => before[f] == 3) && faces.Skip(14).All(f => before[f] == 2),
            "liquids: before the rule the water took the teal floor tile nearest in colour and the ground the lava (test build 21)");
        var notMeasured = Assign(false, false);
        check(faces.All(f => notMeasured[f] == before[f]), "liquids: a level whose textures were not measured is matched as before");
        var report = Host(true).LiquidFaces(now);
        check(report.Count == 14 && report.All(l => l.Shown == l.Wanted && !l.Brought) && Spyro2TerrainCompiler.TextureMatch.LiquidNote(report, "Made-up Level") == null,
            $"liquids: the compile reports each liquid face and what it became ({report.Count})");
        var dry = new Spyro2TerrainCompiler.TextureMatch(-1, [(60f, 140f, 60f), (60f, 150f, 150f)], [true, true], [[100, 0, 0], [50, 0, 0]], [null, null]);
        var dryFaces = dry.Assign(faces, null);
        check(Spyro2TerrainCompiler.TextureMatch.LiquidNote(dry.LiquidFaces(dryFaces), "Glimmer") is { } note && note.Contains("Glimmer has no water or lava", StringComparison.Ordinal),
            "liquids: a level with no liquid of its own says so in the report");
    }
}
