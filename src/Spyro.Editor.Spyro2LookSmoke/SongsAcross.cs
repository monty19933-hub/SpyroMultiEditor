using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

/// <summary>Songs across the two games, on the real discs (manual; the images are for the emulator):
/// <c>--into-spyro1 USA.bin SPYRO2.bin workspace out-prefix level=song …</c> builds a Spyro the Dragon image through
/// the Create BIN music step (<see cref="LevelMusicPatchExporter.ExportBatchAsync"/>) with Spyro 2 songs given to
/// levels, then reads the image back: every copied sector against the Spyro 2 disc's, the slot's layout (file, channel,
/// end-of-file flag, EDC), the loop mark and the levels' music words.</summary>
internal static class SongsAcross
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
        Console.WriteLine("  ok: " + what);
    }

    public static async Task<int> IntoSpyro1(string usa, string spyro2Path, string workspace, string prefix, IEnumerable<string> pairs, bool build = true)
    {
        var catalog = LevelCatalog.Load(workspace);
        var spyro2 = new Spyro2Disc(spyro2Path);
        List<LevelMusicReplacement> edits = [];
        foreach (string pair in pairs)
        {
            var parts = pair.Split('=');
            var level = catalog.FindByKey(parts[0]) ?? throw new ArgumentException("no level " + parts[0]);
            edits.Add(new(level, MusicTrackCatalog.Spyro2TrackBase + int.Parse(parts[1])));
        }
        // --read-spyro1: an image Create BIN already made (prefix = that image), read back only.
        var result = build ? await LevelMusicPatchExporter.ExportBatchAsync(new LevelMusicBatchPatchRequest(usa, Path.ChangeExtension(usa, ".cue"), prefix, edits, true, Spyro2: spyro2))
            : new LevelMusicBatchPatchResult(prefix, Path.ChangeExtension(prefix, ".cue"), "", null!, false);
        Console.WriteLine(build ? $"built {result.OutputImagePath} ({result.Plan.PatchCount} music words)" : $"reading {result.OutputImagePath}");
        var places = LevelMusicPatchExporter.ForeignSongPlaces(result.OutputImagePath, edits.Select(e => MusicTrackCatalog.FindAny(e.TrackId)!));
        byte[] exe = UniversalDiscImage.Read(result.OutputImagePath).Exe.ToArray();
        int mapping = LevelMusicPatchExporter.MappingTableOffset(exe, [.. Enumerable.Range(0, 6).Select(i => PeteXa(result.OutputImagePath, i).Lba)]);
        int endTable = CustomMusicSlots.EndTableOffset(exe, result.OutputImagePath);
        foreach (var edit in edits)
        {
            int slot = places[edit.TrackId];
            int word = BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(mapping + 4 * MusicTrackCatalog.GetLevelIndex(edit.Level)));
            Check(word == slot, $"{edit.Level.DisplayName} plays slot {slot} ({MusicTrackCatalog.FindAny(edit.TrackId)!.DisplayName})");
        }
        // A copy's place freed: its entry of the level-to-track table (named by the late music) plays its identical twin.
        foreach (int slot in places.Values.Where(MusicTrackCatalog.IsTwinSlot).Distinct().Order())
            Check(BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(mapping + 4 * slot)) == MusicTrackCatalog.TwinOf(slot),
                $"late music naming track {slot} plays its identical twin {MusicTrackCatalog.TwinOf(slot)}");
        foreach (var group in edits.GroupBy(e => e.TrackId))
        {
            var track = MusicTrackCatalog.FindAny(group.Key)!;
            var song = MusicTrackCatalog.Spyro2SongOf(group.Key)!;
            int slot = places[group.Key];
            byte[][] source = Spyro2Music.SongSectors(spyro2, song);
            var (lba, _, fileSectors) = PeteXa(result.OutputImagePath, slot / 8);
            int channel = slot % 8, passes = 2 * source.Length <= CustomMusicSlots.Capacity(result.OutputImagePath, slot) ? 2 : 1;
            byte[] raw = new byte[2352];
            int audio = 0, same = 0, badEdc = 0, eof = -1, fileNumber = -1;
            double energy = 0; long samples = 0;
            var left = new XaAudio.ChannelState(); var right = left; short[] pcm = new short[2 * XaAudio.FramesPerSector];
            using (var fs = File.OpenRead(result.OutputImagePath))
                for (int k = channel; k < fileSectors; k += 8)
                {
                    fs.Position = (long)(lba + k) * 2352; fs.ReadExactly(raw);
                    if ((raw[18] & 4) == 0) break;
                    if (raw[17] != channel || raw[19] != 1) break;
                    if (fileNumber < 0) fileNumber = raw[16];
                    if (raw.AsSpan(24, XaAudio.SectorDataBytes).SequenceEqual(source[audio % source.Length])) same++;
                    if (BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(2348)) != XaAudio.Form2Edc(raw)) badEdc++;
                    if (raw[18] == 0xE4) eof = k;
                    if (audio < 1200)
                    {
                        XaAudio.DecodeSector(raw.AsSpan(24), ref left, ref right, pcm);
                        foreach (short v in pcm) { energy += (double)v * v; samples++; }
                    }
                    audio++;
                    if (raw[18] == 0xE4) break;
                }
            int mark = BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(endTable + 4 * slot));
            Console.WriteLine($"{track.DisplayName}: slot {slot} = PETEXA{slot / 8}.STR channel {channel} (lba {lba}), {source.Length} sectors a pass, {passes} pass(es), audio {audio}, same {same}, eof {eof}, mark {mark}, rms {Math.Sqrt(energy / Math.Max(1, samples)):0}");
            Check(audio == passes * source.Length && same == audio, $"{song.Name}: all {audio} sectors are Spyro 2's, byte for byte ({passes} pass(es))");
            Check(badEdc == 0 && eof == channel + 8 * (audio - 1) && fileNumber == 1, $"{song.Name}: file 1, channel {channel}, the last flagged end-of-file, every EDC right");
            Check(mark == eof + 2, $"{song.Name}: the loop mark two sectors after the last ({mark})");
            Check(Math.Sqrt(energy / Math.Max(1, samples)) > 1000, $"{song.Name}: decodes to sound, not silence");
        }
        Console.WriteLine($"SONGS_INTO_SPYRO1_OK checks={_checks}");
        return 0;
    }

    /// <summary><c>--from-spyro1 SPYRO2.bin USA.bin workspace out.bin level=track …</c>: a Spyro 2 image made by Create BIN
    /// (<see cref="Spyro2Export.Build"/>) with Spyro the Dragon's songs given to levels, read back: the image's new size and
    /// ISO volume, the song table and level bytes, every copied sector against the Spyro the Dragon disc's (data, file 1,
    /// channel, address, EDC) and the stretch's filler.</summary>
    public static int FromSpyro1(string spyro2Path, string usa, string workspace, string outBin, IEnumerable<string> pairs)
    {
        var edits = new Spyro2Edits();
        foreach (string pair in pairs)
        {
            var parts = pair.Split('=');
            var level = Spyro2Levels.All.Single(l => l.Name.Replace(" ", "").Replace("'", "").Equals(parts[0], StringComparison.OrdinalIgnoreCase));
            Spyro2LookEditing.SetSpyro1Song(edits, level, int.Parse(parts[1]));
        }
        var options = new Spyro2ExportOptions { Spyro1 = new UniversalSourceLibrary(usa, LevelCatalog.Load(workspace)) };
        var disc = new Spyro2Disc(spyro2Path);
        var problems = Spyro2Export.Check(disc, edits, options);
        foreach (string p in problems) Console.WriteLine("REFUSED: " + p);
        if (problems.Count > 0) return 1;
        var result = Spyro2Export.Build(spyro2Path, edits, outBin, options);
        var plan = Spyro2SongsFromSpyro1.Plan(edits).Plan!;
        long length = new FileInfo(outBin).Length;
        Console.WriteLine($"built {outBin}: {length / 2352:N0} sectors ({Spyro2SongsFromSpyro1.Minutes((int)(length / 2352))}), {result.SectorsWritten:N0} written; the songs' stretch at {plan.RegionLba:N0}, {plan.RegionSectors:N0} sectors");
        Check(length == (long)plan.ImageSectors * 2352 && plan.ImageSectors <= Spyro2SongsFromSpyro1.MaxImageSectors, $"the image grew to {plan.ImageSectors:N0} sectors (a 74-minute CD-R holds {Spyro2SongsFromSpyro1.MaxImageSectors:N0})");
        using var fs = File.OpenRead(outBin);
        byte[] raw = new byte[2352];
        byte[] User(int lba) { fs.Position = (long)lba * 2352; fs.ReadExactly(raw); return raw.AsSpan(24, 2048).ToArray(); }
        byte[] pvd = User(16);
        Check(BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(80)) == plan.ImageSectors && BinaryPrimitives.ReadInt32BigEndian(pvd.AsSpan(84)) == plan.ImageSectors, "the ISO volume's size is the image's");
        byte[] exe = [.. Enumerable.Range(0, 175).SelectMany(k => User(24 + k))];
        int table = Spyro2Names.Offset(Spyro2Music.SongTableAddress), levelBytes = Spyro2Names.Offset(Spyro2Music.LevelSongsAddress);
        foreach (var song in plan.Songs)
        {
            string name = Spyro1Music.Name(song.Track);
            Console.WriteLine($"{name}: entry {song.Entry} = [{song.StartSector}, {song.TableSectors}, channel {song.Channel}] (lba {song.Lba}, position {song.Position}, {song.Sectors} sectors, {Spyro1Music.Length(song.Track)}), levels {string.Join(", ", song.Levels.Select(l => Spyro2Levels.All[l].Name))}");
            Check(BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(table + 8 * song.Entry)) == song.StartSector && BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(table + 8 * song.Entry + 4)) == song.TableSectors &&
                BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(table + 8 * song.Entry + 6)) == song.Channel && song.Levels.All(l => exe[levelBytes + l] == song.Entry),
                $"{name}: the song table's entry {song.Entry} and its levels' bytes");
            byte[][] source = Spyro1Music.Read(usa, song.Track);
            int same = 0, headers = 0, edc = 0;
            for (int i = 0; i < song.Sectors; i++)
            {
                int lba = song.Lba + 8 * i, abs = lba + 150;
                fs.Position = (long)lba * 2352; fs.ReadExactly(raw);
                if (raw.AsSpan(24, XaAudio.SectorDataBytes).SequenceEqual(source[i])) same++;
                if (raw[12] == Bcd(abs / 75 / 60) && raw[13] == Bcd(abs / 75 % 60) && raw[14] == Bcd(abs % 75) && raw[15] == 2 && raw[16] == 1 && raw[17] == song.Channel && raw[18] == 0x64 && raw[19] == 1 && raw.AsSpan(16, 4).SequenceEqual(raw.AsSpan(20, 4))) headers++;
                if (BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(2348)) == XaAudio.Form2Edc(raw)) edc++;
            }
            Check(same == song.Sectors && headers == song.Sectors && edc == song.Sectors, $"{name}: all {song.Sectors} sectors are Spyro the Dragon's, byte for byte, as file 1 channel {song.Channel} at their own address with their EDC");
            fs.Position = (long)(song.Lba + 8 * song.Sectors) * 2352; fs.ReadExactly(raw);
            Check(raw[17] != song.Channel, $"{name}: the sector after its last on its position is not on its channel (the game's loop overshoot is silent)");
        }
        Console.WriteLine($"SONGS_FROM_SPYRO1_OK checks={_checks}");
        return 0;
    }

    private static byte Bcd(int v) => (byte)(((v / 10) << 4) | (v % 10));

    /// <summary>A root file of a raw MODE2/2352 image (its first sector, size and 2,048-byte sectors).</summary>
    internal static (int Lba, int Size, int Sectors) RootFile(string image, string wanted)
    {
        using var fs = File.OpenRead(image);
        byte[] Sector(int lba) { byte[] b = new byte[2048]; fs.Position = (long)lba * 2352 + 24; fs.ReadExactly(b); return b; }
        byte[] pvd = Sector(16);
        int rootLba = BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(158)), rootSize = BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(166));
        for (int k = 0; k < (rootSize + 2047) / 2048; k++)
        {
            byte[] d = Sector(rootLba + k);
            for (int o = 0; o < 2048 && d[o] > 0; o += d[o])
            {
                string name = System.Text.Encoding.Latin1.GetString(d, o + 33, d[o + 32]).Split(';')[0];
                int lba = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(o + 2)), size = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(o + 10));
                if (name.Equals(wanted, StringComparison.OrdinalIgnoreCase)) return (lba, size, size / 2048);
            }
        }
        throw new InvalidDataException(wanted + " is not on " + image);
    }

    private static (int Lba, int Size, int Sectors) PeteXa(string image, int index) => RootFile(image, $"PETEXA{index}.STR");
}
