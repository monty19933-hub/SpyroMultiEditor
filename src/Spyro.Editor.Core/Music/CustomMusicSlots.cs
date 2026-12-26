using System.Buffers.Binary;
using System.Collections.Concurrent;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Music;

/// <summary>The music of one Spyro the Dragon game: the track each level given music plays, by its level index
/// (<see cref="MusicTrackCatalog.GetLevelIndex"/>), and the tracks anything else in the game plays (the levels of a new world).
/// It tells which songs need a free song place and which of Spyro's own tracks nobody hears any more.</summary>
public sealed record SpyroGameMusic(IReadOnlyDictionary<int, int> Levels, IReadOnlyCollection<int>? AlsoPlayed = null)
{
    /// <summary>The songs from other games and brand-new songs it plays.</summary>
    public IReadOnlyList<int> Songs => [.. Levels.Values.Concat(AlsoPlayed ?? []).Where(MusicTrackCatalog.IsCustom).Distinct().Order()];
}

/// <summary>Songs from other games in Spyro's unused XA slots. Spyro's music is six streams of eight interleaved XA
/// channels (track t is channel t % 8 of PETEXA{t / 8}.STR: every eighth sector). A track is its audio sectors, the
/// last flagged end-of-file, then non-audio filler; the executable's end table holds, per track, the file sector the
/// game seeks back to the start from (two sectors after the track's last). The new song is laid out the same way.</summary>
public static class CustomMusicSlots
{
    private const int Channels = 8, Streams = 6, TrackCount = 48;
    private const int SubmodeAudio = 0x64, SubmodeAudioEnd = 0xE4, StereoCoding = 0x01;
    /// <summary>The loop mark sits this many sectors after the track's last sector, as in Spyro's own tracks.</summary>
    private const int EndMarkAfterLast = 2;

    public sealed record EncodedSong(MusicTrackEntry Track, int Slot, int Passes, byte[][] Sectors)
    {
        public int EndMark => Channels * (Sectors.Length - 1) + Slot % Channels + EndMarkAfterLast;
        public double Seconds => Sectors.Length * (double)XaAudio.FramesPerSector / XaAudio.SampleRate;
    }

    private static readonly ConcurrentDictionary<(string Disc, int Track, int Capacity, int Slot), EncodedSong> Cache = new();

    /// <summary>How many sectors each free song place holds on the USA disc (its channel, to the end of its stream file
    /// with the loop mark inside it): slot A (30) 4,702 (4:10), slot B (35) 5,197 (4:37), the twins' places (40, 42-45,
    /// 47, all in PETEXA5.STR) 4,640 or 4,641 (4:08). <see cref="Capacity"/> reads it from an image.</summary>
    public const int ReleaseCapacityA = 4702, ReleaseCapacityB = 5197;
    /// <summary>PETEXA5.STR's length in sectors on the USA disc (it holds tracks 40-47).</summary>
    private const int ReleaseStream5Sectors = 37128;

    /// <summary>The six stream files' lengths in sectors on the USA disc (PETEXA0-5.STR).</summary>
    private static readonly int[] ReleaseStreamSectors = [24584, 28864, 33736, 37624, 41576, ReleaseStream5Sectors];

    public static int ReleaseCapacity(int slot) =>
        slot == MusicTrackCatalog.UnusedSlotA ? ReleaseCapacityA : slot == MusicTrackCatalog.UnusedSlotB ? ReleaseCapacityB
        : slot is >= 0 and < TrackCount ? (ReleaseStreamSectors[slot / Channels] - EndMarkAfterLast - 1 - slot % Channels) / Channels + 1 : 0;

    private static string Places(int more) => $"{Words(MusicTrackCatalog.FreeSlots.Count + more)} free song places";
    private static string Words(int n) => n switch { 2 => "two", 8 => "eight", _ => n.ToString() };

    /// <summary>The track the title screen and the ending start from their own code (no table names it).</summary>
    private const int TitleTrack = 20;

