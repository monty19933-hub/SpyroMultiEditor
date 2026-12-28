using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>What one area's edits come to once written.</summary>
public sealed record YotdAreaWriteResult(YearOfTheDragonArea Area, int PlacedObjects, int AddedObjects, int RemovedObjects, int Gems, int ReleaseGems,
    int StoredBytes, int ReleaseStoredBytes);

/// <summary>What a level's edits come to once written: the new data entry, each edited area and the figures the checks used.</summary>
public sealed record YotdLevelWriteResult(YearOfTheDragonLevel Level, byte[] Entry, IReadOnlyList<YotdAreaWriteResult> Areas, int Gems, int ReleaseGems,
    int MemoryGrowth, int MemoryRoom)
{
    /// <summary>The level's code overlay when objects of other games changed its class table (null: kept as released;
    /// <see cref="YearOfTheDragonForeignWriter"/>), and what those objects brought.</summary>
    public byte[]? Overlay { get; init; }
    internal int[] DragonflyBits { get; init; } = [];
    /// <summary>The classes its new objectives' people and animals took (<see cref="YearOfTheDragonTasks"/>).</summary>
    internal IReadOnlyList<int> TaskClasses { get; init; } = [];
    /// <summary>What the main area's own chests are worth on the player's disc (<see cref="YearOfTheDragonHolders.Worth"/>), when it has a new ground.</summary>
    internal int? OwnHolderGems { get; init; }
    public YotdForeignReport? Foreign { get; init; }
    internal int RescueDetail { get; init; }
    /// <summary>How much of the rescue's performance the level's memory leaves (<see cref="YearOfTheDragonRescueCamera.Scene"/>;
    /// -1: not asked), and whether the memory cost it some of that or of its model's detail.</summary>
    internal int RescueScene { get; init; } = -1;
    internal bool RescueCut { get; init; }
}

