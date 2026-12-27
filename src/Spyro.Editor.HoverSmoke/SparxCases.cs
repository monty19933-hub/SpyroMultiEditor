using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Universal;

/// <summary>Sparx points to treasure (NativeSparxFinder): the saved choice beside Hover's, the program added after a level's own
/// code, and every level of the USA game with it.</summary>
internal static class SparxCases
{
    private static uint Word(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b[at..]);

    public static void Saved(string root, Action<bool, string> check, Action<Action, string> refuse)
    {
        string path = SpyroMovesSettings.PathFor(root);
        File.Delete(path);
        check(!SpyroMovesSettings.LoadSparxTreasure(root), "a project's Sparx does not point until it is turned on");
        SpyroMovesSettings.SaveSparxTreasure(root, true);
        check(SpyroMovesSettings.LoadSparxTreasure(root) && !SpyroMovesSettings.LoadHover(root), "turned on, it is saved alone");
        SpyroMovesSettings.SaveHover(root, true);
        check(SpyroMovesSettings.LoadSparxTreasure(root) && SpyroMovesSettings.LoadHover(root), "the hover's choice keeps Sparx's");
        SpyroMovesSettings.SaveSparxTreasure(root, false);
        check(!SpyroMovesSettings.LoadSparxTreasure(root) && SpyroMovesSettings.LoadHover(root), "and the other way round");
        SpyroMovesSettings.SaveHover(root, false);
        check(!File.Exists(path), "with both off the file goes");
        File.WriteAllText(path, "{\"schemaVersion\":1,\"hover\":true}");
        check(SpyroMovesSettings.LoadHover(root) && !SpyroMovesSettings.LoadSparxTreasure(root), "a file from before Sparx's help is read as without it");
        File.WriteAllText(path, "{\"schemaVersion\":1,\"hover\":true,\"sparxTreasure\":3}");
        refuse(() => SpyroMovesSettings.LoadSparxTreasure(root), "an unknown choice is refused");
        SpyroMovesSettings.SaveSparxTreasure(root, true);
        check(SpyroMovesSettings.LoadSparxTreasure(root), "choosing again replaces a file that can't be read");
        SpyroMovesSettings.SaveSparxTreasure(root, false);
        SpyroMovesSettings.SaveHover(root, false);
    }

