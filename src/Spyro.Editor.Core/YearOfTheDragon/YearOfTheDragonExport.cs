using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>One level as written.</summary>
public sealed record YotdExportLevel(YearOfTheDragonLevel Level, IReadOnlyList<YotdAreaWriteResult> Areas, int Gems, int ReleaseGems, int MemoryGrowth,
    int MemoryRoom, int EntryBytes, int ReleaseEntryBytes)
{
    /// <summary>Frame buffer allocation per frame on new ground, in KiB. Zero keeps the original table.</summary>
    public byte DrawingKiB { get; init; }
}

/// <summary>What <see cref="YearOfTheDragonExport.Build"/> wrote.</summary>
public sealed record YotdExportResult(string BinPath, string CuePath, IReadOnlyList<YotdExportLevel> Levels, int WadBytes, int ReleaseWadBytes, int SectorsWritten)
{
    /// <summary>Sectors the WAD may still grow by before SPEECH.STR.</summary>
    public int WadRoomSectors { get; init; }

    /// <summary>What the player should know about the game that was made, in words.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];
}

/// <summary>Builds a playable Spyro: Year of the Dragon (USA, Rev 1) disc image from the user's disc and the editor's
/// <see cref="YotdEdits"/>:
/// <list type="bullet">
/// <item>each edited level's data entry is rewritten by <see cref="YearOfTheDragonLevelWriter"/> (only its areas' object
/// files change); every other WAD entry, the level code overlays and the executable are kept byte for byte;</item>
/// <item>the game guards itself against changed code: every level load runs a checksum over most of the executable and the
/// start of the level's code overlay (0x8002CAE8, a 23-bit CRC over 0x80012021-0x80065034 and 0x80074A2C-0x8007B874 that
/// must come out 0), and when it does not, it quietly zeroes a random instruction of the game's code (0x8002AB5C-0x8002AC58).
/// Level data — the ground, the models, the objects — is not checked, so the editor changes only level data and never patches
/// code (nothing to rebalance). The emulator proof compares that code in memory with the disc's after levels load;</item>
/// <item>WAD.WAD keeps its place (sector 500: the game reads its table of 195 (offset, size) pairs from there at boot into
/// 0x8006D9B8 and finds every entry through it) and its order; entries after a level that grew move up, and the table says
/// where. It may grow into the unused sectors before SPEECH.STR (sector 90,000; 8,236 sectors, 16 MB);</item>
/// <item>only sectors whose contents change are written, as Mode 2 Form 1 with fresh EDC and ECC; the ISO directory gives
/// WAD.WAD's new size. With no edits the image is the source image, byte for byte.</item>
/// </list>
/// Gems: every level's placed gems keep the release's sum (the game counts a level finished at its total, which the
/// executable keeps per level in hundreds at 0x80067034 and which also counts the gems the level gives in other ways). The
/// source disc is only read. Refusals are <see cref="InvalidDataException"/>s in words for the user.</summary>
public static class YearOfTheDragonExport
{
    public const int WadLba = 500, RawSector = 2352, UserOffset = 24, User = 2048, TablePairs = 256;

    /// <summary>The problems Build would refuse with, without writing anything (empty: buildable).</summary>
    public static IReadOnlyList<string> Check(YearOfTheDragonDisc disc, YotdEdits edits, YotdForeignSources? foreign = null, ICollection<string>? told = null)
    {
        edits = UpgradeOldGrounds(disc, edits, foreign);
        List<string> problems = [];
        var levels = YearOfTheDragonLevels.Read(disc);
        int objectiveCount = ObjectiveCount(edits);
        var objectives = new YotdObjectivesBuild();
        var powers = new Powers.YotdPowersBuild();
        if (Powers.YotdPowers.Refusal(edits) is { } powerProblem) problems.Add(powerProblem);
        if (YearOfTheDragonHunter.Refusal(edits) is { } playerProblem) problems.Add(playerProblem);
        foreach (var level in levels)
        {
            var levelEdits = edits.OfLevel(level.Index);
            var sky = edits.LookOf(level.Index)?.Sky;
            if (levelEdits.Count == 0 && sky == null) continue;
            try
            {
                var r = WriteLevel(disc, level, levelEdits, sky, foreign, objectiveCount);
                CheckGems(r);
                YearOfTheDragonRandomObjects.CheckRoute(r, levelEdits);
                r = objectives.Level(level, r);
                powers.Level(level, r, levelEdits);
            }
            catch (InvalidDataException e) { problems.Add(e.Message); }
        }
        // Power-ups and shrines, then dragons and orbs: the code every level then carries (Powers.YotdPowers,
        // YearOfTheDragonObjectives).
        if (problems.Count == 0)
            try
            {
                foreach (var (index, data) in powers.GameCode(disc, objectives.Placed)) objectives.Written(index, data);
                if (told != null) foreach (string note in powers.Notes) told.Add(note);
                int? extraHomeSource = edits.NewWorld is { IsEmpty: false } extraHome ? extraHome.Home : null;
                _ = objectives.GameCode(disc, extraHomeSource, foreign?.Spyro1, spyro2: foreign?.Spyro2);
            }
            catch (InvalidDataException e) { problems.Add(e.Message); }
        // Look › Music: the levels' songs (YearOfTheDragonSongs).
        problems.AddRange(YearOfTheDragonSongs.Check(disc, edits));
        if (edits.NewWorld is { IsEmpty: false } world && YearOfTheDragonNewWorld.Refusal(world) is { } worldProblem) problems.Add(worldProblem);
        return problems;
    }

    /// <summary>The edits with every main-area ground made before Spyro drowned in every level (2026-11-29: holes in its
    /// deadly liquids, the fall height under them) upgraded (2026-11-30, no remake: Spyro2.HurtWater.FillHoles): the holes
    /// become deadly sinking ground and the fall height the level's own, so Create BIN gives the level Spyro's sinking. A
    /// level the upgrade would not fit keeps its old ground. The same edits when none needs it (otherwise a copy).</summary>
    public static YotdEdits UpgradeOldGrounds(YearOfTheDragonDisc disc, YotdEdits edits, YotdForeignSources? foreign = null)
    {
        YotdEdits? copy = null;
        foreach (var a in edits.Areas)
        {
            if (a.Area != 0 || a.NewGround is not { IsEmpty: false, FallHeight: not null } ground || a.Level is < 0 or >= YearOfTheDragonLevels.Count) continue;
            var level = YearOfTheDragonLevels.All[a.Level];
            List<Spyro2.Spyro2GroundKindRecord> kinds;
            try
            {
                kinds = ground.Kinds is { } brought ? [.. brought.Select(k => new Spyro2.Spyro2GroundKindRecord(k[0], [.. k.Skip(1)]))]
                    : [.. YearOfTheDragonTerrainCompiler.Terrain(level, YearOfTheDragonLevels.ReadEntry(disc, level)).Kinds];
            }
            catch (InvalidDataException) { continue; }
            if (Spyro2.HurtWater.FillHoles(ground.Sectors, ground.Collision, kinds, level.Name) is not { } filled) continue;
            copy ??= YotdEdits.FromJson(edits.ToJson());
            var g = copy.Areas.First(x => x.Level == a.Level && x.Area == 0 && x.NewGround is not null).NewGround!;
            var (collision, triangles, kindList, fall) = (g.Collision, g.Triangles, g.Kinds, g.FallHeight);
            (g.Collision, g.Triangles, g.Kinds, g.FallHeight) = (filled.Collision, filled.Triangles, filled.Kinds, null);
            try { _ = WriteLevel(disc, level, copy.OfLevel(level.Index), copy.LookOf(level.Index)?.Sky, foreign); }
            catch (InvalidDataException) { (g.Collision, g.Triangles, g.Kinds, g.FallHeight) = (collision, triangles, kindList, fall); }
        }
        return copy ?? edits;
    }

