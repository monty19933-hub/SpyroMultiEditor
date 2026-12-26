using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks against the user's Spyro 2 disc (read only).</summary>
internal static class LookDisc
{
    public static int Run(string image, string? outFolder)
    {
        var disc = new Spyro2Disc(image);
        var levels = Spyro2Levels.Read(disc);
        byte[] exe = disc.Executable();
        int checks = 0, failures = 0;
        void Check(bool ok, string what) { checks++; if (!ok) { failures++; Console.WriteLine("FAILED: " + what); } }

        // Names: the table, the font's widths, the release names within the rules.
        var names = Spyro2Names.Read(exe);
        Check(names.SequenceEqual(levels.Select(l => l.Name)), "the name table holds the 29 release names");
        Check(Spyro2Names.Widths.All(p => Spyro2Names.Width(p.Key.ToString(), exe) == p.Value), "the font widths the editor knows are the disc's (0x800636A4)");
        Check(levels.Max(l => Spyro2Names.Width(l.Name, exe)) == Spyro2Names.MaxWidth && Spyro2Names.Width("Canyon Speedway", exe) == Spyro2Names.MaxWidth, "Canyon Speedway is the widest name (151 pixels)");
        Check(levels.All(l => Spyro2Names.Problem(l.Name) is null), "every release name passes the name rules");
        Check(levels.Sum(l => l.Name.Length + 1) <= Spyro2Names.PoolBytes, "the release names fit the pools packed");
        for (int c = 32; c < 127; c++)
        {
            ushort h = BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(Spyro2Names.Offset(Spyro2Names.WidthTableAddress) + 2 * c));
            if (Spyro2Names.IsAllowed((char)c) && c != ' ') Check((h & 0xFF) != 0xFF, $"'{(char)c}' has a glyph in the game's font");
        }
        foreach (var (address, bytes) in Spyro2Names.Pools)
        {
            int at = Spyro2Names.Offset(address);
            Check(exe[at - 1] == 0 && exe[at + bytes] != 0, $"pool 0x{address:X8} is bounded by other strings");
        }
        var pooled = Enumerable.Range(0, 29).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Spyro2Levels.NameTableOffset + 4 * i))).ToList();
        Check(pooled.All(p => Spyro2Names.Pools.Any(pool => p >= pool.Address && p < pool.Address + pool.Bytes)), "every release name lies in one of the two pools");
        Check(Spyro2Names.Pools.Sum(p => p.Bytes) == 416, "the pools hold 416 bytes");
        // No other word of the executable points into the pools (a moved name leaves nothing pointing at old text).
        int outside = 0;
        for (int o = 0x800; o + 4 <= exe.Length; o += 4)
        {
            uint v = BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(o));
            bool table = o >= Spyro2Levels.NameTableOffset && o < Spyro2Levels.NameTableOffset + 4 * 29;
            if (!table && Spyro2Names.Pools.Any(pool => v >= pool.Address && v < pool.Address + pool.Bytes)) outside++;
        }
        Check(outside == 0, "nothing but the name table points into the name pools");

        // Songs: the table, the level bytes, and each song's sectors on the disc (file 1, its channel, audio).
        var (songs, levelSongs) = Spyro2Music.Read(exe);
        Check(levelSongs.SequenceEqual(Spyro2Music.ReleaseLevelSongs), "the level songs are the release's");
        using (var fs = File.OpenRead(image))
        {
            byte[] head = new byte[4];
            foreach (var song in songs)
            {
                int own = 0, sampled = 0;
                for (int s = 0; s < song.Sectors; s += 8 * 37)
                {
                    fs.Position = (long)(Spyro2Music.SpeechLba + song.StartSector + s) * 2352 + 16;
                    fs.ReadExactly(head);
                    sampled++;
                    if (head[0] == 1 && head[1] == song.Channel && (head[2] & 0x04) != 0) own++;
                }
                Check(own == sampled && sampled > 0, $"song {song.Number}'s sectors are XA audio of file 1, channel {song.Channel}");
            }
        }
        Check(songs.Count == 38 && songs.Sum(s => s.Levels.Count) == 29, "38 songs, 29 level songs");
        Console.WriteLine(string.Join("\n", songs.Select(s => $"  song {s.Number,2}: {s.Name} ({s.Seconds:0} s, channel {s.Channel}, sector {Spyro2Music.SpeechLba + s.StartSector})")));

        // Skies: every level's decodes exactly, on a 1,024 sphere, with the reader's background colour.
        Dictionary<int, Spyro2SkyData> skies = [];
        Dictionary<int, byte[]> entries = [];
        foreach (var level in levels)
        {
            byte[] entry = Spyro2Levels.ReadEntry(disc, level);
            entries[level.Index] = entry;
            var sky = Spyro2Sky.Read(level, entry);
            skies[level.Index] = sky;
            var data = Spyro2LevelData.Parse(level, entry);
            double min = sky.Triangles.Min(t => Math.Min(t.A.Length, Math.Min(t.B.Length, t.C.Length))), max = sky.Triangles.Max(t => Math.Max(t.A.Length, Math.Max(t.B.Length, t.C.Length)));
            Check(sky.Triangles.Count > 200 && min > 1020 && max < 1028, $"{level.Name}'s sky decodes ({sky.Triangles.Count} triangles, radius {min:0}-{max:0})");
            Check(data.SkyBackground == sky.Background, $"{level.Name}'s sky background is the reader's");
            Console.WriteLine($"  sky {level.Index,2} {level.Name,-16} {sky.Bytes,6:N0} bytes, {sky.Parts,2} parts, {sky.Triangles.Count,4} triangles, background ({sky.Background.R},{sky.Background.G},{sky.Background.B})");
            if (outFolder is not null)
            {
                Directory.CreateDirectory(outFolder);
                var picture = Spyro2Sky.Render(sky, 1024);
                TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(outFolder, $"sky-{level.Index:00}-{level.Name.Replace("'", "").Replace(' ', '-').ToLowerInvariant()}.png"), picture.Width, picture.Height, picture.Pixels).GetAwaiter().GetResult();
            }
        }

        DoorwaySkyCases.Disc(Check, disc, levels);

        // Every sky into every level: the sky is the other's, everything else stays, the memory rule decides.
        byte[] wad0 = disc.WadEntry(0);
        int fits = 0, refusedPairs = 0;
        foreach (var level in levels)
        {
            byte[] entry = entries[level.Index];
            var subs = Spyro2LevelData.Subfile(entry, level.Name);
            foreach (var from in levels)
            {
                if (from.Index == level.Index) continue;
                byte[] result = Spyro2Sky.Replace(level, entry, skies[from.Index].Block);
                var newSubs = Spyro2LevelData.Subfile(result, level.Name);
                bool same = true;
                foreach (int k in new[] { 0, 2, 3 })
                    same &= result.AsSpan(newSubs[k].Offset, newSubs[k].Size).SequenceEqual(entry.AsSpan(subs[k].Offset, subs[k].Size));
                Check(same && result.Length >= entry.Length && newSubs[1].Size >= subs[1].Size && newSubs[1].Size % 2048 == 0, $"{from.Name}'s sky in {level.Name}: the other sub-files are kept");
                Check(Spyro2Sky.Read(level, result).Block.AsSpan().SequenceEqual(skies[from.Index].Block), $"{from.Name}'s sky in {level.Name} reads back");
                var models = Spyro2Models.Registered(entry);
                Check(Spyro2Models.Registered(result).Select(m => (m.Slot, m.Class, m.EntryOffset - newSubs[2].Offset)).SequenceEqual(models.Select(m => (m.Slot, m.Class, m.EntryOffset - subs[2].Offset))), $"{from.Name}'s sky in {level.Name}: the model registrations keep pointing at the same models");
                if (from.Index % 7 == level.Index % 7)
                {
                    var data = Spyro2LevelData.Parse(level, result);
                    Check(data.SkyBackground == skies[from.Index].Background && data.Objects.Count == Spyro2LevelData.Parse(level, entry).Objects.Count, $"{from.Name}'s sky in {level.Name}: the level reads");
                }
                int room = Spyro2Memory.Room(exe, wad0, disc.WadEntrySize(level.OverlayEntry), level, result);
                int before = Spyro2Memory.Room(exe, wad0, disc.WadEntrySize(level.OverlayEntry), level, entry);
                Check(before - room == skies[from.Index].Bytes - skies[level.Index].Bytes, $"{from.Name}'s sky in {level.Name} costs its size difference in memory");
                if (room >= Spyro2LevelWriter.MemoryMargin) fits++; else refusedPairs++;
            }
        }
        Console.WriteLine($"  skies into other levels: {fits} fit, {refusedPairs} refused for memory");
        Check(fits > 700, "most skies fit most levels");

        // Export: a look-only level keeps its object file byte for byte; names and songs go into the executable only.
        var edits = new Spyro2Edits();
        var glimmer = levels[1];
        Spyro2LookEditing.SetName(edits, glimmer, "Shimmer Hollow");
        Spyro2LookEditing.SetSong(edits, glimmer, 20);
        Spyro2LookEditing.SetSky(edits, glimmer, levels[16]);
        Check(Spyro2Export.Check(disc, edits).Count == 0, "look edits pass the export check");
        var (preview, write) = Spyro2Export.Preview(disc, glimmer, edits.For(glimmer));
        var releaseSubs = Spyro2LevelData.Subfile(entries[1], glimmer.Name);
        var newEntrySubs = Spyro2LevelData.Subfile(write.Entry, glimmer.Name);
        Check(write.Entry.AsSpan(newEntrySubs[3].Offset, newEntrySubs[3].Size).SequenceEqual(entries[1].AsSpan(releaseSubs[3].Offset, releaseSubs[3].Size)), "a look-only level keeps its object file byte for byte");
        Check(preview.SkyBackground == skies[16].Background && write.Entry.Length == entries[1].Length, "Shady Oasis's sky in Glimmer (smaller: the entry keeps its size)");
        byte[] newExe = Spyro2LookWriter.Executable(exe, edits);
        Check(Spyro2Names.Read(newExe)[1] == "Shimmer Hollow" && Spyro2Names.Read(newExe).Where((n, i) => i != 1).SequenceEqual(names.Where((n, i) => i != 1)), "the executable names Glimmer anew and keeps the others");
        Check(Spyro2Music.LevelSongs(newExe)[1] == 20 && Spyro2Music.LevelSongs(newExe).Where((s, i) => i != 1).SequenceEqual(levelSongs.Where((s, i) => i != 1)), "the executable gives Glimmer song 20");
        var changedBytes = Enumerable.Range(0, exe.Length).Where(i => exe[i] != newExe[i]).ToList();
        int tableAt = Spyro2Levels.NameTableOffset, songAt = Spyro2Names.Offset(Spyro2Music.LevelSongsAddress);
        Check(changedBytes.All(i => (i >= tableAt && i < tableAt + 4 * 29) || i == songAt + 1 || Spyro2Names.Pools.Any(p => i >= Spyro2Names.Offset(p.Address) && i < Spyro2Names.Offset(p.Address) + p.Bytes)),
            "only the name table, the pools and Glimmer's song byte change in the executable");
        Check(ReferenceEquals(Spyro2LookWriter.Executable(exe, new Spyro2Edits()), exe), "no look edits: the executable is untouched");
        var big = new Spyro2Edits();
        Spyro2LookEditing.SetSky(big, levels[5], levels[18]);
        var refusals = Spyro2Export.Check(disc, big);
        Check(refusals.Count == 1 && refusals[0].Contains("Aquaria Towers has no memory for Fracture Hills' sky", StringComparison.Ordinal), "a sky too large for Aquaria Towers is refused: " + string.Join(" | ", refusals));

        // Spyro's colours: the 24 palettes in every level and film, recoloured there only.
        foreach (var level in levels)
            Check(Spyro2SpyroColours.IsRelease(Spyro2SpyroColours.Read(Spyro2LevelData.Parse(level, entries[level.Index]).Vram)), $"{level.Name} holds Spyro's palettes");
        foreach (int film in Spyro2SpyroColours.FilmEntries.Where(f => f != 95))
            Check(Spyro2SpyroColours.IsRelease(Spyro2SpyroColours.Read(disc.WadEntry(film).AsSpan(0x800, Spyro2LevelData.VramBytes))), $"film entry {film} holds Spyro's palettes");
        var paint = new Spyro2Edits();
        Spyro2SpyroColours.Set(paint, "body", new(40, 200, 60));
        Spyro2SpyroColours.Set(paint, "wingSkin", new(40, 90, 230));
        Check(Spyro2Export.Check(disc, paint).Count == 0, "Spyro's colours pass the export check");
        var films = Spyro2LookWriter.OtherEntries(disc, paint);
        Check(films.Count == 12, "all eleven films and the title screen are recoloured");
        foreach (var (index, bytes) in films)
        {
            byte[] before = disc.WadEntry(index);
            int changedHere = Enumerable.Range(0, before.Length).Count(i => before[i] != bytes[i]);
            int inMemory = Enumerable.Range(0x800, Spyro2LevelData.VramBytes).Count(i => before[i] != bytes[i]);
            Check(bytes.Length == before.Length && changedHere == inMemory && changedHere > 50, $"film entry {index}: only its texture memory changes ({changedHere} bytes)");
            Console.WriteLine($"  film entry {index}: {changedHere} bytes recoloured");
        }
        byte[] recolouredGlimmer = Spyro2LookWriter.Entry(disc, glimmer, Spyro2LookWriter.Find(paint, glimmer));
        var diff = Enumerable.Range(0, entries[1].Length).Where(i => entries[1][i] != recolouredGlimmer[i]).ToList();
        Check(recolouredGlimmer.Length == entries[1].Length && diff.Count > 100 && diff.All(i => Enumerable.Range(0, Spyro2SpyroColours.PaletteCount).Any(k => i >= 0x800 + Spyro2SpyroColours.VramOffset(k) && i < 0x800 + Spyro2SpyroColours.VramOffset(k) + 32)),
            $"recolouring Spyro changes only his palettes in Glimmer ({diff.Count} bytes)");
        Check(levels.All(l => Spyro2LookWriter.Find(paint, l) is { Look: not null }) && levels.All(l => Spyro2LookWriter.Find(new Spyro2Edits(), l) is null), "with Spyro's colours every level is written (without, none)");
        var bad = new Spyro2Edits(); bad.EnsureWholeGame().SpyroColours = new() { ["body"] = "green" };
        var badProblems = Spyro2Export.Check(disc, bad);
        Check(badProblems.Count == 1 && badProblems[0].Contains("is not a colour", StringComparison.Ordinal), "a colour the editor cannot read is refused once: " + string.Join(" | ", badProblems));
        var originalsColours = Spyro2SpyroColours.OriginalColours(Spyro2SpyroColours.Read(Spyro2LevelData.Parse(glimmer, entries[1]).Vram));
        Console.WriteLine("  Spyro's parts: " + string.Join(", ", originalsColours.Select(p => $"{p.Key} {Spyro2SpyroColours.Format(p.Value)}")));
        Check(originalsColours.Count == 9 && originalsColours["body"].B > originalsColours["body"].G && originalsColours["belly"].R > originalsColours["belly"].B, "his parts' colours: a purple body, a tan belly");

        Console.WriteLine(failures == 0 ? $"SPYRO2_LOOK_DISC_OK checks={checks}" : $"SPYRO2_LOOK_DISC_FAILED failures={failures} checks={checks}");
        return failures == 0 ? 0 : 1;
    }
}