/// <summary>Writes a Spyro: Year of the Dragon level's edits (<see cref="YotdAreaEdits"/>, one per edited area) into its WAD
/// data entry. Only the areas' object files (sub-files 3, 5, 7, 9, 11) change; the level's code overlay, which the game
/// checks (see <see cref="YearOfTheDragonExport"/>), and every other sub-file are kept byte for byte. In an object file
/// (<see cref="YearOfTheDragonLogicFile"/>):
/// <list type="bullet">
/// <item>moves, turns and gem values change the object's record in place (+0x0C/+0x10/+0x14 position in world units =
/// editor units x 16, +0x46 heading, +0x50 gem value);</item>
/// <item>a removed object keeps its record and its number, so no other object, save bit or object list shifts. Gems, gem
/// holders, eggs and whatever else the game remembers as collected (record byte +0x3B = 125) get the state the game gives
/// a placed object it has collected (+0x48 = 0xFD) and drop 0x100000 below the level; anything else (creatures, people,
/// things the game brings back each time the level loads) is sent away whole, record and the home its own data keeps, to a
/// place beside the level's ground and far under it (<see cref="Spyro2TerrainCompiler.Park"/>), and put away too
/// (+0x48 = 0xFD), so its code never runs there;</item>
/// <item>an added object is a copy of a placed object's record and own data (from this area, another area of the level or
/// another level): its record goes after the area's placed records (the object block grows by 0x58 bytes per object, so the
/// area keeps its 10,240 bytes of dynamic slots), its own data is copied to the end of block 13, and the fix-up list gains
/// the new record's +0x00 and the copy's inner pointers. Everything after the object block moves, and every stored offset
/// into it moves with it;</item>
/// <item>Spyro's start (main area) is the header's first three words and byte 0x0E.</item>
/// </list>
/// The entry's sub-files keep their order, each on a 2,048-byte boundary; the ones after a grown object file move, and the
/// entry's table of sub-files (which the game copies to 0x80072178 and reads every sub-file through) and its model
/// registrations say where. Refused plainly (<see cref="InvalidDataException"/>): unknown objects, gem values on objects that
/// hold no gems, positions outside the game's object grid, remembered objects (gems, holders, eggs) numbered 255 or more and
/// other added objects numbered 256 or more unless the area places that class that high, copies of objects this area
/// cannot draw (no model for the class in its memory) or this level cannot run (it places no object of that class), and
/// growth past the memory the level leaves free (<see cref="YearOfTheDragonMemory"/>).</summary>
public static class YearOfTheDragonLevelWriter
{
    public const byte RemovedState = 0xFD;
    public const int RemovedDrop = 0x100000;
    /// <summary>Objects numbered at or above this cannot be gems, gem holders or eggs (the game keeps 256 bits per area).</summary>
    public const int MaxRememberedIndex = 254;
    public const int GridCells = 32, GridCellUnits = 8192, WorldLimit = GridCells * GridCellUnits;
    /// <summary>Bytes kept free below the drawing buffers after growth.</summary>
    public const int MemoryMargin = 0x400;
    /// <summary>The game's keeper of a level's animals (USA Rev 1, every ordinary level's and homeworld's code, e.g. Sunny Villa
    /// 0x80079964): every few seconds it brings back to life one put-away object of the class its own data's first word
    /// names (Sunny Villa's keeps the frogs, 0x0F1) that stands more than 1,536 units from Spyro: it puts it back at the home
    /// its own data keeps, sets it running and links it into the object grid. The game links every object into the grid as
    /// the level loads, put away or not, so an animal the editor had put away there was linked twice: its link named itself,
    /// the game walked that list for ever as the level opened, and the screen stayed black (seen in the emulator,
    /// 2026-11-29, Sunny Villa made "Everything new" with two frogs swapped for Spyro the Dragon's rabbits).</summary>
    public const int KeeperClass = 0x3EA;
    private const int PersistCollected = 125;

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static void W32(Span<byte> b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b[at..], v);
    private static int Class(byte[] r) => BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36));

    /// <summary>The level's data entry with the edits written (the entry unchanged, byte for byte, when there are none).
    /// <paramref name="memoryRoom"/>: bytes the level's object files may grow by in memory (<see cref="YearOfTheDragonMemory.Room"/>;
    /// null skips that check, for tests on synthetic levels). <paramref name="otherArea"/> gives the release entry of
    /// another level (for copies of its objects).</summary>
    public static YotdLevelWriteResult Apply(YearOfTheDragonLevel level, byte[] entry, IEnumerable<YotdAreaEdits> edits, int? memoryRoom,
        Func<YearOfTheDragonLevel, byte[]>? otherLevel = null)
    {
        string name = level.Name;
        var list = edits.Where(e => !e.IsEmpty).ToList();
        if (list.FirstOrDefault(e => e.Level != level.Index) is { } stray) throw new InvalidDataException($"These edits belong to {YearOfTheDragonLevels.All[Math.Clamp(stray.Level, 0, YearOfTheDragonLevels.Count - 1)].Name}, not {name}.");
        if (list.GroupBy(e => e.Area).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidDataException($"The edits list {name}'s area {twice.Key} twice.");
        var areas = YearOfTheDragonAreas.Read(level, entry);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, name);
        byte[] Sub(int k) => entry.AsSpan(subs[k].Offset, subs[k].Size).ToArray();

        // The classes this level runs (every area shares the level's code) and each area's gems as released.
        var levelClasses = new HashSet<int>();
        var releaseGems = new Dictionary<int, int>();
        foreach (var area in areas)
        {
            var recs = Records(Sub(area.LogicSubfile), area.Name, out _);
            foreach (var r in recs) levelClasses.Add(Class(r));
            releaseGems[area.Number] = recs.Sum(GemsOf);
        }
        int releaseTotal = releaseGems.Values.Sum();
        if (list.Count == 0) return new(level, entry, [], releaseTotal, releaseTotal, 0, memoryRoom ?? 0);

        Dictionary<int, byte[]> newLogic = [];
        List<YotdAreaWriteResult> results = [];
        Dictionary<int, byte[]> otherEntries = [];
        foreach (var areaEdits in list)
        {
            if (areaEdits.Area < 0 || areaEdits.Area >= areas.Count) throw new InvalidDataException($"{name} has no area {areaEdits.Area}.");
            var area = areas[areaEdits.Area];
            if (areaEdits.Start is not null && !area.Main) throw new InvalidDataException($"{area.Name} starts Spyro where the level's challenge puts him; only {name}'s main area has a start the editor can move.");
            if (areaEdits.NewGround is not null && !area.Main) throw new InvalidDataException($"{area.Name} keeps its own ground: only {name}'s main area can take a new ground.");
            byte[] SourceLogic(int fromLevel, int fromArea)
            {
                if (fromLevel == level.Index)
                {
                    if (fromArea < 0 || fromArea >= areas.Count) throw new InvalidDataException($"An added object in {area.Name} copies an object of {name}'s area {fromArea}, which the level does not have.");
                    return Sub(areas[fromArea].LogicSubfile);
                }
                if (fromLevel is < 0 or >= YearOfTheDragonLevels.Count) throw new InvalidDataException($"An added object in {area.Name} copies an object of level {fromLevel}, which the game does not have.");
                var other = YearOfTheDragonLevels.All[fromLevel];
                if (otherLevel is null) throw new InvalidDataException($"An added object in {area.Name} copies an object of {other.Name}: open the Year of the Dragon disc first.");
                if (!otherEntries.TryGetValue(fromLevel, out var e)) otherEntries[fromLevel] = e = otherLevel(other);
                var otherAreas = YearOfTheDragonAreas.Read(other, e);
                if (fromArea < 0 || fromArea >= otherAreas.Count) throw new InvalidDataException($"An added object in {area.Name} copies an object of {other.Name}'s area {fromArea}, which that level does not have.");
                var os = YearOfTheDragonAreaData.Subfiles(e, other.Name);
                var (o, s) = os[otherAreas[fromArea].LogicSubfile];
                return e.AsSpan(o, s).ToArray();
            }
            var models = RegisteredClasses(entry, subs, area);
            var (logic, result) = ApplyArea(area, Sub(area.LogicSubfile), areaEdits, levelClasses, models, SourceLogic);
            newLogic[area.LogicSubfile] = logic;
            results.Add(result);
        }

        // Gems: the level's placed gems (every area) keep the release's sum, so the game's own count (its total per level, in
        // the executable) still adds up; gems the level gives in other ways (challenges, creatures) are kept as they are.
        int gems = areas.Sum(a => results.FirstOrDefault(r => r.Area.Number == a.Number)?.Gems ?? releaseGems[a.Number]);

        // The entry: sub-files in order, each on a 2,048-byte boundary; the table and the main area's model registrations
        // follow the ones that move.
        byte[] rebuilt = Relayout(entry, subs, newLogic, name);
        int before = YearOfTheDragonMemory.ReservedLogicSubfiles.Max(k => subs[k].Size);
        var newSubs = YearOfTheDragonAreaData.Subfiles(rebuilt, name);
        int after = YearOfTheDragonMemory.ReservedLogicSubfiles.Max(k => newSubs[k].Size);
        int growth = after - before;
        if (memoryRoom is { } room && growth > 0 && growth > room - MemoryMargin)
            throw new InvalidDataException($"{name} has no memory left for these additions: they need {growth:N0} more bytes and the level leaves {Math.Max(0, room - MemoryMargin):N0} free below the game's drawing buffers. Add fewer objects, or copy objects with less data (gems and baskets need little; creatures with paths need more).");
        return new(level, rebuilt, results, gems, releaseTotal, growth, memoryRoom ?? 0)
        {
            OwnHolderGems = list.Any(e => e.Area == 0 && e.NewGround is { IsEmpty: false }) ? YearOfTheDragonHolders.Worth(YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry).Objects) : null,
        };
    }

    /// <summary>The entry with some sub-files replaced: every sub-file in index order from 0x800, each on a 2,048-byte
    /// boundary (as the release lays them out); the 18-pair table and the 64 model registrations at 0xA0 (entry offsets) move
    /// with the sub-files they point into.</summary>
    internal static byte[] Relayout(byte[] entry, (int Offset, int Size)[] subs, IReadOnlyDictionary<int, byte[]> replaced, string name)
    {
        if (replaced.Count == 0) return entry;
        static int Align(int n) => (n + 0x7FF) & ~0x7FF;
        var placed = new (int Offset, int Size)[subs.Length];
        int at = 0x800;
        for (int k = 0; k < subs.Length; k++)
        {
            int size = replaced.TryGetValue(k, out var r) ? r.Length : subs[k].Size;
            if (size == 0) { placed[k] = (0, 0); continue; }
            placed[k] = (at, size);
            at += Align(size);
        }
        byte[] result = new byte[at];
        entry.AsSpan(0, 0x800).CopyTo(result);
        for (int k = 0; k < subs.Length; k++)
        {
            W32(result, 8 * k, placed[k].Offset);
            W32(result, 8 * k + 4, placed[k].Size);
            if (placed[k].Size == 0) continue;
            ReadOnlySpan<byte> data = replaced.TryGetValue(k, out var r) ? r : entry.AsSpan(subs[k].Offset, subs[k].Size);
            data.CopyTo(result.AsSpan(placed[k].Offset));
        }
        // The main area's model registrations name places in the entry: they move with their sub-file.
        for (int i = 0; i < YearOfTheDragonAreaData.Registrations; i++)
        {
            int o = I32(entry, YearOfTheDragonAreaData.RegistrationOffsets + 4 * i);
            if (o <= 0) continue;
            int k = Array.FindIndex(subs, s => s.Size > 0 && o >= s.Offset && o < s.Offset + s.Size);
            if (k < 0) continue;
            W32(result, YearOfTheDragonAreaData.RegistrationOffsets + 4 * i, o - subs[k].Offset + placed[k].Offset);
        }
        return result;
    }

    /// <summary>The classes an area registers a model for (the main area in the entry's header, a sub-area in its model file).</summary>
    internal static HashSet<int> RegisteredClasses(byte[] entry, (int Offset, int Size)[] subs, YearOfTheDragonArea area)
    {
        List<(int Slot, int Class, int Offset)> list;
        if (area.Main) list = YearOfTheDragonAreaData.Registered(entry, YearOfTheDragonAreaData.RegistrationOffsets, YearOfTheDragonAreaData.RegistrationClasses);
        else
        {
            var (o, s) = subs[area.TerrainSubfile];
            byte[] file = entry.AsSpan(o, s).ToArray();
            int at = file.Length >= 4 ? I32(file, 0) : -1;
            if (at < 4 || at + YearOfTheDragonAreaData.SubAreaRegistrationBytes > file.Length) return [];
            list = YearOfTheDragonAreaData.Registered(file, at, at + 4 * YearOfTheDragonAreaData.Registrations);
        }
        return [.. list.Where(r => r.Slot > 0 && r.Class != 0 && r.Offset > 0).Select(r => r.Class)];
    }

    private static List<byte[]> Records(byte[] logic, string name, out YearOfTheDragonLogicFile file)
    {
        file = YearOfTheDragonLogicFile.Parse(logic, name);
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var copy = logic;
        return [.. Enumerable.Range(0, file.ObjectCount).Select(i => copy.AsSpan(objectsAt + 8 + i * YotdAreaObject.RecordBytes, YotdAreaObject.RecordBytes).ToArray())];
    }

    /// <summary>One area's object file with its edits written.</summary>
    private static (byte[] Logic, YotdAreaWriteResult Result) ApplyArea(YearOfTheDragonArea area, byte[] logic, YotdAreaEdits edits, HashSet<int> levelClasses,
        HashSet<int> models, Func<int, int, byte[]> sourceLogic)
    {
        string name = area.Name;
        var records = Records(logic, name, out var file);
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        int RecordAt(int i) => objectsAt + 8 + i * YotdAreaObject.RecordBytes;
        int count = records.Count;
        int releaseGems = records.Sum(GemsOf);

        // Placed objects: changes in place.
        if (edits.Objects.Where(c => !c.IsEmpty).GroupBy(c => c.Index).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new InvalidDataException($"The edits list object {twice.Key} in {name} twice.");
        int removed = 0;
        List<(int Index, (int X, int Y, int Z) Home)> exiled = [];
        // The classes the area's keepers bring back to life (KeeperClass; a keeper taken out brings none back), and the class a
        // put-away animal of theirs takes instead (PutAwayClass).
        var removing = edits.Objects.Where(c => !c.IsEmpty && c.Removed).Select(c => c.Index).ToHashSet();
        var kept = Kept(records, logic, removing);
        int? putAway = null;
        Vector3f? park = null;
        Vector3f Park()
        {
            if (park is { } known) return known;
            // (Where everything that stays will stand: what is taken out says nothing about the ground.)
            var changes = edits.Objects.Where(c => !c.IsEmpty).ToDictionary(c => c.Index);
            var (lo, hi) = Spyro2TerrainCompiler.Box(records.Select((r, i) => (r, Change: changes.GetValueOrDefault(i))).Where(x => x.Change?.Removed != true)
                .Select(x => x.Change?.Position ?? new Vector3f(I32(x.r, 0x0C) / 16f, I32(x.r, 0x10) / 16f, I32(x.r, 0x14) / 16f)));
            return (park = Spyro2TerrainCompiler.Park(lo, hi)).Value;
        }
        foreach (var change in edits.Objects.Where(c => !c.IsEmpty))
        {
            if (change.Index < 0 || change.Index >= count) throw new InvalidDataException($"{name} has no object {change.Index} (it places {count}).");
            byte[] r = records[change.Index];
            string what = $"Object {change.Index} in {name} ({YearOfTheDragonClasses.Find(Class(r)).Name})";
            if (change.Position is { } p) SetPosition(r, p, what);
            if (change.Heading is { } h) r[0x46] = (byte)YotdEdits.CheckHeading(h);
            if (change.GemValue is { } v) SetGems(r, v, what);
            if (change.Removed && YearOfTheDragonClasses.Find(Class(r)).Kind == "egg")
                throw new InvalidDataException($"{what} can be moved but not taken out: the game counts each level's eggs (the totals are in its code), so a level without one could never be finished.");
            if (change.Removed)
            {
                if (Remembered(r))
                {
                    r[0x48] = RemovedState;
                    W32(r, 0x14, I32(r, 0x14) - RemovedDrop);
                }
                else
                {
                    byte[] release = logic.AsSpan(RecordAt(change.Index), YotdAreaObject.RecordBytes).ToArray();
                    exiled.Add((change.Index, (I32(release, 0x0C), I32(release, 0x10), I32(release, 0x14))));
                    var at = Park();
                    W32(r, 0x0C, (int)(at.X * 16)); W32(r, 0x10, (int)(at.Y * 16)); W32(r, 0x14, I32(release, 0x14) - RemovedDrop);
                    // And put away (the state a placed object has once collected), so its code never runs: sent away alone, an
                    // egg thief still ran there (2026-11-28, Midday Garden made "everything new": at the far corner his turn
                    // towards Spyro overflowed the game's angle table, a bus error, and the game froze as the level opened).
                    r[0x48] = RemovedState;
                    // An animal the area's keeper brings back to life takes a class nothing in the game knows (no code, no model,
                    // no keeper): else the keeper links it into the object grid a second time and the level never opens.
                    if (kept.Contains(Class(r)))
                    {
                        putAway ??= PutAwayClass(records, edits, name);
                        r[0x36] = (byte)putAway.Value; r[0x37] = (byte)(putAway.Value >> 8);
                    }
                }
                removed++;
            }
        }
        // A spot that hides one of the level's eggs until a person walking a path over the level's own ground reaches it
        // (Lost Fleet's treasure, which Crazy Ed digs up) is put away on a new ground, older edits too: its egg lies on the
        // floor to pick up (YearOfTheDragonEverythingNew.EggHolders).
        if (area.Main && edits.NewGround is { IsEmpty: false } && YearOfTheDragonEverythingNew.EggHolders.TryGetValue(area.Level.Index, out var holder))
            for (int i = 0; i < count; i++)
            {
                byte[] r = records[i];
                int holderOwn = I32(r, 0);
                if (Class(r) != holder.Class || r[0x48] == RemovedState || holderOwn <= 0 || holderOwn + 4 > logic.Length) continue;
                int egg = I32(logic, holderOwn);
                if (egg < 0 || egg >= count || Class(records[egg]) != YearOfTheDragonEverythingNew.EggClass) continue;
                int was = RecordAt(i);
                exiled.Add((i, (I32(logic, was + 0x0C), I32(logic, was + 0x10), I32(logic, was + 0x14))));
                var at = Park();
                W32(r, 0x0C, (int)(at.X * 16)); W32(r, 0x10, (int)(at.Y * 16)); W32(r, 0x14, I32(logic, was + 0x14) - RemovedDrop);
                r[0x48] = RemovedState;
                removed++;
            }

        // Chests only something of the old ground could open are baskets on a new one (YearOfTheDragonHolders; older edits too).
        if (area.Main && edits.NewGround is { IsEmpty: false }) YearOfTheDragonHolders.OpenStrongChests(area.Level.Index, records);
        // The way home of a new ground stands open from the start (YearOfTheDragonWaits.ArchOpen), older edits too.
        if (area.Main && edits.NewGround is { IsEmpty: false })
            foreach (byte[] r in records)
                if (Class(r) == YearOfTheDragonTerrainCompiler.HomeArch && r[0x48] == 0) r[0x48] = YearOfTheDragonWaits.ArchOpen;

        // Added objects: copies of placed records and their own data.
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int ownEnd = ownAt + ownLength;

        // People who speak when Spyro stands behind them (Crystal Islands' people) must have his start ahead of them, else they
        // speak as he arrives and the arrival never ends (black screen, no pause menu): any whose place or heading was edited
        // (every one when the start moved) is turned to face the start if it would speak (old edits too).
        Vector3f arrival = edits.Start?.Position ?? new(I32(file.Header, 0) / 16f, I32(file.Header, 4) / 16f, I32(file.Header, 8) / 16f);
        var gone = edits.Objects.Where(c => !c.IsEmpty && c.Removed).Select(c => c.Index).ToHashSet();
        foreach (int i in edits.Start is not null ? Enumerable.Range(0, count)
            : edits.Objects.Where(c => !c.IsEmpty && (c.Position is not null || c.Heading is not null)).Select(c => c.Index))
        {
            byte[] r = records[i];
            if (gone.Contains(i) || !YearOfTheDragonArrivalTalk.Watches(r, logic, ownAt, ownEnd)) continue;
            r[0x46] = (byte)YearOfTheDragonArrivalTalk.Mend(new(I32(r, 0x0C) / 16f, I32(r, 0x10) / 16f, I32(r, 0x14) / 16f), r[0x46], arrival,
                $"Object {i} in {name} ({YearOfTheDragonClasses.Find(Class(r)).Name})");
        }
        // The person who walks up to Spyro on his first arrival (Lost Fleet's Crazy Ed): Spyro takes no input until he arrives,
        // so he stands near the start (YearOfTheDragonArrivalWalk). One an older edit left far from the start of a new ground is
        // stood behind it (his places moved along, below); one dragged that far on the level's own ground is refused.
        List<int> walkMoved = [];
        if (area.Main && YearOfTheDragonArrivalWalk.Class(area.Level.Index) is int walkClass)
            for (int i = 0; i < count; i++)
            {
                byte[] r = records[i];
                if (gone.Contains(i) || Class(r) != walkClass) continue;
                var at = new Vector3f(I32(r, 0x0C) / 16f, I32(r, 0x10) / 16f, I32(r, 0x14) / 16f);
                if (YearOfTheDragonArrivalWalk.Distance(at, arrival) <= YearOfTheDragonArrivalWalk.Reach) continue;
                string what = $"Object {i} in {name} (the person who walks up to Spyro as he first arrives)";
                if (edits.NewGround is null or { IsEmpty: true })
                {
                    if (edits.Objects.Any(c => !c.IsEmpty && c.Index == i && c.Position is not null))
                        throw new InvalidDataException($"{what} stands {YearOfTheDragonArrivalWalk.Distance(at, arrival):0} units from Spyro's start: on Spyro's first visit he walks straight to Spyro, and Spyro cannot move until he arrives. Move him within {YearOfTheDragonArrivalWalk.Reach:0} units of the start.");
                    continue;
                }
                var (spot, facing) = YearOfTheDragonArrivalWalk.Behind(arrival, edits.Start?.Heading ?? r[0x46]);
                SetPosition(r, spot, what);
                r[0x46] = (byte)facing;
                walkMoved.Add(i);
            }
        var starts = records.Select(r => I32(r, 0)).Where(o => o > ownAt && o < ownEnd).Append(ownEnd).Distinct().Order().ToList();
        List<byte[]> added = [];
        // Per added object: its own data copied (null: it shares the target, as release objects whose +0x00 points outside
        // block 13's data do), the copy's pointer words (from its start) with their targets in the source file, and the
        // source file's stretch the copy came from.
        List<(byte[]? Data, int SourceAt, (int Word, int Target)[] Inner, bool SameFile)> copies = [];
        int index = count;
        var releaseHigh = records.Skip(256).Select(Class).ToHashSet();
        var sources = new Dictionary<(int, int), (byte[] Logic, YearOfTheDragonLogicFile File, List<byte[]> Records)>();
        foreach (var add in edits.Added)
        {
            int fromLevel = add.FromLevel ?? area.Level.Index, fromArea = add.FromArea ?? area.Number;
            bool same = fromLevel == area.Level.Index && fromArea == area.Number;
            if (!sources.TryGetValue((fromLevel, fromArea), out var src))
            {
                byte[] s = same ? logic : sourceLogic(fromLevel, fromArea);
                var recs = Records(s, name, out var f);
                sources[(fromLevel, fromArea)] = src = (s, f, recs);
            }
            string fromName = same ? name : new YearOfTheDragonArea(YearOfTheDragonLevels.All[fromLevel], fromArea).Name;
            if (add.Source < 0 || add.Source >= src.Records.Count) throw new InvalidDataException($"An added object in {name} copies object {add.Source} of {fromName}, which places {src.Records.Count}.");
            byte[] source = (byte[])src.Records[add.Source].Clone();
            int cls = Class(source);
            string kind = YearOfTheDragonClasses.Find(cls).Name;
            string what = add.Patch?.Name is { } foreign ? $"{foreign} in {name}"
                : same ? $"The added {kind} (a copy of object {add.Source}) in {name}" : $"The {kind} brought from {fromName} (its object {add.Source}) into {name}";
            if (!same)
            {
                if (!levelClasses.Contains(cls))
                    throw new InvalidDataException($"{what} cannot be added: {area.Level.Name} has no {kind} anywhere, so the level's own code does not know how to run one (only kinds the level already has can come from elsewhere for now).");
                if (!models.Contains(cls) && YearOfTheDragonClasses.Find(cls).Kind != "controller" && add.Patch is null)
                    throw new InvalidDataException($"{what} cannot be added: {name} does not hold its model in memory, so the game could not draw it there. Choose a kind this area already shows.");
            }
            if (YearOfTheDragonClasses.Find(cls).Kind == "egg")
                throw new InvalidDataException($"{what} cannot be added: the game counts each level's eggs (the totals are in its code), so an egg can be moved but not copied.");
            if (Remembered(source) && index > MaxRememberedIndex)
                throw new InvalidDataException($"{what} cannot be added: {name} already numbers its objects up to {index - 1}, and the game remembers collected gems, gem holders and eggs only among an area's first {MaxRememberedIndex + 1} objects.");
            if (index >= 256 && !releaseHigh.Contains(cls))
                throw new InvalidDataException($"{what} cannot be added: it would be object {index}, and the game keeps track of defeated objects only among an area's first 256 (the original {name} places no object of this kind that high).");
            var (srcObjectsAt, _) = src.File.Block(YearOfTheDragonLogicFile.ObjectBlock);
            int sourceRecordAt = srcObjectsAt + 8 + add.Source * YotdAreaObject.RecordBytes;
            if (!src.File.Fixups.Contains(sourceRecordAt))
                throw new InvalidDataException($"{what} cannot be added: the original object's own data is not where the game keeps it.");
            byte[] r = (byte[])source.Clone();
            SetPosition(r, add.Position, what);
            r[0x46] = (byte)YotdEdits.CheckHeading(add.Heading);
            if (add.GemValue is { } v) SetGems(r, v, what);
            add.Patch?.ApplyTo(r);
            if (add.Patch is null && YearOfTheDragonArrivalTalk.Watches(source, src.Logic, src.File.Block(YearOfTheDragonLogicFile.OwnDataBlock).At,
                    src.File.Block(YearOfTheDragonLogicFile.OwnDataBlock).At + src.File.Block(YearOfTheDragonLogicFile.OwnDataBlock).Length))
                r[0x46] = (byte)YearOfTheDragonArrivalTalk.Mend(add.Position, r[0x46], arrival, what);
            var (srcOwnAt, srcOwnLength) = src.File.Block(YearOfTheDragonLogicFile.OwnDataBlock);
            int srcOwnEnd = srcOwnAt + srcOwnLength;
            int own = I32(source, 0);
            if (own > srcOwnAt && own < srcOwnEnd)
            {
                var srcStarts = src.Records.Select(x => I32(x, 0)).Where(o => o > srcOwnAt && o < srcOwnEnd).Append(srcOwnEnd).Distinct().Order().ToList();
                int end = Spyro2LevelWriter.OwnDataEnd(src.Records, cls, own, srcOwnEnd, srcStarts, src.File.Fixups, at => I32(src.Logic, at));
                var inner = src.File.Fixups.Where(f => f >= own && f < end).Select(f => (f - own, I32(src.Logic, f))).ToArray();
                // A pointer out of the copied stretch is kept only within the same file (it names data this file has).
                if (!same && inner.Any(x => x.Item2 < own || x.Item2 >= end))
                    throw new InvalidDataException($"{what} cannot be added: its own data points at other data of {fromName}, which does not travel with it. Copy one of {name}'s own objects of this kind instead.");
                byte[] copied = src.Logic.AsSpan(own, end - own).ToArray();
                // A copy (Add a Copy, or an object of another game doing a donor's job) takes its places along: every place
                // its own data keeps near where the original stood (its home, its waking zone, its path's points; a Sunny
                // Villa rhynoc keeps its zone 140 units off its spot and 350 up) moves by as much as the copy stands from it,
                // as a creature moved with its places does (else the copy walks off to the original's place, or never wakes:
                // seen in the emulator, a bone warrior doing a Sunny Villa rhynoc's job stood still when flamed).
                (int X, int Y, int Z) was = (I32(source, 0x0C), I32(source, 0x10), I32(source, 0x14)), now = (I32(r, 0x0C), I32(r, 0x10), I32(r, 0x14));
                var innerWords = inner.Select(x => x.Item1).ToHashSet();
                foreach (int k in Spyro2ScatterPlaces.Find(copied, 0, copied.Length, innerWords.Contains, was))
                {
                    W32(copied, k, I32(copied, k) + now.X - was.X);
                    W32(copied, k + 4, I32(copied, k + 4) + now.Y - was.Y);
                    W32(copied, k + 8, I32(copied, k + 8) + now.Z - was.Z);
                }
                MoveHome(copied, was, now);
                copies.Add((copied, own, inner, same));
            }
            else if (same) copies.Add((null, own, [], true));
            else throw new InvalidDataException($"{what} cannot be added: it shares data with other objects of {fromName}. Copy one of {name}'s own objects of this kind instead.");
            added.Add(r);
            index++;
        }
        // An egg somebody gives for a new objective lies nowhere (YearOfTheDragonTasks).
        if (edits.NewGround?.Tasks is { Count: > 0 })
            foreach (var (i, words) in YearOfTheDragonEverythingNew.OwnWords(logic, name, 1))
                if (i < count && Class(records[i]) == YearOfTheDragonEverythingNew.EggClass && records[i][0x48] != RemovedState && YearOfTheDragonTasks.Gives(edits.NewGround, words[0]))
                {
                    records[i][0x48] = RemovedState;
                    W32(records[i], 0x14, I32(records[i], 0x14) - RemovedDrop);
                }
        // "Everything new": the eggs of tasks that needed the old ground, placed after the area's objects as the game's own
        // placed eggs (class 0x084, own data [its number, -1, 0, 0, 0, 0]; YearOfTheDragonEverythingNew).
        if (edits.NewGround?.TaskEggs is { Count: > 0 } taskEggs)
        {
            var own = YearOfTheDragonEverythingNew.OwnWords(logic, name, 1);
            var lying = records.Select((r, i) => (r, i)).Where(x => Class(x.r) == YearOfTheDragonEverythingNew.EggClass && x.r[0x48] != RemovedState && own.ContainsKey(x.i)).Select(x => own[x.i][0]).ToHashSet();
            foreach (var row in taskEggs)
            {
                if (row.Length != 5 || row[0] is < 0 or > 7) throw new InvalidDataException($"An egg to pick up in {name} is written wrongly (the ground was saved by another version: make the level again).");
                if (YearOfTheDragonTasks.Gives(edits.NewGround, row[0])) continue;
                if (!lying.Add(row[0])) throw new InvalidDataException($"{name} would hold egg {row[0]} twice: make the level again.");
                if (index > MaxRememberedIndex) throw new InvalidDataException($"{name}'s egg to pick up cannot be added: the area already numbers its objects up to {index - 1}, and the game counts eggs only among an area's first {MaxRememberedIndex + 1} objects.");
                byte[] r = YearOfTheDragonEverythingNew.EggRecord(records);
                W32(r, 0x0C, row[1]); W32(r, 0x10, row[2]); W32(r, 0x14, row[3]);
                r[0x46] = (byte)row[4];
                r[0x48] = 0;
                copies.Add((YearOfTheDragonEverythingNew.EggOwnData(row[0]), 0, [], false));
                added.Add(r);
                index++;
            }
        }

        int gems = records.Sum(GemsOf) + added.Sum(GemsOf);

        // New layout: block 12 grows by the added records (its spare room keeps its size, so the area keeps its dynamic
        // slots), block 13 by the copies; everything after block 12 moves.
        int delta12 = added.Count * YotdAreaObject.RecordBytes;
        int[] copyAt = new int[copies.Count];
        int grow13 = 0;
        for (int k = 0; k < copies.Count; k++)
            if (copies[k].Data is { } data) { copyAt[k] = ownEnd + delta12 + grow13; grow13 += (data.Length + 3) & ~3; }
        List<(int Pointer, int At, byte[] Data, bool Shared)> thiefRuns = [];
        foreach (var chase in edits.NewGround?.ThiefChases ?? [])
        {
            string task = $"The egg thief in {name}";
            CheckChasePosition(chase.Thief, chase.Start);
            CheckChasePosition(chase.Egg, chase.EggAt);
            // Bamboo Terrace starts the pair underground (state 50) until a
            // scene on the original ground. A fitted chase starts in the
            // ordinary setup state, which checks the Atlas and takes the egg.
            // Keep the original level and all other actors untouched.
            var runner = records[chase.Thief];
            if (Class(runner) == 0x246 && runner[0x48] == 50 && runner[0x49] == 0)
                runner[0x48] = 0;
            foreach (var (pointer, source, shared, nodes) in YearOfTheDragonThiefChase.WriteRuns(logic, file, chase, name))
            {
                int at = shared ? ownEnd + delta12 + grow13 : source + delta12;
                thiefRuns.Add((pointer, at, nodes, shared));
                if (shared) grow13 += nodes.Length;
            }

            void CheckChasePosition(int index, Vector3f position)
            {
                var (x, y, z) = World(position, task);
                if (index < 0 || index >= count || records[index][0x48] == RemovedState || I32(records[index], 0x0C) != x
                    || I32(records[index], 0x10) != y || I32(records[index], 0x14) != z)
                    throw new InvalidDataException($"{task} and his egg must stand on the course. Remake this ground to lay out another chase.");
            }
        }
        int Relocate(int offset) => offset >= ownEnd ? offset + delta12 + grow13 : offset >= ownAt ? offset + delta12 : offset;

        byte[] block12 = new byte[file.Blocks[YearOfTheDragonLogicFile.ObjectBlock].Length + delta12];
        W32(block12, 0, block12.Length);
        W32(block12, 4, count + added.Count);
        for (int i = 0; i < count; i++) records[i].CopyTo(block12, 8 + i * YotdAreaObject.RecordBytes);
        for (int k = 0; k < added.Count; k++) added[k].CopyTo(block12, 8 + (count + k) * YotdAreaObject.RecordBytes);
        byte[] block13 = new byte[ownLength + grow13];
        file.Blocks[YearOfTheDragonLogicFile.OwnDataBlock].CopyTo(block13, 0);
        W32(block13, 0, block13.Length);
        for (int k = 0; k < copies.Count; k++)
            if (copies[k].Data is { } data) data.CopyTo(block13, copyAt[k] - delta12 - ownAt);
        // An object sent away takes its home along (the place its own data keeps that is exactly where it stood).
        foreach (var (i, home) in exiled)
        {
            int own = I32(records[i], 0);
            if (own <= ownAt || own >= ownEnd) continue;
            int next = starts.First(o => o > own);
            for (int k = own; k + 12 <= next; k += 4)
                if (I32(block13, k - ownAt) == home.X && I32(block13, k - ownAt + 4) == home.Y && I32(block13, k - ownAt + 8) == home.Z)
                {
                    W32(block13, k - ownAt, I32(records[i], 0x0C)); W32(block13, k - ownAt + 4, I32(records[i], 0x10)); W32(block13, k - ownAt + 8, I32(records[i], 0x14));
                    k += 8;
                }
        }
        // An object moved with its places (YotdObjectChange.PlacesFollow: a new ground's creatures, people and props): every
        // place its own data keeps near where it stood (its home, its path's points) moves by as much as it did.
        var pointers = file.Fixups.ToHashSet();
        // A record with no own data of its own points where the next one's starts (Sunny Villa's 0x15B, Molten Crater's tiki
        // people point at a sub-area portal's): a sub-area portal's own data is never shifted for another record (its places
        // are written with the doorway, YearOfTheDragonSubDoorways).
        var portalOwn = records.Where(r => Class(r) == YearOfTheDragonSubDoorways.PortalClass).Select(r => I32(r, 0)).ToHashSet();
        foreach (int follower in edits.Objects.Where(c => !c.IsEmpty && c.PlacesFollow == true && c.Position is not null && !c.Removed).Select(c => c.Index).Union(walkMoved))
        {
            int own = I32(records[follower], 0);
            if (own <= ownAt || own >= ownEnd || portalOwn.Contains(own)) continue;
            // Empty rows alias the next actor's data. Only its owner may translate the path.
            // In Sunny Villa row 115 otherwise moves row 116's chase and camera a second time.
            if (follower + 1 < count && I32(records[follower + 1], 0) == own) continue;
            int next = starts.First(o => o > own);
            int from = RecordAt(follower);
            (int X, int Y, int Z) was = (I32(logic, from + 0x0C), I32(logic, from + 0x10), I32(logic, from + 0x14));
            (int X, int Y, int Z) now = (I32(records[follower], 0x0C), I32(records[follower], 0x10), I32(records[follower], 0x14));
            foreach (int k in Spyro2ScatterPlaces.Find(block13, own - ownAt, next - ownAt, x => pointers.Contains(x + ownAt), was))
            {
                W32(block13, k, I32(block13, k) + now.X - was.X);
                W32(block13, k + 4, I32(block13, k + 4) + now.Y - was.Y);
                W32(block13, k + 8, I32(block13, k + 8) + now.Z - was.Z);
            }
        }
        // Own-data words a new ground changes (a homeworld doorway that no longer waits for a piece of the old ground; the
        // chase's run over the new ground): written last, over the places moved above.
        foreach (var w in edits.NewGround?.OwnWords ?? [])
        {
            if (w.Length != 3 || w[0] < 0 || w[0] >= count || w[1] < 0) throw new InvalidDataException($"A change to an object's data in {name} is written wrongly (make the level again).");
            int own = I32(records[w[0]], 0);
            if (own <= ownAt || own + 4 * w[1] + 4 > ownEnd) throw new InvalidDataException($"Object {w[0]} in {name} has no data word {w[1]} to change.");
            W32(block13, own - ownAt + 4 * w[1], w[2]);
        }
        // (And its "?" vases have no places to hop to: the first hit bursts them.)
        if (area.Main && edits.NewGround is { IsEmpty: false }) YearOfTheDragonHolders.StopHops(records, logic, block13, ownAt);
        // A person who comes to Spyro once a thing is done, whose thing the new ground put away; the open way home's light
        // begins from nothing (YearOfTheDragonWaits).
        if (area.Main && edits.NewGround is { IsEmpty: false })
            for (int i = 0; i < count; i++)
            {
                if (records[i][0x48] == RemovedState || I32(records[i], 0) is not (var own and > 0) || own <= ownAt || own + 4 > ownEnd) continue;
                if (YearOfTheDragonWaits.Plain(area.Level.Index, Class(records[i]), logic, own, ownEnd, x => x >= 0 && x < count && records[x][0x48] == RemovedState))
                    block13[own - ownAt] = 0;
                if (Class(records[i]) == YearOfTheDragonTerrainCompiler.HomeArch && records[i][0x48] == YearOfTheDragonWaits.ArchOpen) W32(block13, own - ownAt, 0);
            }
        foreach (var run in thiefRuns) run.Data.CopyTo(block13, run.At - delta12 - ownAt);
        var blocks = file.Blocks.Select(x => (byte[])x.Clone()).ToList();
        blocks[YearOfTheDragonLogicFile.ObjectBlock] = block12;
        blocks[YearOfTheDragonLogicFile.OwnDataBlock] = block13;

        // The fix-up list names words that hold sub-file offsets: both the entries and those words' values move.
        int[] blockAt = new int[blocks.Count];
        for (int k = 0, at = YearOfTheDragonLogicFile.HeaderBytes; k < blocks.Count; at += blocks[k].Length, k++) blockAt[k] = at;
        void Put(int offset, int value)
        {
            int k = Array.FindLastIndex(blockAt, a => a <= offset);
            if (k < 0) throw new InvalidDataException($"{name}'s object file names a pointer outside its blocks.");
            W32(blocks[k], offset - blockAt[k], value);
        }
        List<int> newFixups = new(file.Fixups.Count + 2 * added.Count);
        foreach (int f in file.Fixups)
        {
            int moved = Relocate(f);
            Put(moved, Relocate(I32(logic, f)));
            newFixups.Add(moved);
        }
        foreach (var run in thiefRuns)
            if (run.Shared) Put(Relocate(run.Pointer), run.At);
        for (int k = 0; k < added.Count; k++)
        {
            int recordAt = RecordAt(count + k);
            var (data, sourceAt, inner, sameFile) = copies[k];
            Put(recordAt, data is null ? Relocate(sourceAt) : copyAt[k]);
            newFixups.Add(recordAt);
            if (data is null) continue;
            foreach (var (word, target) in inner)
            {
                // A pointer into the copied data points into the copy; any other (same file only) keeps its moved target.
                Put(copyAt[k] + word, target >= sourceAt && target < sourceAt + data.Length ? copyAt[k] + (target - sourceAt) : sameFile ? Relocate(target) : throw new InvalidOperationException());
                newFixups.Add(copyAt[k] + word);
            }
        }

        // Spyro's start.
        byte[] header = (byte[])file.Header.Clone();
        if (edits.Start is { } start)
        {
            var (x, y, z) = World(start.Position, $"Spyro's start in {name}");
            W32(header, 0, x); W32(header, 4, y); W32(header, 8, z);
            header[0x0E] = (byte)YotdEdits.CheckHeading(start.Heading);
        }

        var rebuilt = file.With(header, blocks, newFixups);
        byte[] result = rebuilt.Build();
        return (result, new(area, count, added.Count, removed, gems, releaseGems, result.Length, logic.Length));
    }

    /// <summary>The classes the area's keepers (<see cref="KeeperClass"/>) bring back to life: the first word of each keeper's own
    /// data (a keeper taken out, <paramref name="removing"/>, brings none back).</summary>
    internal static HashSet<int> Kept(IReadOnlyList<byte[]> records, byte[] logic, IReadOnlySet<int> removing)
    {
        HashSet<int> result = [];
        for (int i = 0; i < records.Count; i++)
        {
            if (Class(records[i]) != KeeperClass || removing.Contains(i) || records[i][0x48] >= 0x80) continue;
            int own = I32(records[i], 0);
            if (own > 0 && own + 4 <= logic.Length && I32(logic, own) is > 0 and < 0x400 and var cls) result.Add(cls);
        }
        return result;
    }

    /// <summary>The class a put-away animal of a keeper takes: one of the classes no level places, registers, runs or names
    /// (<see cref="YearOfTheDragonForeign.FreeClasses"/>), from the end (objects of other games take theirs from the start), not
    /// used in this area by anything else.</summary>
    internal static int PutAwayClass(IReadOnlyList<byte[]> records, YotdAreaEdits edits, string name)
    {
        var used = records.Select(Class).Concat(edits.Added.Where(a => a.Patch is not null).Select(a => a.Patch!.Class)).ToHashSet();
        foreach (int c in YearOfTheDragonForeign.FreeClasses.Reverse())
            if (!used.Contains(c)) return c;
        throw new InvalidDataException($"{name} uses every class the editor can give a put-away animal: bring fewer kinds of objects from other games into it.");
    }

    /// <summary>Every place in own data equal to <paramref name="from"/> (three words in a row) set to <paramref name="to"/>.</summary>
    internal static void MoveHome(byte[] data, (int X, int Y, int Z) from, (int X, int Y, int Z) to)
    {
        for (int k = 0; k + 12 <= data.Length; k += 4)
            if (I32(data, k) == from.X && I32(data, k + 4) == from.Y && I32(data, k + 8) == from.Z)
            {
                W32(data, k, to.X); W32(data, k + 4, to.Y); W32(data, k + 8, to.Z);
                k += 8;
            }
    }

    /// <summary>The gems an object record is or holds (0 once removed).</summary>
    internal static int GemsOf(byte[] r) =>
        r[0x48] != RemovedState && YearOfTheDragonClasses.Find(Class(r)).Kind is "gem" or "container" && r[0x50] is 1 or 2 or 5 or 10 or 25 ? r[0x50] : 0;

    private static void SetGems(byte[] r, int value, string what)
    {
        if (YearOfTheDragonClasses.Find(Class(r)).Kind is not ("gem" or "container")) throw new InvalidDataException($"{what} is not a gem and holds no gems, so it has no gem value.");
        r[0x50] = (byte)YotdEdits.CheckGemValue(value);
    }

    /// <summary>Whether the game remembers the object as collected (gems, gem holders, eggs and the like keep a removed state);
    /// creatures, people and things it brings back each time the level loads.</summary>
    private static bool Remembered(byte[] r) => r[0x3B] == PersistCollected || YearOfTheDragonClasses.Find(Class(r)).Kind is "gem" or "container" or "egg";

    private static void SetPosition(byte[] r, Vector3f p, string what)
    {
        var (x, y, z) = World(p, what);
        W32(r, 0x0C, x); W32(r, 0x10, y); W32(r, 0x14, z);
    }

    /// <summary>Editor units to world units (x 16), refused outside the game's object grid.</summary>
    internal static (int X, int Y, int Z) World(Vector3f p, string what)
    {
        static int W(float v) => (int)Math.Round(v * 16.0, MidpointRounding.AwayFromZero);
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) throw new InvalidDataException($"{what} has no position.");
        int x = W(p.X), y = W(p.Y), z = W(p.Z);
        if (x < 0 || y < 0 || x >= WorldLimit || y >= WorldLimit || z < 0 || z >= WorldLimit)
            throw new InvalidDataException($"{what} is outside the level: the game places objects only from 0 to {WorldLimit / 16 - 1} editor units across and above 0 (it is at {p.X:0.#}, {p.Y:0.#}, {p.Z:0.#}).");
        return (x, y, z);
    }
}
