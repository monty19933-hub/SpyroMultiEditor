using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary><c>--songs-lab YOTD.bin USA.bin SPYRO2.bin out.bin [L=track ...]</c>: builds a Year of the Dragon game whose levels
/// play songs of the other games (default: Sunrise Spring plays Spyro the Dragon's Stone Hill, Sunny Villa plays Spyro 2's
/// Glimmer, Midday Garden plays Year of the Dragon's Icy Peak) and reads it back byte for byte: only the executable's music
/// tables changed (nothing in the code the game checks), each song's sectors are its own game's, in the planned place, file
/// and channel, with valid EDC; the table entries and level bytes point at them; the ISO volume's new size; the CD-R limit.
/// L=track: level index = Spyro the Dragon track (0-47), Spyro 2 (200+n) or own:n for one of Year of the Dragon's.</summary>
static class SongsSkiesLab
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; Console.WriteLine("ok: " + what); }

    public static int Songs(string yotd, string usa, string spyro2, string output, string[] picks)
    {
        var edits = new YotdEdits { Discs = new YotdOtherDiscs(usa, spyro2) };
        var levels = YearOfTheDragonLevels.All;
        if (picks.Length == 0) picks = ["0=2", "1=201", "9=own:30"];
        foreach (string pick in picks)
        {
            var parts = pick.Split('=');
            var level = levels[int.Parse(parts[0])];
            if (parts[1].StartsWith("own:", StringComparison.Ordinal)) YearOfTheDragonSongs.SetSong(edits, level, int.Parse(parts[1][4..]));
            else YearOfTheDragonSongs.SetOtherSong(edits, level, int.Parse(parts[1]));
        }
        var disc = new YearOfTheDragonDisc(yotd);
        var problems = YearOfTheDragonExport.Check(disc, edits);
        foreach (string p in problems) Console.WriteLine("PROBLEM: " + p);
        if (problems.Count > 0) return 1;
        var plan = YearOfTheDragonSongs.Plan(edits, YearOfTheDragonSongs.ImageSectors(yotd)).Plan;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var r = YearOfTheDragonExport.Build(yotd, edits, output);
        Console.WriteLine($"built {r.BinPath} in {watch.Elapsed.TotalSeconds:0.0}s: {r.SectorsWritten} sectors written");

        // The executable: only the music tables changed.
        byte[] release = disc.Executable(), built;
        using (var fs = File.OpenRead(output))
        {
            var layout = DiscImage.DetectLayout(fs);
            var record = DiscImage.FindRootFileRecord(fs, layout, n => n.Equals(YearOfTheDragonDisc.BootName, StringComparison.OrdinalIgnoreCase));
            built = DiscImage.ReadFileBytes(fs, layout, record.Lba, 0, record.Size);
        }
        int table = YearOfTheDragonSongs.Offset(YearOfTheDragonSongs.SongTableAddress), lv = YearOfTheDragonSongs.Offset(YearOfTheDragonSongs.LevelSongsAddress);
        var changed = Enumerable.Range(0, release.Length).Where(i => built[i] != release[i]).ToList();
        Check(changed.Count > 0 && changed.All(i => i >= table && i < table + 8 * YearOfTheDragonSongs.Songs || i >= lv && i < lv + YearOfTheDragonSongs.Levels),
            $"executable: {changed.Count} bytes changed, all in the song table (exe 0x{table:X}) or the level songs (exe 0x{lv:X})");
        int codeStart = YearOfTheDragonSongs.Offset(0x80012021), codeEnd = YearOfTheDragonSongs.Offset(YearOfTheDragonSongs.ChecksummedCodeEnd);
        Check(built.AsSpan(codeStart, codeEnd - codeStart).SequenceEqual(release.AsSpan(codeStart, codeEnd - codeStart)), "the code the game checksums (0x80012021-0x80065034) is the release's, byte for byte");
        Check(changed.Min() > codeEnd, $"the first changed byte (RAM 0x{0x80010000 + changed.Min() - 0x800:X8}) lies after the checked code");
        foreach (var level in levels)
        {
            int want = edits.LookOf(level.Index)?.OtherSong is { } t ? plan!.Songs.First(s => s.Track == t).Entry : YearOfTheDragonSongs.SongOf(edits, level.Index);
            if (built[lv + level.Index] != want) throw new InvalidOperationException($"{level.Name} plays song {built[lv + level.Index]}, not {want}");
        }
        Check(true, "every level's song byte is the one chosen (37 levels)");

        // The songs after the image's end.
        long imageBytes = new FileInfo(output).Length;
        Check(plan != null && imageBytes == (long)plan.ImageSectors * 2352, $"image {imageBytes / 2352:N0} sectors = the plan's ({YearOfTheDragonSongs.Minutes((int)(imageBytes / 2352))} of a 74-minute CD-R's {YearOfTheDragonSongs.Minutes(YearOfTheDragonSongs.MaxImageSectors)})");
        Check(plan!.ImageSectors <= YearOfTheDragonSongs.MaxImageSectors, "fits a 74-minute CD-R");
        using (var fs = File.OpenRead(output))
        {
            byte[] raw = new byte[2352];
            fs.Position = 16L * 2352; fs.ReadExactly(raw);
            Check(BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(24 + 80)) == plan.ImageSectors && BinaryPrimitives.ReadInt32BigEndian(raw.AsSpan(24 + 84)) == plan.ImageSectors, "the ISO volume's size is the new image's");
            foreach (var song in plan.Songs)
            {
                var source = YearOfTheDragonSongs.ReadSong(song.Track, usa, spyro2);
                Check(source.Length == song.Sectors, $"{YearOfTheDragonSongs.SongName(song.Track)}: {source.Length:N0} sectors on its own disc");
                for (int i = 0; i < song.Sectors; i++)
                {
                    fs.Position = (long)(song.Lba + 8 * i) * 2352; fs.ReadExactly(raw);
                    if (raw[16] != 1 || raw[17] != song.Channel || raw[18] != 0x64 || raw[19] != 1 || !raw.AsSpan(16, 4).SequenceEqual(raw.AsSpan(20, 4)))
                        throw new InvalidOperationException($"{YearOfTheDragonSongs.SongName(song.Track)} sector {i}: subheader {Convert.ToHexString(raw, 16, 8)}");
                    if (!raw.AsSpan(24, XaAudio.SectorDataBytes).SequenceEqual(source[i])) throw new InvalidOperationException($"{YearOfTheDragonSongs.SongName(song.Track)} sector {i} differs from its own disc's");
                    if (BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(24 + XaAudio.SectorDataBytes)) != XaAudio.Form2Edc(raw)) throw new InvalidOperationException($"sector {song.Lba + 8 * i}: bad EDC");
                }
                Check(true, $"{YearOfTheDragonSongs.SongName(song.Track)}: {song.Sectors:N0} sectors copied byte for byte at LBA {song.Lba:N0} (every eighth), file 1, channel {song.Channel}, EDC valid");
                int e = table + 8 * song.Entry;
                Check(BinaryPrimitives.ReadInt32LittleEndian(built.AsSpan(e)) == song.Lba - YearOfTheDragonSongs.SpeechLba && BinaryPrimitives.ReadUInt16LittleEndian(built.AsSpan(e + 4)) == song.TableSectors
                    && BinaryPrimitives.ReadUInt16LittleEndian(built.AsSpan(e + 6)) == song.Channel && !YearOfTheDragonSongs.PlayedByCode.Contains(song.Entry),
                    $"  plays from song-table entry {song.Entry} (was {YearOfTheDragonSongs.OwnSongName(song.Entry)}'s): start {song.Lba - YearOfTheDragonSongs.SpeechLba:N0} from SPEECH.STR, length {song.TableSectors:N0}, channel {song.Channel}; levels {string.Join(", ", song.Levels.Select(l => levels[l].Name))}");
            }
            // Sectors of the stretch no song uses are silent filler (channel 255).
            fs.Position = (long)(plan.RegionLba + plan.RegionSectors - 1) * 2352; fs.ReadExactly(raw);
            Check(raw[16] == 1 && raw[17] == 255, "the stretch's tail is silent filler on channel 255");
        }
        // The game's own image before the songs is the release's apart from the executable's changed sectors.
        using (var a = File.OpenRead(yotd)) using (var b = File.OpenRead(output))
        {
            byte[] x = new byte[2352 * 64], y = new byte[2352 * 64];
            int differ = 0;
            for (long at = 0; at < a.Length; at += x.Length)
            {
                int n = a.Read(x); b.ReadExactly(y.AsSpan(0, n));
                for (int s = 0; s < n / 2352; s++) if (!x.AsSpan(s * 2352, 2352).SequenceEqual(y.AsSpan(s * 2352, 2352))) differ++;
            }
            Check(differ == r.SectorsWritten - (plan.RegionSectors + YearOfTheDragonSongs.PostgapSectors + 1) + 1, $"the release's part of the image: {differ} sectors differ (the executable's and the volume descriptor)");
        }
        Console.WriteLine($"YOTD_SONGS_LAB_OK checks={checks}");
        return 0;
    }
}
