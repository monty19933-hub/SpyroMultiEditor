using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a level's edits come to once written: the new data entry and the figures the checks used.</summary>
public sealed record Spyro2LevelWriteResult(
    Spyro2Level Level, byte[] Entry, int PlacedObjects, int AddedObjects, int RemovedObjects, int Gems, int ReleaseGems,
    int DynamicSlots, int MemoryGrowth, int MemoryRoom)
{
    /// <summary>The level's code overlay when objects brought from other levels changed it (<see cref="Spyro2ObjectImport"/>).</summary>
    public byte[]? Overlay { get; init; }
    internal int[] DragonflyBits { get; init; } = [];
    public Spyro2ImportReport? Imported { get; init; }
    /// <summary>The dragons and eggs the level holds (<see cref="Spyro2Objectives"/>), with their object numbers.</summary>
    public IReadOnlyList<Spyro2ObjectivePlaced> Objectives { get; init; } = [];
    /// <summary>The bytes of the simpler models the level's crystal dragon and egg stand in for its memory (none: they are whole), and
    /// what the objects from Spyro the Dragon had to give up there (<see cref="Spyro2Spyro1Import"/>).</summary>
    internal IReadOnlyDictionary<int, int> StandingBytes { get; init; } = new Dictionary<int, int>();
    /// <summary>The level's talisman in the look of its new land, for the Guidebook (null: the game's own stays).</summary>
    internal ushort[]? Talisman { get; init; }
    /// <summary>What the level gave up for its dragons and eggs, so that it can be written again without looking for it.</summary>
    internal Spyro2Spyro1Import.Savings? Savings { get; init; }
    internal IReadOnlyList<string> ForeignWarnings { get; init; } = [];
    /// <summary>The classes Spyro the Dragon's gems were given in the level (<see cref="Spyro2Spyro1Import"/>).</summary>
    public IReadOnlyList<int> Spyro1GemClasses { get; init; } = [];
    /// <summary>The free classes the level's new objectives gave their people and animals (<see cref="Spyro2Tasks"/>).</summary>
    internal IReadOnlyList<int> TaskClasses { get; init; } = [];
    /// <summary>What the kinds from Spyro the Dragon are in the level, by the class each was given.</summary>
    internal IReadOnlyDictionary<int, Spyro2Spyro1Role> ForeignRoles { get; init; } = new Dictionary<int, Spyro2Spyro1Role>();
}

