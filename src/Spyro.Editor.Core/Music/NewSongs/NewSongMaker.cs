using System.Collections.Concurrent;
using System.Text;

namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>Makes brand-new songs: as sound (to listen to or to save), and as the sectors of music the three games stream.</summary>
public static class NewSongMaker
{
    private const int Kept = 12;
    private static readonly ConcurrentDictionary<int, NewSongScore> Scores = new();
    private static readonly Lock Gate = new();
    private static readonly List<((string Discs, int Track, int Bars) Key, byte[][] Sectors)> Made = [];

    /// <summary>The song's score (needs no disc).</summary>
    public static NewSongScore Score(NewSong song)
    {
        if (Scores.TryGetValue(song.TrackId, out var known)) return known;
        if (Scores.Count > 500) Scores.Clear();
        return Scores[song.TrackId] = NewSongComposer.Compose(song);
    }

    /// <summary>How many sectors of a song channel one time through takes (needs no disc).</summary>
    public static int Sectors(NewSong song) => Score(song).Sectors;

    /// <summary>How many it takes where there is room for <paramref name="room"/>: several times through, to its end
    /// (<see cref="NewSongEnding"/>; needs no disc).</summary>
    public static int Sectors(NewSong song, int room) => NewSongEnding.Sectors(Score(song), room);

    /// <summary>The song as sound: 16-bit stereo at 37.8 kHz, one time through; its end runs into its start.</summary>
    public static short[] Make(NewSong song, INewSongSource source, CancellationToken cancel = default) => Take(song, source, cancel).Round;

    /// <summary>The song as sound, with the opening it has when nothing came before.</summary>
    public static NewSongTake Take(NewSong song, INewSongSource source, CancellationToken cancel = default) => NewSongRenderer.Take(Score(song), new NewSongBank(source), cancel);

    /// <summary>The song as one hears it, <paramref name="times"/> times through and then at its end.</summary>
    public static short[] Play(NewSong song, NewSongTake take, int times) => NewSongEnding.Play(Score(song), take, times * Score(song).Bars);

    /// <summary>The song as the games stream it: 2,304 bytes of XA sound a sector, <see cref="Sectors(NewSong, int)"/> of them for a
    /// place of <paramref name="room"/> sectors.</summary>
    public static byte[][] Xa(NewSong song, NewSongDiscs discs, int room, CancellationToken cancel = default)
    {
        int bars = NewSongEnding.Bars(Score(song), room);
        var key = (discs.Name, song.TrackId, bars);
        lock (Gate) if (Made.FirstOrDefault(m => m.Key == key).Sectors is { } known) return known;
        byte[][] sectors = NewSongEnding.Xa(Score(song), Take(song, discs, cancel), bars);
        lock (Gate)
        {
            if (Made.All(m => m.Key != key)) Made.Add((key, sectors));
            if (Made.Count > Kept) Made.RemoveAt(0);
        }
        return sectors;
    }

    /// <summary>Encodes sound of whole sectors that loops: the coder starts as the end leaves it, so the jump back is smooth.</summary>
    public static byte[][] Xa(short[] sound) => Encode(sound).Sectors;

    /// <summary>The same, with how the coder stands after each sector.</summary>
    internal static (byte[][] Sectors, (XaAudio.ChannelState Left, XaAudio.ChannelState Right)[] After) Encode(short[] sound)
    {
        const int sector = 2 * XaAudio.FramesPerSector;
        int count = sound.Length / sector;
        if (count == 0 || sound.Length % sector != 0) throw new ArgumentException("A song is whole sectors long.", nameof(sound));
        byte[][] result = new byte[count][];
        var after = new (XaAudio.ChannelState, XaAudio.ChannelState)[count];
        var left = new XaAudio.ChannelState();
        var right = left;
        byte[] spare = new byte[XaAudio.SectorDataBytes];
        for (int i = Math.Max(0, count - 3); i < count; i++) XaAudio.EncodeSector(sound.AsSpan(i * sector, sector), ref left, ref right, spare);
        for (int i = 0; i < count; i++)
        {
            XaAudio.EncodeSector(sound.AsSpan(i * sector, sector), ref left, ref right, result[i] = new byte[XaAudio.SectorDataBytes]);
            after[i] = (left, right);
        }
        return (result, after);
    }

    /// <summary>What the console plays of encoded sectors.</summary>
    public static short[] Decode(byte[][] sectors)
    {
        short[] sound = new short[sectors.Length * 2 * XaAudio.FramesPerSector];
        var left = new XaAudio.ChannelState();
        var right = left;
        for (int i = 0; i < sectors.Length; i++) XaAudio.DecodeSector(sectors[i], ref left, ref right, sound.AsSpan(i * 2 * XaAudio.FramesPerSector, 2 * XaAudio.FramesPerSector));
        return sound;
    }

    /// <summary>Writes 16-bit stereo sound at 37.8 kHz as a WAV file.</summary>
    public static void WriteWave(Stream to, short[] sound)
    {
        int bytes = 2 * sound.Length;
        using var w = new BinaryWriter(to, Encoding.ASCII, leaveOpen: true);
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2);
        w.Write(XaAudio.SampleRate); w.Write(XaAudio.SampleRate * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
        w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(sound.AsSpan()));
    }
}