    /// <summary>The level as written (every check but the gem balance), for the tab's preview and refusals.</summary>
    public static YotdLevelWriteResult Preview(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, IEnumerable<YotdAreaEdits> edits, YotdForeignSources? foreign = null) =>
        WriteLevel(disc, level, edits, foreign: foreign);

    /// <summary>Why a level's edits can't be written (every check but the gem balance; null: they can).</summary>
    public static string? Refusal(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, IEnumerable<YotdAreaEdits> edits, YotdForeignSources? foreign = null)
    {
        try { _ = WriteLevel(disc, level, edits, foreign: foreign); return null; }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>Measures a candidate level with its sky and the shared code already present or planned for its campaign.</summary>
    public static string? CampaignRefusal(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdEdits edits,
        YotdForeignSources? foreign, int plannedObjectives = 0, Sky.OtherGameSky? proposedSky = null)
    {
        int objectives = ObjectiveCount(edits, plannedObjectives);
        bool powers = edits.Areas.Any(a => a.Foreign.Any(o => Powers.YotdPowers.IsPowerKind(o.Kind)));
        int reserve = powers ? Powers.YotdPowers.Sector : 0;
        if (edits.NewWorld is { IsEmpty: false } world && world.Home == level.Index)
            reserve += YearOfTheDragonObjectiveCode.Sector;
        try
        {
            var written = WriteLevel(disc, level, edits.OfLevel(level.Index), proposedSky ?? edits.LookOf(level.Index)?.Sky, foreign, objectives);
            YearOfTheDragonRandomObjects.CheckRoute(written, edits.OfLevel(level.Index));
            if (reserve == 0 && objectives == 0) return null;
            byte[] overlay = written.Overlay ?? disc.WadEntry(level.WadEntry + 1);
            int room = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), overlay.Length, level, written.Entry);
            reserve += YearOfTheDragonObjectiveCode.BlockBytesFor(overlay, objectives, room - YearOfTheDragonLevelWriter.MemoryMargin - reserve);
            return room >= YearOfTheDragonLevelWriter.MemoryMargin + reserve ? null
                : $"{level.Name} needs {reserve:N0} bytes for the campaign's shared code and has {Math.Max(0, room - YearOfTheDragonLevelWriter.MemoryMargin):N0} free.";
        }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>Why Add Object cannot offer one more of a kind in an area of a level (null: it can), its edits as given. The
    /// level is written with the object at a place of no meaning, so where it stands is not judged: it is put down, and its way
    /// checked, afterwards.</summary>
    public static string? AddRefusal(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, int area, string editsJson, string kind, YotdForeignSources? foreign) =>
        CampaignRefusal(disc, level, AddTrial(level, area, editsJson, kind), foreign);

    internal static YotdEdits AddTrial(YearOfTheDragonLevel level, int area, string editsJson, string kind)
    {
        var trial = YotdEdits.FromJson(editsJson);
        foreach (var a in trial.OfLevel(level.Index))
            if (a.NewGround is { } ground) ground.CheckCompletion = false;
        trial.For(new YearOfTheDragonArea(level, area)).AddForeign(kind, new(4096, 4096, 64), 0);
        return trial;
    }

    private static int ObjectiveCount(YotdEdits edits, int plannedObjectives = 0)
    {
        int count = Math.Max(plannedObjectives, edits.Areas.SelectMany(a => a.Foreign).Count(o => YearOfTheDragonObjectives.KindOf(o.Kind) != null));
        return Math.Min(count, YearOfTheDragonObjectiveCode.MaxObjectives);
    }

    internal const int CompactRescueDetail = DragonRescueAppearance.SmallestModel;
    private const int SilentRescueDetail = CompactRescueDetail + 1;

    /// <summary>A level's edits written into its data entry, with the memory check. The brought containers and creatures sound
    /// like the level's own kinds when their own sounds' settings are what the level has no memory for, or what a dragon's
    /// rescue would have to be cut for.</summary>
    internal static YotdLevelWriteResult WriteLevel(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, IEnumerable<YotdAreaEdits> edits,
        Sky.OtherGameSky? sky = null, YotdForeignSources? foreign = null, int objectiveCount = 0, int rescueDetail = 0,
        int? dialoguePoseCount = null, bool shareRescueFaces = false)
    {
        var list = edits.ToList();
        bool sounds = list.SelectMany(a => a.Foreign).Any(o => YearOfTheDragonForeign.Find(o.Kind)?.Role is YotdForeignRole.Holder or YotdForeignRole.Fodder or YotdForeignRole.Enemy);
        YotdLevelWriteResult Write(bool springGems) =>
            SoundsLast(sounds, own => WriteLevelOnce(disc, level, list, sky, foreign, objectiveCount, rescueDetail, dialoguePoseCount, shareRescueFaces, own, springGems));
        return SpringsLast(list.SelectMany(a => a.Foreign).Any(YearOfTheDragonForeign.IsSpringChest), Write);
    }

    /// <summary>A level written with the brought kinds' own sounds, or without them (<paramref name="write"/> false) when the
    /// memory they take refuses the level or cuts a dragon's rescue: the sounds are optional, the rescue is not.</summary>
    internal static YotdLevelWriteResult SoundsLast(bool sounds, Func<bool, YotdLevelWriteResult> write)
    {
        YotdLevelWriteResult result;
        try { result = write(true); }
        catch (InvalidDataException e) when (sounds && e.Message.Contains("memory", StringComparison.Ordinal)) { return write(false); }
        if (!sounds || !result.RescueCut) return result;
        var quiet = write(false);
        return (quiet.RescueDetail, quiet.RescueScene) == (result.RescueDetail, result.RescueScene) ? result : quiet;
    }

    /// <summary>A level written with the gems its spring chests throw up (an object each), or without them
    /// (<paramref name="write"/> false: a hit opens those chests) when the level is refused with them: a level that was built before
    /// the gems came along (2026-12-23) is still built.</summary>
    internal static T SpringsLast<T>(bool springs, Func<bool, T> write)
    {
        try { return write(true); }
        catch (InvalidDataException) when (springs) { return write(false); }
    }

