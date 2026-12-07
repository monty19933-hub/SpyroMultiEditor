using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

/// <summary>Year of the Dragon's songs in the other two games, on the real discs (manual; the images are for the emulator):
/// <c>--yotd-into-spyro1 USA.bin YOTD.bin workspace out-prefix level=track …</c> builds a Spyro the Dragon image through
/// the Create BIN music step with Year of the Dragon songs (tracks 101 or 300 + song number) given to levels and reads
/// back the levels' music words and every copied sector against the Year of the Dragon disc's;
/// <c>--yotd-into-spyro2 SPYRO2.bin YOTD.bin out.bin level=track …</c> builds a Spyro 2 image (Spyro2Export) with them
/// appended after the disc's end, and reads back the song table and every copied sector.</summary>
internal static class YotdSongs
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what);
        if (!ok) throw new InvalidOperationException(what);
        _checks++;
    }

    public static async Task<int> IntoSpyro1(string usa, string yotdPath, string workspace, string prefix, IEnumerable<string> pairs)
    {
        var catalog = LevelCatalog.Load(workspace);
        var yotd = new YearOfTheDragonDisc(yotdPath);
        List<LevelMusicReplacement> edits = [];
        foreach (string pair in pairs)
        {
            var parts = pair.Split('=');
            edits.Add(new(catalog.FindByKey(parts[0]) ?? throw new ArgumentException("no level " + parts[0]), int.Parse(parts[1])));
        }
        var result = await LevelMusicPatchExporter.ExportBatchAsync(new LevelMusicBatchPatchRequest(usa, Path.ChangeExtension(usa, ".cue"), prefix, edits, true, Yotd: yotd));
        Console.WriteLine($"built {result.OutputImagePath} ({result.Plan.PatchCount} music words)");
        var places = LevelMusicPatchExporter.ForeignSongPlaces(result.OutputImagePath, edits.Select(e => MusicTrackCatalog.FindAny(e.TrackId)!));
        byte[] exe = UniversalDiscImage.Read(result.OutputImagePath).Exe.ToArray();
        var files = Enumerable.Range(0, 6).Select(i => SongsAcross.RootFile(result.OutputImagePath, $"PETEXA{i}.STR")).ToArray();
        int mapping = LevelMusicPatchExporter.MappingTableOffset(exe, [.. files.Select(f => f.Lba)]);
        foreach (var edit in edits)
        {
            int slot = places[edit.TrackId];
            int word = BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(mapping + 4 * MusicTrackCatalog.GetLevelIndex(edit.Level)));
            Check(word == slot, $"{edit.Level.DisplayName} plays slot {slot} ({MusicTrackCatalog.FindAny(edit.TrackId)!.DisplayName})");
        }
        foreach (var group in edits.GroupBy(e => e.TrackId))
        {
            var song = YearOfTheDragonDisc.SongOf(group.Key)!;
            int slot = places[group.Key];
            byte[][] source = yotd.Song(song.Number);
            var (lba, _, fileSectors) = files[slot / 8];
            int channel = slot % 8, audio = 0, same = 0;
            byte[] raw = new byte[2352];
            using (var fs = File.OpenRead(result.OutputImagePath))
                for (int k = channel; k < fileSectors; k += 8)
                {
                    fs.Position = (long)(lba + k) * 2352; fs.ReadExactly(raw);
                    if ((raw[18] & 4) == 0 || raw[17] != channel || raw[19] != 1) break;
                    if (raw.AsSpan(24, XaAudio.SectorDataBytes).SequenceEqual(source[audio % source.Length])) same++;
                    audio++;
                    if (raw[18] == 0xE4) break;
                }
            Console.WriteLine($"{song.Name}: slot {slot} = PETEXA{slot / 8}.STR channel {channel}, {source.Length} sectors a pass, audio {audio}, same {same}");
            Check(source.Length == song.Sectors && audio >= source.Length && same == audio, $"{song.Name}: all {audio} sectors are Year of the Dragon's, byte for byte");
        }
        Console.WriteLine($"YOTD_SONGS_INTO_SPYRO1_OK checks={_checks}");
        return 0;
    }

    public static int IntoSpyro2(string spyro2Path, string yotdPath, string outBin, IEnumerable<string> pairs)
    {
        var edits = new Spyro2Edits();
        foreach (string pair in pairs)
        {
            var parts = pair.Split('=');
            var level = Spyro2Levels.All.Single(l => l.Name.Replace(" ", "").Replace("'", "").Equals(parts[0], StringComparison.OrdinalIgnoreCase));
            Spyro2LookEditing.SetSpyro1Song(edits, level, int.Parse(parts[1]));
        }
        var options = new Spyro2ExportOptions { YearOfTheDragonDisc = yotdPath };
        var disc = new Spyro2Disc(spyro2Path);
        var problems = Spyro2Export.Check(disc, edits, options);
        foreach (string p in problems) Console.WriteLine("REFUSED: " + p);
        if (problems.Count > 0) return 1;
        Spyro2Export.Build(spyro2Path, edits, outBin, options);
        var plan = Spyro2SongsFromSpyro1.Plan(edits).Plan!;
        var yotd = new YearOfTheDragonDisc(yotdPath);
        using var fs = File.OpenRead(outBin);
        Check(fs.Length == (long)plan.ImageSectors * 2352, $"the image grew to {plan.ImageSectors:N0} sectors");
        byte[] raw = new byte[2352];
        byte[] User(int lba) { fs.Position = (long)lba * 2352; fs.ReadExactly(raw); return raw.AsSpan(24, 2048).ToArray(); }
        byte[] exe = [.. Enumerable.Range(0, 175).SelectMany(k => User(24 + k))];
        int table = Spyro2Names.Offset(Spyro2Music.SongTableAddress), levelBytes = Spyro2Names.Offset(Spyro2Music.LevelSongsAddress);
        foreach (var song in plan.Songs)
        {
            var y = YearOfTheDragonDisc.SongOf(song.Track)!;
            Console.WriteLine($"{y.Name}: entry {song.Entry} = [{song.StartSector}, {song.TableSectors}, channel {song.Channel}] (lba {song.Lba}, {song.Sectors} sectors), levels {string.Join(", ", song.Levels.Select(l => Spyro2Levels.All[l].Name))}");
            Check(BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(table + 8 * song.Entry)) == song.StartSector && song.Levels.All(l => exe[levelBytes + l] == song.Entry),
                $"{y.Name}: the song table's entry {song.Entry} and its levels' bytes");
            byte[][] source = yotd.Song(y.Number);
            int same = 0;
            for (int i = 0; i < song.Sectors; i++)
            {
                fs.Position = (long)(song.Lba + 8 * i) * 2352; fs.ReadExactly(raw);
                if (raw.AsSpan(24, XaAudio.SectorDataBytes).SequenceEqual(source[i]) && raw[16] == 1 && raw[17] == song.Channel) same++;
            }
            Check(same == song.Sectors, $"{y.Name}: all {song.Sectors} sectors are Year of the Dragon's, byte for byte, as file 1 channel {song.Channel}");
        }
        Console.WriteLine($"YOTD_SONGS_INTO_SPYRO2_OK checks={_checks}");
        return 0;
    }
}
