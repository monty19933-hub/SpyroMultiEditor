using System.Buffers.Binary;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;

/// <summary>States of Spyro's that object code asks for (<see cref="UniversalPlayerStateRequests"/>) on the disc: every level
/// is read completely, and an object that needs an animation some levels lack brings it along (a cannon pushed in a
/// level without animation 27 stopped the game).</summary>
internal static class StateRequestCases
{
    internal static int Run(UniversalSourceLibrary library, LevelCatalog catalog)
    {
        int checks = 0;
        void Check(bool value, string label) { checks++; if (!value) throw new InvalidOperationException(label); }
        var animations = library.PlayerAnimations(); byte[] exe = library.Disc.Exe;
        HashSet<int> Has(int level) => [.. animations.Levels.Single(l => l.LevelId == level).Stream.Records.Select(r => r.AnimationId), .. animations.SharedAnimationIds];
        SortedSet<(string Level, int Class, int State, int Animation)> needs = [];
        foreach (var level in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64))
        {
            var source = library.Get(level.Key); var overlay = source.Overlay; var sw = UniversalDispatchAnalysis.FindUpdateSwitch(overlay);
            var init = UniversalPlayerStateRequests.Analyze(overlay, UniversalDispatchAnalysis.Closure(overlay, overlay.Init, [overlay.Init], new HashSet<uint>()).Instructions);
            Check(init.Requests.Count == 0 && init.Unknown.Count == 0, $"{level.Key}: no object asks for a state as the level starts");
            var all = UniversalPlayerStateRequests.Analyze(overlay, UniversalDispatchAnalysis.Closure(overlay, sw.Function, [sw.Function], new HashSet<uint>()).Instructions);
            Check(all.Unknown.Count == 0, $"{level.Key}: every state its objects ask for together is known");
            foreach (int c in source.Data.Registrations().Select(r => r.ClassId).Concat(Enumerable.Range(0, source.Data.Scene().RowCount).Select(r => (int)BinaryPrimitives.ReadUInt16LittleEndian(source.Data.Row(r).AsSpan(0x36)))).Distinct())
            {
                uint entry = UniversalDispatchAnalysis.Trace(overlay, sw.TreeStart, c, sw.Seeds, sw.ClassRegister).Stop;
                if (entry == sw.DefaultStop) continue;
                var (requests, unknown) = UniversalPlayerStateRequests.Analyze(overlay, UniversalDispatchAnalysis.Closure(overlay, sw.Function, [entry], new HashSet<uint> { sw.TreeStart }).Instructions, [entry]);
                Check(unknown.Count == 0, $"{level.Key} class {c:X3}: every state it asks for is known");
                foreach (int state in requests.Select(r => r.State).Distinct())
                {
                    int animation = UniversalPlayerStateRequests.AnimationIds([state], exe).Single();
                    Check(Has(level.LevelId).Contains(animation), $"{level.Key} class {c:X3} state {state}: its own level has animation {animation}");
                    if (!animations.SharedAnimationIds.Contains(animation)) needs.Add((level.Key, c, state, animation));
                }
            }
        }
        // Peace Keepers' and Dream Weavers' cannons (pushed), High Caves' 0x6D, Dark Passage's 0x32, the flight levels' 0x166.
        (string, int, int, int)[] known = [("peacekeepers", 0xE1, 26, 27), ("dreamweavers", 0x5B, 26, 27), ("highcaves", 0x6D, 8, 9), ("highcaves", 0x6D, 17, 18), ("darkpassage", 0x32, 35, 36),
            .. new[] { "sunnyflight", "nightflight", "crystalflight", "wildflight", "icyflight" }.Select(k => (k, 0x166, 32, 33))];
        Check(needs.SetEquals(known), "the objects that need an animation some levels lack: " + string.Join("; ", needs));

