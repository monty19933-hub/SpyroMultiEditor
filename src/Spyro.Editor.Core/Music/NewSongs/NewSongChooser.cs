using Spyro.Editor.Core.Generation;

namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>Picks a brand-new song for a level: its mood by what the level looks like, how busy it is and its seed by the level's
/// own seed; and lets levels share songs when a game can't hold one for each.</summary>
public static class NewSongChooser
{
    /// <summary>The mood of the three games' levels, by name (letters only).</summary>
    private static readonly Dictionary<string, NewSongMood> Levels = Table(
        (NewSongMood.Meadow, "Artisans, Stone Hill, Magic Crafters, Alpine Ridge, Tree Tops, Summer Forest, Glimmer, Zephyr, Sunrise Spring, Midday Garden, Bamboo Terrace"),
        (NewSongMood.Castle, "Dark Hollow, Town Square, Lofty Castle, Haunted Towers, Blowhard, Gnasty's Loot, Colossus, Crush's Dungeon, Autumn Plains, Fracture Hills, Sunny Villa, Buzz's Dungeon, Enchanted Towers, Charmed Ridge, Sorceress's Lair"),
        (NewSongMood.Desert, "Peace Keepers, Dry Canyon, Cliff Town, Doctor Shemp, Idol Springs, Skelos Badlands, Scorch, Shady Oasis, Magma Cone, Molten Crater, Desert Ruins, Haunted Tomb"),
        (NewSongMood.Ice, "Ice Cavern, Wizard Peak, Crystal Glacier, Winter Tundra, Sheila's Alp, Icy Peak, Frozen Altars, Bentley's Outpost, Crystal Islands"),
        (NewSongMood.Swamp, "Toasty, High Caves, Beast Makers, Misty Bog, Terrace Village, Dark Passage, Mystic Marsh, Crawdad Farm, Spooky Swamp, Spider Town"),
        (NewSongMood.Metal, "Metalhead, Gnasty's World, Gnorc Cove, Twilight Harbor, Gnasty Gnorc, Hurricos, Gulp's Overlook, Robotica Farms, Metropolis, Ripto's Arena, Sgt. Byrd's Base, Spike's Arena, Fireworks Factory, Scorch's Pit, Dino Mines, Agent 9's Lab, Bugbot Factory"),
        (NewSongMood.Dream, "Dream Weavers, Jacques, Cloud Temples, Cloud Spires, Midnight Mountain, Super Bonus Round"),
        (NewSongMood.Water, "Aquaria Towers, Sunny Beach, Breeze Harbor, Dragon Shores, Seashell Shore, Evening Lake, Lost Fleet, Starfish Reef"),
        (NewSongMood.Speedway, "Sunny Flight, Night Flight, Crystal Flight, Wild Flight, Icy Flight, Ocean Speedway, Metro Speedway, Icy Speedway, Canyon Speedway, Mushroom Speedway, Country Speedway, Honey Speedway, Harbor Speedway"));

    private static Dictionary<string, NewSongMood> Table(params (NewSongMood Mood, string Names)[] rows) =>
        rows.SelectMany(r => r.Names.Split(',').Select(n => (Letters(n), r.Mood))).ToDictionary(p => p.Item1, p => p.Mood);

