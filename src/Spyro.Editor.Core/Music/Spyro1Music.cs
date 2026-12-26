using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Music;

/// <summary>Spyro the Dragon's (USA) music as XA sectors, read from the user's disc to be copied into another game.
/// Track t is channel t % 8 of PETEXA{t / 8}.STR (every eighth sector from sector t % 8): stereo, 37.8 kHz, file 1, its
/// audio sectors up to the one flagged end-of-file. The release's lengths are kept here so lists and plans need no disc;
/// a disc whose track differs is refused when it is read. Nothing is written to the disc.</summary>
public static class Spyro1Music
{
    public const int Tracks = 48, Channels = 8;

    /// <summary>Each track's audio sectors (of its channel) on the USA disc.</summary>
    private static readonly int[] ReleaseSectors =
    [
        2135, 2396, 2444, 2712, 2801, 2831, 2861, 3073,
        3087, 3252, 3303, 3445, 3465, 3522, 3604, 3608,
        3612, 3660, 3714, 3841, 3993, 4036, 4046, 4217,
        4281, 4372, 4431, 4476, 4479, 4573, 4671, 4703,
        4721, 4808, 5197, 5197, 4641, 3997, 3638, 4177,
        3817, 2830, 4641, 3997, 3638, 4177, 3817, 2830,
    ];

    /// <summary>How many sectors of its channel track <paramref name="track"/> has on the USA disc.</summary>
    public static int Sectors(int track) => track is >= 0 and < Tracks ? ReleaseSectors[track] : throw new ArgumentOutOfRangeException(nameof(track));

    /// <summary>"m:ss".</summary>
    public static string Length(int track) => CustomMusicSlots.Length(Sectors(track));

    /// <summary>The name a track is listed under in another game (the two songs Spyro the Dragon never plays named so).</summary>
    public static string Name(int track) => track switch
    {
        MusicTrackCatalog.UnusedSlotA => "Unused song A (never played in the game)",
        MusicTrackCatalog.UnusedSlotB => "Unused song B (never played in the game)",
        _ => MusicTrackCatalog.Find(track)?.DisplayName ?? throw new ArgumentOutOfRangeException(nameof(track)),
    };

    /// <summary>Track <paramref name="track"/>'s sectors from the user's Spyro the Dragon (USA) disc image: the data of each
    /// (2,324 bytes, Mode 2 Form 2 without its EDC), checked to be the track's (file 1, its channel, stereo audio) and as
    /// long as the release's.</summary>
    public static byte[][] Read(string usaImage, int track) => ReadPart(usaImage, track, 0, Sectors(track));

    /// <summary>Sectors <paramref name="first"/> onwards of a track (as many of <paramref name="wanted"/> as it has).</summary>
    public static byte[][] ReadPart(string usaImage, int track, int first, int wanted)
    {
        int total = Sectors(track), channel = track % Channels, count = Math.Clamp(total - first, 0, wanted);
        DiscLayout layout = DiscImage.DetectLayout(usaImage);
        if (layout.SectorSize != 2352) throw new InvalidDataException("Spyro the Dragon's songs need its disc as a raw MODE2/2352 image (.bin/.cue).");
        using var fs = File.OpenRead(usaImage);
        var file = DiscImage.FindRootFileRecord(fs, layout, name => name.Equals($"PETEXA{track / Channels}.STR", StringComparison.OrdinalIgnoreCase));
        byte[] raw = new byte[2352];
        var result = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            fs.Position = (long)(file.Lba + channel + Channels * (first + i)) * 2352;
            fs.ReadExactly(raw);
            bool last = (raw[18] & 0x80) != 0;
            if (raw[16] != 1 || raw[17] != channel || (raw[18] & 0x04) == 0 || raw[19] != 0x01 || last != (first + i == total - 1))
                throw new InvalidDataException($"{Name(track)} on this Spyro the Dragon disc differs from the USA release's.");
            result[i] = raw.AsSpan(24, XaAudio.SectorDataBytes).ToArray();
        }
        return result;
    }
}