    public static void Program(Action<bool, string> check)
    {
        const uint at = 0x80090000, update = 0x8008A000;
        var (code, entry) = NativeSparxFinder.Program(at, update);
        check(entry == at && Word(code, 0) == NativeSparxFinder.EntryMarker && NativeSparxFinder.ProgramBytes == code.Length && code.Length < 0x600,
            $"the program starts with its mark and is small ({code.Length} bytes)");
        check(Enumerable.Range(0, code.Length / 4).Count(i => Word(code, 4 * i) == UniversalMips.EncodeJ(3, update)) == 1, "it runs the level's update once");
        // A level's code with it: the update goes to the program, which names what it runs; a save map's head stays in front.
        byte[] overlay = new byte[0x10000 + 0x8000];
        uint copy = UniversalOverlay.Base + 0x17000, own = UniversalOverlay.Base + 0x1000;
        var laid = NativeLevelProgram.Lay(overlay, own, copy, a => NativeSparxFinder.Program(a, own));
        check(laid.Update == copy && laid.CopyBuffer >= copy + code.Length && laid.Overlay.Length % 0x800 == 0, "it goes where the level's copy buffer was, which moves past it");
        check(NativeSparxFinder.NextUpdate(laid.Overlay, laid.Update) == own && NativeMobySaveMap.Behind(laid.Overlay, laid.Update) == own,
            "what looks behind the update (swimming, Spyro's look) still finds the level's own");
        const uint leaf = 0x80081234;
        NativeMobySaveMap.Head(own, own + 0x40, leaf).CopyTo(overlay, 0x1000);
        var mapped = NativeLevelProgram.Lay(overlay, own, copy, a => NativeSparxFinder.Program(a, own));
        check(NativeMobySaveMap.Leaf(mapped.Overlay, mapped.Update) == leaf && NativeMobySaveMap.Behind(mapped.Overlay, mapped.Update) == own + 0x40,
            "a level whose rows are saved through a map keeps its map");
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
        var catalog = Catalog();
        foreach (var mode in new[] { GameMemoryMode.PlayStation2MB, GameMemoryMode.Emulator8MB })
        {
            byte[] exe = disc.Exe.ToArray();
            Dictionary<int, byte[]> changed = [];
            using var ram = GameRam.Use(mode);
            NativeSparxFinder.ApplyForExport(changed, disc.EntryBytes, exe, catalog.Levels);
            check(changed.Count == 0 && exe.AsSpan().SequenceEqual(disc.Exe), "with the choice off nothing changes");
            using var sparx = NativeSparxFinder.Use(true);
            NativeSparxFinder.ApplyForExport(changed, disc.EntryBytes, exe, catalog.Levels);
            Console.WriteLine($"SPARX_ROOM {mode}: " + string.Join(", ", catalog.Levels.Select(l => (l.DisplayName, Room: GameRam.ModelRoom(new UniversalLevelData(disc.EntryBytes(l.SourceWadEntry)),
                UniversalExeBindings.Read(disc.Exe, l.LevelId)[UniversalExeBindings.CopyBufferGlobal].Value))).OrderBy(l => l.Room).Take(6).Select(l => $"{l.DisplayName} {l.Room}")));
            check(NativeSparxFinder.CurrentLevelsWithout.SequenceEqual(mode == GameMemoryMode.PlayStation2MB ? ["Twilight Harbor"] : []) &&
                changed.Count == 35 - NativeSparxFinder.CurrentLevelsWithout.Count, $"every level with memory to spare has it ({mode}): without " + string.Join(", ", NativeSparxFinder.CurrentLevelsWithout));
            check(changed.All(c => catalog.Levels.Any(l => l.SourceWadEntry - 1 == c.Key)), "only the levels' code changes");
            check(catalog.Levels.All(l => NativeSparxFinder.Carries(exe, l.LevelId, changed.TryGetValue(l.SourceWadEntry - 1, out var c) ? c : disc.EntryBytes(l.SourceWadEntry - 1)) == changed.ContainsKey(l.SourceWadEntry - 1)), "each level's update is the program");
            const int turn = (int)(0x80035F90 - 0x8000F800);
            var rest = exe.Select((b, i) => (b, i)).Where(x => x.b != disc.Exe[x.i]).Select(x => x.i).Where(i => i < turn || i >= turn + 24).ToList();
            check(!exe.AsSpan(turn, 24).SequenceEqual(disc.Exe.AsSpan(turn, 24)) && rest.Count <= 35 * 8 * 2, "the camera's two buttons and each level's two addresses are all that changes in the game's program");
            byte[] exeOnce = exe.ToArray();
            var once = new Dictionary<int, byte[]>(changed);
            NativeSparxFinder.ApplyForExport(changed, disc.EntryBytes, exe, catalog.Levels);
            check(exe.AsSpan().SequenceEqual(exeOnce) && changed.All(c => ReferenceEquals(c.Value, once[c.Key])), "a second time changes nothing");
        }
        // The camera: v1 = the held buttons, v0 = its turn, by the game's words and by the new ones.
        foreach (int held in new[] { 0, 1, 2, 3, 0xC, 0xF, 0x201 })
        {
            int l2 = held & 1, r2 = held >> 1 & 1, turned = (l2 - r2) << 10, before = r2 != 0 ? -0x400 : l2 != 0 ? 0x400 : 0;
            check(turned == ((held & 3) == 3 ? 0 : before), "each camera button alone turns it as before, both together don't");
        }
        byte[] other = disc.Exe.ToArray();
        other[(int)(0x80038EE0 - 0x8000F800)] ^= 1;
        using (NativeSparxFinder.Use(true))
        {
            bool refused = false;
            try { NativeSparxFinder.ApplyForExport(new Dictionary<int, byte[]>(), disc.EntryBytes, other, catalog.Levels); } catch (InvalidDataException) { refused = true; }
            check(refused, "another executable is refused");
        }
    }

    /// <summary>The USA game with Sparx's help and nothing else, a new game starting in a level (for the emulator).</summary>
    public static void WriteImage(string usa, string output, int startLevel)
    {
        var disc = UniversalDiscImage.Read(usa);
        byte[] exe = disc.Exe.ToArray();
        Dictionary<int, byte[]> changed = [];
        using var ram = GameRam.Use(GameMemoryMode.PlayStation2MB);
        using var sparx = NativeSparxFinder.Use(true);
        NativeSparxFinder.ApplyForExport(changed, disc.EntryBytes, exe, Catalog().Levels);
        NativeClearedRetailBinding.ApplyNewGameStart(disc.Exe, exe, startLevel);
        disc.WriteImage(output, disc.RebuildWad(changed), exe);
        File.WriteAllLines(Path.ChangeExtension(output, ".cue"), ["FILE \"" + Path.GetFileName(output) + "\" BINARY", "  TRACK 01 MODE2/2352", "    INDEX 01 00:00:00"]);
        Console.WriteLine($"SPARX_IMAGE levels={changed.Count} without={string.Join(", ", NativeSparxFinder.CurrentLevelsWithout)}");
    }
}
