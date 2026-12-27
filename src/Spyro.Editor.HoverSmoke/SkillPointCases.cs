using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.SkillPoints;
using Spyro.Editor.Core.Universal;

/// <summary>Skill points in Spyro the Dragon (NativeSkillPoints): the saved choice, the challenges' words and numbers, what a
/// changed level's becomes, and every level of the USA game with its own.</summary>
internal static class SkillPointCases
{
    public static void Saved(string root, Action<bool, string> check, Action<Action, string> refuse)
    {
        string path = SpyroMovesSettings.PathFor(root);
        File.Delete(path);
        check(!SpyroMovesSettings.LoadSkillPoints(root), "a project's games have no skill points until they are turned on");
        SpyroMovesSettings.SaveSkillPoints(root, true);
        check(SpyroMovesSettings.LoadSkillPoints(root) && !SpyroMovesSettings.LoadHover(root) && !SpyroMovesSettings.LoadSparxTreasure(root), "turned on, they are saved alone");
        SpyroMovesSettings.SaveSparxTreasure(root, true); SpyroMovesSettings.SaveHover(root, true);
        check(SpyroMovesSettings.LoadSkillPoints(root), "Sparx's and the hover's choices keep them");
        SpyroMovesSettings.SaveSkillPoints(root, false);
        check(!SpyroMovesSettings.LoadSkillPoints(root) && SpyroMovesSettings.LoadHover(root) && SpyroMovesSettings.LoadSparxTreasure(root), "and the other way round");
        File.WriteAllText(path, "{\"schemaVersion\":1,\"hover\":false,\"skillPoints\":\"yes\"}");
        refuse(() => SpyroMovesSettings.LoadSkillPoints(root), "an unknown choice is refused");
        SpyroMovesSettings.SaveSkillPoints(root, true);
        check(SpyroMovesSettings.LoadSkillPoints(root), "choosing again replaces a file that can't be read");
        SpyroMovesSettings.SaveSkillPoints(root, false);
        check(!File.Exists(path), "with everything off the file goes");
    }