    /// <summary>Spyro's own tracks nobody hears in <paramref name="game"/>, so a song can be written over them: a track no level
    /// plays, neither as its music nor as the late music it changes to after 8-12 minutes (a level given music keeps that music
    /// instead). The title's track always stays. The eight <see cref="MusicTrackCatalog.FreeSlots"/> are not listed.</summary>
    public static IReadOnlyList<int> Freed(SpyroGameMusic? game)
    {
        if (game == null) return [];
        HashSet<int> heard = [TitleTrack, .. MusicTrackCatalog.FreeSlots];
        foreach (int track in game.AlsoPlayed ?? []) Hear(track);
        // (Entry 35 of the table is the New Level's.)
        for (int level = 0; level < MappedLevels; level++)
        {
            if (game.Levels.TryGetValue(level, out int given)) { Hear(given); continue; }
            Hear(MusicTrackCatalog.NativeTrack(level));
            if (MusicTrackCatalog.LateMusic(level) is { } late) for (int k = 0; k < 3; k++) Hear(late + k);
        }
        return [.. Enumerable.Range(0, TrackCount).Where(t => !heard.Contains(t))];

        void Hear(int track)
        {
            heard.Add(track);
            if (MusicTrackCatalog.IsTwinSlot(track)) heard.Add(MusicTrackCatalog.TwinOf(track));
        }
    }

    private const int MappedLevels = 36;