/// <summary>Writes a Spyro 2 level's edits (<see cref="Spyro2LevelEdits"/>) into its WAD data entry, the way the game's
/// loader (0x8001C734, USA) reads sub-file 3 (<see cref="Spyro2LogicFile"/>):
/// <list type="bullet">
/// <item>moves, turns and gem values change the object's record in place (+0x0C/+0x10/+0x14 position in world units =
/// editor units x 16, +0x46 heading, +0x50 gem value);</item>
/// <item>a removed object keeps its record and its number, so no other object, save bit or object list shifts: its state
/// (+0x48) becomes 0xFD, the state the game gives a placed object it has killed or collected (the update list
/// 0x80040EB0 and the draw list 0x80043924 skip negative states), and its height (+0x14) drops by 0x100000, below
/// zero, so the object grid (which the loader fills from x and y alone and the collision walk reads without looking at
/// the state) never brings it near Spyro; the game skips floor searches for negative positions (0x8003EEC8). The
/// release height is kept recoverable (+0x100000);</item>
/// <item>an added object is a copy of a placed object's record and own data: its record goes after the level's placed
/// records (the object block grows by 0x58 bytes per object, so the level keeps every one of its dynamic slots), its own
/// data is copied to the end of block 9, and the fix-up list gains the new record's +0x00 and the copy's inner pointers.
/// Everything after the object block moves, and every stored offset into it (fix-up entries and the pointers they name)
/// moves with it;</item>
/// <item>Spyro's start is the header's first three words and byte 0x0E.</item>
/// </list>
/// Refused plainly (<see cref="InvalidDataException"/>): unknown objects, gem values on objects that do not hold gems,
/// positions outside the 32 x 32 grid of 8,192-unit cells the game files objects in (or below zero), gems and gem holders
/// numbered 255 or more (the game keeps collected gems as one bit per object in 256 bits per level, and a dropped gem
/// names its holder in a byte where 255 means none), other added objects numbered 256 or more unless the release places
/// that class that high in the same level (the kill record is also 256 bits), and growth past the memory the level leaves
/// free below its drawing buffers (<see cref="Spyro2Memory"/>).</summary>
public static class Spyro2LevelWriter
{
    public const byte RemovedState = 0xFD;
    public const int RemovedDrop = 0x100000;
    /// <summary>The game's keeper of a level's animals (USA, every ordinary level's code, e.g. Hurricos 0x800706C0), the same
    /// as Year of the Dragon's (<see cref="YearOfTheDragon.YearOfTheDragonLevelWriter.KeeperClass"/>): every few seconds it
    /// takes an object of the class its own data's first word names whose state is 0x80 or more and whose home is far from
    /// the camera, puts it back at that home, sets it running and links it into the object grid once more.</summary>
    public const int KeeperClass = 3;
    /// <summary>Objects numbered at or above this cannot be gems or hold them (see the class summary).</summary>
    public const int MaxGemObjectIndex = 254;
    /// <summary>Add Object's words for a level that already numbers <paramref name="objects"/> objects: past the 256 the
    /// game keeps marks for (collected gems, defeated creatures) nothing that is collected or defeated can come in (null:
    /// it has room). Summer Forest numbers 272 (2026-12-06: its lists of the other games' objects said only "can't come in").</summary>
    public static string? FullNote(string levelName, int objects) => objects < 256 ? null :
        $"{levelName} already has {objects} objects, and Spyro 2 remembers collected gems and defeated creatures only for a level's first 256, " +
        "so nothing that holds gems, is collected or can be defeated can be added here: gems, chests, baskets, animals, enemies and people. " +
        "Dragons, eggs and placed rewards (Collectibles › Objectives) and power-ups can, and other levels have room.";
    public const int GridCells = 32, GridCellUnits = 8192, WorldLimit = GridCells * GridCellUnits;
    /// <summary>Bytes kept free below the drawing buffers after growth.</summary>
    public const int MemoryMargin = 0x400;

    private const int PersistCollected = 125;

    /// <summary>Keep a new ground's exit on a dry floor joined to its walk. The native exit actor, state and
    /// conditions are unchanged. This only replaces a terrain-generated move that left it off the route.</summary>
    private static IReadOnlyList<Spyro2ObjectChange> FitExit(Spyro2LevelData data, Vector3f start,
        IReadOnlyList<Spyro2ObjectChange> changes)
    {
        var exit = data.Objects.First(o => o.Class == Spyro2RewardGround.ExitClass && !o.Removed);
        var moving = changes.FirstOrDefault(c => c.Index == exit.Index);
        if (moving is { Removed: true } or { Position: not null, PlacesFollow: not true }) return changes;
        var at = moving?.Position ?? exit.Position;
        var to = Spyro2TerrainCompiler.FitExitPosition(Spyro2ScatterFloor.From(data), start, at, data.Level.Name);
        if (to == at) return changes;
        var repaired = new Spyro2ObjectChange
        {
            Index = exit.Index, Position = to, Heading = moving?.Heading, GemValue = moving?.GemValue,
            PlacesFollow = true,
        };
        return moving is null ? [.. changes, repaired] : [.. changes.Select(c => ReferenceEquals(c, moving) ? repaired : c)];
    }

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static void W32(Span<byte> b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b[at..], v);