    public static void Rules(Action<bool, string> check)
    {
        var all = SkillPointCatalog.Original;
        var wrong = all.Where(p => p.Value.Problem() != null).Select(p => $"{p.Key} {p.Value.Problem()}").ToList();
        check(all.Count == 35 && wrong.Count == 0 && all.Values.Select(p => p.Name).Distinct().Count() == 35, "35 levels, 35 names, each drawn and checked by the game: " + string.Join("; ", wrong));
        // The record beside a level's code.
        byte[] record = NativeSkillPoints.Record(all[10], [3, 17, 255]);
        check(record.Length == NativeSkillPoints.RecordBytes && Encoding.ASCII.GetString(record, 0, 4) == "SKPT" && Encoding.ASCII.GetString(record).Contains("COUNTING SHEEP\0") && Encoding.ASCII.GetString(record).Contains("TOAST 5 SHEEP IN A ROW\0") &&
            record[128] == 8 && record[130] == 2 && record[159] == 0x80, "a level's record holds its words and which objects count");
        // The program lies in unused routines, no two parts over each other, and its other calls stay.
        var (code, labels) = NativeSkillPoints.Program([.. Enumerable.Repeat((byte)255, 35)], 0x80019698, 0x80018880);
        var parts = code.OrderBy(c => c.Address).ToList();
        check(parts.Zip(parts.Skip(1)).All(p => p.First.Address + 4 * (uint)p.First.Words.Length <= p.Second.Address) && parts.All(c => NativeSkillPoints.Caves.Any(r => c.Address >= r.Start && c.Address + 4 * (uint)c.Words.Length <= r.End)),
            "the program's parts lie in the game's unused routines, one beside the other");
        var words = code.SelectMany(c => c.Words).ToList();
        check(words.Contains(UniversalMips.EncodeJ(3, 0x80019698)) || words.Contains(UniversalMips.EncodeJ(2, 0x80019698)), "what the game did there is still done in play");
        check(words.Contains(UniversalMips.EncodeJ(2, 0x80018880)) && labels.ContainsKey("Play"), "and on the pause screen");
        // A changed level.
        static SkillPointPicker.Row[] Of(int n, int cls) => [.. Enumerable.Range(0, n).Select(i => new SkillPointPicker.Row(cls, i, 0, 0))];
        var vultures = all[22];
        check(ReferenceEquals(SkillPointPicker.Fitted(vultures, Of(7, 230), Of(7, 230), false), vultures), "what it asks for is all there: it stays");
        check(SkillPointPicker.Fitted(vultures, Of(9, 230), Of(7, 230), false) is { Count: 9, Hint: "BEAT ALL 9 VULTURES UNHURT" }, "two vultures more: it asks for nine");
        check(SkillPointPicker.Fitted(vultures, Of(2, 230), Of(7, 230), false) is null, "two left are too few");
        check(SkillPointPicker.Fitted(vultures, Of(40, 230), Of(7, 230), false) is { Count: SkillPoint.MaxCount }, "no more than can be counted");
        check(SkillPointPicker.Fitted(all[10], Of(6, 10), Of(19, 10), false) == all[10] && SkillPointPicker.Fitted(all[10], Of(4, 10), Of(19, 10), false) is null, "five of many sheep need five sheep");
        check(SkillPointPicker.Fitted(all[24], [], Of(1, 371), false) is null && SkillPointPicker.Fitted(all[24], Of(1, 371), Of(1, 371), false) == all[24], "a boss's needs the boss");
        check(SkillPointPicker.Fitted(all[11], [], [], true) == all[11] && SkillPointPicker.Fitted(all[11], [], [], false) is null, "a glide needs the ground it was measured on");
        check(SkillPointPicker.Fitted(all[15], [], [], false) == all[15], "a flight keeps its own");
        check(!SkillPointPicker.Foes.Overlaps(SkillPointPicker.Animals), "no creature is both");
        check(new SkillPoint("LOW", "a", SkillPointKind.Glide) { Distance = 600 }.Problem() != null && new SkillPoint("", "A", SkillPointKind.Glide) { Distance = 600 }.Problem() != null, "letters the game can't draw, and no name, are refused");
    }

