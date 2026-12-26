using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Serialization;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>One level of Year of the Dragon's extra homeworld: the level of the copied homeworld it is made from (its data
/// and code as Create BIN writes them) and its name.</summary>
public sealed class YotdNewWorldLevel
{
    public int Source { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>Year of the Dragon's extra homeworld (yotd-edits.json "newWorld", <see cref="YearOfTheDragonNewWorld"/>).</summary>
public sealed class YotdNewWorldPlan
{
    public string Name { get; set; } = YearOfTheDragonNewWorld.DefaultName;
    /// <summary>The homeworld it is copied from and where its entrance is (Sunrise Spring).</summary>
    public int Home { get; set; } = 0;
    /// <summary>The level whose doorway in <see cref="Home"/> becomes the entrance (its copy still leads there:
    /// Mushroom Speedway).</summary>
    public int Entrance { get; set; } = 5;
    /// <summary>The level whose doorway in the new homeworld leads back to <see cref="Home"/> (Seashell Shore).</summary>
    public int WayBack { get; set; } = 4;
    public List<YotdNewWorldLevel> Levels { get; set; } = [];

    [JsonIgnore] public bool IsEmpty => Levels.Count == 0;
}

/// <summary>
/// Spyro: Year of the Dragon (USA Rev 1) with an extra homeworld and two levels, in the game's own three spare level
/// places (measured 2026-11-22): WAD rows 171-176 (levels 37-39: data 97 + 2i, code 98 + 2i) are empty in the release;
/// every per-level table of the executable has 40 places (<see cref="Tables"/>: songs, memory sizes, gem and egg
/// totals, return slots, homeworld ids, fall heights; the saved game's bits 0x80071B90 + 32 x level and gems
/// 0x80071AF0). The new homeworld is index 37, its levels 38 and 39, each taking its source's entries; the WAD's rows get
/// the copies (WAD.WAD grows into the 16 MB free before the speech). Doorways (the doorway table, +66 the level id) and
/// doorway markers (class 0x3DC, own data word 0 the level id) are retargeted the way <see cref="Spyro2.Spyro2NewWorld"/>
/// does; the names go into the level-name pool (0x80010CCC, unchecked), packed.
/// <para>Which ids (measured 2026-11-30): a doorway gives a level id; the loading overlay (WAD entry with first word 8,
/// code the game checks) turns it into the level index by the id table 0x800670AC only for ids below 60: ids 60 and up
/// are the game's films (index = id - 60, from the film table), so ids 60-62 loaded Sunrise Spring, Sunny Villa and Cloud
/// Spires. The new places take ids the game never uses, below 60: the homeworld its source's id + 9 (19 for Sunrise
/// Spring: inside the source's tens, so coming back out by its doorway the game's own return place is the entrance's),
/// the levels <see cref="LevelIds"/> (51, 52: last digit 1 and 2, the game's ordinary-level digits; never 0, 5, 7 or 8,
/// the game's homeworld, speedway, boss and Sparx digits). The same loading overlay marks a homeworld by id ending in 0
/// (0x8006C5E8, which doorways, the walk-out on arrival and the pause menu read), so the new homeworld's code carries
/// <see cref="Program"/> (one sector appended past the release's last, outside the checked code; the doorway marker
/// class's entry sent to it): every frame it marks the place a homeworld and, once loaded, gives it its source's id (10),
/// so the copied people, balloon and Sparx doorway act as the source's. Its first run comes before the game's arrival
/// code (emulator: objects update a frame before the walk-out), so Spyro walks out of the doorway he came through.</para></summary>
public static class YearOfTheDragonNewWorld
{
    public const string DefaultName = "Crystal Isles Home";
    public const int MaxLevels = 2, HomeIndex = 37;
    public static readonly IReadOnlyList<int> LevelIndices = [38, 39];
    /// <summary>The new levels' ids (the id table's unused 51 and 52).</summary>
    public static readonly IReadOnlyList<int> LevelIds = [51, 52];
    /// <summary>The first id the loading overlay takes for a film (ids 60 and up are not looked up in the id table).</summary>
    public const int FirstFilmId = 60;
    /// <summary>What the release's id table gives an id it never uses (the third spare place).</summary>
    public const byte UnusedIdIndex = 39;
    public const uint IdToIndex = 0x800670AC, IndexToId = 0x800670F4, HomeworldIds = 0x80067280, ReturnSlots = 0x8006711C,
        NameTable = 0x80069DD8, NamePool = 0x80010CCC, NamePoolEnd = 0x80010F3C, CheckedCodeEnd = 0x80065034;
    /// <summary>The level id being played and the loading overlay's "this place is a homeworld" word.</summary>
    public const uint LevelId = 0x8006C69C, HomeworldFlag = 0x8006C5E8;
    /// <summary>The program's first word ("NWH1") and the class whose entry runs it (the doorway marker, in every homeworld).</summary>
    public const uint Magic = 0x3148574E;
    public const int HookClass = DoorwayMarker, Sector = 2048;
    /// <summary>The code's header word 4 (offset 0x10, plain): its object maker, which the loader calls to make Sparx while
    /// the level loads.</summary>
    public const int SpawnWord = 0x10;
    /// <summary>The previous level id, the return table (slots by index, places by slot, headings by slot) and Spyro's
    /// position (twice) and heading words.</summary>
    public const uint PreviousId = 0x8006C81C, ReturnPlaces = 0x80067144, ReturnHeadings = 0x80067214,
        SpyroPosition = 0x80070408, SpyroPositionAgain = 0x8007052C, SpyroHeadingByte = 0x80070416;
    public static readonly IReadOnlyList<uint> SpyroHeadings = [0x8007046C, 0x800704AC];

    /// <summary>The new homeworld's id: its source's id + 9 (19, 29, 39 or 49; never used by the game).</summary>
    public static int HomeIdOf(YotdNewWorldPlan plan) => IdOf(plan.Home) + 9;
    /// <summary>The new places' ids (homeworld, then the two levels).</summary>
    public static IReadOnlyList<int> IdsOf(YotdNewWorldPlan plan) => [HomeIdOf(plan), .. LevelIds];
    /// <summary>The three other pointers to boss names (Buzz's Dungeon, Spike's Arena, Scorch's Pit) kept with the pool.</summary>
    public static readonly IReadOnlyList<uint> OtherNamePointers = [0x80069A58, 0x80069A60, 0x80069A68];
    public const int DoorwayMarker = 0x3DC;

    public static readonly IReadOnlyList<(uint Address, int Stride)> Tables =
    [
        (0x8006580C, 1), (0x80065950, 1), (0x80066CB4, 18), (0x80067034, 1), (0x8006705C, 1), (0x80067084, 1), (0x8006711C, 1), (0x80067728, 4),
    ];

    private static int Off(uint a) => (int)(a - 0x80010000) + 0x800;

    /// <summary>A level's data and code WAD rows.</summary>
    public static (int Data, int Code) Rows(int index) => (97 + 2 * index, 98 + 2 * index);

    /// <summary>The levels with a doorway in a homeworld (its first eight; the boss is reached another way).</summary>
    public static IReadOnlyList<YearOfTheDragonLevel> DoorwayLevels(int home) =>
        [.. YearOfTheDragonLevels.All.Where(l => l.Index / 9 == home / 9 && l.Index != home && l.Index < 36 && l.Index % 9 != 7)];

    /// <summary>The ordinary levels of a homeworld (the new world's levels' sources).</summary>
    public static IReadOnlyList<YearOfTheDragonLevel> Sources(int home) =>
        [.. DoorwayLevels(home).Where(l => l.Index % 9 is 1 or 2 or 3 or 4)];

    public static YotdNewWorldPlan Default() => new()
    {
        Levels = [new() { Source = 1, Name = "Glass Grotto" }, new() { Source = 2, Name = "Prism Peaks" }],
    };

    public static string? Refusal(YotdNewWorldPlan plan)
    {
        if (plan.Home is not (0 or 9 or 18 or 27)) return "The extra homeworld is copied from Sunrise Spring, Midday Garden, Evening Lake or Midnight Mountain.";
        if (plan.Levels.Count is < 1 or > MaxLevels) return $"The extra homeworld holds 1 or {MaxLevels} levels (the game has room for {MaxLevels}).";
        var sources = Sources(plan.Home).Select(l => l.Index).ToHashSet();
        string home = YearOfTheDragonLevels.All[plan.Home].Name;
        if (plan.Levels.Any(l => !sources.Contains(l.Source))) return $"The extra homeworld's levels are copied from {home}'s levels: {string.Join(", ", Sources(plan.Home).Select(s => s.Name))}.";
        if (plan.Levels.Select(l => l.Source).Distinct().Count() != plan.Levels.Count) return "The extra homeworld's two levels must be copied from two different levels.";
        if (!DoorwayLevels(plan.Home).Any(l => l.Index == plan.Entrance)) return $"The entrance is the doorway of one of {home}'s levels.";
        if (!sources.Contains(plan.WayBack)) return $"The way back is the doorway of one of {home}'s ordinary levels.";
        if (plan.Levels.Any(l => l.Source == plan.Entrance || l.Source == plan.WayBack) || plan.Entrance == plan.WayBack)
            return "The entrance, the way back and the two levels must use four different doorways.";
        foreach (var name in plan.Levels.Select(l => l.Name).Prepend(plan.Name))
            if (string.IsNullOrWhiteSpace(name) || name.Length > 24 || name.Any(c => c < 0x20 || c > 0x7E)) return $"\"{name}\": a name is 1-24 plain letters, digits and punctuation.";
        return null;
    }

    /// <summary>The level id of an index (the game's id table).</summary>
    public static int IdOf(int index) => index == 36 ? 50 : (index / 9 + 1) * 10 + index % 9;

    /// <summary>The WAD rows Create BIN writes ({row: entry}): the new places' data and code, and the entrance homeworld's
    /// data. <paramref name="dataOf"/>/<paramref name="codeOf"/>: a level's entries as the build writes them.</summary>
    public static IReadOnlyDictionary<int, byte[]> Entries(YotdNewWorldPlan plan, Func<int, byte[]> dataOf, Func<int, byte[]> codeOf)
    {
        if (Refusal(plan) is { } why) throw new InvalidDataException(why);
        int homeId = IdOf(plan.Home);
        var ids = IdsOf(plan);
        var doorIds = new Dictionary<int, int> { [IdOf(plan.WayBack)] = homeId };
        for (int k = 0; k < plan.Levels.Count; k++) doorIds[IdOf(plan.Levels[k].Source)] = ids[1 + k];
        var result = new Dictionary<int, byte[]>
        {
            [Rows(HomeIndex).Data] = Retarget(dataOf(plan.Home), doorIds),
            [Rows(HomeIndex).Code] = AddProgram(codeOf(plan.Home), ids[0], homeId, plan.Home, YearOfTheDragonLevels.All[plan.Home].Name),
            [Rows(plan.Home).Data] = Retarget(dataOf(plan.Home), new Dictionary<int, int> { [IdOf(plan.Entrance)] = ids[0] }),
        };
        for (int k = 0; k < MaxLevels; k++)
        {
            var l = plan.Levels[Math.Min(k, plan.Levels.Count - 1)];
            result[Rows(LevelIndices[k]).Data] = dataOf(l.Source);
            result[Rows(LevelIndices[k]).Code] = codeOf(l.Source);
        }
        return result;
    }

    /// <summary>The dragonfly eggs the new places have as copies of their sources (<paramref name="eggs"/>: the game's own levels').</summary>
    public static IReadOnlyList<Universal.HuntEgg> Copied(YotdNewWorldPlan plan, IReadOnlyList<Universal.HuntEgg> eggs) =>
        [.. plan.Levels.Take(MaxLevels).Select((l, k) => (Place: LevelIndices[k], l.Source)).Prepend((Place: HomeIndex, Source: plan.Home))
            .SelectMany(p => eggs.Where(e => e.Level == p.Source).Select(e => e with { Level = p.Place }))];

    /// <summary>A homeworld's main area with doorways (doorway table records +66, doorway markers' own word 0) leading
    /// elsewhere ({old id: new id}).</summary>
    public static byte[] Retarget(byte[] entry, IReadOnlyDictionary<int, int> ids)
    {
        byte[] result = (byte[])entry.Clone();
        var subs = YearOfTheDragonAreaData.Subfiles(entry, "the homeworld");
        var (off, size) = subs[1];
        var file = YearOfTheDragonTerrainFile.Parse(entry.AsSpan(off, size).ToArray(), "the homeworld");
        if (file.PortalTable() is { } table)
        {
            int restAt = off + size - file.Rest.Length;
            for (int k = 0; k < table.Count; k++)
            {
                int at = restAt + table.At + 8 + YearOfTheDragonTerrainFile.PortalRecordBytes * k + 66;
                if (ids.TryGetValue(result[at], out int to)) result[at] = (byte)to;
            }
        }
        // Doorway markers: the logic's block 12 holds the objects (0x58 bytes, +0 their own data's offset in the logic,
        // +0x36 the class); a marker's own word 0 is the level id it stands for.
        var (logicAt, logicSize) = subs[3];
        int block = logicAt + YearOfTheDragonAreaData.LogicHeaderBytes;
        for (int k = 0; k < YearOfTheDragonAreaData.ObjectBlockIndex; k++) block += BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(block));
        int count = BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(block + 4));
        for (int i = 0; i < count; i++)
        {
            int rec = block + 8 + 0x58 * i;
            if (BinaryPrimitives.ReadUInt16LittleEndian(result.AsSpan(rec + 0x36)) != DoorwayMarker) continue;
            int own = BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(rec));
            if (own < 0 || own + 4 > logicSize) continue;
            int at = logicAt + own;
            int id = BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(at));
            if (ids.TryGetValue(id, out int to)) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), to);
        }
        return result;
    }

    /// <summary>The executable with the new places: their sources' entries in every table, homeworld ids, ids both ways,
    /// return slots (back from the new homeworld: by the entrance's doorway; arriving from the homeworld it is copied from:
    /// by the way back's), and the names packed into the name pool.</summary>
    public static byte[] Executable(byte[] exe, YotdNewWorldPlan plan)
    {
        if (Refusal(plan) is { } why) throw new InvalidDataException(why);
        var ids = IdsOf(plan);
        int[] places = [HomeIndex, .. LevelIndices];
        if (places.Any(p => exe[Off(IndexToId) + p] != 0xFF) || ids.Any(id => id >= FirstFilmId || exe[Off(IdToIndex) + id] != UnusedIdIndex))
            throw new InvalidDataException("This Year of the Dragon executable's spare level places are not the release's (or are used already).");
        byte[] r = (byte[])exe.Clone();
        int[] sources = [plan.Home, .. Enumerable.Range(0, MaxLevels).Select(k => plan.Levels[Math.Min(k, plan.Levels.Count - 1)].Source)];
        foreach (var (address, stride) in Tables)
        {
            if (address <= CheckedCodeEnd) throw new InvalidOperationException("A table inside the checked code.");
            for (int k = 0; k < 3; k++) r.AsSpan(Off(address) + stride * sources[k], stride).CopyTo(r.AsSpan(Off(address) + stride * places[k]));
        }
        for (int k = 0; k < 3; k++)
        {
            r[Off(HomeworldIds) + places[k]] = (byte)ids[0];
            r[Off(IndexToId) + places[k]] = (byte)ids[k];
            r[Off(IdToIndex) + ids[k]] = (byte)places[k];
        }
        // Coming into a homeworld, the game stands Spyro in the doorway that leads to the place he left and walks him out
        // to the return place of that place's index (emulator): back in the homeworld from the new one he comes out of
        // the entrance (which leads to it), so he walks to the entrance's place; into the new homeworld from the homeworld
        // the program stands him at the way back's place (its doorway leads home).
        r[Off(ReturnSlots) + HomeIndex] = r[Off(ReturnSlots) + plan.Entrance];
        r[Off(ReturnSlots) + plan.Home] = r[Off(ReturnSlots) + plan.WayBack];
        return Names(r, AddedNames(plan));
    }

    private static string[] AddedNames(YotdNewWorldPlan plan) =>
        [plan.Name, .. Enumerable.Range(0, MaxLevels).Select(k => plan.Levels[Math.Min(k, plan.Levels.Count - 1)].Name)];

    /// <summary>The names the game shows for its 37 levels: a random level's own where the list has room (beside the extra
    /// homeworld's), else the release's.</summary>
    public static IReadOnlyList<string> GameNames(YotdEdits edits)
    {
        int added = edits.NewWorld is { IsEmpty: false } world ? AddedNames(world).Sum(n => n.Length + 1) : 0;
        var release = YearOfTheDragonLevels.All.Select(l => l.Name).ToArray();
        const string home = " Home"; // "Sunrise Spring Home": the game's homeworlds
        const int longest = 17; // "Mushroom Speedway"
        return Generation.GeneratedNames.Fit(release, new string?[release.Length],
            [.. YearOfTheDragonLevels.All.Select(l => Generation.GeneratedNames.Of(edits.Find(l.Index, 0)?.NewGround?.Name) is { } name
                ? name + (l.Name.EndsWith(home, StringComparison.Ordinal) ? home : "") : null)],
            name => name.Length <= longest + (name.EndsWith(home, StringComparison.Ordinal) ? home.Length : 0) && name.All(c => char.IsAsciiLetter(c) || c is ' ' or '-' or '\''),
            names => names.Sum(n => n.Length + 1) + added <= NamePoolEnd - NamePool);
    }

    /// <summary>The executable with <see cref="GameNames"/> (unchanged when every level keeps its own).</summary>
    public static byte[] WithLevelNames(byte[] exe, YotdEdits edits)
    {
        string?[] names = [.. GameNames(edits).Select((n, i) => n == YearOfTheDragonLevels.All[i].Name ? null : n)];
        return names.All(n => n == null) ? exe : Names(exe, [], names);
    }

    /// <summary>The new homeworld's program put together to run at <paramref name="at"/> (its first word the magic) and the
    /// address of its second entry. Both entries mark the place a homeworld (0x8006C5E8) and, while the level id is still
    /// the new homeworld's own (<paramref name="ownId"/>, the one its doorways load it by), make it its source's
    /// (<paramref name="sourceId"/>); a doorway's id the game writes later is left alone. The first goes on to the
    /// doorway marker's own code at <paramref name="marker"/> (every frame). The second goes on to the code's object maker
    /// at <paramref name="spawn"/> (header word 4, which the loader calls to make Sparx right after the level's start is
    /// set, before the first frame), and the first time after a load it does the arrival the game skipped: the game's
    /// arrival code reads the homeworld word before any of the level's code runs (emulator: arrival check, then the
    /// level's start, then this call, then the objects' first frame), and the loading overlay sets it only for ids ending
    /// in 0, so Spyro would stand at the start; coming from one of the new levels (<paramref name="levelIds"/>, the game's
    /// previous id 0x8006C81C) or from <paramref name="home"/> (<paramref name="sourceId"/>), he is put where the game's
    /// return table puts him coming out of that level's doorway (slot 0x8006711C[index], place 0x80067144 + 8 x slot in
    /// quarters, heading 0x80067214[slot]).</summary>
    internal static (uint[] Words, uint SpawnEntry) Program(uint at, uint marker, uint spawn, int ownId, int sourceId, int home, IReadOnlyList<int> levelIds)
    {
        var asm = new Exporting.NativeCaveAssembler();
        var c = asm.Code("NewWorld");
        c.Word(Magic);
        foreach (var label in new[] { "Hook", "Spawn" })
        {
            c.Label(label);
            c.La("t0", HomeworldFlag).Li("t1", 1).Sw("t1", 0, "t0");
            c.La("t0", LevelId).Lw("t2", 0, "t0").Li("t3", ownId);
            c.Bne("t2", "t3", label + "Id").Li("t1", sourceId);
            c.Sw("t1", 0, "t0");
            c.Label(label + "Id");
            if (label == "Hook") { c.J(marker).Nop(); continue; }
            // Once per load: the arrival.
            c.La("t0", "Done").Lw("t1", 0, "t0").Nop();
            c.Bnez("t1", "Go").Li("t1", 1);
            c.Sw("t1", 0, "t0");
            c.La("t0", PreviousId).Lw("t2", 0, "t0").Nop();
            for (int k = 0; k < levelIds.Count; k++)
                c.Li("t4", LevelIndices[k]).Li("t3", levelIds[k]).Beq("t2", "t3", "Place").Nop();
            c.Li("t4", home).Li("t3", sourceId).Bne("t2", "t3", "Go").Nop();
            c.Label("Place");
            c.La("t0", ReturnSlots).Addu("t0", "t0", "t4").Lbu("t5", 0, "t0").Nop();
            c.Sll("t6", "t5", 3).La("t0", ReturnPlaces).Addu("t0", "t0", "t6");
            c.Lh("t7", 0, "t0").Lh("t8", 2, "t0").Lh("t9", 4, "t0").Sll("t7", "t7", 2).Sll("t8", "t8", 2).Sll("t9", "t9", 2);
            foreach (uint where in new[] { SpyroPosition, SpyroPositionAgain })
                c.La("t0", where).Sw("t7", 0, "t0").Sw("t8", 4, "t0").Sw("t9", 8, "t0");
            c.La("t0", ReturnHeadings).Addu("t0", "t0", "t5").Lbu("t6", 0, "t0").Nop().Sll("t7", "t6", 4);
            foreach (uint where in SpyroHeadings) c.La("t0", where).Sw("t7", 0, "t0");
            c.La("t0", SpyroHeadingByte).Sb("t6", 0, "t0");
            c.Label("Go").J(spawn).Nop();
            c.Label("Done").Word(0);
        }
        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var b in asm.Blocks)
        {
            labels.Add(b.Name, b.Address);
            foreach (var (name, index) in b.Labels) labels.Add(name, b.Address + 4 * (uint)index);
        }
        return ([.. c.Encode(labels)], labels["Spawn"]);
    }

    /// <summary>Where the dragons' and orbs' program starts in a level's code (it is the last whole sectors), what it holds
    /// and which classes run its updates; null when the code carries none.</summary>
    internal static (int Start, IReadOnlyList<YotdObjectivePlaced> Placed, IReadOnlyDictionary<YotdObjectiveKind, int> Classes)? ObjectivesBlock(byte[] overlay)
    {
        if (YearOfTheDragonObjectiveCode.ReadBlock(overlay) is not { } block) return null;
        var labels = YearOfTheDragonObjectiveCode.Program(block.Placed, YearOfTheDragonForeignWriter.OverlayBase + (uint)block.Start).Labels;
        var table = YearOfTheDragonForeignWriter.ClassTable(overlay, "the homeworld", out _);
        Dictionary<YotdObjectiveKind, int> classes = [];
        for (int c = 1; c < table.Length; c++)
        {
            if (table[c] == labels["UpdateDragon"]) classes[YotdObjectiveKind.Dragon] = c;
            else if (table[c] == labels["UpdateOrb"]) classes[YotdObjectiveKind.Orb] = c;
        }
        return (block.Start, block.Placed, classes);
    }

    /// <summary>Whether a homeworld's code carries the program.</summary>
    public static bool Carries(byte[] overlay)
    {
        for (int start = overlay.Length - Sector; start >= Sector; start -= Sector)
            if (BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(start)) == Magic) return true;
        return false;
    }

    /// <summary>The new homeworld's code: its source's (a whole number of sectors, any programs the build put in kept) with
    /// <see cref="Program"/> appended in one sector and the doorway marker's class entry sent to it. The dragons' and orbs'
    /// program stays last (the Atlas finds it at the code's end): when the source carries it, it is taken off, this program
    /// added, and it is put back after (put together for its new place, the same classes sent to it).</summary>
    public static byte[] AddProgram(byte[] overlay, int ownId, int sourceId, int home, string name)
    {
        if (Carries(overlay)) throw new InvalidDataException($"{name}'s code already carries the extra homeworld's program.");
        if (ObjectivesBlock(overlay) is var (start, placed, classes))
        {
            bool rescueCamera = YearOfTheDragonRescueCamera.Precedes(overlay, start);
            byte[] level = YearOfTheDragonRescueCamera.Strip(overlay, start, rescueCamera);
            level = YearOfTheDragonOrbHud.Strip(level, out bool orbHud);
            level = YearOfTheDragonOrbTrails.Strip(level, out bool orbTrails);
            level = YearOfTheDragonStandOff.StripSector(level, out bool standOffSector);
            string? caption = YearOfTheDragonRescueCamera.ReadCaption(overlay, start);
            bool voiced = YearOfTheDragonRescueCamera.Voiced(overlay, start);
            bool compactVoice = YearOfTheDragonRescueCamera.CompactVoice(overlay, start);
            bool compactHud = YearOfTheDragonRescueCamera.CompactHud(overlay, start);
            bool compactShots = YearOfTheDragonRescueCamera.CompactShots(overlay, start);
            bool departureEffects = YearOfTheDragonRescueCamera.DepartureEffects(overlay, start);
            byte[]? counterArt = YearOfTheDragonRescueCamera.ReadCounter(overlay, start);
            byte? localDeparture = YearOfTheDragonRescueCamera.ReadLocalDeparture(overlay, start);
            bool actorSight = YearOfTheDragonRescueCamera.HasActorSight(overlay, start);
            byte[] actorBounds = YearOfTheDragonObjectiveCode.ReadActorBounds(overlay, start);
            int packedTable = YearOfTheDragonObjectiveCode.ReadPackedTableAt(overlay, start);
            if (packedTable != 0)
                level.AsSpan(packedTable, YearOfTheDragonObjectiveCode.TableBytes(placed.Count)).Clear();
            bool standsOff = YearOfTheDragonObjectiveCode.StandsOff(overlay, start);
            int shared = 0;
            byte[] made = YearOfTheDragonObjectiveCode.AddToOverlay(AddProgram(level, ownId, sourceId, home, name), name, placed, classes,
                rescueCamera, caption, voiced, orbTrails, orbHud, departureEffects, counterArt, localDeparture,
                compactVoice, compactHud, compactShots, actorSight, packedTable, actorBounds, standOff: standsOff,
                needResidentStandOff: at => shared = at, standOffSector: standOffSector);
            // The shared routine is only there when the homeworld it was copied from uses it.
            if (shared != 0 && YearOfTheDragonObjectiveCode.StandsOff(overlay, start, YearOfTheDragonCompactRescueHud.StandOffAddress))
                YearOfTheDragonObjectiveCode.StandOffFirst(made, shared, YearOfTheDragonCompactRescueHud.StandOffAddress);
            return made;
        }
        if (overlay.Length % Sector != 0) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        uint marker = YearOfTheDragonForeignWriter.ClassTable(overlay, name, out _)[HookClass];
        if (marker < YearOfTheDragonForeignWriter.OverlayBase || marker >= YearOfTheDragonForeignWriter.OverlayBase + (uint)overlay.Length)
            throw new InvalidDataException($"{name}'s code has no doorway marker code where the game keeps it.");
        uint spawn = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(SpawnWord));
        if (spawn < YearOfTheDragonForeignWriter.OverlayBase || spawn >= YearOfTheDragonForeignWriter.OverlayBase + (uint)overlay.Length)
            throw new InvalidDataException($"{name}'s code has no object maker where the game keeps it.");
        uint at = YearOfTheDragonForeignWriter.OverlayBase + (uint)overlay.Length;
        var (words, spawnEntry) = Program(at, marker, spawn, ownId, sourceId, home, LevelIds);
        byte[] result = new byte[overlay.Length + Sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(SpawnWord), spawnEntry);
        return YearOfTheDragonForeignWriter.WithClassTable(result, name, new Dictionary<int, uint> { [HookClass] = at + 4 });
    }

    /// <summary>The 37 names and the three new ones packed into the pool (one zero after each), the table and the other
    /// pointers to the boss names moved with them.</summary>
    private static byte[] Names(byte[] exe, IReadOnlyList<string> added, IReadOnlyList<string?>? changed = null)
    {
        string Read(uint p) { int at = Off(p), end = Array.IndexOf(exe, (byte)0, at); return Encoding.Latin1.GetString(exe, at, end - at); }
        var old = Enumerable.Range(0, 37).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(NameTable) + 4 * i))).ToList();
        if (old.Any(p => p < NamePool || p >= NamePoolEnd)) throw new InvalidDataException("This Year of the Dragon executable's level names are not where the release keeps them.");
        var names = old.Select((p, i) => changed?[i] ?? Read(p)).Concat(added).ToList();
        int bytes = names.Sum(n => Encoding.Latin1.GetByteCount(n) + 1);
        if (bytes > NamePoolEnd - NamePool) throw new InvalidDataException($"The extra homeworld's names are {bytes - (int)(NamePoolEnd - NamePool)} letters too long for the game's name list.");
        var others = OtherNamePointers.Select(a => (a, Index: old.IndexOf(BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(a)))))).ToList();
        byte[] r = (byte[])exe.Clone();
        r.AsSpan(Off(NamePool), (int)(NamePoolEnd - NamePool)).Clear();
        uint at = NamePool;
        var placed = new uint[names.Count];
        for (int i = 0; i < names.Count; i++)
        {
            byte[] text = Encoding.Latin1.GetBytes(names[i]);
            text.CopyTo(r, Off(at));
            placed[i] = at;
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(Off(NameTable) + 4 * i), at);
            at += (uint)text.Length + 1;
        }
        foreach (var (address, index) in others)
            if (index >= 0) BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(Off(address)), placed[index]);
        return r;
    }
}