    /// <summary>The level's data entry with the edits written (the entry unchanged, byte for byte, when there are
    /// none). <paramref name="memoryRoom"/>: bytes the level may grow by in memory (from <see cref="Spyro2Memory.Room"/>;
    /// null skips that check, for tests on synthetic levels).</summary>
    public static Spyro2LevelWriteResult Apply(Spyro2Level level, byte[] entry, Spyro2LevelEdits? edits, int? memoryRoom, bool? openAnywhere = null)
    {
        string name = level.Name;
        if (edits is not null && edits.Level != level.Index) throw new InvalidDataException($"These edits belong to {Spyro2Levels.All[Math.Clamp(edits.Level, 0, Spyro2Levels.Count - 1)].Name}, not {name}.");
        // The ground first (sub-file 1; sub-files 2 and 3 follow it): what it grows by comes off the memory room.
        var ground = edits?.NewGround is { IsEmpty: false } fresh ? Spyro2TerrainCompiler.Write(level, entry, fresh, memoryRoom) : Spyro2TerrainWriter.Apply(level, entry, edits?.Terrain, memoryRoom);
        byte[] oldGround = entry;
        entry = ground.Entry;
        // The result reports the room before the ground (with the growth of ground and objects beside it), as the brought
        // objects' writer takes room minus growth.
        int? roomBefore = memoryRoom;
        if (memoryRoom is { } beforeGround) memoryRoom = beforeGround - ground.MemoryGrowth;
        var subs = Spyro2LevelData.Subfile(entry, name);
        var (logicAt, logicSize) = subs[3];
        if (logicSize == 0 || logicAt + logicSize != entry.Length || subs.Skip(4).Any(s => s.Size != 0))
            throw new InvalidDataException($"{name}'s level file is not laid out as the game's (its object file is not the last part).");
        byte[] logic = entry.AsSpan(logicAt, logicSize).ToArray();
        var file = Spyro2LogicFile.Parse(logic, name);
        var (objectsAt, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        int count = file.ObjectCount;
        var records = Enumerable.Range(0, count).Select(i => logic.AsSpan(objectsAt + 8 + i * Spyro2Object.RecordBytes, Spyro2Object.RecordBytes).ToArray()).ToList();
        int releaseGems = records.Sum(GemsOf);
        IReadOnlyList<Spyro2ObjectChange> placed = edits?.Objects ?? [];
        if (edits?.NewGround is { IsEmpty: false } && edits.Start is { } newStart && !level.IsHomeworld &&
            records.Any(r => Class(r) == Spyro2RewardGround.ExitClass && r[0x48] != RemovedState))
        {
            // The saved move was chosen by the terrain editor before it knew which floors connect to Spyro's start.
            // Repair detached exits from older projects in preview and Create BIN as well as in new random games.
            placed = FitExit(Spyro2LevelData.Parse(level, entry), newStart.Position, placed);
        }
        if (edits?.NewGround is { IsEmpty: false })
            placed = Spyro2OldThings.WithoutEarlySpeakers(level, [.. records.Select(Class)], placed);
        if (edits?.NewGround is { IsEmpty: false })
            placed = Spyro2OldThings.Beside(level, [.. records.Select(r => (Class(r), new Vector3f(I32(r, 0x0C) / 16f, I32(r, 0x10) / 16f, I32(r, 0x14) / 16f)))], placed);
        // A made level's rockets go with the strong chests they were for (Spyro2Containers).
        bool containers = openAnywhere ?? Spyro2Containers.Changes(edits);
        if (containers && Spyro2Containers.Rockets(records) is { Count: > 0 } rockets)
            placed = [.. placed.Where(c => !rockets.Contains(c.Index)), .. rockets.Select(i => new Spyro2ObjectChange { Index = i, Removed = true })];
        if (edits is null || !containers && (edits.IsEmpty || edits.Start is null && edits.Added.Count == 0 && placed.All(o => o.IsEmpty)))
            return new(level, entry, count, 0, 0, releaseGems, releaseGems, file.DynamicSlots, ground.MemoryGrowth, roomBefore ?? 0);

        int RecordAt(int i) => objectsAt + 8 + i * Spyro2Object.RecordBytes;
        // Placed objects: changes in place.
        if (placed.Where(c => !c.IsEmpty).GroupBy(c => c.Index).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new InvalidDataException($"The edits list object {twice.Key} in {name} twice.");
        int removed = 0;
        // Removing: gems, gem holders and whatever else the game remembers as collected are marked collected (state 0xFD) and
        // dropped under the level, as the game leaves them. Anything else (creatures, people, things) gets the same state, for
        // the game's object loop (Hurricos 0x8006F834) passes over every object whose state is 0x80 or more: left running, one
        // sent away still turned towards Spyro, looked for its neighbours or was woken by the group it belongs to (+0x43),
        // and the game stopped (Hurricos' lightning orbs, Aquaria Towers' submarine). It is also sent away whole, record and
        // home: beside everything else in the level and far under the ground (Spyro2TerrainCompiler.Park), should anything
        // set it running again. The animals a keeper brings back to life (KeeperClass) need more: the game links every
        // object with a model into the object grid as the level loads, whatever its state, so one brought back is linked
        // twice, the cell's list loops, and the game stops when it is walked. They take the class the game's setup gives
        // neither a model nor a place in the grid (Spyro2FlyIn.InertClass), which no keeper looks for.
        List<(int Index, (int X, int Y, int Z) Home)> exiled = [];
        List<(int Index, (int X, int Y, int Z) From, (int X, int Y, int Z) To)> followed = [];
        var kept = Kept(records, logic, placed.Where(c => !c.IsEmpty && c.Removed).Select(c => c.Index).ToHashSet());
        Vector3f? park = null;
        Vector3f Park()
        {
            if (park is { } known) return known;
            // (Where everything that stays will stand: what is taken out says nothing about the ground.)
            var changes = placed.Where(c => !c.IsEmpty).ToDictionary(c => c.Index);
            var (lo, hi) = Spyro2TerrainCompiler.Box(records.Select((r, i) => (r, Change: changes.GetValueOrDefault(i))).Where(x => x.Change?.Removed != true)
                .Select(x => x.Change?.Position ?? new Vector3f(I32(x.r, 0x0C) / 16f, I32(x.r, 0x10) / 16f, I32(x.r, 0x14) / 16f)));
            return (park = Spyro2TerrainCompiler.Park(lo, hi)).Value;
        }
        foreach (var change in placed.Where(c => !c.IsEmpty))
        {
            if (change.Index < 0 || change.Index >= count) throw new InvalidDataException($"{name} has no object {change.Index} (it places {count}).");
            byte[] r = records[change.Index];
            string what = $"Object {change.Index} in {name} ({Spyro2Classes.Find(Class(r)).Name})";
            if (change.Position is { } p) SetPosition(r, p, what);
            if (change.Position is not null && change.PlacesFollow == true && !change.Removed)
                followed.Add((change.Index, (I32(logic, RecordAt(change.Index) + 0x0C), I32(logic, RecordAt(change.Index) + 0x10), I32(logic, RecordAt(change.Index) + 0x14)), (I32(r, 0x0C), I32(r, 0x10), I32(r, 0x14))));
            if (change.Heading is { } h) r[0x46] = (byte)Spyro2Edits.CheckHeading(h);
            if (change.GemValue is { } v) SetGems(r, v, what);
            if (change.Removed)
            {
                if (Remembered(r))
                {
                    r[0x48] = RemovedState;
                    W32(r, 0x14, I32(r, 0x14) - RemovedDrop);
                }
                else
                {
                    byte[] release = logic.AsSpan(RecordAt(change.Index), Spyro2Object.RecordBytes).ToArray();
                    exiled.Add((change.Index, (I32(release, 0x0C), I32(release, 0x10), I32(release, 0x14))));
                    var at = Park();
                    W32(r, 0x0C, (int)(at.X * 16)); W32(r, 0x10, (int)(at.Y * 16)); W32(r, 0x14, I32(release, 0x14) - RemovedDrop);
                    r[0x48] = RemovedState;
                    if (kept.Contains(Class(r))) BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), Spyro2FlyIn.InertClass);
                }
                removed++;
            }
        }

        // Containers that need the level's own ground become ones that open anywhere.
        IReadOnlyList<Spyro2Containers.Swap> swaps = [];
        if (containers)
        {
            var release = Enumerable.Range(0, count).Select(i => logic.AsSpan(RecordAt(i), Spyro2Object.RecordBytes).ToArray()).ToList();
            swaps = Spyro2Containers.Swaps(records, release, file.Fixups.ToHashSet());
            foreach (var swap in swaps) records[swap.Index] = Spyro2Containers.Record(records[swap.Index], release[swap.Like]);
        }

        // Added objects: copies of placed records and their own data.
        var (ownAt, ownLength) = file.Block(Spyro2LogicFile.OwnDataBlock);
        int ownEnd = ownAt + ownLength;
        var starts = records.Select(r => I32(r, 0)).Where(o => o > ownAt && o < ownEnd).Append(ownEnd).Distinct().Order().ToList();
        var fixups = new HashSet<int>(file.Fixups);
        List<byte[]> added = [];
        // Per added object: its own data copied (null: it shares the target, as the release's objects whose word +0x00
        // points outside block 9's data do), where the copy came from, and the copy's pointer words (from its start).
        List<(byte[]? Data, int SourceAt, int[] Inner)> copies = [];
        int index = count;
        var releaseHigh = records.Skip(256).Select(Class).ToHashSet();
        foreach (var add in edits.Added)
        {
            if (add.Source < 0 || add.Source >= count) throw new InvalidDataException($"An added object in {name} copies object {add.Source}, which the level does not place (it places {count}).");
            byte[] source = logic.AsSpan(RecordAt(add.Source), Spyro2Object.RecordBytes).ToArray();
            int cls = Class(source);
            string what = $"The added {Spyro2Classes.Find(cls).Name} (a copy of object {add.Source}) in {name}";
            if (source[0x3B] == PersistCollected && index > MaxGemObjectIndex)
                throw new InvalidDataException($"{what} cannot be added: {name} already numbers its objects up to {index - 1}, and the game remembers collected gems and gem holders only among a level's first {MaxGemObjectIndex + 1} objects.");
            if (index >= 256 && !releaseHigh.Contains(cls))
                throw new InvalidDataException($"{what} cannot be added: it would be object {index}, and the game keeps track of defeated objects only among a level's first 256 (the original {name} places no object of this kind that high).");
            if (!fixups.Contains(RecordAt(add.Source)))
                throw new InvalidDataException($"{what} cannot be added: the original object's own data is not where the game keeps it.");
            byte[] r = (byte[])source.Clone();
            SetPosition(r, add.Position, what);
            r[0x46] = (byte)Spyro2Edits.CheckHeading(add.Heading);
            if (add.GemValue is { } v) SetGems(r, v, what);
            int own = I32(source, 0);
            if (own > ownAt && own < ownEnd)
            {
                int end = OwnDataEnd(records, cls, own, ownEnd, starts, fixups, at => I32(logic, at));
                copies.Add((logic.AsSpan(own, end - own).ToArray(), own, [.. file.Fixups.Where(f => f >= own && f < end).Select(f => f - own)]));
            }
            else copies.Add((null, own, []));
            added.Add(r);
            index++;
        }

        // Gems: the game counts a level complete at its release total (the executable's table at 0x800647F4, in hundreds).
        int gems = records.Sum(GemsOf) + added.Sum(GemsOf);

        // New layout: block 8 grows by the added records (its spare room keeps its size, so the level keeps its dynamic
        // slots), block 9 by the copies; everything after block 8 moves.
        int delta8 = added.Count * Spyro2Object.RecordBytes;
        int[] copyAt = new int[copies.Count];
        int grow9 = 0;
        for (int k = 0; k < copies.Count; k++)
            if (copies[k].Data is { } data) { copyAt[k] = ownEnd + delta8 + grow9; grow9 += (data.Length + 3) & ~3; }
        int Relocate(int offset) => offset >= ownEnd ? offset + delta8 + grow9 : offset >= ownAt ? offset + delta8 : offset;

        byte[] block8 = new byte[file.Blocks[Spyro2LogicFile.ObjectBlock].Length + delta8];
        W32(block8, 0, block8.Length);
        W32(block8, 4, count + added.Count);
        for (int i = 0; i < count; i++) records[i].CopyTo(block8, 8 + i * Spyro2Object.RecordBytes);
        for (int k = 0; k < added.Count; k++) added[k].CopyTo(block8, 8 + (count + k) * Spyro2Object.RecordBytes);
        byte[] block9 = new byte[ownLength + grow9];
        file.Blocks[Spyro2LogicFile.OwnDataBlock].CopyTo(block9, 0);
        W32(block9, 0, block9.Length);
        for (int k = 0; k < copies.Count; k++)
            if (copies[k].Data is { } data) data.CopyTo(block9, copyAt[k] - delta8 - ownAt);
        // An object sent away takes its home along: the place its own data keeps that is exactly where it stood (its own
        // data only, up to the next object's).
        foreach (var (i, home) in exiled)
        {
            int own = I32(records[i], 0);
            if (own <= ownAt || own >= ownEnd) continue;
            int next = starts.First(o => o > own);
            for (int k = own; k + 12 <= next; k += 4)
                if (I32(block9, k - ownAt) == home.X && I32(block9, k - ownAt + 4) == home.Y && I32(block9, k - ownAt + 8) == home.Z)
                {
                    W32(block9, k - ownAt, I32(records[i], 0x0C)); W32(block9, k - ownAt + 4, I32(records[i], 0x10)); W32(block9, k - ownAt + 8, I32(records[i], 0x14));
                    k += 8;
                }
        }
        // An object moved with its places (Spyro2ObjectChange.PlacesFollow): its home and path move with it.
        // People, and the parts of tasks that work on any ground, are sent to those places by their scripts: on a new ground
        // they are fitted to its floor (Spyro2ScatterPlaces.Fit).
        var lamps = Spyro2LampChase.Active(level, edits);
        var people = new Lazy<(IReadOnlySet<int> Who, Spyro2ScatterFloor Before, Spyro2ScatterFloor Now, Dictionary<Spyro2ScatterFloor.Place, int> Walk)?>(() =>
        {
            if (edits.NewGround is not { IsEmpty: false }) return null;
            var was = Spyro2LevelData.Parse(level, oldGround);
            var speakers = Spyro2OldThings.Speakers(was, oldGround);
            var home = Spyro2Levels.All[level.TemplateIndex];
            var who = was.Objects.Where(o => Spyro2OldThings.IsPerson(o, speakers) || Spyro2OldThings.Kept(home, o.Class)).Select(o => o.Index).ToHashSet();
            if (!followed.Any(f => who.Contains(f.Index))) return null;
            var now = Spyro2ScatterFloor.From(Spyro2LevelData.Parse(level, entry));
            return (who, Spyro2ScatterFloor.From(was), now, now.Walk(edits.Start?.Position ?? was.Start, requireReturn: true));
        });
        HashSet<int> pointersGone = [];
        List<(int At, int Target)> pointersNew = [];
        foreach (var swap in swaps)
        {
            int own = I32(records[swap.Index], 0);
            var (gone, made) = Spyro2Containers.OwnData(swap, block9, ownAt, own, starts.First(o => o > own), I32(logic, I32(logic, RecordAt(swap.Like)) + Spyro2Containers.Table), fixups);
            pointersGone.UnionWith(gone);
            if (made is { } pointer) pointersNew.Add(pointer);
        }
        foreach (var (i, from, to) in followed)
        {
            if (swaps.Any(s => s.Index == i)) continue;   // (a hopping vase's places went with it)
            if (lamps?.Thieves.FirstOrDefault(t => t.Index == i) is { } thief)
                Spyro2LampChase.Write(thief, block9, ownAt, I32(records[i], 0), starts, fixups);
            else if (people.Value is { } p && p.Who.Contains(i))
                Spyro2ScatterPlaces.Fit(level, Class(records[i]), block9, ownAt, starts, fixups, I32(records[i], 0), from, to, p.Before, p.Now, p.Walk);
            else Spyro2ScatterPlaces.Shift(level, Class(records[i]), block9, ownAt, starts, fixups, I32(records[i], 0), from, to);
        }
        if (Spyro2GlimmerHunt.Active(level, edits) is { } hunt)
            Spyro2GlimmerHunt.WriteEscort(hunt, block9, ownAt, I32(records[Spyro2GlimmerHunt.Guide], 0), starts, fixups);
        var blocks = file.Blocks.Select(x => (byte[])x.Clone()).ToList();
        blocks[Spyro2LogicFile.ObjectBlock] = block8;
        blocks[Spyro2LogicFile.OwnDataBlock] = block9;

        // The fix-up list names words that hold sub-file offsets: both the entries and those words' values move.
        int[] blockAt = new int[blocks.Count];
        for (int k = 0, at = Spyro2LogicFile.HeaderBytes; k < blocks.Count; at += blocks[k].Length, k++) blockAt[k] = at;
        void Put(int offset, int value)
        {
            int k = Array.FindLastIndex(blockAt, a => a <= offset);
            if (k < 0) throw new InvalidDataException($"{name}'s object file names a pointer outside its blocks.");
            W32(blocks[k], offset - blockAt[k], value);
        }
        List<int> newFixups = new(file.Fixups.Count + 2 * added.Count);
        foreach (int f in file.Fixups)
        {
            if (pointersGone.Contains(f)) continue;
            int moved = Relocate(f);
            Put(moved, Relocate(I32(logic, f)));
            newFixups.Add(moved);
        }
        foreach (var (at, target) in pointersNew)
        {
            Put(Relocate(at), Relocate(target));
            newFixups.Add(Relocate(at));
        }
        for (int k = 0; k < added.Count; k++)
        {
            int recordAt = RecordAt(count + k);
            var (data, sourceAt, inner) = copies[k];
            Put(recordAt, data is null ? Relocate(sourceAt) : copyAt[k]);
            newFixups.Add(recordAt);
            if (data is null) continue;
            foreach (int word in inner)
            {
                int target = I32(logic, sourceAt + word);
                // A pointer into the copied data points into the copy; any other keeps its (moved) target.
                Put(copyAt[k] + word, target >= sourceAt && target < sourceAt + data.Length ? copyAt[k] + (target - sourceAt) : Relocate(target));
                newFixups.Add(copyAt[k] + word);
            }
        }

        // Spyro's start.
        byte[] header = (byte[])file.Header.Clone();
        if (edits.Start is { } start)
        {
            var (x, y, z) = World(start.Position, $"Spyro's start in {name}");
            W32(header, 0, x); W32(header, 4, y); W32(header, 8, z);
            header[0x0E] = (byte)Spyro2Edits.CheckHeading(start.Heading);
        }

        var rebuilt = file.With(header, blocks, newFixups);
        int growth = rebuilt.MemoryBytes(demo: true) - file.MemoryBytes(demo: true);
        if (memoryRoom is { } room && growth > room - MemoryMargin)
            throw new InvalidDataException($"{name} has no memory left for these additions: they need {growth:N0} more bytes and the level leaves {Math.Max(0, room - MemoryMargin):N0} free below the game's drawing buffers. Add fewer objects, or copy objects with less data (gems and vases need little; creatures with paths need more).");
        byte[] newLogic = rebuilt.Build();
        byte[] result = new byte[logicAt + newLogic.Length];
        entry.AsSpan(0, logicAt).CopyTo(result);
        newLogic.CopyTo(result, logicAt);
        W32(result, 8 * 3 + 4, newLogic.Length);
        return new(level, result, count, added.Count, removed, gems, releaseGems, rebuilt.DynamicSlots, growth + ground.MemoryGrowth, roomBefore ?? 0);
    }

