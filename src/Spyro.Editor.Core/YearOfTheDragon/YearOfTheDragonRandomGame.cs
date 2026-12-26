using System.Text.Json;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>What a level of Year of the Dragon gets in a Random Game: a new ground in its main area (with its objects placed
/// afresh over it), or its own ground with its gems, gem holders, animals and creatures re-laid.</summary>
public enum YotdRandomGameWay { NewGround, Relaid }

/// <summary>The levels' songs in a Random Game: each its own, Year of the Dragon's songs shuffled among the levels made anew,
/// or songs of all three games (Spyro the Dragon's and Spyro 2's copied from their discs at Create BIN).</summary>
public enum YotdSongShuffle { Own, Shuffle, AllGames }

/// <summary>The levels' skies in a Random Game: each its own, Year of the Dragon's levels' skies shuffled, or skies of all
/// three games' levels (Spyro 2 keeps skies as Year of the Dragon does; Spyro the Dragon's are turned into that layout,
/// <see cref="Sky.Spyro1Skies"/>).</summary>
public enum YotdSkyShuffle { Own, Shuffle, AllGames }

/// <summary>A Year of the Dragon Random Game's choices: the shared ones (<see cref="RandomGameOptions"/>: the seed, the
/// difficulty, kinds, looks, buildings and trees, size, swimming, the levels, levels made again another way; its
/// <see cref="RandomGameOptions.AllGamesObjects"/> mixes the other two games' kinds into the levels' objects), whether the
/// levels that can take a new ground get one, and the songs and skies.</summary>
public sealed record YotdRandomGameOptions
{
    public RandomGameOptions Game { get; init; } = new();
    public bool NewGrounds { get; init; } = true;
    /// <summary>The four homeworlds too ("homeworlds too"): each a new ground with every doorway, Spyro coming back out of
    /// each level in front of its doorway (<see cref="YearOfTheDragonHomeworlds"/>).</summary>
    public bool Homeworlds { get; init; }
    /// <summary>"Everything new" (<see cref="YearOfTheDragonEverythingNew"/>): every level that can take a new ground gets
    /// one, even where a task needed the level's own ground: that task's egg lies on the new ground to pick up (its thief and
    /// the Moneybags who sold a piece of the old ground left out). Needs <see cref="NewGrounds"/>.</summary>
    public bool EverythingNew { get; init; }
    public YotdSongShuffle Songs { get; init; }
    public YotdSkyShuffle Skies { get; init; }
    /// <summary>Each level made gets a fly-in where it can have one (<see cref="YearOfTheDragonFlyIn"/>); off unless chosen.</summary>
    public bool FlyIn { get; init; }
    public int Dragons { get; init; }
    public int Orbs { get; init; }
}

/// <summary>One level of a Year of the Dragon Random Game: what it gets, its random level's options (a new ground) and the
/// seed its objects are placed and mixed with.</summary>
public sealed record YotdRandomGameLevel(YearOfTheDragonLevel Level, YotdRandomGameWay Way, RandomLevelOptions Ground, long ObjectsSeed);

/// <summary>Year of the Dragon as the host of a Random Game (the tab's Create › Random Game…): from one seed every ordinary
/// level (the four of each homeworld Spyro plays on foot) is made anew. Every one of the sixteen can take a new ground in
/// its main area (<see cref="NewGroundLevels"/>) and gets one, made as Random Level Here makes it, its objects placed
/// afresh over it; with "every level keeps its ground", or where a new ground does not fit, the level keeps its ground and
/// its gems, gem holders, animals and creatures are re-laid over it. Kinds of
/// the other two games can be mixed in (<see cref="YearOfTheDragonRandomObjects.Mix"/>), and the songs and skies shuffled.
/// Each level keeps its eggs (the game counts them in its code) and its gems still add up to its total; the homeworlds,
/// speedways, bosses, Sparx's and the friends' levels and the Super Bonus Round stay as they are
/// (<see cref="Kept"/>). The same seed and choices make the same game; one level can be made again another way.</summary>
public static class YotdRandomGame
{
    /// <summary>Levels whose main area takes a new ground (<see cref="YearOfTheDragonTerrainCompiler.Refusal"/>): all sixteen
    /// ordinary levels (USA Rev 1). Seashell Shore, Enchanted Towers, Lost Fleet, Fireworks Factory, Desert Ruins and Dino
    /// Mines keep their collision with their models and Icy Peak names one piece of its ground for its code: since
    /// 2026-11-22 the compiler writes their new grounds the way each keeps its own (played in the emulator).</summary>
    public static IReadOnlyList<int> NewGroundLevels { get; } = [1, 2, 3, 4, 6, 10, 11, 12, 13, 15, 19, 20, 21, 22, 24, 28, 29, 30, 31];

    /// <summary>Ordinary levels that always keep their ground in a Random Game and get their objects re-laid (none since
    /// every one can take a new ground; "every level keeps its ground" re-lays them all).</summary>
    public static IReadOnlyList<int> RelaidLevels { get; } = [];

    /// <summary>The ordinary levels (Spyro on foot: not homeworlds, speedways, bosses, Sparx's or the friends' levels or the
    /// bonus level), in the game's order.</summary>
    public static IReadOnlyList<YearOfTheDragonLevel> Ordinary { get; } = [.. YearOfTheDragonLevels.All.Where(l => YearOfTheDragonAreas.Play(l) == YearOfTheDragonPlay.Level)];

    /// <summary>The levels a Random Game makes anew (<see cref="Kept"/> null): the sixteen ordinary levels and three of the
    /// friends' levels (not Agent 9's Lab), in the game's order; with "homeworlds too" (<see cref="YotdRandomGameOptions.Homeworlds"/>)
    /// the four homeworlds as well (<see cref="Plan"/>).</summary>
    public static IReadOnlyList<YearOfTheDragonLevel> Randomized { get; } = [.. YearOfTheDragonLevels.All.Where(l => Kept(l) == null)];

    /// <summary>What isn't randomized, in words for the owner.</summary>
    public const string NotRandomized =
        "Everything new: a task made for a level's old ground (a thief's run, Moneybags' bridge, a glide lesson, a friend's errand) has its egg put on the new ground to pick up, counted and saved as the game's own; the window at the end lists them. " +
        "Not randomized: the four homeworlds unless you tick \"homeworlds too\" (each then gets a new ground with all its doorways; Spyro comes back out of every level in front of its doorway, and the people at the doorways, such as Moneybags at a friend's cage, move with them), the speedways (flown through rings), the bosses' arenas, Sparx's levels, Agent 9's Lab (it could not be tested with a new ground), the Super Bonus Round, and every level's sub-areas (they keep their own ground and objects). " +
        "Every level keeps its eggs (the game counts them in its code: on a new ground they are moved, on a level's own ground they stay where they are), its gems add up to its total, and its skill points stay as the game has them (one built round its old ground may not be done on a new one).";

    /// <summary>Why a level stays as it is in every Random Game (null: it is made anew).</summary>
    public static string? Kept(YearOfTheDragonLevel level) => level.Index == YearOfTheDragonTerrainCompiler.AgentNineLab
        ? $"{level.Name} could not be tested with a new ground (in the emulator it stops as it loads, its own level too): it stays."
        : YearOfTheDragonAreas.Play(level) switch
    {
        YearOfTheDragonPlay.Homeworld => $"{level.Name} is a homeworld: made anew only when you tick \"homeworlds too\" (a new ground with all its doorways); otherwise it stays.",
        YearOfTheDragonPlay.Speedway => $"{level.Name} is a speedway, flown through rings: it stays.",
        YearOfTheDragonPlay.Boss => $"{level.Name} is a boss's arena, made for its fight: it stays.",
        YearOfTheDragonPlay.Sparx => $"{level.Name} is played as Sparx from above: it stays.",
        YearOfTheDragonPlay.Bonus => $"{level.Name} is the bonus level, made for its own ground: it stays.",
        _ => null,
    };

    /// <summary>What a level gets (null: it stays, <see cref="Kept"/>).</summary>
    public static YotdRandomGameWay? WayOf(YearOfTheDragonLevel level, bool newGrounds, bool homeworlds = false) =>
        IsHomeworld(level) ? (homeworlds && newGrounds ? YotdRandomGameWay.NewGround : null)
        : Kept(level) != null ? null : newGrounds && NewGroundLevels.Contains(level.Index) ? YotdRandomGameWay.NewGround : YotdRandomGameWay.Relaid;

    /// <summary>One of the four homeworlds (made anew only with "homeworlds too", and only with a new ground: its people's
    /// errands are not re-laid on its own ground).</summary>
    public static bool IsHomeworld(YearOfTheDragonLevel level) => YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Homeworld;

    /// <summary>A level's place among the game's seeds (apart from Spyro the Dragon's place ids and Spyro 2's 1000+).</summary>
    private static int Place(int index) => 3000 + index;

    /// <summary>A level's random level for its new ground: its own seed from the game's, the game's choices (small or
    /// medium: a level's memory holds no more).</summary>
    public static RandomLevelOptions GroundOptions(RandomGameOptions o, int index) => o.WithTerrain(new RandomLevelOptions
    {
        // A homeworld is made medium at least (room for its doorways).
        OriginalCampaignSeed = o.TurnOf(index) == 0 ? null : RandomGamePlanner.SlotSeed(o.Seed, Place(index)),
        Seed = RandomGamePlanner.SlotSeed(o.Seed, Place(index), o.TurnOf(index)),
        Size = o.Size == LevelSize.Medium || YearOfTheDragonTerrainCompiler.DoorwayCount(YearOfTheDragonLevels.All[index]) > 0 ? LevelSize.Medium : LevelSize.Small,
        Difficulty = o.Difficulty, Looks = o.Looks, Kinds = o.Kinds, SceneryFrom = o.SceneryFrom, Places = o.Places, Swimming = o.Swimming,
        Pictures = new Dictionary<SurfaceRole, string>(),
        Doorways = YearOfTheDragonTerrainCompiler.DoorwayCount(YearOfTheDragonLevels.All[index]),
        DoorwayLooks = YearOfTheDragonHomeworlds.Behind(YearOfTheDragonLevels.All[index]),
        // Supercharge tracks down to metal chests (YearOfTheDragonSupercharge): left to the seed and kind (none for a friend or a speedway).
        SuperchargeTracks = SuperchargeRules.YotdTracksRefusal(YearOfTheDragonLevels.All[index]) is null ? null : false,
    }, YearOfTheDragonLevels.All[index].Kind == YearOfTheDragonLevelKind.Homeworld);

    /// <summary>The seed a level's objects are placed and mixed with.</summary>
    public static long ObjectsSeed(RandomGameOptions o, int index) => RandomGamePlanner.SlotSeed(o.Seed ^ 0x4F42_4A53, Place(index), o.TurnOf(index));

    /// <summary>The game's levels: those asked for (every ordinary level when none are named), each with what it gets.</summary>
    public static IReadOnlyList<YotdRandomGameLevel> Plan(YotdRandomGameOptions options)
    {
        var asked = options.Game.Levels is { } l ? l.ToHashSet() : Randomized.Concat(options.Homeworlds ? YearOfTheDragonLevels.All.Where(IsHomeworld) : []).Select(x => x.Index).ToHashSet();
        List<YotdRandomGameLevel> result = [];
        foreach (var level in YearOfTheDragonLevels.All.Where(x => asked.Contains(x.Index)))
            if (WayOf(level, options.NewGrounds, options.Homeworlds) is { } way)
                result.Add(new(level, way, GroundOptions(options.Game, level.Index), ObjectsSeed(options.Game, level.Index)));
        return result;
    }

    // -----------------------------------------------------------------------------------------------------------------
    // Songs and skies.

    /// <summary>Spyro the Dragon's songs a level can be given: its level songs and the late songs, without the two it never
    /// plays and the copies (tracks 30, 35, 40, 42-47).</summary>
    public static IReadOnlyList<int> Spyro1Songs { get; } = [.. Enumerable.Range(0, 42).Where(t => t is not 30 and not 35 and not 40)];

    /// <summary>Spyro 2's songs a level can be given (those its levels play), as Year of the Dragon tracks.</summary>
    public static IReadOnlyList<int> Spyro2Songs { get; } = [.. Spyro2Music.All.Where(s => s.Levels.Count > 0).Select(s => MusicTrackCatalog.Spyro2TrackBase + s.Number)];

    /// <summary>Gives every level its brand-new song (<see cref="NewSongChooser.Share"/> where they don't all fit). Null, with
    /// nothing changed, when the game can't hold even one.</summary>
    private static IReadOnlyList<string>? SetNewSongs(YotdEdits edits, IReadOnlyList<YearOfTheDragonLevel> levels, Func<YearOfTheDragonLevel, NewSong> brandNew)
    {
        var before = levels.Select(l => (Level: l, Song: edits.LookOf(l.Index)?.Song, Other: edits.LookOf(l.Index)?.OtherSong)).ToList();
        var given = NewSongChooser.Share([.. levels.Select(l => (l.Index, brandNew(l)))], songs =>
        {
            foreach (var level in levels) { var look = edits.Look(level); look.Song = null; look.OtherSong = songs[level.Index].TrackId; }
            return YearOfTheDragonSongs.Plan(edits).Problem == null;
        }, level => level / 9);
        if (given == null)
        {
            foreach (var (level, song, other) in before) { var look = edits.Look(level); look.Song = song; look.OtherSong = other; }
            edits.TidyLooks();
            return null;
        }
        return [.. levels.Select(l => $"{l.Name} plays {given[l.Index].Name}.")];
    }

    /// <summary>Gives the levels their songs by <paramref name="shuffle"/> (deterministic by the game's seed): Year of the
    /// Dragon's own songs shuffled among them, or for each level a game picked (Year of the Dragon, or Spyro the Dragon's /
    /// Spyro 2's when their discs are there) and one of its songs. A song of another game the game has no room for (one
    /// song place each, a 74-minute CD-R: <see cref="YearOfTheDragonSongs.Plan"/>) gives way to one of Year of the Dragon's.
    /// With <paramref name="brandNew"/> every level gets the brand-new song it names instead; levels whose songs are most alike
    /// share one where the game can't hold one each. Returns a line per level that changed.</summary>
    public static IReadOnlyList<string> SetSongs(YotdEdits edits, IReadOnlyList<YearOfTheDragonLevel> levels, YotdSongShuffle shuffle, long seed, bool spyro1, bool spyro2, RandomSources? sources = null,
        Func<YearOfTheDragonLevel, NewSong>? brandNew = null)
    {
        List<string> said = [];
        if (levels.Count == 0) return said;
        if (brandNew != null && SetNewSongs(edits, levels, brandNew) is { } given) return given;
        if (shuffle == YotdSongShuffle.Own) return said;
        var rnd = new LevelRandom(RandomGamePlanner.SlotSeed(seed ^ 0x534F_4E47, 3999));
        var own = YearOfTheDragonSongs.OwnSongs.Select(s => s.Number).Where(n => n >= 0).Distinct().Order().ToList();
        // Year of the Dragon's songs: the levels' own, shuffled so each plays another's where it can; more songs drawn when
        // the levels are few.
        var pool = levels.Select(l => YearOfTheDragonSongs.ReleaseLevelSongs[l.Index]).ToList();
        rnd.Shuffle(pool);
        for (int i = 0; i < pool.Count; i++)
            if (pool[i] == YearOfTheDragonSongs.ReleaseLevelSongs[levels[i].Index])
            {
                int j = (i + 1) % pool.Count;
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
        if (levels.Count < 4) pool = [.. levels.Select(_ => rnd.Pick(own))];
        List<string> games = ["yotd"];
        if (spyro1) games.Add("spyro1");
        if (spyro2) games.Add("spyro2");
        if (sources != null)
        {
            if (!sources.Music.HasFlag(SourceGames.Spyro1)) games.Remove("spyro1");
            if (!sources.Music.HasFlag(SourceGames.Spyro2)) games.Remove("spyro2");
            if (!sources.Music.HasFlag(SourceGames.Spyro3)) games.Remove("yotd");
            if (games.Count == 0) return ["No selected soundtrack is available. Existing music kept."];
        }
        var order = new List<string>();
        var songs = new Dictionary<string, List<int>>();
        for (int i = 0; i < levels.Count; i++)
        {
            var level = levels[i];
            if (sources != null && order.Count == 0) { order.AddRange(games); rnd.Shuffle(order); }
            string game = sources != null ? order[^1] : shuffle == YotdSongShuffle.AllGames ? rnd.Pick(games) : "yotd";
            if (sources != null) order.RemoveAt(order.Count - 1);
            try
            {
                if (game != "yotd")
                {
                    var tracks = game == "spyro1" ? Spyro1Songs : Spyro2Songs;
                    int track;
                    if (sources == null) track = rnd.Pick(tracks);
                    else
                    {
                        if (!songs.TryGetValue(game, out var bag) || bag.Count == 0)
                        {
                            songs[game] = bag = [.. tracks];
                            rnd.Shuffle(bag);
                        }
                        track = bag[^1];
                        bag.RemoveAt(bag.Count - 1);
                    }
                    try
                    {
                        YearOfTheDragonSongs.SetOtherSong(edits, level, track);
                        said.Add($"{level.Name} plays {YearOfTheDragonSongs.SongName(track)}.");
                        continue;
                    }
                    catch (InvalidDataException) when (sources != null)
                    {
                        // Reuse a selected song already on the disc before falling back to a host song.
                        bool reused = false;
                        foreach (int used in YearOfTheDragonLevels.All.Select(l => edits.LookOf(l.Index)?.OtherSong).OfType<int>().Distinct().ToArray())
                        {
                            if (!sources.Music.HasFlag(MusicTrackCatalog.IsSpyro2(used) ? SourceGames.Spyro2 : SourceGames.Spyro1)) continue;
                            try { YearOfTheDragonSongs.SetOtherSong(edits, level, used); reused = true; break; }
                            catch (InvalidDataException) { }
                        }
                        if (reused) continue;
                        if (!games.Contains("yotd")) { said.Add($"{level.Name} kept existing music. No selected song fits."); continue; }
                    }
                    catch (InvalidDataException) { }
                }
                YearOfTheDragonSongs.SetSong(edits, level, pool[i]);
                if (pool[i] != YearOfTheDragonSongs.ReleaseLevelSongs[level.Index])
                    said.Add($"{level.Name} plays {YearOfTheDragonSongs.OwnSongName(pool[i])} (Year of the Dragon).");
            }
            catch (InvalidDataException) { }
        }
        return said;
    }

    /// <summary>Original rooms sometimes hide most of the sky behind walls. On generated
    /// ground, prefer a sky that draws more than its flat background across the horizon.
    /// Sample from the horizon up to about 34 degrees, ignoring tiny shading differences.</summary>
    public static bool HasOpenHorizon(Sky.SkyImage panorama, Primitives.ColorRgba background)
    {
        int end = panorama.Height / 2, start = end - Math.Max(1, panorama.Height * 3 / 16);
        if (end == 0) return false;
        int visible = 0;
        for (int y = start; y < end; y++)
            for (int x = 0; x < panorama.Width; x++)
            {
                var c = panorama.Pixels[y * panorama.Width + x];
                if (Math.Abs(c.R - background.R) >= 12 || Math.Abs(c.G - background.G) >= 12 ||
                    Math.Abs(c.B - background.B) >= 12) visible++;
            }
        return 2 * visible >= (end - start) * panorama.Width;
    }

    /// <summary>The skies the levels are offered, in order of trying (deterministic by the game's seed): for each level, Year
    /// of the Dragon's levels' skies (not its own), and with <see cref="YotdSkyShuffle.AllGames"/> Spyro 2's levels' and Spyro
    /// the Dragon's too (where their discs are open). The caller tries them in order and keeps the first the level has memory
    /// for.</summary>
    public static IReadOnlyList<(string Game, int Level)> SkyChoices(YearOfTheDragonLevel level, YotdSkyShuffle shuffle, long seed, bool spyro2, int tries = 4, bool spyro1 = false)
    {
        if (shuffle == YotdSkyShuffle.Own) return [];
        var rnd = new LevelRandom(RandomGamePlanner.SlotSeed(seed ^ 0x534B_5953, Place(level.Index)));
        List<(string Game, int Level)> all = [.. YearOfTheDragonLevels.All.Where(l => l.Index != level.Index && YearOfTheDragonAreas.Play(l) != YearOfTheDragonPlay.Bonus).Select(l => (Sky.OtherGameSky.YearOfTheDragon, l.Index))];
        if (shuffle == YotdSkyShuffle.AllGames && spyro2) all.AddRange(Spyro2Levels.All.Select(l => (Sky.OtherGameSky.Spyro2, l.Index)));
        if (shuffle == YotdSkyShuffle.AllGames && spyro1) all.AddRange(Sky.Spyro1Skies.All.Select(l => (Sky.OtherGameSky.Spyro1, l.Index)));
        rnd.Shuffle(all);
        return [.. all.Take(tries)];
    }
}

/// <summary>A project's Year of the Dragon Random Game (random-game-yotd.json in the project folder): its choices and what
/// each level got (<see cref="RandomGameMade"/>: LevelId is the level's index, Treasure its gems), so the game can be shown, a
/// level made again and the whole game made again the same way.</summary>
public sealed record YotdRandomGameRecord
{
    public const string FileName = "random-game-yotd.json";
    public int Schema { get; init; } = 1;
    public long Seed { get; init; }
    public LevelDifficulty Difficulty { get; init; } = LevelDifficulty.Medium;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SpreadSourceGames { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool MatchCampaignLooks { get; init; }
    public LookGames? Looks { get; init; }
    public LookGames? Kinds { get; init; }
    public SceneryFrom? SceneryFrom { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public PlacesMix Places { get; init; }
    public bool AllGamesObjects { get; init; }
    public RandomSources? Sources { get; init; }
    public RandomGemSource GemSource { get; init; }
    public RandomGameTerrain? Terrain { get; init; }
    public bool? Swimming { get; init; }
    public LevelSize? Size { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FitEncounters { get; init; }
    public bool NewGrounds { get; init; } = true;
    public bool Homeworlds { get; init; }
    public bool EverythingNew { get; init; }
    public YotdSongShuffle Songs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NewSongs { get; init; }
    public YotdSkyShuffle Skies { get; init; }
    public bool FlyIn { get; init; }
    public bool Powers { get; init; }
    public int Dragons { get; init; }
    public int Orbs { get; init; }
    public List<int> Levels { get; init; } = [];
    public Dictionary<int, int>? Turns { get; init; }
    public List<RandomGameMade> Made { get; init; } = [];
    /// <summary>The songs and skies the levels were given, in words.</summary>
    public List<string> SongsAndSkies { get; init; } = [];
    /// <summary>The checker's line on the game (<see cref="YearOfTheDragonRandomGameLogic"/>): finishable and how, or why not.</summary>
    public string? Logic { get; init; }
    /// <summary>Levels that keep their own ground so the game can be finished (their tasks rely on it).</summary>
    public List<int>? KeptOwnGround { get; init; }
    /// <summary>"Everything new": what became of each level's tasks, in words (eggs to pick up, who was left out).</summary>
    public List<string>? TaskEggs { get; init; }

    public YotdRandomGameOptions Options() => new()
    {
        Game = new RandomGameOptions
        {
            SpreadSourceGames = SpreadSourceGames,
            MatchCampaignLooks = MatchCampaignLooks,
            Seed = Seed, Difficulty = Difficulty, Looks = Looks, Kinds = Kinds, SceneryFrom = SceneryFrom, Places = Places, AllGamesObjects = AllGamesObjects, BothGamesObjects = AllGamesObjects, Sources = Sources, GemSource = GemSource, Terrain = Terrain,
            Swimming = Swimming, Size = Size, FitEncounters = FitEncounters, Levels = Levels, Turns = Turns, Powers = Powers,
            NewSongs = NewSongs,
        },
        NewGrounds = NewGrounds, Homeworlds = Homeworlds, EverythingNew = EverythingNew && NewGrounds, Songs = Songs, Skies = Skies, FlyIn = FlyIn, Dragons = Dragons, Orbs = Orbs,
    };

    public static YotdRandomGameRecord From(YotdRandomGameOptions o, IEnumerable<RandomGameMade>? made = null) => new()
    {
        SpreadSourceGames = o.Game.SpreadSourceGames,
        MatchCampaignLooks = o.Game.MatchCampaignLooks,
        Seed = o.Game.Seed, Difficulty = o.Game.Difficulty, Looks = o.Game.Looks, Kinds = o.Game.Kinds, SceneryFrom = o.Game.SceneryFrom, Places = o.Game.Places, AllGamesObjects = o.Game.AllGamesObjects, Sources = o.Game.Sources, GemSource = o.Game.GemSource, Terrain = o.Game.Terrain,
        Swimming = o.Game.Swimming, Size = o.Game.Size, FitEncounters = o.Game.FitEncounters, NewGrounds = o.NewGrounds, Homeworlds = o.Homeworlds, EverythingNew = o.EverythingNew && o.NewGrounds, Songs = o.Songs, Skies = o.Skies, FlyIn = o.FlyIn, Powers = o.Game.Powers, Dragons = o.Dragons, Orbs = o.Orbs,
        Levels = [.. o.Game.Levels ?? YotdRandomGame.Randomized.Select(l => l.Index)], Turns = o.Game.Turns is { Count: > 0 } t ? new Dictionary<int, int>(t) : null, Made = [.. made ?? []],
        NewSongs = o.Game.NewSongs,
    };

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
    public static string PathFor(string projectRoot) => Path.Combine(projectRoot, FileName);
    public static YotdRandomGameRecord? Read(string projectRoot)
    {
        string path = PathFor(projectRoot);
        if (!File.Exists(path)) return null;
        try { return FromJson(File.ReadAllText(path)); }
        catch (JsonException) { return null; }
    }
    public void Save(string projectRoot)
    {
        string path = PathFor(projectRoot), temp = path + ".tmp";
        File.WriteAllText(temp, ToJson());
        File.Move(temp, path, overwrite: true);
    }
    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static YotdRandomGameRecord? FromJson(string json)
    {
        try
        {
            var record = JsonSerializer.Deserialize<YotdRandomGameRecord>(json, Json);
            return record?.Sources is { } sources && !sources.Valid() ? null : record;
        }
        catch (JsonException) { return null; }
    }
    /// <summary>This record with a level's result replacing the one it had.</summary>
    public YotdRandomGameRecord With(RandomGameMade made) => this with { Made = [.. Made.Where(m => m.LevelId != made.LevelId).Append(made).OrderBy(m => m.LevelId)] };
}