    /// <summary>"m:ss" for a number of sectors of a song channel.</summary>
    public static string Length(int sectors)
    {
        int seconds = (int)Math.Round(sectors * (double)XaAudio.FramesPerSector / XaAudio.SampleRate);
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    /// <summary>Which free song place (slot) each song from another game takes in one game. Spyro the Dragon has eight
    /// (<see cref="MusicTrackCatalog.FreeSlots"/>: 30, 35 and the six twins' places); a song keeps one place for every
    /// level that plays it. Crash Bandicoot: Warped's song always uses slot 30 and Year of the Dragon's slot 35; Spyro 2's
    /// songs take the places left, 30 and 35 first (the longest the larger), then the twins' places, so a game with two
    /// songs from other games or fewer leaves the twins as they are. The same songs always get the same places, so every
    /// part of Create BIN agrees. When the eight are not enough, Spyro's own tracks nobody hears in the game any more
    /// (<paramref name="freed"/>, <see cref="Freed"/>) are used as well. Refusals are <see cref="InvalidDataException"/>s in words
    /// for the user.</summary>
    public static IReadOnlyDictionary<int, int> Assign(IEnumerable<MusicTrackEntry> tracks, Func<int, int>? capacity = null, IReadOnlyList<int>? freed = null)
    {
        var (places, problem) = TryAssign(tracks, capacity ?? ReleaseCapacity, freed ?? []);
        return problem == null ? places : throw new InvalidDataException(problem);
    }

    /// <summary>Why <paramref name="track"/> cannot come into a game whose other levels play <paramref name="others"/>
    /// (a song and the levels that play it); null when it can (Spyro's own tracks always can).</summary>
    public static string? WhyNot(MusicTrackEntry track, IEnumerable<(MusicTrackEntry Track, string Level)> others, Func<int, int>? capacity = null,
        IReadOnlyList<int>? freed = null)
    {
        capacity ??= ReleaseCapacity;
        freed ??= [];
        int all = MusicTrackCatalog.FreeSlots.Count + freed.Count;
        var used = others.Where(o => o.Track.CustomSlot != null).ToList();
        if (track.CustomSlot == null || used.Any(o => o.Track.TrackId == track.TrackId)) return null;
        if (TryAssign([track], capacity, freed).Problem is { } alone) return alone;
        if (TryAssign([.. used.Select(o => o.Track), track], capacity, freed).Problem == null) return null;
        var songs = used.GroupBy(o => o.Track.TrackId).Select(g => $"{g.First().Track.DisplayName} in {string.Join(" and ", g.Select(o => o.Level).Distinct())}").ToList();
        if (TryAssign(used.Select(o => o.Track), capacity, freed).Problem != null)
            return $"Your game already asks for more songs from other games than Spyro the Dragon's {Places(freed.Count)} hold ({string.Join("; ", songs)}).";
        if (songs.Count >= all) return $"All {Places(freed.Count)} are taken: {string.Join(", and ", songs)}.";
        // Places left, but too short for this song (or for one already there, moved).
        int left = MusicTrackCatalog.FreeSlots.Concat(freed).Max(capacity);
        return $"It is longer ({Length(track.SlotSectors ?? 0)}) than the free song places left ({Length(left)} at most): {string.Join(", and ", songs)} have the others.";
    }

    private static (IReadOnlyDictionary<int, int> Places, string? Problem) TryAssign(IEnumerable<MusicTrackEntry> tracks, Func<int, int> capacity, IReadOnlyList<int> freed)
    {
        var list = tracks.Where(t => t.CustomSlot != null).DistinctBy(t => t.TrackId).ToList();
        Dictionary<int, int> places = [];
        Dictionary<int, MusicTrackEntry> owner = [];
        foreach (var t in list.Where(t => !t.AnySlot))
        {
            int slot = t.CustomSlot!.Value;
            if (owner.TryGetValue(slot, out var other))
                return (places, $"{t.DisplayName} and {other.DisplayName} both play from the same free song place: give one of them Spyro's own music.");
            if (t.SlotSectors is { } n && n > capacity(slot))
                return (places, $"{t.DisplayName} ({Length(n)}) is longer than its free song place ({Length(capacity(slot))}).");
            places[t.TrackId] = slot; owner[slot] = t;
        }
        var free = new[] { MusicTrackCatalog.UnusedSlotA, MusicTrackCatalog.UnusedSlotB }.Where(s => !owner.ContainsKey(s))
            .OrderByDescending(capacity).ThenBy(s => s).Concat(MusicTrackCatalog.TwinSlots).ToList();
        var flexible = list.Where(t => t.AnySlot).OrderByDescending(t => t.SlotSectors ?? 0).ThenBy(t => t.TrackId).ToList();
        // More songs than the eight places take, or longer ones: the tracks nobody hears any more too, the longest song in the largest.
        if (freed.Count > 0 && (flexible.Count > free.Count || flexible.Where((t, i) => (t.SlotSectors ?? 0) > capacity(free[i])).Any()))
            free = [.. free.Concat(freed).OrderByDescending(capacity).ThenBy(s => freed.Contains(s)).ThenBy(s => s)];
        if (flexible.Count > free.Count)
            return (places, $"Spyro the Dragon has {Places(freed.Count)} for songs from other games, and this game asks for {list.Count}: {string.Join(", ", list.Select(t => t.DisplayName))}. Give some of those levels Spyro's own music.");
        for (int i = 0; i < flexible.Count; i++)
        {
            var t = flexible[i]; int slot = free[i];
            if (t.SlotSectors is { } n && n > capacity(slot))
                return (places, i == 0 && owner.Count == 0
                    ? $"{t.DisplayName} ({Length(n)}) is longer than the free song places ({Length(capacity(slot))} at most)."
                    : $"{t.DisplayName} ({Length(n)}) is longer than the free song place left ({Length(capacity(slot))}).");
            places[t.TrackId] = slot; owner[slot] = t;
        }
        return (places, null);
    }

    /// <summary>Renders and encodes a song for its slot (<paramref name="slot"/>: the place <see cref="Assign"/> gave it;
    /// default its own): two passes of it when they fit (the game's loop seek is then half as frequent), each a whole
    /// number of sectors long. The slot's capacity comes from the image.</summary>
    public static EncodedSong Encode(MusicTrackEntry track, CrashWarpedDisc? crash, string imagePath, YearOfTheDragonDisc? yotd = null,
        Spyro2Disc? spyro2 = null, int? slot = null, NewSongDiscs? newSongs = null)
    {
        int place = slot ?? track.CustomSlot ?? throw new ArgumentException($"{track.DisplayName} is one of Spyro's own tracks.", nameof(track));
        if (place is < 0 or >= TrackCount or TitleTrack) throw new ArgumentException($"A song can't be written over track {place}.", nameof(slot));
        if (NewSong.Of(track.TrackId) is { } made)
        {
            // Made now, from the sounds on the user's own discs (never the image being built: its tracks may be written over).
            if (newSongs == null || newSongs.Missing(made) is { })
                throw new InvalidDataException(newSongs?.Missing(made) ?? $"{track.DisplayName} is made from the music on your own discs, and none was given.");
            int free = Capacity(imagePath, place);
            if (NewSongMaker.Sectors(made) > free) throw new InvalidDataException($"{track.DisplayName} ({Length(NewSongMaker.Sectors(made))}) is longer than its free song place ({Length(free)}).");
            byte[][] whole = NewSongMaker.Xa(made, newSongs, free);
            return new EncodedSong(track, place, whole.Length / NewSongMaker.Sectors(made), whole);
        }
        if (MusicTrackCatalog.Spyro2SongOf(track.TrackId) is { } spyro2Song)
        {
            // Spyro 2's music is the same XA as Spyro's (stereo, 37.8 kHz, one sector in eight): copied as it is.
            if (spyro2 == null)
                throw new InvalidDataException($"{track.DisplayName} comes from Spyro 2: Ripto's Rage!. Choose your Spyro 2 disc (Look › Music → Spyro 2 disc…), or pick another track.");
            int room = Capacity(imagePath, place);
            return Cache.GetOrAdd((spyro2.ImagePath, track.TrackId, room, place), _ => Copied(track, place, room, Spyro2Music.SongSectors(spyro2, spyro2Song)));
        }
        if (YearOfTheDragonDisc.LevelSongs.FirstOrDefault(s => s.TrackId == track.TrackId) is { } level)
        {
            // Already Spyro-format XA: the sectors are copied as they are, twice when two passes fit.
            if (yotd == null)
                throw new InvalidDataException($"{track.DisplayName} comes from Spyro: Year of the Dragon. Choose your Year of the Dragon disc in Look › Music, or pick another track.");
            int room = Capacity(imagePath, place);
            return Cache.GetOrAdd((yotd.ImagePath, track.TrackId, room, place), _ => Copied(track, place, room, yotd.LevelSong(level)));
        }
        var song = CrashMusic.Songs.FirstOrDefault(s => s.TrackId == track.TrackId)
            ?? throw new InvalidDataException($"{track.DisplayName} has no source.");
        if (crash == null)
            throw new InvalidDataException($"{track.DisplayName} comes from Crash Bandicoot: Warped. Choose your Crash disc with \"Crash disc…\" in the Add Object browser, or pick another track.");
        int capacity = Capacity(imagePath, place);
        int slotNumber = place;
        return Cache.GetOrAdd((crash.ImagePath, track.TrackId, capacity, place), _ =>
        {
            var (instruments, sequence) = CrashMusic.Load(crash, song);
            int sectorsPerPass = Math.Max(1, (int)Math.Round(CrashMusic.PassSeconds(sequence) * XaAudio.SampleRate / XaAudio.FramesPerSector));
            int passes = 2 * sectorsPerPass <= capacity ? 2 : sectorsPerPass <= capacity ? 1
                : throw new InvalidDataException($"{track.DisplayName} is longer than the free music slot ({capacity * (double)XaAudio.FramesPerSector / XaAudio.SampleRate:0} s).");
            short[] pcm = CrashMusic.RenderLoop(instruments, sequence, XaAudio.SampleRate, passes, sectorsPerPass * XaAudio.FramesPerSector);
            byte[][] sectors = new byte[pcm.Length / 2 / XaAudio.FramesPerSector][];
            var left = new XaAudio.ChannelState(); var right = left;
            for (int i = 0; i < sectors.Length; i++)
            {
                sectors[i] = new byte[XaAudio.SectorDataBytes];
                XaAudio.EncodeSector(pcm.AsSpan(2 * i * XaAudio.FramesPerSector, 2 * XaAudio.FramesPerSector), ref left, ref right, sectors[i]);
            }
            return new EncodedSong(track, slotNumber, passes, sectors);
        });
    }

    /// <summary>A song that is already XA audio, copied into its place: twice when two passes fit, once when one does.</summary>
    private static EncodedSong Copied(MusicTrackEntry track, int slot, int room, byte[][] pass)
    {
        int passes = 2 * pass.Length <= room ? 2 : pass.Length <= room ? 1
            : throw new InvalidDataException($"{track.DisplayName} ({Length(pass.Length)}) is longer than its free song place ({Length(room)}).");
        return new EncodedSong(track, slot, passes, [.. Enumerable.Repeat(pass, passes).SelectMany(p => p)]);
    }

    /// <summary>How many sectors the slot's channel can hold with its loop mark still inside the stream file.</summary>
    public static int Capacity(string imagePath, int slot)
    {
        var (_, _, sectors) = Stream(imagePath, slot / Channels);
        return (sectors - EndMarkAfterLast - 1 - slot % Channels) / Channels + 1;
    }

    /// <summary>Sets the slot's loop mark in the executable's end table (just before the level-to-track table).</summary>
    public static void PatchEndTable(byte[] exe, string imagePath, EncodedSong song)
    {
        int table = EndTableOffset(exe, imagePath);
        int fileSectors = Stream(imagePath, song.Slot / Channels).Sectors;
        if (song.EndMark >= fileSectors) throw new InvalidDataException("The song does not fit its music slot.");
        BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(table + 4 * song.Slot), song.EndMark);
    }

