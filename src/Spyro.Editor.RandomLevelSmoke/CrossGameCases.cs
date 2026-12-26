using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Random levels in both games' looks, without a disc: Spyro 2's measured looks (made-up measurements and
/// pictures written here) as looks of the generator, carried in a Spyro the Dragon level's spare texture slots or standing
/// in with its nearest textures, used as they are or brought in on the Spyro 2 tab, with their sky; mixes of both games;
/// the seed's choice among one game's looks, both, or a mix; and levels made without the new choices pinned to the
/// fingerprints they had before both games' looks (the same seed and choices still make the same level).</summary>
internal static class CrossGameCases
{
    /// <summary>Made by <c>--fingerprint</c> at 3afdf22, before both games' looks: (seed, style, size, look, Spyro 2 host).
    /// Made again on 2026-11-21 for the path fix (trodden paths laid in one piece, wider, on their rooms' own gentle
    /// floor; open water not under the land): every level with trodden paths or open water changed only there (within
    /// 400 units of a path, its trees and rocks only taken out where the paths now run, and the open water's squares
    /// cut smaller by the land); the castles, which have none, kept theirs.
    /// Made again on 2026-11-22 for side branches (BranchCases): each level is the one it was (made with none asked for
    /// and trodden paths as before, BranchCases proves every one of these as pinned) with its branches added (0-5 a
    /// level, 3 to 285 faces more: 11 Valley 2,494 -> 2,677 faces and 3 branches, 31 on Glimmer 1,799 -> 2,200 and 4),
    /// and trodden paths kept to their own floor's height with lone path faces mended (22 Canyon drycanyon: no branch
    /// fits, 2,339 faces as before, its paths only); 32 on Glimmer kept its fingerprint. Objects: none (the generator
    /// places none).</summary>
    internal static readonly (long Seed, LevelStyle Style, LevelSize Size, string? Theme, string? Host, string Fingerprint)[] Pinned =
    [
        (11, LevelStyle.Valley, LevelSize.Small, null, null, "04f560ffedb70532962c6d531caacd753232298b1753be3ee7ca5b3f0da7e963"),
        (12, LevelStyle.Islands, LevelSize.Small, null, null, "80144ca4f5160cbdc2cc3e8b2792314584319b4048512f4345d2c39c057a1060"),
        (13, LevelStyle.SkyIslands, LevelSize.Small, null, null, "1315ba659457e15e6478c0ab79bbb5b716181da05d96a8227c45c434e159c9e2"),
        (14, LevelStyle.Caverns, LevelSize.Small, null, null, "c8ec8c88851252821b8d276e04050b4632b4607ec0459c61e5ef46174a18b60f"),
        (15, LevelStyle.Canyon, LevelSize.Small, null, null, "b037676da774128beb82db197a5bd026b631a8080ff2b3b3a3aeff2747c32752"),
        (16, LevelStyle.Castle, LevelSize.Small, null, null, "6d8f10edbba21063b063a33a30c4238e58d7150473290c7088d92912f0c1693c"),
        (21, LevelStyle.Valley, LevelSize.Medium, "artisans", null, "86c40067d37a107d5f6c09de3f14eecb63fa6b66b025114b76eda760b550b311"),
        (22, LevelStyle.Canyon, LevelSize.Small, "drycanyon", null, "9f6afa7754a33f57441d1347b749147589e75fcd6ccf3af1eb2803652bfb3f01"),
        (23, LevelStyle.Castle, LevelSize.Small, "hauntedtowers", null, "8d365ac0dfa88d8fcc57b836ebd95780c5669919cec308bcee53dbd5cd9d80f4"),
        (24, LevelStyle.SkyIslands, LevelSize.Small, "loftycastle", null, "e6dc9f3252d4ac00a83eacea55cf986242dcba4527ccd778597f1db10ae5bf87"),
        (25, LevelStyle.Islands, LevelSize.Small, "mistybog", null, "6b0549e6b56bcbaf5cf9918664b525019b9d47cedcfda839e5a562079c7aa0f5"),
        (26, LevelStyle.Caverns, LevelSize.Small, "icecavern", null, "7018b11260eedc2a619857739f1b901011a9e0ea5adc7847ef184af0238ed7d8"),
        (31, LevelStyle.Valley, LevelSize.Small, null, "Glimmer", "8f16de2aa7c9c9f8bd78b537e83ee210756644c9e3e021f9582de32a9c990008"),
        (32, LevelStyle.Canyon, LevelSize.Small, "drycanyon", "Glimmer", "46c22b2d91a07611323614ab4ba255e823cdc815b65fa63b42e5169cb38a275e"),
        (33, LevelStyle.Islands, LevelSize.Small, "stonehill", "Summer Forest", "ae15ddcdeae0b3077a85f9c7c271c41d7ce4723e1a5f6f431ae1b80e0317098d"),
    ];

    /// <summary>(Made as before the textures matched and some levels went without paths: anything goes, paths always; the
    /// level made with the usual choices is checked by TexturePathCases.)</summary>
    private static RandomLevelOptions Options(long seed, LevelStyle style, LevelSize size, string? theme, string? host) => new()
    {
        Seed = seed, Style = style, Size = size, Theme = theme, TextureMix = TextureMix.AnythingGoes, Paths = LevelPaths.Always,
        ForGame = host == null ? SceneryGame.SpyroTheDragon : SceneryGame.Spyro2, HostLevel = host,
    };

    public static void Run(LevelCatalog catalog, Action<bool, string> check, bool pinned)
    {
        // 1. Made without the new choices, a level is the one it was before (only where the gate's inputs are the same:
        // no level cache, no scenery library).
        // (2026-11-24: made as before the natural hills rule, TextureNature.RuleOff; with the rule the same faces, a
        // natural landform's taking the look's natural texture where its own was built: ThreeGamesCases.SameButNatural.)
        if (pinned)
            foreach (var (seed, style, size, theme, host, fingerprint) in Pinned)
            {
                RandomLevelResult r;
                TextureNature.RuleOff = true;
                try { r = RandomLevelGenerator.Generate(Options(seed, style, size, theme, host), catalog, compile: host == null); }
                finally { TextureNature.RuleOff = false; }
                check(r.Scene.Fingerprint() == fingerprint, $"both games' looks: {style} {seed} {theme ?? "(seed's look)"}{(host != null ? " on Spyro 2's " + host : "")} is the level it was before");
                // (As made before 2026-11-28 too: TrueSpyro's lower land, start and clumps move faces; TrueSpyroCases checks those.)
                RandomLevelResult now;
                TrueSpyro.Off = true;
                try { now = RandomLevelGenerator.Generate(Options(seed, style, size, theme, host), catalog, compile: false); }
                finally { TrueSpyro.Off = false; }
                check(ThreeGamesCases.SameButNatural(r, now) is null, $"both games' looks: {style} {seed} with natural hills is the same level, only natural faces drawn otherwise ({ThreeGamesCases.SameButNatural(r, now)})");
            }
        {
            var plain = RandomLevelGenerator.Generate(Options(11, LevelStyle.Valley, LevelSize.Small, null, null) with { Looks = LookGames.SpyroTheDragon }, catalog, compile: false, looks: RandomLevelLooks.Spyro1Only);
            var before = RandomLevelGenerator.Generate(Options(11, LevelStyle.Valley, LevelSize.Small, null, null), catalog, compile: false);
            check(plain.Scene.Fingerprint() == before.Scene.Fingerprint(), "both games' looks: \"Spyro the Dragon's looks\" asked for by name is the level made without the choice");
        }

        // 2. The measured looks of a made-up Spyro 2 level, saved and read back as a project keeps them.
        string folder = Path.Combine(Path.GetTempPath(), "spyro-crossgame-" + Guid.NewGuid().ToString("N"));
        // (The made-up level's texture numbers are the real Glimmer's, whose roles differ from the jobs made up for them here: off
        // with the role rule, which TextureRoleCases checks.)
        TextureRoles.RuleOff = true;
        try
        {
            var looks = MadeUpLooks(folder, check);
            if (looks == null) return;
            var glimmer = looks.Find("spyro2:glimmer");
            check(glimmer is { Game: SceneryGame.Spyro2, Title: "Spyro 2's Glimmer", Spyro2Level: "Glimmer" } && glimmer.Partner != null && LevelThemes.Find(glimmer.Partner) != null,
                $"both games' looks: a Spyro 2 level is a look, with a Spyro the Dragon look beside it ({glimmer?.Partner})");
            if (glimmer == null) return;
            check(glimmer.Textures[SurfaceRole.Ground] is { Picture: not null, Entry: 17, Id: 8, Instead: { Picture: null } } && glimmer.Textures[SurfaceRole.Path].Id == 28 && glimmer.Textures[SurfaceRole.Cliff].Id == 9,
                "both games' looks: its ground, paths and rock walls are its own textures (each with a Spyro the Dragon stand-in)");
            check(glimmer.Textures[SurfaceRole.Rock].Id == 53 && glimmer.Textures[SurfaceRole.CliffTop] == glimmer.Textures[SurfaceRole.Cliff] && glimmer.Textures[SurfaceRole.Leaves].Picture == null,
                "both games' looks: jobs it has no texture for take the usual stand-ins; made trees take the Spyro the Dragon look's leaves");
            check(glimmer.Textures[SurfaceRole.Water] is { Id: 30, Picture: not null } && glimmer.Liquid == SurfaceRole.Water, "both games' looks: its water is its own water");
            check(glimmer.Textures[SurfaceRole.Ground].Ramp is { Count: 6 } ramp && ramp[0].G < ramp[5].G, "both games' looks: its ground is painted with its own colours, darkest to lightest");

            // 3. In Spyro the Dragon with spare texture slots: the look's pictures ride in them; its sky comes with it.
            string carried = Path.Combine(folder, "level");
            var carriers = new PictureCarriers([.. Enumerable.Range(0, 60).Select(k => (12, 100 + k))], carried);
            var options = Options(41, LevelStyle.Valley, LevelSize.Small, "spyro2:glimmer", null);
            var made = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, looks: looks);
            var images = made.Materials.Where(m => m.Image != null).ToList();
            check(images.Count >= 5 && images.All(m => m.SourceWadEntry == 12 && m.Image!.StartsWith(carried, StringComparison.Ordinal)) && made.Pictures.Count == images.Count,
                $"both games' looks: in Spyro the Dragon its {images.Count} textures ride in spare texture slots, their pictures in the level's folder");
            check(made.Scene.Surfaces.Any(s => s.Material?.Image is { } p && p.Contains("spyro2-17-008", StringComparison.Ordinal)), "both games' looks: the floor is Glimmer's ground");
            check(made.Scene.CustomSky is { } sky && sky.SequenceEqual(glimmer.Sky!) && made.Scene.SkySourceWadEntry == null && made.Scene.SkyColor == glimmer.SkyBackground,
                "both games' looks: it brings Glimmer's sky (in Spyro the Dragon's sky format) and its background colour");
            check(made.Report is { LookGame: SceneryGame.Spyro2, Spyro2Level: "Glimmer", LookStandIns: 0 } && made.Report.ObjectsLevel == glimmer.Partner && made.Report.Summary.Contains("in the style of Spyro 2's Glimmer", StringComparison.Ordinal),
                "both games' looks: the summary names the look; Random objects starts on the Spyro the Dragon look beside it");
            // The sky under the horizon goes on in the sea's colour as it is seen from afar: its picture under its light, not the light
            // alone (a dark purple sea lit red had a red band behind it, 2026-12-23).
            // (With the role rule, as the app makes it: it is what marks the faces that are water.)
            RandomLevelResult coast;
            TextureRoles.RuleOff = false;
            try { coast = RandomLevelGenerator.Generate(Options(1, LevelStyle.Coast, LevelSize.Medium, "spyro2:glimmer", null), catalog, carriers, compile: false, looks: looks); }
            finally { TextureRoles.RuleOff = true; }
            var seen = coast.Pictures.ToDictionary(p => p.Path, p => new ColorRgba((byte)p.Pixels.Average(x => x.R), (byte)p.Pixels.Average(x => x.G), (byte)p.Pixels.Average(x => x.B)), StringComparer.Ordinal);
            var afar = Spyro.Editor.Core.Exporting.NativeAuthoredFarColors.Derive(coast.Scene, m => m.Image is { } image ? seen[image] : null).Surfaces;
            static int Apart(ColorRgba? a, ColorRgba? b) => a is { } p && b is { } q ? Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B))) : 255;
            check(Apart(coast.Scene.SeaBelow, FarSea.Colour(afar)) <= 2 && Apart(FarSea.Colour(coast.Scene.Surfaces), FarSea.Colour(afar)) > 12
                && Apart(coast.Scene.SkyBelow, RandomLevelGenerator.GroundColour(afar, own: true)) <= 2,
                $"both games' looks: beyond its sea the sky takes the colour its water's picture shows ({coast.Scene.SeaBelow} for {FarSea.Colour(afar)}; its light alone is {FarSea.Colour(coast.Scene.Surfaces)})");
            var again = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, looks: looks);
            check(again.Scene.Fingerprint() == made.Scene.Fingerprint(), "both games' looks: the same seed and look make the same level");
            var painted = RandomLevelGenerator.Generate(options with { PaintedSky = true }, catalog, carriers, compile: false, looks: looks);
            check(painted.Scene.CustomSky != null && !painted.Scene.CustomSky.SequenceEqual(glimmer.Sky!), "both games' looks: a painted sky can be asked for instead");
            // Without slots (no Spyro the Dragon disc for them): its nearest textures stand in, and the summary says so.
            var bare = RandomLevelGenerator.Generate(options, catalog, null, compile: false, looks: looks);
            check(bare.Materials.All(m => m.Image == null) && bare.Report.LookStandIns > 0 && bare.Report.Summary.Contains("took Spyro the Dragon's texture nearest in colour instead", StringComparison.Ordinal),
                $"both games' looks: without spare slots Spyro the Dragon's nearest textures stand in, and the summary says so ({bare.Report.LookStandIns})");
            check(bare.Scene.Surfaces.Select(s => s.Vertices.Length).SequenceEqual(made.Scene.Surfaces.Select(s => s.Vertices.Length)), "both games' looks: it is the same level, only painted otherwise");
            // Fewer slots than textures: the first are carried, the rest stand in.
            var few = RandomLevelGenerator.Generate(options, catalog, carriers with { Slots = [.. carriers.Slots.Take(3)] }, compile: false, looks: looks);
            check(few.Materials.Count(m => m.Image != null) == 3 && few.Report.LookStandIns > 0, "both games' looks: as many as the slots hold are carried, the rest stand in");

            // 4. On the Spyro 2 tab: the level's own textures where the look is the level itself; another level's are
            // brought in as pictures.
            var own = RandomLevelGenerator.Generate(Options(42, LevelStyle.Valley, LevelSize.Small, "spyro2:glimmer", "Glimmer"), catalog, compile: false, looks: looks);
            check(own.Materials.Any(m => m.SourceWadEntry == 17 && m.TextureId == 8 && m.Image == null) && !own.Materials.Any(m => m.SourceWadEntry == 17 && m.Image != null),
                "both games' looks: on the Spyro 2 tab, in Glimmer's own look Glimmer keeps its own textures");
            var other = RandomLevelGenerator.Generate(Options(42, LevelStyle.Valley, LevelSize.Small, "spyro2:glimmer", "Summer Forest"), catalog, compile: false, looks: looks);
            check(other.Materials.Any(m => m.SourceWadEntry == 17 && m.TextureId == 8 && m.Image != null && File.Exists(m.Image)) && other.Report.Spyro2Level == "Glimmer",
                "both games' looks: in another Spyro 2 level, Glimmer's textures come as pictures (and its sky is named for the level to take)");

            // 5. Mixes: one game's ground with the other's rock.
            var mix = looks.Find("mix:spyro2:glimmer+stonehill");
            check(mix is { Game: SceneryGame.Spyro2, Partner: "stonehill" } && mix.Textures[SurfaceRole.Ground].Picture != null && mix.Textures[SurfaceRole.Cliff].Level == "stonehill"
                && mix.Title.Contains("Glimmer", StringComparison.Ordinal) && mix.Title.Contains("Stone Hill", StringComparison.Ordinal),
                $"both games' looks: a mix takes Glimmer's ground and Stone Hill's rock ({mix?.Title})");
            var mixedLevel = RandomLevelGenerator.Generate(Options(43, LevelStyle.Canyon, LevelSize.Small, "mix:spyro2:glimmer+stonehill", null), catalog, carriers, compile: false, looks: looks);
            check(mixedLevel.Materials.Any(m => m.Image != null) && mixedLevel.Materials.Any(m => m.Image == null && catalog.Levels.Any(l => l.Key == "stonehill" && l.SourceWadEntry == m.SourceWadEntry)),
                "both games' looks: a mixed level has textures of both games");
            var reverse = looks.Find("mix:stonehill+spyro2:glimmer");
            check(reverse is { Game: SceneryGame.SpyroTheDragon } && reverse.Textures[SurfaceRole.Ground].Level == "stonehill" && reverse.Textures[SurfaceRole.Cliff].Picture != null, "both games' looks: and the other way round");
            // The seed's choice among the games' looks.
            var keys = Enumerable.Range(0, 24).Select(s => RandomLevelGenerator.Generate(Options(500 + s, LevelStyle.Valley, LevelSize.Small, null, null) with { Looks = LookGames.Mixed }, catalog, carriers, compile: false, looks: looks).Report.Theme).ToList();
            check(keys.All(RandomLevelLooks.IsMixKey), $"both games' looks: \"Mix both games\" always mixes ({string.Join(", ", keys.Distinct().Take(4))})");
            var both = Enumerable.Range(0, 30).Select(s => looks.Choose(LevelStyle.Valley, LookGames.BothGames, new LevelRandom(900 + s))).ToList();
            check(both.Any(t => t.Game == SceneryGame.Spyro2) && both.Any(t => t.Game == SceneryGame.SpyroTheDragon), "both games' looks: \"Surprise me from both games\" takes either game's");
            check(Enumerable.Range(0, 10).All(s => looks.Choose(LevelStyle.Canyon, LookGames.Spyro2, new LevelRandom(s)).Game == SceneryGame.Spyro2), "both games' looks: \"Surprise me from Spyro 2\" takes Spyro 2's");
            // Without the Spyro 2 disc: Spyro the Dragon's, said in words.
            var none = RandomLevelGenerator.Generate(Options(44, LevelStyle.Valley, LevelSize.Small, "spyro2:glimmer", null), catalog, compile: false);
            check(none.Report.LookGame == SceneryGame.SpyroTheDragon && none.Report.Notes.Any(n => n.Contains("Spyro 2 disc", StringComparison.Ordinal)), "both games' looks: without the Spyro 2 disc a Spyro the Dragon look is used, and the notes say why");
        }
        finally
        {
            TextureRoles.RuleOff = false;
            try { Directory.Delete(folder, true); } catch (IOException) { }
        }
    }

    /// <summary>Glimmer as made-up measurements (its real texture numbers' jobs, made-up colours and pictures), saved as a
    /// project keeps Spyro 2's looks and read back.</summary>
    internal static RandomLevelLooks? MadeUpLooks(string folder, Action<bool, string> check)
    {
        static ColorRgba C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        static IReadOnlyList<ColorRgba> Ramp(ColorRgba c) => [.. Enumerable.Range(0, 6).Select(k => C(c.R * (60 + 15 * k) / 128, c.G * (60 + 15 * k) / 128, c.B * (60 + 15 * k) / 128))];
        Spyro2LookTexture T(int id, ColorRgba avg, int floor = 0, int wall = 0, int ceiling = 0, int water = 0, bool see = false) =>
            new(id, avg, Ramp(C(128, 128, 128)), floor, wall, ceiling, water, 0, 0, see);
        List<Spyro2LookTexture> textures =
        [
            T(8, C(64, 123, 56), floor: 650_000), T(7, C(68, 130, 62), floor: 360_000), T(28, C(161, 156, 106), floor: 218_000),
            T(9, C(168, 180, 164), wall: 260_000), T(53, C(160, 176, 154), wall: 83_000), T(14, C(78, 79, 84), ceiling: 270_000),
            T(30, C(40, 90, 150), water: 50_000), T(40, C(90, 160, 210), floor: 300_000, see: true),
        ];
        var roles = Spyro2Looks.RolesOf(textures);
        check(roles != null && roles[SurfaceRole.Ground] == 8 && roles[SurfaceRole.Path] == 28 && roles[SurfaceRole.GroundAlt] == 7 && roles[SurfaceRole.Cliff] == 9 && roles[SurfaceRole.Rock] == 53
            && roles[SurfaceRole.Ceiling] == 14 && roles[SurfaceRole.Water] == 30 && !roles.ContainsValue(40),
            "both games' looks: the ground is the floor a level has most of, a path the next of another colour, rock walls its walls, water what lies on its water (see-through floors are no ground)");
        if (roles == null) return null;
        var level = new Spyro2LookLevel(1, "Glimmer", 17, roles, textures, C(255, 182, 237), C(55, 50, 171), C(191, 145, 251), C(120, 100, 160), SurfaceRole.Water);
        Directory.CreateDirectory(Path.Combine(folder, Spyro2Looks.PictureFolder));
        Directory.CreateDirectory(Path.Combine(folder, Spyro2Looks.SkyFolder));
        foreach (var t in textures.Where(t => roles.ContainsValue(t.Id)))
            TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(folder, Spyro2Looks.PictureFolder, $"s2-01-{t.Id:000}.png"), 64, 64,
                [.. Enumerable.Range(0, 64 * 64).Select(i => new Rgba32((byte)Math.Min(255, t.Average.R + i % 9), t.Average.G, t.Average.B, 255))]).GetAwaiter().GetResult();
        File.WriteAllBytes(Path.Combine(folder, Spyro2Looks.SkyFolder, "s2-01.sky"), ProceduralSky.Build(LevelThemes.DarkHollow, new LevelRandom(5)));
        new Spyro2Looks { Levels = [level] }.Save(folder);
        var back = Spyro2Looks.Load(folder);
        check(back is { Levels.Count: 1 } && back.Levels[0].Roles.Count == roles.Count && back.Levels[0].Textures.Zip(textures).All(p => p.First.Average == p.Second.Average && p.First.Ramp.SequenceEqual(p.Second.Ramp) && p.First.Floor == p.Second.Floor)
            && back.Levels[0].SkyTop == level.SkyTop, "both games' looks: the measured looks are kept in the project's cache and read back as they were");
        File.Move(Path.Combine(folder, Spyro2Looks.PictureFolder, "s2-01-008.png"), Path.Combine(folder, "away.png"));
        check(Spyro2Looks.Load(folder) == null, "both games' looks: a cache whose pictures are missing is made again");
        File.Move(Path.Combine(folder, "away.png"), Path.Combine(folder, Spyro2Looks.PictureFolder, "s2-01-008.png"));
        return RandomLevelLooks.From(Spyro2Looks.Load(folder));
    }
}
