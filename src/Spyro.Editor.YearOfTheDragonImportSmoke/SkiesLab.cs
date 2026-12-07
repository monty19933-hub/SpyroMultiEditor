using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary><c>--sky-lab YOTD.bin SPYRO2.bin spyro2-out.bin yotd-out.bin [spyro2Level=yotdLevel] [yotdLevel=spyro2Level]</c>: builds
/// a Spyro 2 game whose level shows a Year of the Dragon level's sky (default Glimmer = Midnight Mountain's) and a Year of the
/// Dragon game whose level shows a Spyro 2 level's (default Sunny Villa = Crystal Glacier's), and reads both back: the sky
/// block in the built level is the other game's byte for byte, the level's memory room before and after, the rest of the
/// entry as before. Then every pairing's memory check (which skies each level of each game has room for).</summary>
static class SkiesLab
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; Console.WriteLine("ok: " + what); }

    public static int Run(string yotdPath, string spyro2Path, string spyro2Out, string yotdOut, string[] picks)
    {
        var yotd = new YearOfTheDragonDisc(yotdPath);
        var s2 = new Spyro2Disc(spyro2Path);
        var pick = picks.Select(p => p.Split('=')).ToList();
        var s2Level = Spyro2Levels.Find(pick.Count > 0 ? pick[0][0] : "Glimmer");
        var yotdForS2 = YearOfTheDragonLevels.Find(pick.Count > 0 ? pick[0][1] : "Midnight Mountain");
        var yLevel = YearOfTheDragonLevels.Find(pick.Count > 1 ? pick[1][0] : "Sunny Villa");
        var s2ForYotd = Spyro2Levels.Find(pick.Count > 1 ? pick[1][1] : "Crystal Glacier");

        // Spyro 2 level with a Year of the Dragon sky.
        var sky = YearOfTheDragonSkies.Sky(yotd, yotdForS2);
        var edits = new Spyro2Edits();
        Spyro2OtherSkies.SetSky(edits, s2Level, sky);
        var problems = Spyro2Export.Check(s2, edits);
        foreach (var p in problems) Console.WriteLine("PROBLEM: " + p);
        if (problems.Count > 0) return 1;
        Spyro2Export.Build(spyro2Path, edits, spyro2Out);
        File.WriteAllBytes(spyro2Out + ".skyblock", sky.Bytes());
        var built = new Spyro2Disc(spyro2Out, verifyRelease: false);
        byte[] entry = built.WadEntry(s2Level.DataEntry), release = Spyro2Levels.ReadEntry(s2, s2Level);
        Check(Spyro2Sky.Read(s2Level, entry).Block.AsSpan().SequenceEqual(sky.Bytes()), $"Spyro 2's {s2Level.Name} holds Year of the Dragon's {yotdForS2.Name} sky byte for byte ({sky.Bytes().Length:N0} bytes; its own {Spyro2Sky.Read(s2Level, release).Bytes:N0})");
        int roomBefore = Spyro2Memory.Room(s2.Executable(), s2.WadEntry(0), s2.WadEntrySize(s2Level.OverlayEntry), s2Level, release);
        int roomAfter = Spyro2Memory.Room(s2.Executable(), s2.WadEntry(0), s2.WadEntrySize(s2Level.OverlayEntry), s2Level, entry);
        Check(roomAfter >= Spyro2LevelWriter.MemoryMargin, $"{s2Level.Name}'s memory room: {roomBefore:N0} before, {roomAfter:N0} after");
        var oldSubs = Spyro2LevelData.Subfile(release, s2Level.Name); var newSubs = Spyro2LevelData.Subfile(entry, s2Level.Name);
        Check(Enumerable.Range(0, Spyro2LevelData.Subfiles).Where(k => k != 1).All(k => release.AsSpan(oldSubs[k].Offset, oldSubs[k].Size).SequenceEqual(entry.AsSpan(newSubs[k].Offset, newSubs[k].Size))),
            "every other sub-file of the level is the release's");
        Console.WriteLine($"spyro2 sky background #{sky.Bytes()[4]:X2}{sky.Bytes()[5]:X2}{sky.Bytes()[6]:X2} parts {Spyro2Sky.Decode(sky.Bytes()).Parts}");

        // Year of the Dragon level with a Spyro 2 sky.
        var s2Sky = Spyro2OtherSkies.Sky(s2, s2ForYotd);
        var yedits = new YotdEdits();
        YearOfTheDragonSkies.SetSky(yedits, yLevel, s2Sky);
        var yProblems = YearOfTheDragonExport.Check(yotd, yedits);
        foreach (var p in yProblems) Console.WriteLine("PROBLEM: " + p);
        if (yProblems.Count > 0) return 1;
        YearOfTheDragonExport.Build(yotdPath, yedits, yotdOut);
        File.WriteAllBytes(yotdOut + ".skyblock", s2Sky.Bytes());
        byte[] yEntry = YearOfTheDragonExport.ReadBuiltEntry(yotdOut, yLevel.WadEntry), yRelease = YearOfTheDragonLevels.ReadEntry(yotd, yLevel);
        Check(YearOfTheDragonSkies.Read(yLevel, yEntry).AsSpan().SequenceEqual(s2Sky.Bytes()), $"Year of the Dragon's {yLevel.Name} holds Spyro 2's {s2ForYotd.Name} sky byte for byte ({s2Sky.Bytes().Length:N0} bytes; its own {YearOfTheDragonSkies.Read(yLevel, yRelease).Length:N0})");
        var a = YearOfTheDragonAreaData.Subfiles(yRelease, yLevel.Name); var b = YearOfTheDragonAreaData.Subfiles(yEntry, yLevel.Name);
        Check(Enumerable.Range(0, a.Length).Where(k => k != 1).All(k => yRelease.AsSpan(a[k].Offset, a[k].Size).SequenceEqual(yEntry.AsSpan(b[k].Offset, b[k].Size))), "every other sub-file of the level is the release's");
        int yBefore = YearOfTheDragonMemory.Room(yotd.Executable(), yotd.WadEntry(0), yotd.WadEntry(yLevel.WadEntry + 1).Length, yLevel, yRelease);
        int yAfter = YearOfTheDragonMemory.Room(yotd.Executable(), yotd.WadEntry(0), yotd.WadEntry(yLevel.WadEntry + 1).Length, yLevel, yEntry);
        Check(yAfter >= YearOfTheDragonLevelWriter.MemoryMargin, $"{yLevel.Name}'s memory room: {yBefore:N0} before, {yAfter:N0} after (its sub-areas included)");
        foreach (var area in YearOfTheDragonAreas.Of(yLevel)) _ = YearOfTheDragonAreaData.Parse(area, yEntry);
        Check(true, $"every area of {yLevel.Name} still reads ({YearOfTheDragonAreas.Of(yLevel).Count()})");

        // Which skies fit where (memory only).
        int fitS2 = 0, allS2 = 0, fitY = 0, allY = 0;
        foreach (var l in Spyro2Levels.All)
            foreach (var y in YearOfTheDragonLevels.All)
            {
                allS2++;
                var t = new Spyro2Edits(); Spyro2OtherSkies.SetSky(t, l, YearOfTheDragonSkies.Sky(yotd, y));
                if (Spyro2Export.Refusal(s2, l, t.For(l)) == null) fitS2++;
            }
        foreach (var y in YearOfTheDragonLevels.All)
            foreach (var l in Spyro2Levels.All)
            {
                allY++;
                if (YearOfTheDragonSkies.Refusal(yotd, y, [], Spyro2OtherSkies.Sky(s2, l)) == null) fitY++;
            }
        Console.WriteLine($"fit: Year of the Dragon skies in Spyro 2 levels {fitS2}/{allS2}; Spyro 2 skies in Year of the Dragon levels {fitY}/{allY}");
        Console.WriteLine($"YOTD_SKY_LAB_OK checks={checks}");
        return 0;
    }
}