    public static int EndTableOffset(byte[] exe, string imagePath)
    {
        int[] lbas = Enumerable.Range(0, Streams).Select(i => Stream(imagePath, i).Lba).ToArray();
        int mapping = LevelMusicPatchExporter.MappingTableOffset(exe, lbas);
        int table = mapping - TrackCount * 4;
        for (int t = 0; t < TrackCount; t++)
        {
            int end = BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(table + 4 * t));
            if (end <= 0 || end >= Stream(imagePath, t / Channels).Sectors)
                throw new InvalidDataException("The executable's music end table is not where this editor expects it.");
        }
        return table;
    }

    /// <summary>Writes the song's sectors into its channel, the last flagged end-of-file, then turns the old track's
    /// remaining audio into filler like the sectors after Spyro's own tracks.</summary>
    public static void WriteAudio(string imagePath, EncodedSong song)
    {
        var (lba, _, sectors) = Stream(imagePath, song.Slot / Channels);
        int channel = song.Slot % Channels;
        DiscLayout layout = DiscImage.DetectLayout(imagePath);
        if (layout.SectorSize != 2352 || layout.UserOffset != 24)
            throw new InvalidDataException("Custom music needs a raw MODE2/2352 disc image.");
        using var stream = File.Open(imagePath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        byte[] raw = new byte[2352];
        void Read(int k) { stream.Seek((long)(lba + k) * 2352, SeekOrigin.Begin); stream.ReadExactly(raw); }
        void Write(int k) { stream.Seek((long)(lba + k) * 2352, SeekOrigin.Begin); stream.Write(raw); }
        byte[]? filler = null;
        for (int k = sectors - 1; k >= 0 && filler == null; k--)
        {
            Read(k);
            if (raw[18] == 0 && raw[22] == 0) filler = raw[16..].ToArray();   // a non-audio filler sector (Form 1, valid ECC)
        }
        Read(channel);
        byte fileNumber = raw[16];
        for (int i = 0; i < song.Sectors.Length; i++)
        {
            int k = Channels * i + channel;
            Read(k);
            if (raw[17] != channel && raw[18] != 0) throw new InvalidDataException($"PETEXA{song.Slot / Channels}.STR is not interleaved as expected.");
            byte submode = (byte)(i == song.Sectors.Length - 1 ? SubmodeAudioEnd : SubmodeAudio);
            for (int copy = 0; copy < 2; copy++)
            {
                raw[16 + 4 * copy] = fileNumber; raw[17 + 4 * copy] = (byte)channel; raw[18 + 4 * copy] = submode; raw[19 + 4 * copy] = StereoCoding;
            }
            XaAudio.ReplaceSectorAudio(raw, song.Sectors[i]);
            Write(k);
        }
        // Old audio after the new end: the drive may read a sector or two past the loop mark before its seek.
        for (int k = Channels * song.Sectors.Length + channel; k < sectors; k += Channels)
        {
            Read(k);
            if ((raw[18] & 0x04) == 0) break;   // the old track's filler starts here
            if (filler != null) filler.CopyTo(raw.AsSpan(16));
            else
            {
                raw[18] = raw[22] = SubmodeAudio;
                XaAudio.ReplaceSectorAudio(raw, new byte[XaAudio.SectorDataBytes]);   // silence
            }
            Write(k);
        }
    }

    /// <summary>Writes songs into a finished image: each one's audio, then its loop mark in the image's executable. Each
    /// goes into the place <paramref name="places"/> gives it (default: <see cref="Assign"/> of these songs).</summary>
    public static IReadOnlyList<EncodedSong> Install(string imagePath, IEnumerable<MusicTrackEntry> tracks, CrashWarpedDisc? crash, YearOfTheDragonDisc? yotd = null,
        Spyro2Disc? spyro2 = null, IReadOnlyDictionary<int, int>? places = null, NewSongDiscs? newSongs = null)
    {
        var list = tracks.Where(t => t.CustomSlot != null).DistinctBy(t => t.TrackId).ToArray();
        places ??= Assign(list, slot => Capacity(imagePath, slot));
        if (list.Any(t => !places.ContainsKey(t.TrackId)) || list.Select(t => places[t.TrackId]).Distinct().Count() != list.Length)
            throw new InvalidDataException("Two songs from other games share one music slot.");
        List<EncodedSong> installed = [];
        foreach (var track in list)
        {
            var song = Encode(track, crash, imagePath, yotd, spyro2, places[track.TrackId], newSongs);
            WriteAudio(imagePath, song);
            DiscLayout layout = DiscImage.DetectLayout(imagePath);
            int exeLba; byte[] exe;
            using (var source = File.OpenRead(imagePath))
            {
                var record = DiscImage.FindRootFileRecord(source, layout, LevelMusicPatchExporter.IsExecutableName);
                exeLba = record.Lba;
                exe = DiscImage.ReadFileBytes(source, layout, record.Lba, 0, record.Size);
            }
            int table = EndTableOffset(exe, imagePath);
            using var stream = File.Open(imagePath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
            DiscImage.WriteFileBytes(stream, layout, exeLba, table + 4 * song.Slot, BitConverter.GetBytes(song.EndMark));
            installed.Add(song);
        }
        return installed;
    }

    private static readonly ConcurrentDictionary<(string Path, long Length, DateTime Written, int Slot), bool> TwinChecks = new();

    /// <summary>Checks that twin slot <paramref name="slot"/> holds the same sound as its twin on this image (the USA disc
    /// does), so the late-music entry can play the twin instead; refuses in words when it doesn't.</summary>
    public static void RequireTwin(string imagePath, int slot)
    {
        int twin = MusicTrackCatalog.TwinOf(slot);
        var info = new FileInfo(imagePath);
        if (TwinChecks.ContainsKey((info.FullName, info.Length, info.LastWriteTimeUtc, slot))) return;
        if (!TrackAudio(imagePath, slot).SequenceEqual(TrackAudio(imagePath, twin)))
            throw new InvalidDataException($"On this disc track {slot} is not the same song as track {twin}, so its place can't be freed for a song from another game: give fewer levels songs from other games (two always fit).");
        TwinChecks[(info.FullName, info.Length, info.LastWriteTimeUtc, slot)] = true;
    }

    /// <summary>A hash of track <paramref name="track"/>'s audio (its channel's audio sectors to the one flagged end-of-file).</summary>
    private static byte[] TrackAudio(string imagePath, int track)
    {
        var (lba, _, sectors) = Stream(imagePath, track / Channels);
        using var fs = File.OpenRead(imagePath);
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        byte[] raw = new byte[2352];
        for (int k = track % Channels; k < sectors; k += Channels)
        {
            fs.Position = (long)(lba + k) * 2352; fs.ReadExactly(raw);
            if ((raw[18] & 0x04) == 0 || raw[17] != track % Channels) break;
            hash.AppendData(raw, 24, XaAudio.SectorDataBytes);
            if ((raw[18] & 0x80) != 0) break;
        }
        return hash.GetHashAndReset();
    }

    private static (int Lba, int Size, int Sectors) Stream(string imagePath, int index)
    {
        DiscLayout layout = DiscImage.DetectLayout(imagePath);
        using FileStream source = File.OpenRead(imagePath);
        var record = DiscImage.FindRootFileRecord(source, layout, name => name.Equals($"PETEXA{index}.STR", StringComparison.OrdinalIgnoreCase));
        return (record.Lba, record.Size, record.Size / 2048);
    }
}
