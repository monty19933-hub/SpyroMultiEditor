using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Serialization;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>One level of Spyro 2's extra homeworld: the level of the copied homeworld it is made from (its template: its
/// code, and its data before the place's own edits) and the name the game shows for it.</summary>
public sealed class Spyro2NewWorldLevel
{
    public int Source { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>Spyro 2's extra homeworld (spyro2-edits.json "newWorld", <see cref="Spyro2NewWorld"/>): a fourth homeworld made
/// from one of the game's (its people, doorways and code) with two levels of its own made from two of that homeworld's
/// levels, a doorway in the homeworld it is made from leading to it, and one of its doorways leading back. Each of the
/// three places (29, 30, 31) is a level of the editor's own, edited like any other (spyro2-edits.json "levels" with level
/// 29-31): Create › Extra Homeworld… and Random Game give each a ground of its own.</summary>
public sealed class Spyro2NewWorldPlan
{
    /// <summary>The name the game shows for the new homeworld (Guidebook, "Entering …").</summary>
    public string Name { get; set; } = Spyro2NewWorld.DefaultName;
    /// <summary>The homeworld it is copied from, and where its entrance is (level index; Winter Tundra).</summary>
    public int Home { get; set; } = 21;
    /// <summary>The level whose doorway in <see cref="Home"/> becomes the new homeworld's entrance (its copy of that
    /// doorway still leads to the level: Dragon Shores).</summary>
    public int Entrance { get; set; } = 27;
    /// <summary>The level whose doorway in the new homeworld leads back to <see cref="Home"/> (Robotica Farms).</summary>
    public int WayBack { get; set; } = 25;
    /// <summary>The new homeworld's levels (up to <see cref="Spyro2NewWorld.MaxLevels"/>), each copied from a level of
    /// <see cref="Home"/> whose doorway it takes over.</summary>
    public List<Spyro2NewWorldLevel> Levels { get; set; } = [];

    [JsonIgnore] public bool IsEmpty => Levels.Count == 0;
}

/// <summary>What Create BIN writes for the extra homeworld: the six WAD entries (homeworld code and data, then each level's
/// code and data: each place as written with its own edits), the loading overlay (WAD entry 1) with its hook, and the
/// entrance homeworld's data entry.</summary>
public sealed record Spyro2NewWorldBuild(IReadOnlyList<byte[]> Entries, byte[] LoadingOverlay, byte[] EntranceData)
{
    /// <summary>Sectors the six entries take after the image's end (each starts on its own sector).</summary>
    public int Sectors => Entries.Sum(e => (e.Length + Spyro2Export.User - 1) / Spyro2Export.User);
}

/// <summary>
/// Spyro 2: Ripto's Rage! (USA) with an extra homeworld and two levels of its own, measured in the executable and the
/// emulator (2026-11-22):
/// <list type="bullet">
/// <item>every per-level table of the executable has 32 places (the game uses 29): gem totals 0x800647F4, orbs
/// 0x80064834, names 0x800649B4, return slots 0x80064A34, homeworld ids 0x80064B84, songs 0x80060140, fall heights
/// 0x80060234 and the rest of <see cref="Tables"/>, and the saved game's arrays (gems found 0x8006AC04, collected bits
/// 0x8006AC84 + 32 x level, talismans 0x8006B264). Levels 29-31 are the spare places: the new homeworld is 29 (id 60),
/// its levels 30 and 31 (ids 63, 64), each given its source level's entries in every table;</item>
/// <item>the game's films are level indices too (ids 70-81 are indices 29-40, with empty code entries: WAD rows 72-95), so
/// the WAD rows of 29-31 belong to the opening films. The loading overlay (WAD entry 1, at 0x8006D264 while a level loads)
/// turns the destination id (0x80066F90) into the index (0x80070504) and stores it (0x80070514); there it now calls
/// <see cref="Cave"/> (a library function nothing calls, 0x80056198-0x8005638F), which stores the index and fills the
/// RAM WAD rows 72-77 with the films' rows, or with the new world's when the destination is one of its ids. Every loader
/// (the loading overlay's and the executable's) then reads the right entries;</item>
/// <item>the six entries are appended after the image's end (the WAD's rows give sectors from WAD.WAD's start, and the
/// game reads any sector of the disc); songs from other games go after them;</item>
/// <item>doorways lead by level id (the doorway table's records, +66): the homeworld's copy keeps its ground and doorways,
/// the levels' doorways lead to the new levels, one leads back; in the source homeworld the entrance level's doorway
/// leads to the new homeworld. Spyro walks out at the return place (0x80064A54 + 8 x slot) of the level he left: the new
/// levels keep their sources' slots (the same ground), leaving the new homeworld walks out at the entrance level's slot,
/// and arriving from the source homeworld at the way-back level's slot.</item>
/// </list></summary>
public static class Spyro2NewWorld
{
    public const string DefaultName = "Crystal Isles";
    public const int MaxLevels = 2, HomeIndex = 29;
    public static readonly IReadOnlyList<int> LevelIndices = [30, 31];
    /// <summary>The new homeworld's id, then its levels'. Unused by the game (the id table gives index 0 for them).</summary>
    public static readonly IReadOnlyList<int> Ids = [60, 63, 64];
    /// <summary>The cave (the 504-byte library function nothing calls): its code (40 words at most), the films' and the new
    /// world's WAD rows (48 bytes each), the new ids (4), the return and load places it swaps (<see cref="MaxSwaps"/> target
    /// addresses ending in 0, then the game's places and the new homeworld's, 8 bytes each), then the names.</summary>
    public const uint Cave = 0x80056198, CaveEnd = 0x80056390, Code = Cave, FilmRows = Cave + 0xA0, NewRows = FilmRows + 48, IdBytes = NewRows + 48,
        SwapTargets = IdBytes + 4, SwapNormal = SwapTargets + 4 * (MaxSwaps + 1), SwapNew = SwapNormal + 8 * MaxSwaps, NamePool = SwapNew + 8 * MaxSwaps;
    /// <summary>Places the cave swaps at most (the return places Spyro walks out at in the new homeworld, its load places).</summary>
    public const int MaxSwaps = 6;
    /// <summary>The RAM WAD rows of indices 29-31 (rows 72-77).</summary>
    public const uint RamRows = 0x80067918;
    public const int FirstFilmRow = 72;
    /// <summary>The loading overlay's store of the level index (lui at,0x8006; sw v0,0x6F54(at)), its load address.</summary>
    public const uint LoadingOverlayBase = 0x8006D264, LevelStore = 0x80070510;
    /// <summary>The Guidebook's world tables (4 places, the game fills 3: counts, first place in the order list, picture)
    /// and its order list (0x80063EA0, 29 + 3 free), and the right arrow's limit (slti v0,v0,2 at 0x80018764).</summary>
    public const uint GuideCounts = 0x80066E60, GuideStarts = 0x80066E64, GuidePictures = 0x80066E68, GuideOrder = 0x80063EA0, GuideArrow = 0x80018764;
    public const uint GuideArrowWorlds3 = 0x28420002, GuideArrowWorlds4 = 0x28420003;
    public const uint IdToIndex = 0x80064940, IndexToId = 0x80064994, HomeworldIds = 0x80064B84, Names = 0x800649B4, ReturnSlots = 0x80064A34;

    /// <summary>The per-level tables (address, bytes a level) the new levels take their source's entries in.</summary>
    public static readonly IReadOnlyList<(uint Address, int Stride)> Tables =
    [
        (0x80060140, 1), (0x800601B4, 4), (0x80060234, 4), (0x80061BB8, 1), (0x800632AC, 1), (0x800647F4, 1), (0x80064814, 1),
        (0x80064834, 1), (0x80064854, 4), (0x800648D4, 1), (0x800648F4, 1), (0x80064A34, 1), (0x80064B1C, 1), (0x80064BA4, 8),
    ];

    private const uint LoadAddress = 0x80010000;
    private const int Header = 0x800;
    private static int Off(uint address) => (int)(address - LoadAddress) + Header;

    /// <summary>The levels of a homeworld with a doorway of their own in it (ordinary levels, speedways, Dragon Shores),
    /// in the game's order.</summary>
    public static IReadOnlyList<Spyro2Level> DoorwayLevels(int home) => [.. Spyro2Levels.All.Where(l => l.Index != home && !l.IsHomeworld && l.Kind != Spyro2LevelKind.Boss &&
        string.Equals(l.Homeworld, Spyro2Levels.All[home].Homeworld, StringComparison.Ordinal))];

    /// <summary>The levels the new homeworld's own levels may be copied from: the copied homeworld's ordinary levels.</summary>
    public static IReadOnlyList<Spyro2Level> Sources(int home) => [.. DoorwayLevels(home).Where(l => l.Kind == Spyro2LevelKind.Level)];

    /// <summary>The extra homeworld's places as levels of the editor's own (none without a plan): the homeworld (29), then
    /// its levels (30, 31), each named as the plan names it, in the new homeworld, with its template's code and release data
    /// (<see cref="Spyro2Level.Template"/>). They are edited, measured and written like the game's own levels.</summary>
    public static IReadOnlyList<Spyro2Level> Places(Spyro2NewWorldPlan? plan)
    {
        if (plan is null || plan.IsEmpty || plan.Home is < 0 or >= Spyro2Levels.Count) return [];
        static Spyro2Level Place(int index, string name, string world, Spyro2Level template) =>
            template with { Index = index, Name = name, Homeworld = world, Template = template.Index };
        List<Spyro2Level> places = [Place(HomeIndex, plan.Name, plan.Name, Spyro2Levels.All[plan.Home])];
        for (int k = 0; k < Math.Min(plan.Levels.Count, MaxLevels); k++)
            if (plan.Levels[k].Source is >= 0 and < Spyro2Levels.Count)
                places.Add(Place(LevelIndices[k], plan.Levels[k].Name, plan.Name, Spyro2Levels.All[plan.Levels[k].Source]));
        return places;
    }

    /// <summary>Renames one of the extra homeworld's places (its plan's name for it); refused as the plan's names are.</summary>
    public static void Rename(Spyro2Edits all, int index, string name)
    {
        var plan = all.NewWorld ?? throw new InvalidDataException("There is no extra homeworld to rename.");
        int k = index - LevelIndices[0];
        if (index != HomeIndex && (k < 0 || k >= plan.Levels.Count)) throw new InvalidDataException($"The extra homeworld has no place {index}.");
        if (Spyro2Names.Problem(name) is { } problem) throw new InvalidDataException(problem);
        if (index == HomeIndex) plan.Name = name; else plan.Levels[k].Name = name;
    }

    /// <summary>Whether a level index is one of the extra homeworld's places (29-31).</summary>
    public static bool IsPlace(int index) => index is >= HomeIndex and < HomeIndex + 1 + MaxLevels;

    /// <summary>The level of that index: one of the game's 29, or a place of the plan's extra homeworld.</summary>
    public static Spyro2Level LevelOf(int index, Spyro2NewWorldPlan? plan) =>
        index is >= 0 and < Spyro2Levels.Count ? Spyro2Levels.All[index]
        : Places(plan).FirstOrDefault(p => p.Index == index) ?? throw new ArgumentException($"Spyro 2 has no level {index}{(IsPlace(index) ? " (no extra homeworld holds it)" : "")}.", nameof(index));

    /// <summary>The level of that index, or null when the game (with the plan's extra homeworld) has none.</summary>
    public static Spyro2Level? FindLevel(int index, Spyro2NewWorldPlan? plan) =>
        index is >= 0 and < Spyro2Levels.Count ? Spyro2Levels.All[index] : Places(plan).FirstOrDefault(p => p.Index == index);

    /// <summary>The game's levels, then the extra homeworld's places.</summary>
    public static IReadOnlyList<Spyro2Level> AllLevels(Spyro2NewWorldPlan? plan) => [.. Spyro2Levels.All, .. Places(plan)];

    /// <summary>The new homeworld's edits as Create BIN writes them: its own, with the boss's trigger (class 1045) and the
    /// boss's doorway object taken out. Its template's boss door is no way to a boss from the new homeworld: the trigger
    /// loads the level of id <c>*0x80066F90 + 16</c>, which from the new homeworld (id 60) is one of the films.</summary>
    public static Spyro2LevelEdits HomeEdits(Spyro2Level place, Spyro2LevelEdits? edits, Spyro2LevelData release, byte[] logic)
    {
        var result = edits is null ? new Spyro2LevelEdits { Level = place.Index, LevelName = place.Name }
            : System.Text.Json.JsonSerializer.Deserialize<Spyro2LevelEdits>(System.Text.Json.JsonSerializer.Serialize(edits))!;
        var boss = Spyro2Homeworlds.BossOf(Spyro2Levels.All[place.TemplateIndex]);
        foreach (var o in release.Objects)
        {
            bool trigger = o.Class == Spyro2Homeworlds.BossDoor;
            bool name = o.Class == Spyro2Homeworlds.DoorwayObject && boss is not null && o.PropertiesOffset > 0 && (long)o.PropertiesOffset + 4 <= logic.Length &&
                BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan((int)o.PropertiesOffset)) == boss.Index;
            if (trigger || name) result.Remove(o.Index);
        }
        return result;
    }

    /// <summary>A plan with the defaults (Winter Tundra, its Dragon Shores doorway as the entrance, Mystic Marsh and Cloud
    /// Temples copied, Robotica Farms' doorway the way back).</summary>
    public static Spyro2NewWorldPlan Default() => new()
    {
        Levels = [new() { Source = 22, Name = "Glass Grotto" }, new() { Source = 23, Name = "Prism Peaks" }],
    };

    /// <summary>Why the plan can't be built (null: it can).</summary>
    public static string? Refusal(Spyro2NewWorldPlan plan)
    {
        if (plan.Home is < 0 or >= Spyro2Levels.Count || !Spyro2Levels.All[plan.Home].IsHomeworld || Spyro2Homeworlds.DoorwayCount(Spyro2Levels.All[plan.Home]) == 0)
            return "The extra homeworld is copied from Summer Forest, Autumn Plains or Winter Tundra.";
        var doors = DoorwayLevels(plan.Home).Select(l => l.Index).ToHashSet();
        string home = Spyro2Levels.All[plan.Home].Name;
        if (plan.Levels.Count is < 1 or > MaxLevels) return $"The extra homeworld holds 1 or {MaxLevels} levels (the game has room for {MaxLevels}).";
        var sources = Sources(plan.Home).Select(l => l.Index).ToHashSet();
        foreach (var l in plan.Levels)
            if (!sources.Contains(l.Source)) return $"The extra homeworld's levels are copied from {home}'s levels: {string.Join(", ", Sources(plan.Home).Select(s => s.Name))}.";
        if (plan.Levels.Select(l => l.Source).Distinct().Count() != plan.Levels.Count) return "The extra homeworld's two levels must be copied from two different levels.";
        if (!doors.Contains(plan.Entrance)) return $"The entrance is the doorway of one of {home}'s levels.";
        if (!sources.Contains(plan.WayBack)) return $"The way back is the doorway of one of {home}'s ordinary levels.";
        if (plan.Levels.Any(l => l.Source == plan.Entrance || l.Source == plan.WayBack) || plan.Entrance == plan.WayBack)
            return "The entrance, the way back and the two levels must use four different doorways.";
        foreach (var name in plan.Levels.Select(l => l.Name).Prepend(plan.Name))
            if (Spyro2Names.Problem(name) is { } problem) return problem;
        return null;
    }

    /// <summary>The entries Create BIN writes for the plan: <paramref name="dataOf"/>/<paramref name="overlayOf"/> give a
    /// level's data and code entries as the build writes them (edited or as released); <paramref name="placeOf"/> gives each
    /// place's (29-31) as written with its own edits (null: its template's, as written: a copy).</summary>
    public static Spyro2NewWorldBuild Build(Spyro2NewWorldPlan plan, Func<int, byte[]> dataOf, Func<int, byte[]> overlayOf, byte[] loadingOverlay,
        Func<int, (byte[] Data, byte[] Code)>? placeOf = null)
    {
        if (Refusal(plan) is { } why) throw new InvalidDataException(why);
        int homeId = Spyro2Homeworlds.LevelIds[plan.Home];
        // The homeworld's copy: the levels' doorways lead to the new levels, the way back's to the homeworld it is copied
        // from; their doorway objects name them.
        var doorIds = new Dictionary<int, int> { [Spyro2Homeworlds.LevelIds[plan.WayBack]] = homeId };
        var doorObjects = new Dictionary<int, int> { [plan.WayBack] = plan.Home };
        for (int k = 0; k < plan.Levels.Count; k++)
        {
            doorIds[Spyro2Homeworlds.LevelIds[plan.Levels[k].Source]] = Ids[1 + k];
            doorObjects[plan.Levels[k].Source] = LevelIndices[k];
        }
        placeOf ??= index => index == HomeIndex ? (dataOf(plan.Home), overlayOf(plan.Home))
            : plan.Levels[Math.Min(index - LevelIndices[0], plan.Levels.Count - 1)] is var l ? (dataOf(l.Source), overlayOf(l.Source)) : default;
        var (homeData, homeCode) = placeOf(HomeIndex);
        byte[] home = DoorwayObjects(Retarget(homeData, doorIds), doorObjects);
        List<byte[]> entries = [homeCode, home];
        for (int k = 0; k < MaxLevels; k++)
        {
            // A plan with one level gives the second place the first's (never reached: no doorway leads to it).
            var (data, code) = placeOf(LevelIndices[Math.Min(k, plan.Levels.Count - 1)]);
            entries.Add(code); entries.Add(data);
        }
        byte[] entrance = DoorwayObjects(Retarget(dataOf(plan.Home), new Dictionary<int, int> { [Spyro2Homeworlds.LevelIds[plan.Entrance]] = Ids[0] }),
            new Dictionary<int, int> { [plan.Entrance] = HomeIndex });
        return new(entries, HookLoadingOverlay(loadingOverlay, plan), entrance);
    }

    /// <summary>The loading overlay's switch over the level being loaded (0x8006D960: its id less 10 indexes a jump table of
    /// 57 cases at 0x8006D268, ids 10-66). Each level's case sets the executable's globals to its code's functions (the
    /// update 0x800670F0, the spawn 0x800670B4, the particles' and the rest: Spyro2Overlay.OverlayGlobals); an id without a
    /// case, as the new world's are, leaves them all zero, so the level's update never runs: none of its objects moves or
    /// talks and no program appended to it (the fly-in, the dragons and eggs', the shrines') ever starts.</summary>
    public const uint LevelCases = 0x8006D268, NoCase = 0x8006FA90;
    public const int FirstCaseId = 10, CaseCount = 57;

    /// <summary>Where the loading overlay works out a level's film (0x80073E48: on a first visit, and with a0 = 1 as a level
    /// is won): its number is a byte by level index (0x80064914; the second film's one more), its place WAD row 96 + number,
    /// and a film without a size is none. Places 29-31 hold the opening films' numbers (36, 41, 46), which New Game needs, so
    /// the new world's levels began with one of those, its people drawn with the level's own pictures.</summary>
    public const uint FilmLookup = 0x80073EAC;
    /// <summary>The first film's level id, and the first of the opening films' numbers (the levels' own end at 35).</summary>
    public const int FirstFilmId = 70, FirstOpeningFilm = 36;

    /// <summary>The film's number (v0) for the level going to (0x80066F90), in the room of the game's own twelve words: for a
    /// film's id the game's count (0x80067118) is added and kept at a1, as before; a level's id with an opening film's
    /// number takes the way of a film without a size (returns 0: no film). Uses at, v1 and a3 (all set again after it).</summary>
    public static uint[] FilmLookupCode() =>
    [
        Lui(1, 0x8006), Lw(3, 0x6F90, 1), Sltiu(7, 2, FirstOpeningFilm), Slti(3, 3, FirstFilmId),   // 0  v1 = a level's id? a3 = its own film?
        Bne(3, 0, 5), 0,                                                                            // 4  a level: to 10
        Lw(3, 0x7118, 1), Addiu(7, 0, 1), Addu(2, 2, 3), Sw(2, 0, 5),                               // 6  a film: its part
        Beq(7, 0, 10), 0,                                                                           // 10 none: to 21 (return 0)
    ];

    /// <summary>The loading overlay (WAD entry 1) calling the cave where it stores the level index, starting no opening film
    /// before a new level (<see cref="FilmLookupCode"/>), and its level switch sending each new place to its template's case (<see cref="LevelCases"/>: the template's code is the place's).</summary>
    public static byte[] HookLoadingOverlay(byte[] overlay, Spyro2NewWorldPlan? plan = null)
    {
        int at = (int)(LevelStore - LoadingOverlayBase);
        if (overlay.Length < at + 8 || BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at)) != Lui(1, 0x8006) || BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at + 4)) != Sw(2, 0x6F54, 1))
            throw new InvalidDataException("This Spyro 2 disc's loading code differs from the USA release's.");
        byte[] result = (byte[])overlay.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at), Jal(Code));
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4), 0);
        int film = (int)(FilmLookup - LoadingOverlayBase);
        uint Word(int k) => BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(film + 4 * k));
        if (overlay.Length < film + 92 || Word(3) != Slti(2, 2, FirstFilmId) || Word(11) != Sw(2, 0, 5) || Word(22) != Addu(2, 0, 0))
            throw new InvalidDataException("This Spyro 2 disc's loading code differs from the USA release's where it starts a level's film.");
        uint[] lookup = FilmLookupCode();
        for (int k = 0; k < lookup.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(film + 4 * k), lookup[k]);
        if (plan is not null)
        {
            int Case(int id) => (int)(LevelCases - LoadingOverlayBase) + 4 * (id - FirstCaseId);
            var places = Places(plan);
            for (int k = 0; k < places.Count; k++)
            {
                int template = Spyro2Homeworlds.LevelIds[places[k].TemplateIndex];
                uint own = BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(Case(Ids[k]))), theirs = BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(Case(template)));
                if (own != NoCase || theirs is < LoadingOverlayBase or >= NoCase)
                    throw new InvalidDataException("This Spyro 2 disc's loading code differs from the USA release's where it starts each level's code.");
                BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(Case(Ids[k])), theirs);
            }
        }
        return result;
    }

    /// <summary>A level's data entry with doorway records leading elsewhere ({old id: new id}).</summary>
    public static byte[] Retarget(byte[] entry, IReadOnlyDictionary<int, int> ids)
    {
        var (off, size) = Spyro2LevelData.Subfile(entry, "the level")[1];
        var file = Spyro2TerrainFile.Parse(entry.AsSpan(off, size).ToArray(), "the level");
        var table = Spyro2Homeworlds.PortalTable(file.Rest) ?? throw new InvalidDataException("The homeworld has no doorway table.");
        int restAt = off + size - file.Rest.Length;
        byte[] result = (byte[])entry.Clone();
        for (int k = 0; k < table.Count; k++)
        {
            int at = restAt + table.At + 8 + Spyro2Homeworlds.PortalRecordBytes * k + 66;
            if (ids.TryGetValue(result[at], out int to)) result[at] = (byte)to;
        }
        return result;
    }

    /// <summary>A level's data entry with its doorway objects (class 1034, own data word 0 = the level they name and open
    /// for) naming other levels ({old index: new index}).</summary>
    public static byte[] DoorwayObjects(byte[] entry, IReadOnlyDictionary<int, int> levels)
    {
        var (logicAt, logicSize) = Spyro2LevelData.Subfile(entry, "the level")[3];
        var data = Spyro2LevelData.Parse(Spyro2Levels.All[0], entry);
        byte[] result = (byte[])entry.Clone();
        foreach (var o in data.Objects.Where(o => o.Class == Spyro2Homeworlds.DoorwayObject))
        {
            long at = logicAt + (long)o.PropertiesOffset;
            if (o.PropertiesOffset >= logicSize - 4) continue;
            int level = BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan((int)at));
            if (levels.TryGetValue(level, out int to)) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan((int)at), to);
        }
        return result;
    }

    /// <summary>The executable with the new world: its levels in the tables, the cave's code, the films' and the new
    /// world's WAD rows (<paramref name="filmRows"/>: the built WAD's rows 72-77; <paramref name="newRows"/>: the six
    /// appended entries, as offsets from WAD.WAD's start), the names; with <paramref name="edits"/>, each place's own song
    /// and fall height, and the places Spyro walks out at in the new homeworld on a ground of its own (<see cref="Swaps"/>).</summary>
    public static byte[] Executable(byte[] exe, Spyro2NewWorldPlan plan, IReadOnlyList<(int Offset, int Size)> filmRows, IReadOnlyList<(int Offset, int Size)> newRows,
        Spyro2Edits? edits = null, byte[]? release = null)
    {
        if (Refusal(plan) is { } why) throw new InvalidDataException(why);
        if (filmRows.Count != 6 || newRows.Count != 6) throw new ArgumentException("Six rows each.");
        Check(exe);
        byte[] r = (byte[])exe.Clone();
        var sources = new[] { plan.Home }.Concat(Enumerable.Range(0, MaxLevels).Select(k => plan.Levels[Math.Min(k, plan.Levels.Count - 1)].Source)).ToArray();
        int[] places = [HomeIndex, .. LevelIndices];
        foreach (var (address, stride) in Tables)
            for (int k = 0; k < 3; k++)
                r.AsSpan(Off(address) + stride * sources[k], stride).CopyTo(r.AsSpan(Off(address) + stride * places[k]));
        for (int k = 0; k < 3; k++)
        {
            r[Off(HomeworldIds) + places[k]] = (byte)Ids[0];
            r[Off(IndexToId) + places[k]] = (byte)Ids[k];
            r[Off(IdToIndex) + Ids[k]] = (byte)places[k];
        }
        // Leaving the new homeworld: by the entrance's doorway; arriving from the homeworld it is copied from: by the way back's.
        r[Off(ReturnSlots) + HomeIndex] = r[Off(ReturnSlots) + plan.Entrance];
        r[Off(ReturnSlots) + plan.Home] = r[Off(ReturnSlots) + plan.WayBack];
        // The Guidebook's fourth world (its tables have room for four): the new homeworld and its levels in the book's
        // order list (29 places used, 32 kept), and the world pages' right arrow allowed past Winter Tundra (0x80018764:
        // slti 2 -> 3; the arrow shows once the new homeworld has been visited).
        int world = plan.Home < 9 ? 0 : plan.Home < 21 ? 1 : 2;
        r[Off(GuideCounts) + 3] = (byte)(1 + MaxLevels);
        r[Off(GuideStarts) + 3] = HomeIndex;
        r[Off(GuidePictures) + 3] = r[Off(GuidePictures) + world];
        for (int k = 0; k < 3; k++) r[Off(GuideOrder) + 29 + k] = (byte)places[k];
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(Off(GuideArrow)), GuideArrowWorlds4);
        // Each place's own song and, on a ground of its own, its fall height (Spyro2FallHeights: below its lowest floor).
        foreach (var place in Places(plan))
        {
            if (edits?.Find(place.Index) is not { } own) continue;
            if (own.Look?.Song is int song)
            {
                if (Spyro2Music.Problem(song) is { } problem) throw new InvalidDataException($"{place.Name}: {problem}");
                r[Off(Spyro2Music.LevelSongsAddress) + place.Index] = (byte)song;
            }
            if (own.NewGround is { IsEmpty: false } ground)
            {
                int fall = Off(FallHeightTable) + 4 * place.Index, mine = BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(fall));
                BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(fall), ground.FallHeight is int deadly ? Math.Max(0, deadly) : Spyro2FallHeights.For(mine, Spyro2FallHeights.Lowest(ground)));
            }
        }
        // The cave: code, rows, ids, swaps, names.
        uint[] code = CaveCode();
        for (int k = 0; k < (FilmRows - Code) / 4; k++) BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(Off(Code) + 4 * k), k < code.Length ? code[k] : 0);
        for (int k = 0; k < 6; k++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(Off(FilmRows) + 8 * k), filmRows[k].Offset);
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(Off(FilmRows) + 8 * k + 4), filmRows[k].Size);
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(Off(NewRows) + 8 * k), newRows[k].Offset);
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(Off(NewRows) + 8 * k + 4), newRows[k].Size);
        }
        for (int k = 0; k < 4; k++) r[Off(IdBytes) + k] = k < 3 ? (byte)Ids[k] : (byte)0;
        r.AsSpan(Off(SwapTargets), (int)(NamePool - SwapTargets)).Clear();
        var swaps = Swaps(r, plan, edits?.Find(HomeIndex)?.NewGround, release);
        for (int k = 0; k < swaps.Count; k++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(Off(SwapTargets) + 4 * k), swaps[k].Target);
            swaps[k].Normal.CopyTo(r, Off(SwapNormal) + 8 * k);
            swaps[k].New.CopyTo(r, Off(SwapNew) + 8 * k);
        }
        uint at = NamePool;
        var names = new[] { plan.Name }.Concat(Enumerable.Range(0, MaxLevels).Select(k => plan.Levels[Math.Min(k, plan.Levels.Count - 1)].Name)).ToArray();
        r.AsSpan(Off(NamePool), (int)(CaveEnd - NamePool)).Clear();
        for (int k = 0; k < 3; k++)
        {
            byte[] text = Encoding.Latin1.GetBytes(names[k].ToUpperInvariant());
            if (at + text.Length + 1 > CaveEnd) throw new InvalidDataException("The extra homeworld's names are too long.");
            text.CopyTo(r, Off(at));
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(Off(Names) + 4 * places[k]), at);
            at += (uint)((text.Length + 4) & ~3);
        }
        return r;
    }

    /// <summary>The fall heights by level index (Spyro2FallHeights; 32 places).</summary>
    public const uint FallHeightTable = 0x80060234;

    /// <summary>One place the cave sets as a level loads (<see cref="Swaps"/>): its address, the 8 bytes it holds for the
    /// game's places and those it holds while the new homeworld's place loads.</summary>
    public sealed record Swap(uint Target, byte[] Normal, byte[] New);

    /// <summary>The places the cave sets as a level loads when the new homeworld has a ground of its own (none: its
    /// template's ground, where its template's places are right). The game keeps one return place per level (0x80064A54 +
    /// 8 x slot) and the new places share their templates' slots (every slot is the game's: 25 of 25), so as the new world
    /// loads the cave writes the new homeworld's places into them, and as any other level loads, the game's back:
    /// <list type="bullet">
    /// <item>Spyro walking out of each new level (slot of its template, the new homeworld's doorway to it);</item>
    /// <item>arriving from the homeworld it is made from (slot of the way back's level, set for that homeworld's index:
    /// the new homeworld's way-back doorway);</item>
    /// <item>its load places (the template homeworld's, 0x80064B3C + 8 x n).</item>
    /// </list>
    /// <paramref name="exe"/>: the executable as written so far (the game's places, moved for its homeworlds' new grounds);
    /// <paramref name="ground"/>: the new homeworld's ground (its <see cref="Spyro2NewGround.Returns"/>: [kind, level or
    /// load place, x, y, z, heading]).</summary>
    public static IReadOnlyList<Swap> Swaps(byte[] exe, Spyro2NewWorldPlan plan, Spyro2NewGround? ground, byte[]? release = null)
    {
        if (ground is not { IsEmpty: false, Returns.Count: > 0 })
        {
            // The new homeworld on its template's own ground while its template has a new one: the release's places
            // (those of the ground it has) while the new world loads.
            if (release is null || release.Length != exe.Length) return [];
            List<Swap> own = [];
            var targets = plan.Levels.Take(MaxLevels).Select(l => l.Source).Append(plan.WayBack).Where(l => exe[Off(ReturnSlots) + l] != 255)
                .Select(l => Spyro2Homeworlds.PlaceTable + 8u * exe[Off(ReturnSlots) + l])
                .Concat(Spyro2Homeworlds.LoadPlacesOf(Spyro2Levels.All[plan.Home]).Select(n => Spyro2Homeworlds.LoadPlaceTable + 8u * (uint)n)).Distinct();
            foreach (uint target in targets)
            {
                byte[] now = exe.AsSpan(Off(target), 8).ToArray(), theirs = release.AsSpan(Off(target), 8).ToArray();
                if (!now.AsSpan().SequenceEqual(theirs)) own.Add(new(target, now, theirs));
            }
            if (own.Count > MaxSwaps) throw new InvalidDataException($"{plan.Name} has more places Spyro walks out at than the game's code has room for.");
            return own;
        }
        List<Swap> list = [];
        void Add(uint target, int[] row)
        {
            int at = Off(target);
            byte[] normal = exe.AsSpan(at, 8).ToArray(), fresh = new byte[8];
            for (int k = 0; k < 3; k++)
            {
                int q = (int)Math.Round(row[2 + k] / 4.0);
                if (q is < 0 or > ushort.MaxValue) throw new InvalidDataException($"{plan.Name}: a place Spyro walks out at lies outside the game's space.");
                BinaryPrimitives.WriteUInt16LittleEndian(fresh.AsSpan(2 * k), (ushort)q);
            }
            BinaryPrimitives.WriteInt16LittleEndian(fresh.AsSpan(6), (short)(row[5] & 0xFFF));
            if (list.All(s => s.Target != target)) list.Add(new(target, normal, fresh));
        }
        int[]? Return(int level) => ground.Returns!.FirstOrDefault(x => x.Length == 6 && x[0] == 0 && x[1] == level);
        uint SlotPlace(int level) => Spyro2Homeworlds.PlaceTable + 8u * exe[Off(ReturnSlots) + level];
        foreach (var l in plan.Levels.Take(MaxLevels))
            if (Return(l.Source) is { } row && exe[Off(ReturnSlots) + l.Source] != 255) Add(SlotPlace(l.Source), row);
        if (Return(plan.WayBack) is { } back && exe[Off(ReturnSlots) + plan.WayBack] != 255) Add(SlotPlace(plan.WayBack), back);
        foreach (var row in ground.Returns!.Where(x => x.Length == 6 && x[0] == 1 && x[1] is >= 0 and < Spyro2Homeworlds.LoadPlaces))
            Add(Spyro2Homeworlds.LoadPlaceTable + 8u * (uint)row[1], row);
        if (list.Count > MaxSwaps) throw new InvalidDataException($"{plan.Name} has more places Spyro walks out at than the game's code has room for.");
        return list;
    }

    /// <summary>Refuses an executable whose cave or tables are not the release's.</summary>
    public static void Check(byte[] exe)
    {
        if (exe.Length != Spyro2Disc.ExecutableBytes) throw new InvalidDataException("The Spyro 2 executable is not the USA release's.");
        // The spare table places are the release's (zero, or the empty name).
        if (exe[Off(HomeworldIds) + HomeIndex] != 0 || exe[Off(IndexToId) + HomeIndex] != 0 || Enumerable.Range(0, 3).Any(k => exe[Off(IdToIndex) + Ids[k]] != 0))
            throw new InvalidDataException("This Spyro 2 executable already uses the spare level places.");
        if (BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(GuideArrow))) != GuideArrowWorlds3 || exe[Off(GuideCounts) + 3] != 0 || exe[Off(GuideOrder) + 29] != 0)
            throw new InvalidDataException("This Spyro 2 executable's Guidebook differs from the USA release's.");
        if (BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(Code))) != ReleaseCaveFirstWord)
            throw new InvalidDataException("This Spyro 2 executable's library code differs from the USA release's.");
    }

    /// <summary>The cave's first word in the release (addiu sp,sp,-40: the unused library function).</summary>
    public const uint ReleaseCaveFirstWord = 0x27BDFFD8;

    /// <summary>The cave's code: called with the index in v0 and the destination id in a1 (the loading overlay's
    /// registers); stores the index, then copies 12 words (rows 72-77) from the films' rows or, for the new world's ids,
    /// from its own; then sets each place of <see cref="SwapTargets"/> (up to the first 0) to the game's 8 bytes or, for
    /// the new world, the new homeworld's (the source runs on from the rows: the films' end where the game's places start
    /// less 48, the new world's 48 later, as its places lie 48 after the game's). Uses at, t8, t9 and v0 (the overlay sets
    /// v0 again right after); every load's value is used two instructions on (the R3000's load delay).</summary>
    public static uint[] CaveCode()
    {
        uint c = IdBytes - 29;
        const int copy = 15, loop = 18, swap = 27, done = 36;
        uint[] w =
        [
            Lui(1, 0x8006), Sw(2, 0x6F54, 1),                                  // 0  LEVEL = index
            Lui(25, Hi(FilmRows)), Addiu(25, 25, Lo(FilmRows)),                // 2  t9 = the films' rows
            Addiu(1, 2, -29), Sltiu(1, 1, 3), Beq(1, 0, copy - 7), 0,         // 4  index 29..31?
            Lui(1, Hi(c)), Addu(1, 1, 2), Lbu(1, Lo(c), 1), 0,                 // 8  at = the new world's id for the index
            Bne(1, 5, copy - 13), 0,                                            // 12 not the destination: the films'
            Addiu(25, 25, 48),                                                  // 14 the new world's rows
            Lui(1, 0x8006), Addiu(1, 1, (int)(RamRows & 0xFFFF)), Addiu(24, 0, 12),   // 15 at = RAM rows, t8 = 12 words
            Lw(2, 0, 25), Addiu(25, 25, 4), Sw(2, 0, 1), Addiu(24, 24, -1), Bne(24, 0, loop - 23), Addiu(1, 1, 4),  // 18
            Addiu(25, 25, (int)(SwapNormal - NewRows)),                         // 24 t9 = the places to set from
            Lui(1, Hi(SwapTargets)), Addiu(1, 1, Lo(SwapTargets)),             // 25 at = the places' addresses
            Lw(2, 0, 1), Addiu(1, 1, 4), Beq(2, 0, done - 30), Lw(24, 0, 25),  // 27 v0 = the next (0: done)
            Addiu(25, 25, 8), Sw(24, 0, 2), Lw(24, -4, 25), Beq(0, 0, swap - 35), Sw(24, 4, 2),   // 31
            Jr(31), 0,                                                          // 36
        ];
        if (w.Length != done + 2 || 4 * w.Length > FilmRows - Code || SwapNew - SwapNormal != 48 || NamePool >= CaveEnd) throw new InvalidOperationException("The cave's code is laid out wrongly.");
        return w;
    }

    // ---- MIPS words ----
    private static int Hi(uint a) => (int)((a + 0x8000) >> 16) & 0xFFFF;
    private static int Lo(uint a) => (int)(a & 0xFFFF);
    private static uint I(int op, int rs, int rt, int imm) => ((uint)op << 26) | ((uint)rs << 21) | ((uint)rt << 16) | ((uint)imm & 0xFFFF);
    internal static uint Lui(int rt, int imm) => I(15, 0, rt, imm);
    internal static uint Sw(int rt, int off, int rs) => I(43, rs, rt, off);
    private static uint Lw(int rt, int off, int rs) => I(35, rs, rt, off);
    private static uint Lbu(int rt, int off, int rs) => I(36, rs, rt, off);
    private static uint Addiu(int rt, int rs, int imm) => I(9, rs, rt, imm);
    internal static uint Slti(int rt, int rs, int imm) => I(10, rs, rt, imm);
    private static uint Sltiu(int rt, int rs, int imm) => I(11, rs, rt, imm);
    /// <summary>Branches by instruction count from the delay slot's successor (offset = target − (pc + 4), in words).</summary>
    private static uint Beq(int rs, int rt, int words) => I(4, rs, rt, words);
    private static uint Bne(int rs, int rt, int words) => I(5, rs, rt, words);
    private static uint Addu(int rd, int rs, int rt) => ((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | 0x21;
    private static uint Jr(int rs) => ((uint)rs << 21) | 8;
    internal static uint Jal(uint target) => (3u << 26) | ((target >> 2) & 0x3FFFFFF);
}