    /// <summary>A level's edits written into its data entry, with the memory check.</summary>
    internal static YotdLevelWriteResult WriteLevelOnce(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, IEnumerable<YotdAreaEdits> edits,
        Sky.OtherGameSky? sky = null, YotdForeignSources? foreign = null, int objectiveCount = 0, int rescueDetail = 0,
        int? dialoguePoseCount = null, bool shareRescueFaces = false, bool ownSounds = true, bool springGems = true)
    {
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        var requestedEdits = edits.ToList();
        // Whoever gives an egg in the game itself that is won another way here leaves the level (YearOfTheDragonTasks).
        var list = YearOfTheDragonTasks.WithoutGivers(level, entry, requestedEdits);
        bool hasRescue = list.Any(e => e.Foreign.Any(o => o.Kind == YearOfTheDragonObjectives.Dragon.Key));
        // A new ground first (the main area's ground file, then its objects on it), then Look › Sky, then objects of other
        // games: the memory left is the new entry's.
        bool newGround = false;
        if (list.FirstOrDefault(e => e.Area == 0 && e.NewGround is { IsEmpty: false }) is { NewGround: { } ground })
        {
            entry = YearOfTheDragonTerrainCompiler.Write(level, entry, ground);
            newGround = true;
        }
        // Look › Sky: another game's sky in the level's ground file first (YearOfTheDragonSkies); the memory left is the new entry's.
        entry = YearOfTheDragonSkies.Apply(level, entry, sky);
        int room = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntry(level.WadEntry + 1).Length, level, entry);
        if (newGround && room < YearOfTheDragonLevelWriter.MemoryMargin)
            throw new InvalidDataException($"{level.Name} has no memory for its new ground: the level would leave {Math.Max(0, room):N0} bytes free below the game's drawing buffers and needs {YearOfTheDragonLevelWriter.MemoryMargin:N0}. Make the random level again smaller or simpler.");
        if (sky != null && room < YearOfTheDragonLevelWriter.MemoryMargin)
            throw new InvalidDataException($"{level.Name} has no memory for the sky of {sky.Name}: with it the level would leave {Math.Max(0, room):N0} bytes free below the game's drawing buffers and needs {YearOfTheDragonLevelWriter.MemoryMargin:N0}. Choose a smaller sky.");
        byte[]? overlay = null;
        YotdForeignReport? report = null;
        void RoomForCode(string what)
        {
            room = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), overlay!.Length, level, entry);
            if (room < YearOfTheDragonLevelWriter.MemoryMargin)
                throw new InvalidDataException($"{level.Name} has no memory left for the code that {what} ({YearOfTheDragonDoorGates.Sector:N0} bytes): make its random level again smaller or simpler.");
        }
        if (list.Any(e => e.Foreign.Count > 0))
        {
            // Objects of other games: their models, pictures and classes next (YearOfTheDragonForeignWriter), then their records.
            byte[] skyEntry = entry;
            byte[] release = disc.WadEntry(level.WadEntry + 1);
            byte[] executable = disc.Executable(), shared = disc.WadEntry(0);
            var requested = list;
            int maximumDetailStep = dialoguePoseCount.HasValue ? rescueDetail : hasRescue ? SilentRescueDetail : 0;
            for (int detail = rescueDetail; ; detail++)
            {
                (entry, overlay, list, report) = YearOfTheDragonForeignWriter.Prepare(level, skyEntry, release, executable,
                    requested, foreign, detail, dialoguePoseCount, shareRescueFaces, ownSounds, springGems);
                room = YearOfTheDragonMemory.Room(executable, shared, release.Length, level, entry);
                if (room >= YearOfTheDragonLevelWriter.MemoryMargin)
                {
                    rescueDetail = detail;
                    break;
                }
                if (detail == maximumDetailStep)
                {
                    int before = YearOfTheDragonMemory.Room(executable, shared, release.Length, level, skyEntry);
                    throw new InvalidDataException($"{level.Name} has no memory left for the objects from other games: their models take {report!.ModelBytes:N0} bytes and the level has {Math.Max(0, before - YearOfTheDragonLevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Bring fewer kinds of them (creatures cost the most), or put them in a level with more room.");
                }
            }
            if (overlay.AsSpan().SequenceEqual(release)) overlay = null;
        }
        // A new ground's sub-area doorways that keep a condition (a friend's, Moneybags'): the door code in the level's overlay.
        if (list.FirstOrDefault(e => e.Area == 0)?.NewGround is { } doors && YearOfTheDragonDoorGates.Needed(doors))
        {
            overlay = YearOfTheDragonDoorGates.AddToOverlay(overlay ?? disc.WadEntry(level.WadEntry + 1), level.Name);
            room = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), overlay.Length, level, entry);
            if (room < YearOfTheDragonLevelWriter.MemoryMargin)
                throw new InvalidDataException($"{level.Name} has no memory left for the code that keeps its doorways shut until a friend comes or Moneybags is paid ({YearOfTheDragonDoorGates.Sector:N0} bytes): make its random level again smaller or simpler.");
        }
        // People who wait for a moving piece of the old ground, or for a Zoe Spyro never met, wait no longer, and Frozen Altars' snowmen melt in his flame (YearOfTheDragonWaits).
        if (newGround)
        {
            byte[] code = overlay ?? disc.WadEntry(level.WadEntry + 1);
            if (YearOfTheDragonWaits.AsksForPieces(code)) entry = YearOfTheDragonWaits.WithPieceAtRest(entry, level);
            byte[] free = YearOfTheDragonWaits.AddRoutines(code, level.Name);
            if (!ReferenceEquals(free, code)) { overlay = free; RoomForCode("lets its people go on without the old ground"); }
        }
        // Spyro the Dragon's deadly liquids in a level without sinking of its own: Charmed Ridge's sinking (the code, and
        // Spyro's sinking piece when the memory allows; YearOfTheDragonSinkDeath).
        if (list.FirstOrDefault(e => e.Area == 0)?.NewGround is { } sinking && YearOfTheDragonSinkDeath.Wanted(sinking)
            && disc.WadEntry(level.WadEntry + 1) is { } released && !YearOfTheDragonSinkDeath.Native(released, YearOfTheDragonLevels.ReadEntry(disc, level), level))
        {
            byte[] exe = disc.Executable(), shared = disc.WadEntry(0);
            (overlay, entry, _) = YearOfTheDragonSinkDeath.Apply(level, overlay ?? released, entry,
                YearOfTheDragonLevels.ReadEntry(disc, YearOfTheDragonLevels.All[YearOfTheDragonSinkDeath.PieceSource]), (bytes, e) => YearOfTheDragonMemory.Room(exe, shared, bytes, level, e),
                YearOfTheDragonLevels.ReadEntry(disc, YearOfTheDragonLevels.All[YearOfTheDragonSinkDeath.SpraySource]),
                sinking.Spray is [var uvPalette, var uvPage] ? ((uint)uvPalette, (uint)uvPage) : null);
            room = YearOfTheDragonMemory.Room(exe, shared, overlay.Length, level, entry);
        }
        // Supercharge ground in a level whose own code has no supercharge: Icy Peak's states 61 and 25 (his supercharged run
        // and jump) and their pieces (YearOfTheDragonSupercharge). After the sinking: its wrappers then go on to the sinking's.
        if (disc.WadEntry(level.WadEntry + 1) is { } own && YearOfTheDragonSupercharge.Wanted(own, list))
        {
            byte[] exe = disc.Executable(), shared = disc.WadEntry(0);
            (overlay, entry) = YearOfTheDragonSupercharge.Apply(level, overlay ?? own, entry,
                disc.WadEntry(YearOfTheDragonLevels.All[YearOfTheDragonSupercharge.CodeDonor].WadEntry + 1),
                YearOfTheDragonLevels.ReadEntry(disc, YearOfTheDragonLevels.All[YearOfTheDragonSupercharge.PieceDonor]), (bytes, e) => YearOfTheDragonMemory.Room(exe, shared, bytes, level, e));
            room = YearOfTheDragonMemory.Room(exe, shared, overlay.Length, level, entry);
        }
        // Seashell Shore begins under water; its new ground doesn't (YearOfTheDragonDryStart, the first to hear of a new state).
        if (newGround && level.Index == YearOfTheDragonDryStart.Level)
        {
            byte[] original = disc.WadEntry(level.WadEntry + 1);
            overlay = YearOfTheDragonDryStart.Apply(overlay ?? original, original);
            RoomForCode("starts Spyro on dry ground");
        }
        // Metal chests (Spyro the Dragon's, as baskets): only a supercharged Spyro breaks them (YearOfTheDragonSupercharge.Guard).
        if (YearOfTheDragonSupercharge.ChestClasses(report) is { Count: > 0 } chests)
        {
            overlay = YearOfTheDragonSupercharge.GuardChests(overlay ?? disc.WadEntry(level.WadEntry + 1), level.Name, chests);
            room = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), overlay.Length, level, entry);
            if (room < YearOfTheDragonLevelWriter.MemoryMargin)
                throw new InvalidDataException($"{level.Name} has no memory left for the code that lets only a supercharged Spyro break its metal chest ({YearOfTheDragonSupercharge.Sector:N0} bytes): take something out of {level.Name}.");
        }
        // Spyro the Dragon's chests that open their own way (Spyro2.ChestGuard): before the basket's code.
        if (YearOfTheDragonForeignWriter.OwnOpenings(report) is { Count: > 0 } openings)
        {
            overlay = YearOfTheDragonForeignWriter.GuardOpenings(overlay ?? disc.WadEntry(level.WadEntry + 1), level.Name, openings,
                report!.Kinds.FirstOrDefault(k => k.Kind == YearOfTheDragonForeign.SpringGem.Key)?.Class ?? 0);
            room = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), overlay.Length, level, entry);
            if (room < YearOfTheDragonLevelWriter.MemoryMargin)
                throw new InvalidDataException($"{level.Name} has no memory left for the code that opens Spyro the Dragon's chests as in their own game ({YearOfTheDragonSupercharge.Sector:N0} bytes): take something out of {level.Name}.");
        }
        // The fly-in (YearOfTheDragonFlyIn): its basket and gem slots added to the main area as props of free classes.
        var flyMain = list.FirstOrDefault(e => e.Area == 0);
        (int Basket, int Gem, int Source)? fly = null;
        if (YearOfTheDragonFlyIn.Wanted(flyMain) && YearOfTheDragonFlyIn.Refusal(level) is null)
        {
            var mainData = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
            int source = YearOfTheDragonFlyIn.ChestClasses.FirstOrDefault(c => mainData.Models.Any(m => m.Class == c && m.Slot > 0), -1);
            if (source < 0) throw new InvalidDataException($"{level.Name} has no basket, vase or bottle for its fly-in's gems to go into.");
            var used = mainData.Objects.Select(o => o.Class).Concat(mainData.Models.Select(m => m.Class))
                .Concat(report?.Kinds.Select(k => k.Class) ?? []).Concat(list.SelectMany(e => e.Added).Where(a => a.Patch is not null).Select(a => a.Patch!.Class));
            var aliases = YearOfTheDragonFlyIn.FreeAliases(used, 2);
            list = [.. list.Select(e => e.Area == 0 ? YearOfTheDragonFlyIn.WithStandIns(e, mainData, aliases) : e)];
            fly = (aliases[0], aliases[1], source);
        }
        YotdLevelWriteResult result;
        try
        {
            result = YearOfTheDragonLevelWriter.Apply(level, entry, list, room, other => YearOfTheDragonLevels.ReadEntry(disc, other));
        }
        catch (InvalidDataException e) when (dialoguePoseCount == null && hasRescue && rescueDetail < SilentRescueDetail
            && e.Message.Contains("has no memory left for these additions:", StringComparison.Ordinal))
        {
            return WriteLevelOnce(disc, level, requestedEdits, sky, foreign, objectiveCount, rescueDetail + 1, ownSounds: ownSounds, springGems: springGems);
        }
        result = report is null ? result with { Overlay = overlay ?? result.Overlay } : result with { Gems = result.Gems + report.Gems, Overlay = overlay, Foreign = report };
        // People the new ground ends in front of turn to where Spyro can stand and talk to them (YearOfTheDragonTalkGround).
        if (list.Any(e => e.Area == 0 && e.NewGround is { IsEmpty: false })) result = result with { Entry = YearOfTheDragonTalkGround.Apply(level, result.Entry) };
        // Lines about what the old ground had (YearOfTheDragonTalk).
        if (list.FirstOrDefault(e => e.Area == 0)?.NewGround is { IsEmpty: false } anew) result = YearOfTheDragonTalk.Write(level, disc.WadEntry(level.WadEntry + 1), result, anew);
        // New objectives (YearOfTheDragonTasks): their people and animals after the main area's objects, and their program.
        if (list.FirstOrDefault(e => e.Area == 0)?.NewGround?.Tasks is { Count: > 0 } tasks)
        {
            result = YearOfTheDragonTasks.Write(level, YearOfTheDragonLevels.ReadEntry(disc, level), disc.WadEntry(level.WadEntry + 1), result, tasks);
            int left = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), result.Overlay!.Length, level, result.Entry);
            if (left < YearOfTheDragonLevelWriter.MemoryMargin && dialoguePoseCount == null && hasRescue && rescueDetail < SilentRescueDetail)
                return WriteLevelOnce(disc, level, requestedEdits, sky, foreign, objectiveCount, rescueDetail + 1, ownSounds: ownSounds, springGems: springGems);
            if (left < YearOfTheDragonLevelWriter.MemoryMargin)
                throw new InvalidDataException($"{level.Name} has no memory left for its new objectives: take one of them, or something else, out of {level.Name}.");
            result = result with { MemoryGrowth = result.MemoryRoom - left };
        }
        if (fly is { } f)
        {
            var foreignGems = (report?.Kinds ?? []).Where(k => YearOfTheDragonForeign.Find(k.Kind)?.Role == YotdForeignRole.Gem).ToDictionary(k => k.Class, k => k.Class);
            var (flyEntry, plan) = YearOfTheDragonFlyIn.Finish(level, result.Entry, Generation.GeneratedNames.Of(list.FirstOrDefault(e => e.Area == 0)?.NewGround?.Name) ?? level.Name, f.Basket, f.Gem, f.Source, foreignGems);
            byte[] code = YearOfTheDragonFlyIn.AddToOverlay(result.Overlay ?? disc.WadEntry(level.WadEntry + 1), level.Name, plan);
            int left = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), code.Length, level, flyEntry);
            if (left < YearOfTheDragonLevelWriter.MemoryMargin && dialoguePoseCount == null && hasRescue && rescueDetail < SilentRescueDetail)
                return WriteLevelOnce(disc, level, requestedEdits, sky, foreign, objectiveCount, rescueDetail + 1, ownSounds: ownSounds, springGems: springGems);
            if (left < YearOfTheDragonLevelWriter.MemoryMargin)
                throw new InvalidDataException($"{level.Name} has no memory left for its fly-in (the basket, its gems and the code): turn the fly-in off for {level.Name}, or take something out of it.");
            result = result with { Entry = flyEntry, Overlay = code, MemoryGrowth = result.MemoryRoom - left };
        }
        if (report != null && result.Overlay is { } existing)
        {
            byte[] code = JapanesePickups.ThirdGame(existing, level, result.Entry, report, out var eggBits);
            if (code != existing)
            {
                int left = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), code.Length, level, result.Entry);
                if (left < YearOfTheDragonLevelWriter.MemoryMargin && dialoguePoseCount == null && hasRescue && rescueDetail < SilentRescueDetail)
                    return WriteLevelOnce(disc, level, requestedEdits, sky, foreign, objectiveCount, rescueDetail + 1, ownSounds: ownSounds, springGems: springGems);
                if (left < YearOfTheDragonLevelWriter.MemoryMargin)
                    throw new InvalidDataException($"{level.Name} needs more memory for the Japanese egg hunt and signs. Take something out of the level.");
                result = result with { Overlay = code, DragonflyBits = eggBits };
            }
        }
        int rescueScene = -1;
        bool rescueCut = hasRescue && rescueDetail > 0;
        if (dialoguePoseCount == null && objectiveCount > 0 && hasRescue && rescueDetail < SilentRescueDetail)
        {
            byte[] exe = disc.Executable(), shared = disc.WadEntry(0), release = disc.WadEntry(level.WadEntry + 1);
            bool hasCaption = DragonRescueCaption.ForSource(foreign?.Spyro1) != null;
            bool hasDialogue = foreign?.Spyro1 is { } source && DragonRescueAppearance.Model(source).Dialogue != null;
            const int minimum = YearOfTheDragonLevelWriter.MemoryMargin;
            int SceneRoom(YotdLevelWriteResult write)
            {
                byte[] code = write.Overlay ?? release;
                int free = YearOfTheDragonMemory.Room(exe, shared, code.Length, level, write.Entry) - minimum;
                return free - YearOfTheDragonObjectiveCode.BlockBytesFor(code, objectiveCount, free);
            }
            YearOfTheDragonRescueCamera.Scene SceneOf(YotdLevelWriteResult write, int remaining, int detail) =>
                YearOfTheDragonRescueCamera.BestScene(write.Overlay ?? release, remaining, hasCaption,
                    hasDialogue && detail < SilentRescueDetail);

            var preferred = hasDialogue
                ? hasCaption ? YearOfTheDragonRescueCamera.Scene.Speech : YearOfTheDragonRescueCamera.Scene.CompactSpeech
                : hasCaption ? YearOfTheDragonRescueCamera.Scene.Named : YearOfTheDragonRescueCamera.Scene.Camera;
            int roomForScene = SceneRoom(result);
            var current = SceneOf(result, roomForScene, rescueDetail);
            rescueScene = (int)current;
            rescueCut |= current < preferred;
            if (current < preferred)
            {
                // Lower the model detail when that gives the rescue back part of its performance.
                try
                {
                    var reduced = WriteLevelOnce(disc, level, requestedEdits, sky, foreign, objectiveCount, rescueDetail + 1, ownSounds: ownSounds, springGems: springGems);
                    if (roomForScene < 0 || SceneOf(reduced, SceneRoom(reduced), reduced.RescueDetail) > current) return reduced;
                }
                catch (InvalidDataException) when (roomForScene >= 0) { }
            }
        }
        // Apply this cosmetic layer last, after the budget for all gameplay objects,
        // dialogue and scripted events has been accounted for.
        if (requestedEdits.FirstOrDefault(e => e.Area == 0)?.NewGround is { IsEmpty: false, FloorTint: { } tint } made)
        {
            var file = YearOfTheDragonAreaData.Subfiles(result.Entry, level.Name)[1];
            int padding = file.Size - YearOfTheDragonMemory.Kept(result.Entry.AsSpan(file.Offset, file.Size));
            int spare = result.MemoryRoom - result.MemoryGrowth - YearOfTheDragonLevelWriter.MemoryMargin;
            var (backed, extra) = Sky.NativeSkyBelow.BackSequel(result.Entry, tint, padding, spare,
                () => YearOfTheDragonSkies.Read(level, result.Entry), block => YearOfTheDragonSkies.Replace(level, result.Entry, block), made.SeaTint, made.TintWhole == true);
            if (extra > 0) result = result with { Entry = backed, MemoryGrowth = result.MemoryGrowth + extra };
        }
        if (result.Overlay is { } written) CheckCode(disc.WadEntry(level.WadEntry + 1), written, level.Name);
        return result with { RescueDetail = rescueDetail, RescueScene = rescueScene, RescueCut = rescueCut };
    }

    /// <summary>A level's own code, from the first word the game adds up to the class table behind it, is the release's
    /// (<see cref="YearOfTheDragonWaits"/>: somebody in the level adds it up, and the level spoils the game when it is not).</summary>
    internal static void CheckCode(byte[] release, byte[] written, string name)
    {
        int first = (int)(YearOfTheDragonWaits.CheckedStart - YearOfTheDragonForeignWriter.OverlayBase);
        _ = YearOfTheDragonForeignWriter.ClassTable(release, name, out int table);
        if (written.Length < release.Length || !written.AsSpan(first, table - first).SequenceEqual(release.AsSpan(first, table - first)))
            throw new InvalidOperationException($"{name}'s own code would change, which the game notices.");
    }

    /// <summary>Refuses a level whose placed gems no longer add up to the release's.</summary>
    public static void CheckGems(YotdLevelWriteResult result)
    {
        if (result.Gems == result.ReleaseGems) return;
        string name = result.Level.Name;
        throw new InvalidDataException(result.ReleaseGems == 0
            ? $"{name}'s gems would add up to {result.Gems}, but the game places none there: take out the gems added to it."
            : $"{name}'s placed gems would add up to {result.Gems}, not {result.ReleaseGems}. The game counts the level finished only when Spyro has all of its gems, so they must add up as before: change gem values, or add or take out gems, until they add up to {result.ReleaseGems} (now {(result.Gems < result.ReleaseGems ? $"{result.ReleaseGems - result.Gems} short" : $"{result.Gems - result.ReleaseGems} too many")}).");
    }

    /// <summary>Writes the edited image to <paramref name="outputBin"/> and a .cue beside it. Refuses an output path that is
    /// the source image.</summary>
    public static YotdExportResult Build(string sourceDisc, YotdEdits edits, string outputBin, YotdForeignSources? foreign = null)
    {
        string source = Path.GetFullPath(sourceDisc), output = Path.GetFullPath(outputBin);
        if (string.Equals(source, output, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a new file for the built game; the editor never writes to your Year of the Dragon disc.");
        if (!output.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The built game must be saved as a .bin file (a .cue is written beside it).");
        var disc = new YearOfTheDragonDisc(source);
        var levels = YearOfTheDragonLevels.Read(disc);
        edits = UpgradeOldGrounds(disc, edits, foreign);

        Dictionary<int, byte[]> replaced = [];
        List<YotdExportLevel> written = [];
        List<HuntEgg> hunt = [];
        var rescues = new List<(IReadOnlyList<YotdAreaEdits> Edits, YotdLevelWriteResult Written, int ReportIndex)>();
        int objectiveCount = ObjectiveCount(edits);
        var objectives = new YotdObjectivesBuild();
        var powers = new Powers.YotdPowersBuild();
        if (Powers.YotdPowers.Refusal(edits) is { } powerProblem) throw new InvalidDataException(powerProblem);
        foreach (var level in levels)
        {
            var levelEdits = edits.OfLevel(level.Index);
            var sky = edits.LookOf(level.Index)?.Sky;
            if (levelEdits.Count == 0 && sky == null) continue;
            var r = WriteLevel(disc, level, levelEdits, sky, foreign, objectiveCount);
            CheckGems(r);
            YearOfTheDragonRandomObjects.CheckRoute(r, levelEdits);
            // Dragons and orbs: each given its collected bit (YearOfTheDragonObjectives); power shrines theirs (Powers.YotdPowers).
            r = objectives.Level(level, r);
            r = powers.Level(level, r, levelEdits);
            int releaseBytes = disc.WadEntry(level.WadEntry).Length;
            if (YearOfTheDragonObjectives.ClassesOf(r.Foreign).ContainsKey(YotdObjectiveKind.Dragon)) rescues.Add((levelEdits, r, written.Count));
            if (!r.Entry.AsSpan().SequenceEqual(YearOfTheDragonLevels.ReadEntry(disc, level))) replaced[level.WadEntry] = r.Entry;
            if (r.Overlay is { } code) replaced[level.WadEntry + 1] = code;
            hunt.AddRange(r.DragonflyBits.Select(bit => new HuntEgg(level.Index, bit)));
            written.Add(new(level, r.Areas, r.Gems, r.ReleaseGems, r.MemoryGrowth, r.MemoryRoom, r.Entry.Length, releaseBytes));
        }
        // The skies seen in the homeworlds' doorways and on the way into the levels, in their own places (YearOfTheDragonDoorwaySkies).
        YearOfTheDragonDoorwaySkies.Apply(disc, edits, levels, replaced);
        // Power-ups and shrines: their program in every level's overlay, before the dragons' and orbs' (whose program the
        // Atlas finds as the overlay's last block).
        foreach (var (index, data) in powers.GameCode(disc, objectives.Placed)) { replaced[index] = data; objectives.Written(index, data); }
        // Dragons and orbs: the program in every level's overlay and the Atlas's hooks.
        int? extraHomeSource = edits.NewWorld is { IsEmpty: false } extraHome ? extraHome.Home : null;
        void InstallObjectiveCode(bool allowCompactHud, bool allowOrbHud = true)
        {
            foreach (var (index, data) in objectives.GameCode(disc, extraHomeSource, foreign?.Spyro1, allowCompactHud, allowOrbHud ? foreign?.Spyro2 : null)) replaced[index] = data;
            // The extra homeworld (YearOfTheDragonNewWorld): copies of the levels as written above in the game's three empty
            // level places (rows 171-176), and the entrance homeworld's doorway leading to it.
            if (edits.NewWorld is { IsEmpty: false } world)
            {
                byte[] DataOf(int i) => replaced.TryGetValue(levels[i].WadEntry, out var d) ? d : disc.WadEntry(levels[i].WadEntry);
                byte[] CodeOf(int i) => replaced.TryGetValue(levels[i].WadEntry + 1, out var c) ? c : disc.WadEntry(levels[i].WadEntry + 1);
                foreach (var (row, data) in YearOfTheDragonNewWorld.Entries(world, DataOf, CodeOf)) replaced[row] = data;
                // The new homeworld's code is a sector longer than its source's (its program): it must still fit in memory.
                var (homeData, homeCode) = YearOfTheDragonNewWorld.Rows(YearOfTheDragonNewWorld.HomeIndex);
                var home = levels[world.Home];
                int room = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), replaced[homeCode].Length, home, replaced[homeData]);
                if (room < 0)
                    throw new InvalidDataException($"The extra homeworld (a copy of {home.Name}) needs {(-room + 1023) / 1024:N0} KB more memory than the game has with its program: take something out of {home.Name}, or leave the extra homeworld out.");
            }
        }
        InstallObjectiveCode(allowCompactHud: true);
        // (The extra homeworld's copies hold their source's dragonfly eggs, in bits of their own: JapanesePickups.)
        if (edits.NewWorld is { IsEmpty: false } copies) hunt.AddRange(YearOfTheDragonNewWorld.Copied(copies, hunt));

        int imageEnd = YearOfTheDragonSongs.ImageSectors(source);
        var (songs, songProblem) = YearOfTheDragonSongs.Plan(edits, imageEnd);
        if (songProblem != null) throw new InvalidDataException(songProblem);
        var dialogue = objectives.Placed.Any(o => o.Kind == YotdObjectiveKind.Dragon)
            ? Objectives.DragonRescueDialogue.ForSource(foreign?.Spyro1) : null;

        using var input = File.OpenRead(source);
        var layout = DiscImage.DetectLayout(input);
        var (wadLba, wadSize, rootRecord, nextLba) = Locate(input, layout);
        if (wadLba != WadLba) throw new InvalidDataException("This Year of the Dragon disc's WAD.WAD is not where the game reads it.");
        byte[] head = DiscImage.ReadFileBytes(input, layout, wadLba, 0, User);
        var old = Table(head);
        int entries = Entries(old);
        var sizes = old.Select((e, i) => replaced.TryGetValue(i, out var r) ? r.Length : e.Size).ToArray();
        var table = Layout(old, sizes, entries);
        int End() => table.Take(entries).Where(e => e.Size > 0).Select(e => e.Offset + Align(e.Size)).DefaultIfEmpty(0).Max();
        int roomOnDisc = (nextLba - wadLba) * User - End();
        if (roomOnDisc < 0 && replaced.Remove(0))
        {
            // The compact presentation spends one disc sector. Keep speech and the level edits
            // when the image has no room for that extra sector.
            InstallObjectiveCode(allowCompactHud: false);
            sizes[0] = old[0].Size;
            table = Layout(old, sizes, entries);
            roomOnDisc = (nextLba - wadLba) * User - End();
        }
        if (roomOnDisc < 0 && replaced.Remove(YearOfTheDragonOrbHud.PicturesEntry))
        {
            // The orb counter's pictures take 32 KB. The levels go before them.
            InstallObjectiveCode(allowCompactHud: false, allowOrbHud: false);
            sizes = old.Select((e, i) => replaced.TryGetValue(i, out var r) ? r.Length : e.Size).ToArray();
            table = Layout(old, sizes, entries);
            roomOnDisc = (nextLba - wadLba) * User - End();
        }
        int speechStart = dialogue?.Bind(songs?.ImageSectors ?? imageEnd, YearOfTheDragonSongs.MaxImageSectors, replaced.Values) ?? 0;
        // Keep the installed code and its objective bits. Use as many source poses as the installed scene can hold.
        foreach (var (levelEdits, compact, index) in rescues)
        {
            var level = compact.Level;
            if (speechStart == 0 || compact.RescueDetail == SilentRescueDetail) continue;
            byte[] code = replaced[level.WadEntry + 1];
            if (!DragonRescueDialogue.HasVoice(code)) continue;
            const int full = DragonRescueAppearance.FullDialogueFrameCount;
            var profiles = DragonRescueAppearance.DialoguePoses;
            int expanded = DragonRescueAppearance.DialogueFrameCount(DragonRescueAppearance.ExpandedCompactPoses);
            bool supportsExpanded = YearOfTheDragonObjectiveCode.ReadBlock(code) is { } block
                && YearOfTheDragonRescueCamera.CompactShots(code, block.Start);
            (int Poses, bool ShareFaces)[] upgrades = compact.RescueDetail == CompactRescueDetail
                ? [(full, true), (DragonRescueAppearance.DialogueFrameCount(profiles[^1]), true), (expanded, true),
                    (DragonRescueAppearance.DialogueFrameCount(profiles[1]), true)]
                : [(full, false), (full, true)];
            foreach (var (poses, shareFaces) in upgrades)
            {
                if (poses == expanded && !supportsExpanded) continue;
                YotdLevelWriteResult complete;
                var staged = new YotdObjectivesBuild();
                var stagedPowers = new Powers.YotdPowersBuild();
                try
                {
                    complete = WriteLevel(disc, level, levelEdits, edits.LookOf(level.Index)?.Sky, foreign,
                        rescueDetail: compact.RescueDetail, dialoguePoseCount: poses, shareRescueFaces: shareFaces);
                    complete = stagedPowers.Level(level, staged.Level(level, complete), levelEdits);
                }
                catch (InvalidDataException) { continue; }
                int extra = Align(complete.Entry.Length) - Align(compact.Entry.Length);
                if (extra > roomOnDisc || !compact.Overlay.AsSpan().SequenceEqual(complete.Overlay)
                    || !staged.Placed.SequenceEqual(objectives.Placed.Where(p => p.Level == level.Index))
                    || !stagedPowers.Placed.SequenceEqual(powers.Placed.Where(p => p.Level == level.Index))) continue;
                int dragonClass = YearOfTheDragonObjectives.ClassesOf(complete.Foreign)[YotdObjectiveKind.Dragon];
                var area = YearOfTheDragonAreaData.Parse(YearOfTheDragonAreas.Of(level)[0], complete.Entry);
                if (area.FindModel(dragonClass) is not { } dragon) continue;
                var model = area.ModelBlock.AsSpan(dragon.Offset, dragon.Length);
                if (DragonRescueAppearance.RescueFrameCount(model) != poses
                    || DragonRescueDialogue.LocalDeparture(model) != DragonRescueDialogue.ReadLocalDeparture(code)) continue;
                int room = YearOfTheDragonMemory.Room(disc.Executable(), disc.WadEntry(0), code.Length, level, complete.Entry);
                if (room < YearOfTheDragonLevelWriter.MemoryMargin) continue;
                replaced[level.WadEntry] = complete.Entry;
                sizes[level.WadEntry] = complete.Entry.Length;
                written[index] = written[index] with { EntryBytes = complete.Entry.Length, MemoryGrowth = complete.MemoryGrowth };
                roomOnDisc -= extra;
                break;
            }
        }
        // (The levels written once more with a fuller rescue get their doorway's picture again; the rest is as it was.)
        if (rescues.Count > 0) YearOfTheDragonDoorwaySkies.Apply(disc, edits, levels, replaced);
        table = Layout(old, sizes, entries);
        int newSize = Math.Max(wadSize, End());
        int sectors = (newSize + User - 1) / User, oldSectors = (wadSize + User - 1) / User;
        if (wadLba + sectors > nextLba)
            throw new InvalidDataException($"The edited levels need {(newSize - wadSize) / 1024:N0} KB more disc space than the {((long)(nextLba - wadLba) * User - wadSize) / 1024:N0} KB free before the game's speech and music.");

        // Size the two primitive lists only after all model, overlay, dialogue and shared-data changes.
        // The extra world's tables inherit the source settings, including the home with a longer program.
        byte[] executable = disc.Executable(), shared = replaced.TryGetValue(0, out var finalShared) ? finalShared : disc.WadEntry(0);
        for (int i = 0; i < written.Count; i++)
        {
            var level = written[i].Level;
            if (!edits.OfLevel(level.Index).Any(a => a.Area == 0 && a.NewGround is { IsEmpty: false })) continue;
            int row = level.WadEntry;
            byte[] entry = replaced.TryGetValue(row, out var built) ? built : YearOfTheDragonLevels.ReadEntry(disc, level);
            int bytes = replaced.TryGetValue(row + 1, out var overlay) ? overlay.Length : disc.WadEntry(row + 1).Length;
            int room = YearOfTheDragonMemory.Room(executable, shared, bytes, level, entry);
            if (extraHomeSource == level.Index)
            {
                var (dataRow, codeRow) = YearOfTheDragonNewWorld.Rows(YearOfTheDragonNewWorld.HomeIndex);
                room = Math.Min(room, YearOfTheDragonMemory.Room(executable, shared, replaced[codeRow].Length, level, replaced[dataRow]));
            }
            if (room < 0) throw new InvalidDataException($"{level.Name} is too large for its drawing buffers. Make a smaller layout.");
            byte original = executable[YearOfTheDragonMemory.BufferTableOffset + level.Index];
            written[i] = written[i] with { DrawingKiB = YearOfTheDragonMemory.DrawingSize(original, room) };
        }

        // Hunter or Ripto in Spyro's place (YearOfTheDragonHunter): over everything the levels were given, in the same sizes.
        if (YearOfTheDragonHunter.Chosen(edits)) YearOfTheDragonHunter.Apply(disc, edits, levels, replaced);

        string? folder = Path.GetDirectoryName(output);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = output + "." + Guid.NewGuid().ToString("N") + ".part";
        // A disc image kept read-only (as copied from a CD, or protected) gives its copy the same mode: the copy is ours.
        DiscImageCopy.WritableCopy(source, temp);
        int changed = 0;
        try
        {
            using (var fs = new FileStream(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                byte[] raw = new byte[RawSector];
                void Put(int sector, ReadOnlySpan<byte> user)
                {
                    byte sub = (byte)(sector == sectors - 1 ? 0x89 : 0x08);
                    fs.Position = (long)(wadLba + sector) * RawSector;
                    fs.ReadExactly(raw);
                    if (sector < oldSectors && raw.AsSpan(UserOffset, User).SequenceEqual(user) && raw[16] == 0 && raw[17] == 0 && raw[18] == sub && raw[19] == 0 && raw.AsSpan(16, 4).SequenceEqual(raw.AsSpan(20, 4))) return;
                    WriteSector(fs, wadLba + sector, user, sub);
                    changed++;
                }
                byte[] newHead = (byte[])head.Clone();
                for (int i = 0; i < entries; i++)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(newHead.AsSpan(8 * i), table[i].Offset);
                    BinaryPrimitives.WriteInt32LittleEndian(newHead.AsSpan(8 * i + 4), table[i].Size);
                }
                int firstEntrySector = old.Take(entries).Where(e => e.Size > 0).Min(e => e.Offset) / User;
                for (int k = 0; k < firstEntrySector; k++)
                    Put(k, k == 0 ? newHead : DiscImage.ReadFileBytes(input, layout, wadLba + k, 0, User));
                int first = Enumerable.Range(0, entries).FirstOrDefault(i => replaced.ContainsKey(i) || table[i] != old[i], -1);
                byte[] user = new byte[User];
                for (int i = first; i >= 0 && i < entries; i++)
                {
                    if (table[i].Size == 0) continue;
                    byte[] data = replaced.TryGetValue(i, out var r) ? r : DiscImage.ReadFileBytes(input, layout, wadLba, old[i].Offset, old[i].Size);
                    for (int at = 0; at < data.Length; at += User)
                    {
                        Array.Clear(user);
                        data.AsSpan(at, Math.Min(User, data.Length - at)).CopyTo(user);
                        Put((table[i].Offset + at) / User, user);
                    }
                }
                if (newSize != wadSize) { PatchSize(fs, rootRecord, newSize); changed++; }
                // Look › Music: the executable's music tables, then songs of the other games after the image's end (YearOfTheDragonSongs).
                changed += YearOfTheDragonSongs.Write(fs, disc, edits, written);
                if (speechStart != 0) changed += dialogue!.Append(fs, speechStart);
            }
            string tempCue = temp + ".cue";
            File.WriteAllText(tempCue, $"FILE \"{Path.GetFileName(output)}\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n", DiscCueSheet.TextEncoding);
            try
            {
                _ = ExportArtifactTransaction.Publish(Path.GetDirectoryName(output)!,
                    [new(output, temp), .. PocketHunt.Stage(output, temp, 3, hunt), new(Path.ChangeExtension(output, ".cue"), tempCue)]);
            }
            catch (ExportArtifactRollbackException) { throw; }
            catch
            {
                File.Delete(tempCue);
                File.Delete(temp + ".hunt.tmp");
                throw;
            }
        }
        catch (ExportArtifactRollbackException) { throw; }
        catch
        {
            try { File.Delete(temp); } catch (IOException) { }
            throw;
        }
        string cue = Path.ChangeExtension(output, ".cue");
        return new(output, cue, written, newSize, wadSize, changed) { WadRoomSectors = nextLba - wadLba - sectors, Notes = powers.Notes };
    }

    /// <summary>A WAD entry of a disc image the editor built (no release checks), for reading back what was written.</summary>
    public static byte[] ReadBuiltEntry(string image, int index)
    {
        using var fs = File.OpenRead(image);
        var layout = DiscImage.DetectLayout(fs);
        var (lba, size, _, _) = Locate(fs, layout);
        var head = Table(DiscImage.ReadFileBytes(fs, layout, lba, 0, User));
        var (offset, length) = head[index];
        if (length <= 0 || (long)offset + length > size) throw new InvalidDataException($"WAD entry {index} is not in the built image.");
        return DiscImage.ReadFileBytes(fs, layout, lba, offset, length);
    }

    private static (int Offset, int Size)[] Table(byte[] head) =>
        [.. Enumerable.Range(0, TablePairs).Select(i => (BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8 * i)), BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8 * i + 4))))];

    /// <summary>How many entries the table holds (the release: 195; the pairs after the last one are zero).</summary>
    private static int Entries((int Offset, int Size)[] table)
    {
        int n = table.Length;
        while (n > 0 && table[n - 1] == (0, 0)) n--;
        return n;
    }

    /// <summary>Where each entry goes: in index order from the first entry's offset, each starting on a 2,048-byte boundary
    /// (as the release lays them out).</summary>
    private static (int Offset, int Size)[] Layout((int Offset, int Size)[] old, int[] sizes, int entries)
    {
        var table = ((int Offset, int Size)[])old.Clone();
        long at = old.Take(entries).Where(e => e.Size > 0).Min(e => e.Offset);
        for (int i = 0; i < entries; i++)
        {
            if (at > int.MaxValue) throw new InvalidDataException("The edited WAD would be too large.");
            table[i] = ((int)at, sizes[i]);
            at += Align(sizes[i]);
        }
        return table;
    }

    private static int Align(int n) => (n + User - 1) / User * User;

    /// <summary>WAD.WAD's first sector and size, where its ISO directory record lies, and the first sector of the next file.</summary>
    private static (int Lba, int Size, long Record, int NextLba) Locate(Stream fs, DiscLayout layout)
    {
        byte[] pvd = DiscImage.ReadFileBytes(fs, layout, 16, 0, User);
        int rootLba = BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(156 + 2)), rootLength = BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(156 + 10));
        if (rootLength is <= 0 or > 0x10000) throw new InvalidDataException("This is not the Spyro: Year of the Dragon (USA) disc (SCUS-94467).");
        byte[] root = DiscImage.ReadFileBytes(fs, layout, rootLba, 0, rootLength);
        (int Lba, int Size, long Record)? wad = null;
        List<int> starts = [];
        for (int o = 0; o < root.Length;)
        {
            int length = root[o];
            if (length == 0) { o = (o / User + 1) * User; continue; }
            if (length < 34 || o + length > root.Length) break;
            int lba = BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 2)), size = BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 10));
            string name = Encoding.Latin1.GetString(root, o + 33, root[o + 32]).Split(';')[0];
            if (name.Equals("WAD.WAD", StringComparison.OrdinalIgnoreCase)) wad = (lba, size, (long)rootLba * User + o);
            if (root[o + 32] > 1 || root[o + 33] > 1) starts.Add(lba);
            o += length;
        }
        if (wad is not { } w) throw new InvalidDataException("WAD.WAD is missing from the Spyro: Year of the Dragon disc.");
        int next = starts.Where(s => s > w.Lba).DefaultIfEmpty(int.MaxValue).Min();
        if (next == int.MaxValue) throw new InvalidDataException("This Year of the Dragon disc has no file after WAD.WAD; it is not laid out as the release.");
        return (w.Lba, w.Size, w.Record, next);
    }

    private static void WriteSector(FileStream fs, int lba, ReadOnlySpan<byte> user, byte subMode)
    {
        byte[] s = new byte[RawSector];
        for (int k = 1; k < 11; k++) s[k] = 0xFF;
        int abs = lba + 150;
        s[12] = Bcd(abs / 75 / 60); s[13] = Bcd(abs / 75 % 60); s[14] = Bcd(abs % 75); s[15] = 2;
        s[18] = subMode; s[22] = subMode;
        user.CopyTo(s.AsSpan(UserOffset));
        UniversalDiscImage.Mode2Form1.Finish(s);
        fs.Position = (long)lba * RawSector;
        fs.Write(s);
    }

    private static byte Bcd(int v) => (byte)(((v / 10) << 4) | (v % 10));

    private static void PatchSize(FileStream fs, long record, int size)
    {
        int lba = (int)(record / User), at = (int)(record % User) + 10;
        byte[] raw = new byte[RawSector];
        fs.Position = (long)lba * RawSector;
        fs.ReadExactly(raw);
        BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(UserOffset + at), size);
        BinaryPrimitives.WriteInt32BigEndian(raw.AsSpan(UserOffset + at + 4), size);
        UniversalDiscImage.Mode2Form1.Finish(raw);
        fs.Position = (long)lba * RawSector;
        fs.Write(raw);
    }
}
