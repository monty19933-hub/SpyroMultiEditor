namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>Writes a brand-new song over one of a game's own songs that nothing in the game plays any more, in the Spyro 2 or Year
/// of the Dragon image being built. Both keep their songs in SPEECH.STR (sector 90,000), each every eighth sector of its stretch on
/// a channel of its own, so the new song takes the old one's sectors, start and channel, the disc doesn't grow, and what is left of
/// the old song is silenced (the drive reads a few sectors past the end before it seeks back).</summary>
internal static class NewSongInPlace
{
    private const int Raw = 2352, Step = 8, FillerChannel = 255;

    /// <summary>Which of the free entries of a song table (<paramref name="free"/>) each brand-new song plays from: the longest song
    /// over the longest of the games' own songs (<paramref name="room"/>: its sectors) and so on, so every song plays as long as it can
    /// before it ends and starts again; songs that find none long enough are left out and go after the disc's end.</summary>
    public static Dictionary<int, int> Entries(IEnumerable<int> songs, List<int> free, Func<int, int> room, Func<int, int> sectors)
    {
        Dictionary<int, int> places = [];
        foreach (int song in songs.OrderByDescending(sectors).ThenBy(s => s))
        {
            if (free.Count == 0) break;
            int at = free.OrderByDescending(room).ThenBy(e => e).First();
            if (room(at) < sectors(song)) continue;
            places[song] = at;
            free.Remove(at);
        }
        return places;
    }

    /// <summary>Writes the song's sectors from sector <paramref name="lba"/> of the image, every eighth, over the old song's on
    /// <paramref name="channel"/>. Returns the sectors written.</summary>
    public static int Write(FileStream image, int lba, int channel, byte[][] song, string name)
    {
        byte[] raw = new byte[Raw];
        int written = 0;
        for (int i = 0; ; i++)
        {
            long at = (long)(lba + Step * i) * Raw;
            if (at + Raw > image.Length) break;
            image.Position = at;
            image.ReadExactly(raw);
            // (The old song's own sectors: file 1, its channel, sound.)
            if (raw[15] != 2 || raw[16] != 1 || raw[17] != channel || (raw[18] & 0x24) != 0x24) break;
            bool plays = i < song.Length;
            for (int copy = 0; copy < 2; copy++)
            {
                raw[16 + 4 * copy] = 1; raw[17 + 4 * copy] = (byte)(plays ? channel : FillerChannel); raw[18 + 4 * copy] = 0x64; raw[19 + 4 * copy] = 0x01;
            }
            XaAudio.ReplaceSectorAudio(raw, plays ? song[i] : new byte[XaAudio.SectorDataBytes]);
            image.Position = at;
            image.Write(raw);
            written++;
        }
        if (written < song.Length) throw new InvalidDataException($"{name} is longer than the song it is written over on this disc.");
        return written;
    }
}
