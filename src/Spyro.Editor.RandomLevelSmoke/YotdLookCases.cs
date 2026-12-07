using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Random levels in Year of the Dragon's looks, without a disc: a made-up measured Year of the Dragon level
/// (Sunny Villa's entry, made-up textures and pictures written here, saved and read back as a project keeps them) as a
/// look, carried in a Spyro the Dragon level's spare texture slots with its sky or standing in, brought in as pictures on
/// the Spyro 2 tab; mixes with the other two games; "Surprise me from Year of the Dragon", "all three games" and "mix all
/// three games"; the old choices unchanged when Year of the Dragon's looks are there; and plain words without the disc.</summary>
internal static class YotdLookCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        var levels = YearOfTheDragonLooks.LookLevels().ToList();
        check(levels.Count == 28 && levels.Any(l => l.Name == "Sunny Villa") && levels.Any(l => l.Name == "Sunrise Spring Home") && !levels.Any(l => l.Name.Contains("Speedway", StringComparison.Ordinal))
            && !levels.Any(l => l.Name is "Buzz's Dungeon" or "Sorceress's Lair"),
            $"Year of the Dragon's looks: its homeworlds, levels and the Super Bonus Round give a look ({levels.Count}), not its speedways or boss arenas");
        string folder = Path.Combine(Path.GetTempPath(), "spyro-yotdlooks-" + Guid.NewGuid().ToString("N"));
        // (The made-up level's texture numbers are the real Sunny Villa's and Glimmer's, whose roles differ from the jobs made up for them here: off
        // with the role rule, which TextureRoleCases checks.)
        TextureRoles.RuleOff = true;
        try
        {
            var (yotd, spyro2) = MadeUp(folder, check);
            if (yotd == null || spyro2 == null) return;
            var looks = RandomLevelLooks.From(spyro2, yotd);
            var twoGames = RandomLevelLooks.From(spyro2);
            check(looks.Yotd.Count == 1 && looks.Spyro2.Count == 1 && looks.All.Count == twoGames.All.Count && looks.AllThree.Count == looks.All.Count + 1,
                "Year of the Dragon's looks: a third list beside Spyro 2's; \"both games\" stays Spyro the Dragon's and Spyro 2's");
            var villa = looks.Find("yotd:sunnyvilla");
            check(villa is { Game: SceneryGame.YearOfTheDragon, Title: "Year of the Dragon's Sunny Villa", YotdLevel: "Sunny Villa", Spyro2Level: null } && villa.Partner != null
                && LevelThemes.Find(villa.Partner) != null && villa.NativeSky != null && File.Exists(villa.NativeSky),
                $"Year of the Dragon's looks: a Year of the Dragon level is a look, with a Spyro the Dragon look beside it ({villa?.Partner}) and its own sky kept for Spyro 2");
            if (villa == null) return;
            check(villa.Textures[SurfaceRole.Ground] is { Picture: not null, Entry: 99, Id: 3, Level: "yotd:sunnyvilla", Instead: { Picture: null } } && villa.Textures[SurfaceRole.Cliff].Id == 12
                && villa.Textures[SurfaceRole.Leaves].Picture == null && villa.Textures[SurfaceRole.Water] is { Id: 20, Picture: not null },
                "Year of the Dragon's looks: its ground, rock and water are its own textures (each with a Spyro the Dragon stand-in); made trees take the partner's leaves");

            // In Spyro the Dragon with spare texture slots: the look's pictures ride in them; its sky comes with it.
            string carried = Path.Combine(folder, "level");
            var carriers = new PictureCarriers([.. Enumerable.Range(0, 60).Select(k => (12, 100 + k))], carried);
            var options = new RandomLevelOptions { Seed = 61, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "yotd:sunnyvilla" };
            var made = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, looks: looks);
            var images = made.Materials.Where(m => m.Image != null).ToList();
            check(images.Count >= 4 && images.All(m => m.SourceWadEntry == 12 && m.Image!.StartsWith(carried, StringComparison.Ordinal))
                && made.Scene.Surfaces.Any(s => s.Material?.Image is { } p && p.Contains("-yotd-99-003", StringComparison.Ordinal)),
                $"Year of the Dragon's looks: in Spyro the Dragon its {images.Count} textures ride in spare texture slots; the floor is Sunny Villa's ground");
            check(made.Scene.CustomSky is { } sky && sky.SequenceEqual(villa.Sky!) && made.Scene.SkyColor == villa.SkyBackground,
                "Year of the Dragon's looks: it brings Sunny Villa's sky (in Spyro the Dragon's sky format) and its background colour");
            check(made.Report is { LookGame: SceneryGame.YearOfTheDragon, Spyro2Level: null, LookStandIns: 0 } && made.Report.ObjectsLevel == villa.Partner
                && made.Report.Summary.Contains("in the style of Year of the Dragon's Sunny Villa", StringComparison.Ordinal),
                "Year of the Dragon's looks: the summary names the look; Random objects starts on the Spyro the Dragon look beside it");
            check(RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, looks: looks).Scene.Fingerprint() == made.Scene.Fingerprint(),
                "Year of the Dragon's looks: the same seed and look make the same level");
            var bare = RandomLevelGenerator.Generate(options, catalog, null, compile: false, looks: looks);
            check(bare.Materials.All(m => m.Image == null) && bare.Report.LookStandIns > 0 && bare.Report.Summary.Contains("Year of the Dragon's Sunny Villa came with", StringComparison.Ordinal),
                "Year of the Dragon's looks: without spare slots Spyro the Dragon's nearest textures stand in, and the summary says so");
            // On the Spyro 2 tab: brought in as pictures (Spyro 2's compiler takes them in as new textures).
            var onSpyro2 = RandomLevelGenerator.Generate(options with { ForGame = SceneryGame.Spyro2, HostLevel = "Glimmer", Seed = 62 }, catalog, compile: false, looks: looks);
            check(onSpyro2.Materials.Any(m => m.SourceWadEntry == 99 && m.TextureId == 3 && m.Image != null && File.Exists(m.Image)) && onSpyro2.Report.Spyro2Level == null
                && onSpyro2.Report.LookGame == SceneryGame.YearOfTheDragon,
                "Year of the Dragon's looks: in a Spyro 2 level its textures come as pictures (no Spyro 2 sky is named for it)");

            // Mixes with the other two games.
            var mix = looks.Find("mix:yotd:sunnyvilla+stonehill");
            check(mix is { Game: SceneryGame.YearOfTheDragon, Partner: "stonehill" } && mix.Textures[SurfaceRole.Ground].Picture != null && mix.Textures[SurfaceRole.Cliff].Level == "stonehill"
                && mix.NativeSky == villa.NativeSky && mix.Title.Contains("Sunny Villa", StringComparison.Ordinal),
                $"Year of the Dragon's looks: a mix takes Sunny Villa's ground (and sky) and Stone Hill's rock ({mix?.Title})");
            var mix2 = looks.Find("mix:spyro2:glimmer+yotd:sunnyvilla");
            check(mix2 is { Game: SceneryGame.Spyro2 } && mix2.Textures[SurfaceRole.Ground].Level == "spyro2:glimmer" && mix2.Textures[SurfaceRole.Cliff].Level == "yotd:sunnyvilla",
                "Year of the Dragon's looks: Spyro 2's ground with Year of the Dragon's rock");
            check(Enumerable.Range(0, 10).All(s => looks.Choose(LevelStyle.Canyon, LookGames.YearOfTheDragon, new LevelRandom(s)).Game == SceneryGame.YearOfTheDragon),
                "Year of the Dragon's looks: \"Surprise me from Year of the Dragon\" takes Year of the Dragon's");
            var all = Enumerable.Range(0, 60).Select(s => looks.Choose(LevelStyle.Valley, LookGames.AllGames, new LevelRandom(900 + s))).ToList();
            check(all.Any(t => t.Game == SceneryGame.YearOfTheDragon) && all.Any(t => t.Game == SceneryGame.Spyro2) && all.Any(t => t.Game == SceneryGame.SpyroTheDragon),
                $"Year of the Dragon's looks: \"Surprise me from all three games\" takes any game's ({all.Count(t => t.Game == SceneryGame.YearOfTheDragon)} of 60 Year of the Dragon's)");
            var mixes = Enumerable.Range(0, 60).Select(s => looks.Choose(LevelStyle.Valley, LookGames.MixedAll, new LevelRandom(300 + s))).ToList();
            check(mixes.All(t => RandomLevelLooks.IsMixKey(t.Key)) && mixes.Any(t => t.Key.Contains("yotd:", StringComparison.Ordinal))
                && mixes.All(t => t.Key[4..].Split('+') is var parts && GameOf(parts[0]) != GameOf(string.Join('+', parts[1..]))),
                "Year of the Dragon's looks: \"Mix all three games\" always mixes two different games' looks, Year of the Dragon's among them");
            // The choices from before keep making what they made.
            check(Enumerable.Range(0, 30).All(s => looks.Choose(LevelStyle.Valley, LookGames.BothGames, new LevelRandom(900 + s)).Key == twoGames.Choose(LevelStyle.Valley, LookGames.BothGames, new LevelRandom(900 + s)).Key)
                && Enumerable.Range(0, 30).All(s => looks.Choose(LevelStyle.Valley, LookGames.Mixed, new LevelRandom(300 + s)).Key == twoGames.Choose(LevelStyle.Valley, LookGames.Mixed, new LevelRandom(300 + s)).Key),
                "Year of the Dragon's looks: \"both games\" and \"mix both games\" choose as before when Year of the Dragon's looks are there too");
            var before = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 63, Style = LevelStyle.Canyon, Size = LevelSize.Small, Looks = LookGames.BothGames }, catalog, carriers, compile: false, looks: twoGames);
            var after = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 63, Style = LevelStyle.Canyon, Size = LevelSize.Small, Looks = LookGames.BothGames }, catalog, carriers, compile: false, looks: looks);
            check(before.Scene.Fingerprint() == after.Scene.Fingerprint(), "Year of the Dragon's looks: a level of \"both games\" is the same level with them there");

            // Without the Year of the Dragon disc: plain words.
            var none = RandomLevelGenerator.Generate(options with { Seed = 64 }, catalog, compile: false, looks: twoGames);
            check(none.Report.LookGame == SceneryGame.SpyroTheDragon && none.Report.Notes.Any(n => n.Contains("Year of the Dragon disc", StringComparison.Ordinal)),
                "Year of the Dragon's looks: without the Year of the Dragon disc a Spyro the Dragon look is used, and the notes say why");
            var allWithout = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 65, Style = LevelStyle.Valley, Size = LevelSize.Small, Looks = LookGames.AllGames }, catalog, compile: false, looks: twoGames);
            check(allWithout.Report.LookGame != SceneryGame.YearOfTheDragon && allWithout.Report.Notes.Any(n => n.Contains("other two games' looks", StringComparison.Ordinal)),
                "Year of the Dragon's looks: \"all three games\" without its disc takes the other two games' looks, and says so");
            check(RandomLevelLooks.NeedsYotd("yotd:sunnyvilla", null) && RandomLevelLooks.NeedsYotd(null, LookGames.MixedAll) && RandomLevelLooks.NeedsYotd("mix:stonehill+yotd:icypeak", null)
                && !RandomLevelLooks.NeedsYotd("spyro2:glimmer", LookGames.BothGames) && RandomLevelLooks.IsCrossKey("yotd:icypeak") && RandomLevelLooks.YotdKeyFor("Agent 9's Lab") == "yotd:agent9slab",
                "Year of the Dragon's looks: their keys (\"yotd:<level>\") are told apart from the other games'");
        }
        finally
        {
            TextureRoles.RuleOff = false;
            try { Directory.Delete(folder, true); } catch (IOException) { }
        }
    }

    private static SceneryGame GameOf(string key) => RandomLevelLooks.IsYotdKey(key) ? SceneryGame.YearOfTheDragon : RandomLevelLooks.IsSpyro2Key(key) ? SceneryGame.Spyro2 : SceneryGame.SpyroTheDragon;

    /// <summary>Sunny Villa (and Spyro 2's Glimmer) as made-up measurements, saved as a project keeps them and read back.</summary>
    private static (YearOfTheDragonLooks?, Spyro2Looks?) MadeUp(string folder, Action<bool, string> check)
    {
        static ColorRgba C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        static IReadOnlyList<ColorRgba> Ramp(ColorRgba c) => [.. Enumerable.Range(0, 6).Select(k => C(c.R * (60 + 15 * k) / 128, c.G * (60 + 15 * k) / 128, c.B * (60 + 15 * k) / 128))];
        Spyro2LookTexture T(int id, ColorRgba avg, int floor = 0, int wall = 0, int ceiling = 0, int water = 0) =>
            new(id, avg, Ramp(C(128, 128, 128)), floor, wall, ceiling, water, 0, 0, false);
        void Write(string dir, string prefix, Spyro2LookLevel level, byte[] sky, byte[]? own)
        {
            Directory.CreateDirectory(Path.Combine(dir, "pictures"));
            Directory.CreateDirectory(Path.Combine(dir, "skies"));
            foreach (var t in level.Textures.Where(t => level.Roles.Values.Contains(t.Id)))
                TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(dir, "pictures", $"{prefix}-{level.Index:00}-{t.Id:000}.png"), 64, 64,
                    [.. Enumerable.Range(0, 64 * 64).Select(i => new Rgba32((byte)Math.Min(255, t.Average.R + i % 7), t.Average.G, t.Average.B, 255))]).GetAwaiter().GetResult();
            File.WriteAllBytes(Path.Combine(dir, "skies", $"{prefix}-{level.Index:00}.sky"), sky);
            if (own != null) File.WriteAllBytes(Path.Combine(dir, "skies", $"{prefix}-{level.Index:00}.s2sky"), own);
        }
        List<Spyro2LookTexture> villaTextures =
        [
            T(3, C(92, 150, 70), floor: 500_000), T(5, C(180, 160, 120), floor: 220_000), T(6, C(96, 140, 74), floor: 120_000),
            T(12, C(170, 150, 120), wall: 240_000), T(14, C(150, 120, 100), wall: 90_000), T(20, C(40, 100, 170), water: 80_000),
        ];
        var roles = Spyro2Looks.RolesOf(villaTextures)!;
        var villa = new Spyro2LookLevel(1, "Sunny Villa", 99, roles, villaTextures, C(54, 143, 255), C(63, 102, 232), C(142, 173, 238), C(100, 120, 160), SurfaceRole.Water);
        string yotdFolder = Path.Combine(folder, "yotd-looks");
        Write(yotdFolder, "s3", villa, ProceduralSky.Build(LevelThemes.Artisans, new LevelRandom(7)), [1, 2, 3, 4]);
        new YearOfTheDragonLooks { Levels = [villa] }.Save(yotdFolder);
        var back = YearOfTheDragonLooks.Load(yotdFolder);
        check(back is { Levels.Count: 1 } && back.Levels[0].Entry == 99 && back.Levels[0].Roles.Count == roles.Count && back.Levels[0].SkyTop == villa.SkyTop
            && back.PicturePath(back.Levels[0], 3)!.EndsWith("s3-01-003.png", StringComparison.Ordinal),
            "Year of the Dragon's looks: the measured looks are kept in the project's cache (editor-cache/yotd-looks) and read back as they were");
        File.Move(Path.Combine(yotdFolder, "pictures", "s3-01-003.png"), Path.Combine(folder, "away.png"));
        check(YearOfTheDragonLooks.Load(yotdFolder) == null && YearOfTheDragonLooks.LoadOrBuild(yotdFolder, null) == null, "Year of the Dragon's looks: a cache whose pictures are missing is made again (nothing without the disc)");
        File.Move(Path.Combine(folder, "away.png"), Path.Combine(yotdFolder, "pictures", "s3-01-003.png"));

        List<Spyro2LookTexture> glimmerTextures = [T(8, C(64, 123, 56), floor: 650_000), T(28, C(161, 156, 106), floor: 218_000), T(9, C(168, 180, 164), wall: 260_000)];
        var glimmer = new Spyro2LookLevel(1, "Glimmer", 17, Spyro2Looks.RolesOf(glimmerTextures)!, glimmerTextures, C(255, 182, 237), C(55, 50, 171), C(191, 145, 251), C(120, 100, 160), SurfaceRole.Water);
        string s2Folder = Path.Combine(folder, "spyro2-looks");
        Write(s2Folder, "s2", glimmer, ProceduralSky.Build(LevelThemes.DarkHollow, new LevelRandom(5)), null);
        new Spyro2Looks { Levels = [glimmer] }.Save(s2Folder);
        return (YearOfTheDragonLooks.Load(yotdFolder), Spyro2Looks.Load(s2Folder));
    }
}