    private static string Letters(string name) => string.Concat(name.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    /// <summary>The mood of a level: by the name of the level it looks like (or is; the first name that is one of the three games'
    /// levels), else by its kind.</summary>
    public static NewSongMood MoodOf(LevelStyle? kind, params ReadOnlySpan<string?> names)
    {
        foreach (string? name in names)
            if (name != null && Levels.TryGetValue(Letters(name), out var mood)) return mood;
        return kind switch
        {
            LevelStyle.Islands or LevelStyle.Lagoon or LevelStyle.Coast => NewSongMood.Water,
            LevelStyle.SkyIslands => NewSongMood.Dream,
            LevelStyle.Canyon or LevelStyle.Badlands => NewSongMood.Desert,
            LevelStyle.Swamp or LevelStyle.Caverns => NewSongMood.Swamp,
            LevelStyle.Mountain => NewSongMood.Ice,
            LevelStyle.Castle or LevelStyle.TempleTown or LevelStyle.Ruins => NewSongMood.Castle,
            _ => NewSongMood.Meadow,
        };
    }

    /// <summary>The brand-new song of a level made from <paramref name="seed"/>: always the same for the same seed, mood and discs.</summary>
    public static NewSong For(long seed, NewSongMood mood, NewSongGame sounds) => Next(new NewSongDice((ulong)seed ^ 0x4E45575F534F4E47UL), mood, sounds);

    /// <summary>How many of a mood's songs a level tries beside the other levels' songs, and how many more while one of its own
    /// homeworld's is still too much like it.</summary>
    private const int Tries = 16, MostTries = 64;

    /// <summary>The brand-new song of a level of a game: of some songs of its mood (its seed's own first) the one least like the songs
    /// the other levels play, those of its own homeworld before all. Always the same for the same seed and the same other songs.</summary>
    public static NewSong For(long seed, NewSongMood mood, NewSongGame sounds, IReadOnlyCollection<NewSongNeighbour>? others)
    {
        if (others is not { Count: > 0 }) return For(seed, mood, sounds);
        var dice = new NewSongDice((ulong)seed ^ 0x4E45575F534F4E47UL);
        var beside = others.Select(o => (Traits: NewSongTraits.Of(o.Song), o.Near)).ToList();
        (NewSong Song, double Cost)? best = null;
        for (int tried = 0; tried < MostTries && (tried < Tries || best!.Value.Cost >= Clash); tried += Tries)
        {
            var songs = Enumerable.Range(0, Tries).Select(_ => Next(dice, mood, sounds)).ToList();
            var costs = songs.AsParallel().AsOrdered().Select(s => { var own = NewSongTraits.Of(s); return beside.Sum(b => Cost(own, b.Traits, b.Near)); }).ToList();
            for (int i = 0; i < songs.Count; i++) if (best == null || costs[i] < best.Value.Cost) best = (songs[i], costs[i]);
        }
        return best!.Value.Song;
    }

    private const double Clash = 1000;

    private static double Cost(NewSongTraits own, NewSongTraits other, bool near) => (near ? 3 : 0.5) * Math.Pow(own.Alike(other), 3) + (near && own.Clashes(other) ? Clash : 0);

    /// <summary>The songs of a game's levels, dealt in order: each as unlike the ones before it as its mood allows
    /// (<paramref name="others"/>: levels that keep the songs they have).</summary>
    public static IReadOnlyDictionary<int, NewSong> Deal(IEnumerable<(int Level, int World, long Seed, NewSongMood Mood)> levels, NewSongGame sounds, IEnumerable<(int World, NewSong Song)>? others = null)
    {
        var had = (others ?? []).ToList();
        Dictionary<int, NewSong> dealt = [];
        foreach (var level in levels.OrderBy(l => l.Level))
        {
            var song = For(level.Seed, level.Mood, sounds, [.. had.Select(h => new NewSongNeighbour(h.Song, h.World == level.World))]);
            dealt[level.Level] = song;
            had.Add((level.World, song));
        }
        return dealt;
    }

    private static NewSong Next(NewSongDice dice, NewSongMood mood, NewSongGame sounds)
    {
        int number = dice.Below(NewSong.Seeds);
        var energy = mood switch
        {
            NewSongMood.Speedway => dice.Weighted(0, 1, 3),
            NewSongMood.Metal => dice.Weighted(1, 4, 5),
            NewSongMood.Dream or NewSongMood.Swamp => dice.Weighted(5, 4, 1),
            _ => dice.Weighted(3, 5, 3),
        };
        return new(number, mood, (NewSongEnergy)energy, sounds == NewSongGame.None ? NewSongGame.All : sounds & NewSongGame.All);
    }

    /// <summary>How unlike two songs are (0: the same mood and energy, 3: nothing alike).</summary>
    public static int Unlike(NewSong a, NewSong b) =>
        a.Mood == b.Mood ? a.Energy == b.Energy ? 0 : 1 : Related(a.Mood, b.Mood) || Related(b.Mood, a.Mood) ? 2 : 3;

    private static bool Related(NewSongMood a, NewSongMood b) => (a, b) is
        (NewSongMood.Meadow, NewSongMood.Water or NewSongMood.Castle) or (NewSongMood.Castle, NewSongMood.Desert) or (NewSongMood.Ice, NewSongMood.Dream)
        or (NewSongMood.Swamp, NewSongMood.Dream) or (NewSongMood.Metal, NewSongMood.Speedway or NewSongMood.Desert) or (NewSongMood.Water, NewSongMood.Dream);

    /// <summary>The song among <paramref name="had"/> most like <paramref name="want"/> (null: none), the one the fewest levels play first.</summary>
    public static NewSong? Closest(NewSong want, IEnumerable<NewSong> had) =>
        had.GroupBy(s => s).OrderBy(g => Unlike(want, g.Key)).ThenBy(g => g.Count()).ThenBy(g => g.Key.TrackId).FirstOrDefault()?.Key;

    /// <summary>Gives each level its own song, or, while <paramref name="fits"/> says the game can't hold them all, lets the two
    /// levels with the most alike songs share one (the later level takes the earlier one's): two of different homeworlds while there
    /// are any (<paramref name="homeworld"/>: a level's). Null when not even one song fits.</summary>
    public static IReadOnlyDictionary<int, NewSong>? Share(IReadOnlyList<(int Level, NewSong Song)> wanted, Func<IReadOnlyDictionary<int, NewSong>, bool> fits, Func<int, int>? homeworld = null)
    {
        var given = wanted.ToDictionary(w => w.Level, w => w.Song);
        // (Of songs equally alike, two whose levels are far apart in the game.)
        int Apart(NewSong a, NewSong b) => given.Where(g => g.Value == a).Min(g => given.Where(h => h.Value == b).Min(h => Math.Abs(g.Key - h.Key)));
        bool Near(NewSong a, NewSong b) => homeworld != null && given.Where(g => g.Value == a).Select(g => homeworld(g.Key)).Intersect(given.Where(g => g.Value == b).Select(g => homeworld(g.Key))).Any();
        while (!fits(given))
        {
            var songs = wanted.Select(w => given[w.Level]).Distinct().ToList();
            if (songs.Count < 2) return null;
            var (keep, drop) = (from i in Enumerable.Range(0, songs.Count) from j in Enumerable.Range(i + 1, songs.Count - i - 1)
                orderby Near(songs[i], songs[j]), Unlike(songs[i], songs[j]), given.Values.Count(s => s == songs[i] || s == songs[j]), Apart(songs[i], songs[j]) descending, j descending, i
                select (songs[i], songs[j])).First();
            foreach (int level in given.Where(g => g.Value == drop).Select(g => g.Key).ToList()) given[level] = keep;
        }
        return given;
    }
}