        // Each of them in a level without that animation, the level's own objects taken out as Start Blank does.
        foreach (string host in new[] { "stonehill", "townsquare" })
            foreach (var need in needs.GroupBy(n => (n.Level, n.Class)).Where(g => g.Key.Class != 0x166 || g.Key.Level == "sunnyflight"))
            {
                var source = library.Get(need.Key.Level); var target = library.Get(host);
                int row = Enumerable.Range(0, source.Data.Scene().RowCount).First(r => BinaryPrimitives.ReadUInt16LittleEndian(source.Data.Row(r).AsSpan(0x36)) == need.Key.Class);
                var (composed, error) = Compose(library, target, need.Key.Level, row, removeOwn: true);
                Check(composed != null, $"{need.Key.Level} class {need.Key.Class:X3} fits in {host}: {error}");
                var level = NativeAnimations(composed!.LevelData, animations);
                foreach (var n in need) Check(level.Contains(n.Animation), $"{need.Key.Level} class {need.Key.Class:X3} in {host} brings Spyro's animation {n.Animation} (state {n.State})");
                Check(composed.PlayerAnimationImports.Sum(p => p.ModelGrowthBytes) <= composed.Ram.ModelGrowth, "the animations count in the level's memory");
            }
        // Stone Hill with all its own objects has no room: refused by name, with what Spyro's moves take.
        var full = Compose(library, library.Get("stonehill"), "dreamweavers", UniversalDreamWeaversCannonRows.CannonRow, removeOwn: false);
        Check(full.Result == null && full.Error!.Contains("Stone Hill does not have enough game RAM") && full.Error.Contains("for Spyro's own moves"), "no room: refused, saying what is missing: " + full.Error);
        Console.WriteLine($"PLAYER_STATE_REQUESTS_OK checks={checks} objects={needs.GroupBy(n => (n.Level, n.Class)).Count()}");
        return checks;
    }

    private static HashSet<int> NativeAnimations(byte[] level, Spyro.Editor.Core.Exporting.NativePlayerAnimationSource animations)
    {
        HashSet<int> ids = []; int at = BinaryPrimitives.ReadInt32LittleEndian(level.AsSpan(0x50)), end = BinaryPrimitives.ReadInt32LittleEndian(level.AsSpan(0x54));
        while (at < end && BinaryPrimitives.ReadInt32LittleEndian(level.AsSpan(at)) is int id and >= 0 and < 46) { ids.Add(id); at += 8 + BinaryPrimitives.ReadInt32LittleEndian(level.AsSpan(at + 4)); }
        ids.UnionWith(animations.SharedAnimationIds); return ids;
    }

    private static (UniversalComposeResult? Result, string? Error) Compose(UniversalSourceLibrary library, (LevelDefinition Level, UniversalLevelData Data, UniversalOverlay Overlay) target, string from, int row, bool removeOwn)
    {
        var placed = UniversalPlacementGroups.Expand(library.Get, new UniversalMobyPlacement(from, row, 7718 * 16, 7846 * 16, 1280 * 16, EditorId: "p0", PersistentSlot: 0))
            .Select((p, n) => p with { EditorId = "p" + n, PersistentSlot = n }).ToArray();
        try
        {
            return (UniversalMobyComposer.Compose(target.Level, target.Data.Bytes, target.Overlay.Bytes.ToArray(), library.Disc.Exe, library.Get, library.SharedClasses,
                UniversalMobyExport.DefaultProtectedVram(library.ImagePath, target.Level), placed, removedRows: removeOwn ? Enumerable.Range(0, target.Data.Scene().RowCount).ToArray() : null,
                protectedVramAfterDrop: dropped => UniversalMobyExport.DefaultProtectedVram(library.ImagePath, target.Level, dropped),
                sharedModelPackage: library.SharedModelPackage, playerAnimationSource: library.PlayerAnimations), null);
        }
        catch (Exception e) when (e is InvalidDataException or UniversalBudgetException) { return (null, e.Message); }
    }
}