    private static LevelCatalog Catalog()
    {
        string repo = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(repo, "spyro-level-catalog.json"))) repo = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(repo)) ?? throw new IOException("No level catalog.");
        return LevelCatalog.Load(repo);
    }

    public static void Source(string usa, Action<bool, string> check)
    {
        var disc = UniversalDiscImage.Read(usa);
        var levels = Catalog().Levels;
        // The original levels hold what their challenges ask for.
        List<string> short_ = [];
        foreach (var l in levels)
        {
            var p = SkillPointCatalog.Original[l.LevelId]; if (p.Kind != SkillPointKind.Defeat) continue;
            int here = SkillPointPicker.Rows(new UniversalLevelData(disc.EntryBytes(l.SourceWadEntry))).Count(r => p.Classes.Contains(r.Class));
            if (here < p.Count || p.Hint.Contains(" ALL ") && p.EndState < 0 && here != p.Count) short_.Add($"{l.DisplayName} {here}/{p.Count}");
        }
        check(short_.Count == 0, "each level has what its challenge asks for: " + string.Join(", ", short_));
        // Levels made anew: from what stands in them. (The game's own, as if no challenge had been written for them.)
        HashSet<string> used = [];
        var picked = levels.Select(l => (l.DisplayName, Point: SkillPointPicker.For(1000, new UniversalLevelData(disc.EntryBytes(l.SourceWadEntry)), null, c => c, used))).ToList();
        Console.WriteLine("SKILL_POINTS_PICKED " + string.Join(" | ", picked.Select(p => $"{p.DisplayName}: {p.Point?.Name} ({p.Point?.Hint}) {p.Point?.Count}")));
        check(picked.All(p => p.Point?.Problem() is null) && picked.Count(p => p.Point != null) >= 28 && picked.Where(p => p.Point != null).Select(p => p.Point!.Name).Distinct().Count() == picked.Count(p => p.Point != null),
            $"{picked.Count(p => p.Point != null)} of 35 levels made anew would have one, each with its own name");
        foreach (var mode in new[] { GameMemoryMode.PlayStation2MB, GameMemoryMode.Emulator8MB })
        {
            byte[] exe = disc.Exe.ToArray();
            Dictionary<int, byte[]> changed = [];
            using var ram = GameRam.Use(mode);
            NativeSkillPoints.ApplyForExport(changed, disc.EntryBytes, exe, levels, disc.EntryBytes);
            using (NativeSkillPoints.Use(false)) NativeSkillPoints.ApplyForExport(changed, disc.EntryBytes, exe, levels, disc.EntryBytes);
            check(changed.Count == 0 && exe.AsSpan().SequenceEqual(disc.Exe), "with the choice off nothing changes");
            using var on = NativeSkillPoints.Use(true);
            NativeSkillPoints.ApplyForExport(changed, disc.EntryBytes, exe, levels, disc.EntryBytes);
            check(changed.Count == 35 && NativeSkillPoints.CurrentLevelsWithout.Count == 0 && NativeSkillPoints.CurrentSkillPoints.All(p => ReferenceEquals(p.Value, SkillPointCatalog.Original[p.Key])),
                $"every level has its own ({mode}): without " + string.Join(", ", NativeSkillPoints.CurrentLevelsWithout));
            check(changed.All(c => levels.Any(l => l.SourceWadEntry - 1 == c.Key)), "only the levels' code changes");
            bool InCave(int i) { uint a = (uint)i + UniversalExeBindings.ExeBase; return NativeSkillPoints.Caves.Any(c => a >= c.Start && a < c.End); }
            var rest = exe.Select((b, i) => (b, i)).Where(x => x.b != disc.Exe[x.i] && !InCave(x.i)).Select(x => x.i / 4).Distinct().ToList();
            check(rest.Count <= 35 + 2, $"beside the unused routines, two calls and each level's address are all that changes in the game's program ({rest.Count})");
            byte[] once = exe.ToArray(); var first = new Dictionary<int, byte[]>(changed);
            NativeSkillPoints.ApplyForExport(changed, disc.EntryBytes, exe, levels, disc.EntryBytes);
            check(exe.AsSpan().SequenceEqual(once) && changed.All(c => ReferenceEquals(c.Value, first[c.Key])), "a second time changes nothing");
        }
        // Edited: four of the vultures gone, a class brought in from another level under a free number.
        var cliff = levels.Single(l => l.LevelId == 22);
        byte[] data = disc.EntryBytes(cliff.SourceWadEntry).ToArray();
        var edited = new UniversalLevelData(data);
        var birds = Enumerable.Range(0, edited.Scene().RowCount).Where(i => BinaryPrimitives.ReadUInt16LittleEndian(edited.Row(i).AsSpan(0x36)) == 230).ToList();
        var original = new UniversalLevelData(disc.EntryBytes(cliff.SourceWadEntry));
        foreach (int i in birds) edited.SetRowClass(i, 0x1FD);
        bool Counts(Func<int, int> kindOf) => Enumerable.Range(1000, 8).Any(id => SkillPointPicker.For(id, edited, null, kindOf, new HashSet<string>())?.Classes.Contains(0x1FD) == true);
        check(Counts(c => c == 0x1FD ? 121 : c), "enemies brought in under a free number count");
        check(!Counts(c => c), "an unknown kind doesn't");
        check(SkillPointPicker.For(22, edited, original, c => c, new HashSet<string>()) is { } anew && anew.Name != SkillPointCatalog.Original[22].Name, "with its vultures gone, the level gets another");
        byte[] other = disc.Exe.ToArray();
        other[(int)(NativeSkillPoints.Caves[0].Start - UniversalExeBindings.ExeBase)] ^= 1;
        using (NativeSkillPoints.Use(true))
        {
            bool refused = false;
            try { NativeSkillPoints.ApplyForExport(new Dictionary<int, byte[]>(), disc.EntryBytes, other, levels, disc.EntryBytes); } catch (InvalidDataException) { refused = true; }
            check(refused, "another executable is refused");
        }
    }
}