    private static int Class(byte[] r) => BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36));

    /// <summary>Where the copy of the own data of an object of class <paramref name="cls"/> starting at
    /// <paramref name="own"/> ends. Objects keep their own data in block 9 one after another, but not always as one
    /// record each: some levels weave them (Metro Speedway's and Canyon Speedway's objects keep zero-ended lists of which
    /// each next object's list is the tail; a creature's path may run on into the next object's data), so the room up to
    /// the next object's data does not tell how much an object reads. Two cases:
    /// <list type="bullet">
    /// <item>a fixed record: at least three objects of the class in the level, every one with the same room up to the
    /// next object's data and pointers at the same places in it, at least 8 bytes in (a gem's 24 bytes of state, a
    /// basket's 4, a vase's 24 bytes and a pointer to a table the vases share; the first vase's room also holds that
    /// table, which every vase's pointer names), and not a record under 12 bytes that some object's data follows with a
    /// pointer (Canyon Speedway's woven 8-byte links). Exactly the record is copied;</item>
    /// <item>anything else: the copy runs to the end of block 9, so whatever the original reads from its start onwards,
    /// the copy reads the same (its pointers into that stretch point into the copy). This costs memory, which the
    /// memory check weighs.</item>
    /// </list></summary>
    internal static int OwnDataEnd(List<byte[]> records, int cls, int own, int ownEnd, List<int> starts, IReadOnlyCollection<int> fixups, Func<int, int> fixupValue)
    {
        int Next(int at) => starts.First(o => o > at);
        var mine = records.Where(r => Class(r) == cls).Select(r => I32(r, 0)).Where(o => o < ownEnd && starts.Contains(o)).Distinct().Order().ToList();
        if (mine.Count >= 3)
        {
            var sizes = mine.Select(o => Next(o) - o).ToList();
            int size = sizes.GroupBy(x => x).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).First().Key;
            var patterns = mine.Select(o => string.Join(",", fixups.Where(f => f >= o && f < o + size).Select(f => f - o).Order())).Distinct().ToList();
            if (sizes.Min() == size && patterns.Count == 1)
            {
                var pattern = fixups.Where(f => f >= mine[0] && f < mine[0] + size).Select(f => f - mine[0]).ToList();
                var larger = mine.Where(o => Next(o) - o != size).ToList();
                // A short record followed straight away by a pointer may be one link of a list woven through the
                // following objects' data (Canyon Speedway's 8-byte entries): copy the rest of block 9 instead.
                bool woven = size < 12 && mine.Any(o => fixups.Contains(Next(o)));
                if (larger.Count == 0 && pattern.All(o => o >= 8) && !woven) return own + size;
                if (larger.Count > 0 && pattern.Count > 0 && pattern.All(o => o >= 8))
                {
                    // The larger rooms hold a table the records' pointers name (the vases' shared table).
                    var targets = mine.SelectMany(o => pattern.Select(k => fixupValue(o + k))).ToHashSet();
                    if (larger.All(o => targets.Any(t => t >= o + size && t < Next(o)))) return own + size;
                }
            }
        }
        return ownEnd;
    }

    /// <summary>The gems an object record is or holds (0 once removed).</summary>
    internal static int GemsOf(byte[] r) =>
        r[0x48] != RemovedState && Spyro2Classes.IsGemHolder(Class(r)) && r[0x50] is 1 or 2 or 5 or 10 or 25 ? r[0x50] : 0;

    private static void SetGems(byte[] r, int value, string what)
    {
        if (!Spyro2Classes.IsGemHolder(Class(r))) throw new InvalidDataException($"{what} is not a gem and holds no gems, so it has no gem value.");
        r[0x50] = (byte)Spyro2Edits.CheckGemValue(value);
    }

    /// <summary>The classes the level's keepers (<see cref="KeeperClass"/>) bring back to life: the first word of each keeper's
    /// own data (a keeper taken out, <paramref name="removing"/>, brings none back).</summary>
    internal static HashSet<int> Kept(IReadOnlyList<byte[]> records, byte[] logic, IReadOnlySet<int> removing)
    {
        HashSet<int> result = [];
        for (int i = 0; i < records.Count; i++)
        {
            if (Class(records[i]) != KeeperClass || removing.Contains(i) || records[i][0x48] >= 0x80) continue;
            int own = I32(records[i], 0);
            if (own > 0 && own + 4 <= logic.Length && I32(logic, own) is > 0 and < Spyro2FlyIn.InertClass and var cls) result.Add(cls);
        }
        return result;
    }

    /// <summary>Whether the game remembers the object as collected (gems, gem holders, orbs and the like keep a removed
    /// state); creatures, people and things it brings back each time the level loads.</summary>
    private static bool Remembered(byte[] r)
    {
        int cls = Class(r);
        return r[0x3B] == PersistCollected || Spyro2Classes.IsGemHolder(cls)
            || Spyro2Classes.Find(cls).Category is Spyro2ClassCategory.Gem or Spyro2ClassCategory.Orb or Spyro2ClassCategory.Talisman;
    }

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
