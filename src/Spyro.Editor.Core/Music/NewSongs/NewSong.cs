namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>What kind of place a brand-new song is for.</summary>
public enum NewSongMood { Meadow, Castle, Desert, Ice, Swamp, Metal, Dream, Water, Speedway }

/// <summary>How busy it is.</summary>
public enum NewSongEnergy { Calm, Medium, Lively }

/// <summary>A brand-new song: nothing but a seed, a mood, how busy it is and the games its sounds come from. The same four always
/// make the same song (for one <see cref="Version"/> of the maker), so a project keeps only its number
/// (<see cref="TrackId"/>), which stands wherever a song's track number does, and the song is made again at Create BIN from the
/// user's own discs.</summary>
public sealed record NewSong(int Seed, NewSongMood Mood, NewSongEnergy Energy, NewSongGame Sounds)
{
    /// <summary>The maker's version, part of the number: a later maker with other rules gets a new one and keeps this one's.</summary>
    public const int Version = 1;
    public const int Seeds = 100_000, Moods = 9, Energies = 3;
    private const int MoodPlaces = 10, SoundPlaces = 8, VersionStep = 100_000_000;

    /// <summary>The number a project keeps: version, seed, mood, energy and sounds in one.</summary>
    public int TrackId => Version * VersionStep + ((Seed * MoodPlaces + (int)Mood) * Energies + (int)Energy) * SoundPlaces + (int)Sounds;

    /// <summary>True for a brand-new song's number.</summary>
    public static bool IsNew(int trackId) => Of(trackId) != null;

    /// <summary>The song of a number; null when it is not a brand-new song (of a version this maker knows).</summary>
    public static NewSong? Of(int trackId)
    {
        int code = trackId - Version * VersionStep;
        if (code < 0 || code >= Seeds * MoodPlaces * Energies * SoundPlaces) return null;
        int sounds = code % SoundPlaces, energy = code / SoundPlaces % Energies, mood = code / SoundPlaces / Energies % MoodPlaces;
        return sounds == 0 || mood >= Moods ? null : new(code / SoundPlaces / Energies / MoodPlaces, (NewSongMood)mood, (NewSongEnergy)energy, (NewSongGame)sounds);
    }

    /// <summary>The one song that stays exactly as its owner heard and chose it: what the maker learnt later leaves it alone.</summary>
    internal bool AsHeard => this is { Seed: 4142, Mood: NewSongMood.Speedway, Energy: NewSongEnergy.Lively, Sounds: NewSongGame.All };

    /// <summary>The four songs their owner chose as they were: a later way of making tunes leaves them alone.</summary>
    internal bool Kept => AsHeard || Sounds == NewSongGame.All && (this is { Seed: 4116 or 4117, Mood: NewSongMood.Ice, Energy: NewSongEnergy.Medium } or { Seed: 4120, Mood: NewSongMood.Ice, Energy: NewSongEnergy.Calm });

    /// <summary>A seed from any number.</summary>
    public static int SeedOf(long number) => (int)(((number % Seeds) + Seeds) % Seeds);

    /// <summary>How lists name it: "Sunny meadow 48213 (brand-new)".</summary>
    public string Name => $"{Title} (brand-new)";
    /// <summary>Its name where it is clear that it is a brand-new song: "Sunny meadow 48213".</summary>
    public string Title => $"{MoodName(Mood)} {Seed}";

    public static string MoodName(NewSongMood mood) => mood switch
    {
        NewSongMood.Meadow => "Sunny meadow",
        NewSongMood.Castle => "Old castle",
        NewSongMood.Desert => "Desert",
        NewSongMood.Ice => "Ice and snow",
        NewSongMood.Swamp => "Spooky swamp",
        NewSongMood.Metal => "Machines and metal",
        NewSongMood.Dream => "Dream",
        NewSongMood.Water => "Beach and water",
        _ => "Speedway",
    };

    public static string EnergyName(NewSongEnergy energy) => energy switch { NewSongEnergy.Calm => "Calm", NewSongEnergy.Lively => "Lively", _ => "In between" };
}

/// <summary>A small random generator that gives the same numbers on every machine.</summary>
internal sealed class NewSongDice(ulong seed)
{
    private ulong _state = seed;

    /// <summary>One for a part of the song: changing how one part rolls leaves the others as they were.</summary>
    public static NewSongDice For(NewSong song, int part) =>
        new((ulong)song.Seed * 0x9E3779B97F4A7C15UL ^ (ulong)((int)song.Mood * 31 + (int)song.Energy) * 0xC2B2AE3D27D4EB4FUL ^ (ulong)part * 0x165667B19E3779F9UL ^ 0x5B1D0D2A6F1E3C77UL);

    public ulong Next()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ z >> 27) * 0x94D049BB133111EBUL;
        return z ^ z >> 31;
    }

    public int Below(int n) => (int)((Next() >> 32) * (ulong)n >> 32);
    public double Unit() => (Next() >> 11) / 9007199254740992.0;
    public bool Chance(double p) => Unit() < p;
    public T Pick<T>(IReadOnlyList<T> list) => list[Below(list.Count)];

    /// <summary>-1 to 1, near 0 most often.</summary>
    public double Wobble() => (Unit() + Unit() + Unit()) / 1.5 - 1;

    /// <summary>An index by weight.</summary>
    public int Weighted(params ReadOnlySpan<double> weights)
    {
        double sum = 0;
        foreach (double w in weights) sum += w;
        double at = Unit() * sum;
        for (int i = 0; i < weights.Length; i++) { at -= weights[i]; if (at < 0) return i; }
        return weights.Length - 1;
    }
}
