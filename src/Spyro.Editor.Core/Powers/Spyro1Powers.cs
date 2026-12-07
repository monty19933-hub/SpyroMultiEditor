using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Powers;

/// <summary>What a Spyro the Dragon power-up or shrine asks and gives, kept with its placement (<see cref="Spyro1Powers.Props"/>
/// turns it into the object's own words).</summary>
/// <param name="Shrine">A shrine (for good) rather than a power-up (for a while).</param>
/// <param name="Seconds">A power-up's time.</param>
/// <param name="Enemies">A power-up's enemies and animals to defeat in the level before it lights (0: lit from the start).</param>
/// <param name="Needs">A shrine's needs (dragons, eggs, gems, orbs of the whole game).</param>
public sealed record Spyro1PowerSettings(bool Shrine, int Seconds, int Enemies, PowerNeeds? Needs = null)
{
    /// <summary>A power-up's creature classes (the level's enemies' and animals' kinds whose defeats it counts).</summary>
    public IReadOnlyList<int> Creatures { get; init; } = [];

    /// <summary>One line for the object's saved settings (kept in its text: "gate;30;5;c=C2,A" or "shrine;dragon=40;gem=6000").</summary>
    public string Encode() => Shrine
        ? "shrine;" + string.Join(";", (Needs ?? new()).Counts.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}={kv.Value}"))
        : $"gate;{Seconds};{Enemies}" + (Creatures.Count > 0 ? ";c=" + string.Join(",", Creatures.Select(c => c.ToString("X"))) : "");

    public static Spyro1PowerSettings? Decode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.Trim().Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (parts[0] == "gate" && parts.Length >= 3 && int.TryParse(parts[1], out int s) && int.TryParse(parts[2], out int e))
        {
            List<int> creatures = [];
            foreach (var p in parts.Skip(3).Where(p => p.StartsWith("c=", StringComparison.Ordinal)))
                foreach (var c in p[2..].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (int.TryParse(c, System.Globalization.NumberStyles.HexNumber, null, out int cls)) creatures.Add(cls);
            return new(false, Math.Clamp(s, 1, Spyro1Powers.MaxSeconds), Math.Clamp(e, 0, Spyro1Powers.MaxEnemies)) { Creatures = creatures };
        }
        if (parts[0] != "shrine") return null;
        var needs = new PowerNeeds();
        foreach (var p in parts.Skip(1))
        {
            var kv = p.Split('=');
            if (kv.Length == 2 && int.TryParse(kv[1], out int n) && n > 0) needs.Counts[kv[0]] = n;
        }
        return new(true, 0, 0, needs);
    }

    public string Words() => Shrine
        ? $"Power shrine: {PowerSupport.Name(PowerKind.Superflame)} for good, for {(Needs ?? new()).Words()}"
        : $"{PowerSupport.Name(PowerKind.Superflame)} power-up for {Seconds} s" +
          (Enemies > 0 ? $", lit after {Enemies} enem{(Enemies == 1 ? "y" : "ies")} or animals defeated in the level" : ", lit from the start");
}

/// <summary>Power-ups and power shrines in Spyro the Dragon (USA).
/// <para><b>The power</b> (measured 2026-11-30, see docs/research/power-ups-20261122.md): the game's only power is
/// superflame, the Haunted Towers fairy's kiss: its timer 0x80078768 (ticks, 60 a second; the kiss gives 900) is kept by
/// the executable's own code in every level (0x80048D10: a timer that is not 0 makes Spyro's breath superflame, the
/// flame code 0x80049ADC/0x80049CE8 reads it, it counts down by the frame's ticks 0x800756CC). Superflame breaks
/// what normal flame bounces off: the armoured knights and the metal chests (class 0x191, also broken by a
/// supercharge).</para>
/// <para><b>Power-up</b> (class <see cref="GateClass"/>): the editor's object with Spyro 2's power-up gate's look (Dragon
/// Shores' class 460, converted from the Spyro 2 disc) and the editor's code (<see cref="UniversalSpecialBehaviors"/>'
/// power update, run each frame by the level): it lights (sparkles) once the level holds at least its number of defeated
/// enemies and animals (objects of the level's creature classes standing at state 253: those defeated now and those the
/// game took out at load because they were defeated before), and Spyro walking into a lit one gets superflame for its
/// time.</para>
/// <para><b>Shrine</b> (class <see cref="ShrineClass"/>): lights once the whole game's counts (dragons 0x80075750, eggs
/// 0x80075810: the egg thieves' and Year of the Dragon's, gems 0x80075860, Spyro 2 orbs: the inventory column's counter)
/// reach its numbers; walking in gives superflame for good: the timer becomes -1. With a shrine in the game the
/// executable is changed in place (<see cref="ForGoodPatches"/>, no code cave): a timer below 0 never counts down or blinks
/// out, the per-level and death resets keep it, New Game clears it, and the memory card keeps it in a byte the game's save
/// never used (the slot's +0x0C), so Load Game brings it back.</para></summary>
public static class Spyro1Powers
{
    /// <summary>Free classes (ObjectivesSmoke --free-classes: no retail level registers, places or shares them, no small
    /// immediate names them, only Doctor Shemp's catch-all switch dispatches them).</summary>
    public const int GateClass = 0x059, ShrineClass = 0x067;
    public const string GateId = "power-superflame-gate", ShrineId = "power-superflame-shrine";
    public const string SourceKey = "powers";
    public const string GateName = "Superflame power-up", ShrineName = "Power shrine: Superflame for good";
    public const string NoSpyro2 = "The power-up's look comes from Spyro 2: Ripto's Rage!'s power-up gate. Choose your Spyro 2 disc (the Spyro 2 tab's \"Choose disc…\") to use it.";

    // Game addresses (USA).
    public const uint Timer = 0x80078768, DragonsFound = 0x80075750, EggsFound = 0x80075810, GemsFound = 0x80075860;
    public const int TicksPerSecond = 60, FairyTicks = 900, MaxSeconds = 600, MaxEnemies = 99, DefaultSeconds = 30;
    /// <summary>The object's own words: a magic, then per kind.</summary>
    public const uint Magic = 0x5057;
    public const int PropsBytes = 48, MaxCreatureClasses = 11;

    public static bool IsId(string? id) => id is GateId or ShrineId;
    public static bool IsClass(int c) => c is GateClass or ShrineClass;
    public static string? IdForClass(int c) => c == GateClass ? GateId : c == ShrineClass ? ShrineId : null;
    public static string? NameForClass(int c) => c == GateClass ? GateName : c == ShrineClass ? ShrineName : null;

    /// <summary>The object's own words: magic and kind, then a power-up's ticks, enemies (and the level's creature classes
    /// as halfwords from +0x18, 0 ended), or a shrine's dragons, eggs, gems, orbs; +0x14 its sparkle countdown.</summary>
    public static byte[] Props(Spyro1PowerSettings settings, IEnumerable<int>? creatureClasses = null)
    {
        creatureClasses ??= settings.Creatures;
        byte[] p = new byte[PropsBytes];
        BinaryPrimitives.WriteUInt32LittleEndian(p, Magic << 16 | (settings.Shrine ? 1u : 0u) << 8);
        if (settings.Shrine)
        {
            var n = settings.Needs ?? new();
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(4), n.Of(PowerRequirementKinds.Dragon.Id));
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(8), n.Of(PowerRequirementKinds.ThiefEgg.Id));
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(12), n.Of(PowerRequirementKinds.Gem.Id));
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(16), n.Of(PowerRequirementKinds.Orb.Id));
        }
        else
        {
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(4), Math.Clamp(settings.Seconds, 1, MaxSeconds) * TicksPerSecond);
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(8), Math.Clamp(settings.Enemies, 0, MaxEnemies));
            int k = 0;
            foreach (int c in (creatureClasses ?? []).Where(c => c is > 0 and < 0x400).Distinct().Take(MaxCreatureClasses))
                BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(0x18 + 2 * k++), (ushort)c);
        }
        return p;
    }

    /// <summary>The object's own words from its saved text (a placement's <see cref="UniversalMobyPlacement.Text"/>); a power
    /// object without settings gets a power-up's or shrine's defaults.</summary>
    public static byte[] PropsFromText(string? specialId, IReadOnlyList<string>? text) =>
        Props(Spyro1PowerSettings.Decode(text is { Count: > 0 } ? text[0] : null) ?? new(specialId == ShrineId, DefaultSeconds, 0, new()));

    /// <summary>The creature classes a power-up's words list (from +0x18, 0 ended).</summary>
    public static List<int> CreatureClasses(ReadOnlySpan<byte> props)
    {
        List<int> list = [];
        for (int k = 0; k < MaxCreatureClasses && 0x18 + 2 * k + 2 <= props.Length; k++)
        {
            int c = BinaryPrimitives.ReadUInt16LittleEndian(props[(0x18 + 2 * k)..]);
            if (c == 0) break;
            list.Add(c);
        }
        return list;
    }

    /// <summary>Adds to a power-up's creature classes the numbers the composer gave them in the level (a class given a number
    /// of its own because the level had one already: <paramref name="map"/> source class to destination class).</summary>
    public static void AddMappedClasses(byte[] props, IEnumerable<(int Source, int Destination)> map)
    {
        if (props.Length < PropsBytes || BinaryPrimitives.ReadUInt32LittleEndian(props) >> 16 != Magic) return;
        var list = CreatureClasses(props);
        foreach (var (s, d) in map.ToList())
            if (list.Contains(s) && !list.Contains(d) && list.Count < MaxCreatureClasses) list.Add(d);
        props.AsSpan(0x18, 2 * MaxCreatureClasses).Clear();
        for (int k = 0; k < list.Count; k++) BinaryPrimitives.WriteUInt16LittleEndian(props.AsSpan(0x18 + 2 * k), (ushort)list[k]);
    }

    /// <summary>A placement of a power-up or shrine (world units, as every placement).</summary>
    public static UniversalMobyPlacement Placement(Spyro1PowerSettings settings, int x, int y, int z, IEnumerable<int>? creatureClasses = null, string? editorId = null) =>
        new(SourceKey, -1, x, y, z, 0, EditorId: editorId ?? Guid.NewGuid().ToString("N"), SpecialId: settings.Shrine ? ShrineId : GateId)
        { SpecialProperties = Props(settings, creatureClasses) };

    // ---- Superflame for good: the executable changed in place ----

    /// <summary>(address, the USA game's word, the word with superflame for good) for every change. A timer below 0 is
    /// superflame for good:
    /// <list type="bullet">
    /// <item>0x80048E08: the last two seconds' blink tests the timer unsigned (a negative one is never "nearly out");</item>
    /// <item>0x80048E98: the count-down's load delay slot skips the count-down for a negative timer;</item>
    /// <item>0x8004AD64-0x8004AD88 and 0x8004ADA4/ADBC/ADF0 (Spyro's two resets at a level's start, at death and on the
    /// way in): the timer becomes timer &gt;&gt; 31 (arithmetic) instead of 0, so -1 stays -1 and any other time is cleared
    /// as before (two of the resets' repeated "lui at" words are reused);</item>
    /// <item>0x80012738/40 (New Game, whose repeated "lui at" words are reused): the timer is cleared;</item>
    /// <item>0x8005988C-0x800598BC (the save, four load delay slots): the slot's never used byte +0x0C = the timer's sign;</item>
    /// <item>0x80059664-0x80059688 (Load Game, four repeated "lui at" words): the timer = -(slot +0x0C).</item>
    /// </list></summary>
    public static IReadOnlyList<(uint Address, uint Before, uint After)> ForGoodPatches { get; } =
    [
        (0x80048E08, 0x28820078, 0x2C820078),    // slti v0,a0,0x78 -> sltiu
        (0x80048E98, 0x00000000, 0x04400006),    // nop -> bltz v0, 0x80048EB4
        (0x8004AD6C, 0xAC228BC4, 0x8C398768),    // sw v0,-0x743C(at) -> lw t9,-0x7898(at)
        (0x8004AD70, 0x2402003F, 0xAC228BC4),    // addiu v0,zero,0x3F -> sw v0,-0x743C(at)
        (0x8004AD74, 0x3C018008, 0x2402003F),    // lui at,0x8008 -> addiu v0,zero,0x3F
        (0x8004AD78, 0xA0228CF8, 0x0019CFC3),    // sb v0,-0x7308(at) -> sra t9,t9,31
        (0x8004AD7C, 0x3C018008, 0xA0228CF8),    // lui at,0x8008 -> sb v0,-0x7308(at)
        (0x8004AD80, 0xAC208768, 0x08012B88),    // sw zero,-0x7898(at) -> j 0x8004AE20
        (0x8004AD84, 0x08012B88, 0xAC398768),    // j 0x8004AE20 -> sw t9,-0x7898(at) (its delay slot)
        (0x8004ADA4, 0x3C018008, 0x8C398768),    // lui at,0x8008 -> lw t9,-0x7898(at)
        (0x8004ADBC, 0x3C018008, 0x0019CFC3),    // lui at,0x8008 -> sra t9,t9,31
        (0x8004ADF0, 0xAC208768, 0xAC398768),    // sw zero,-0x7898(at) -> sw t9,-0x7898(at)
        (0x80012738, 0x3C018007, 0x3C198008),    // lui at,0x8007 -> lui t9,0x8008
        (0x80012740, 0x3C018007, 0xAF208768),    // lui at,0x8007 -> sw zero,-0x7898(t9)
        (0x8005988C, 0x00000000, 0x3C198008),    // nop -> lui t9,0x8008
        (0x8005989C, 0x00000000, 0x8F398768),    // nop -> lw t9,-0x7898(t9)
        (0x800598AC, 0x00000000, 0x0019CFC2),    // nop -> srl t9,t9,31
        (0x800598BC, 0x00000000, 0xA219000C),    // nop -> sb t9,0x0C(s0)
        (0x80059664, 0x3C018007, 0x9219000C),    // lui at,0x8007 -> lbu t9,0x0C(s0)
        (0x80059670, 0x3C018007, 0x0019C823),    // lui at,0x8007 -> subu t9,zero,t9
        (0x8005967C, 0x3C018007, 0x3C188008),    // lui at,0x8007 -> lui t8,0x8008
        (0x80059688, 0x3C018007, 0xAF198768),    // lui at,0x8007 -> sw t9,-0x7898(t8)
    ];

    private static int Off(uint address) => checked((int)(address - UniversalExeBindings.ExeBase));

    /// <summary>Superflame for good is in the executable.</summary>
    public static bool ForGoodInstalled(byte[] exe) =>
        exe.Length >= 0x66000 && ForGoodPatches.All(p => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(p.Address))) == p.After);

    /// <summary>Puts superflame for good into the executable (again: no change); refuses one that differs from the USA game
    /// where it goes.</summary>
    public static void InstallForGood(byte[] exe)
    {
        if (exe.Length != 0x66000) throw new InvalidDataException("Superflame for good needs the complete USA executable.");
        foreach (var (a, before, after) in ForGoodPatches)
        {
            uint now = BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(a)));
            if (now != before && now != after)
                throw new InvalidDataException($"The executable differs from the USA game where superflame for good goes (0x{a:X8}): another change uses that code.");
        }
        foreach (var (a, _, after) in ForGoodPatches) BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(a)), after);
    }

    /// <summary>Superflame for good when the game holds a shrine (its placements' special ids).</summary>
    public static void ApplyForExport(byte[] exe, IEnumerable<string?> specialIds)
    {
        if (specialIds.Any(id => id == ShrineId)) InstallForGood(exe);
    }

    // ---- Add Object ----

    public const int ModelBytes = 3000, CodeBytes = 0x2C0;

    /// <summary>Add Object entries (Power-ups): both need the Spyro 2 disc (the look).</summary>
    public static IReadOnlyList<UniversalMobyCatalogEntry> CatalogEntries(bool spyro2DiscAvailable)
    {
        var gate = new UniversalMobyVariant(GateClass, SourceKey, -1, PropsBytes, ModelBytes, CodeBytes, true, false, true);
        var shrine = new UniversalMobyVariant(ShrineClass, SourceKey, -1, PropsBytes, ModelBytes, CodeBytes, true, false, true);
        string? why = spyro2DiscAvailable ? null : NoSpyro2;
        return
        [
            new(GateClass, GateName, "Power-ups", "Power-ups", [gate], gate, [SourceKey], why,
                "Spyro 2's power-up gate. It lights (sparkles) once Spyro has defeated the number of enemies and animals you choose in this level (0: lit from the start); walking into it gives superflame, the Haunted Towers fairy's red fireballs, for the seconds you choose. Superflame breaks metal chests and armoured knights."),
            new(ShrineClass, ShrineName, "Power-ups", "Power-ups", [shrine], shrine, [SourceKey], why,
                "A shrine that stays dark until the whole game's counts reach what you choose (dragons, eggs, gems, orbs); then it sparkles, and walking into it gives superflame for good: kept in every level, after a death, and by the memory card."),
        ];
    }

    // ---- The look: Spyro 2's power-up gate ----

    public const string LookLevel = "Dragon Shores";
    public const int LookClass = 460;

    private sealed record Cache(string? Spyro2, IReadOnlyList<UniversalSpecialAsset> Assets);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, Cache> Cached = new();

    /// <summary>The power-up and the shrine for the composer (none without a Spyro 2 disc attached to the library).</summary>
    public static IReadOnlyList<UniversalSpecialAsset> Assets(UniversalSourceLibrary library)
    {
        var spyro2 = Spyro2IntoSpyro1.DiscOf(library);
        if (Cached.TryGetValue(library, out var hit) && hit.Spyro2 == spyro2?.ImagePath) return hit.Assets;
        List<UniversalSpecialAsset> assets = [];
        if (spyro2 != null)
        {
            var dark = library.Get("darkhollow").Data;
            int basketRow = Enumerable.Range(0, dark.Scene().RowCount).First(i => BinaryPrimitives.ReadUInt16LittleEndian(dark.Row(i).AsSpan(0x36)) == UniversalCrashBoxes.BasketClass);
            byte[] row = dark.Row(basketRow);
            var (package, vram) = GateModel(spyro2);
            byte[] Template(int cls)
            {
                byte[] t = row.ToArray();
                BinaryPrimitives.WriteUInt16LittleEndian(t.AsSpan(0x36), (ushort)cls);
                t[0x53] = 0xFF;
                t.AsSpan(0x3C, 5).Clear();
                t[0x41] = package[BinaryPrimitives.ReadInt32LittleEndian(package.AsSpan(0x38)) + 0xC];
                return t;
            }
            assets.Add(new(GateId, GateName, GateClass, UniversalSpecialBehavior.Power, package, vram, dark, Template(GateClass)) { SourceKey = SourceKey });
            assets.Add(new(ShrineId, ShrineName, ShrineClass, UniversalSpecialBehavior.Power, package, vram, dark, Template(ShrineClass)) { SourceKey = SourceKey });
        }
        Cached.AddOrUpdate(library, new(spyro2?.ImagePath, assets));
        return assets;
    }

    /// <summary>Spyro 2's power-up gate (Dragon Shores' class 460, its first pose) as a Spyro the Dragon object package and
    /// the texture image its faces point into.</summary>
    public static (byte[] Package, byte[] Vram) GateModel(Spyro2Disc disc)
    {
        var level = Spyro2Levels.Find(LookLevel);
        var models = Spyro2Models.Read(disc, level);
        var entry = models.Find(LookClass) ?? throw new InvalidDataException($"{level.Name} has no power-up gate model (class {LookClass}).");
        Spyro2Shape shape = entry.Animated
            ? Spyro2Shape.Animated("Spyro 2 power-up gate", models.Animations(entry), [0])
            : throw new InvalidDataException("Spyro 2's power-up gate is not the animated model it should be.");
        var sheet = new Spyro2PictureSheet(new byte[Spyro2PictureSheet.Side * Spyro2PictureSheet.Side * 2], models.Vram, []);
        var donor = new Spyro2ToSpyro1Model.Donor([1], [64], Enumerable.Repeat((byte)0xFF, 16).ToArray());
        var built = Spyro2ToSpyro1Model.Build(shape, donor, [0], sheet, 1, collision: false, keepOrigin: true);
        return (built.Package, sheet.Vram);
    }

    // ---- What a shrine can ask in a Spyro the Dragon game ----

    /// <summary>The whole game's collectibles a Spyro the Dragon shrine counts: dragons, eggs (the egg thieves' and Year of the
    /// Dragon's, as the game counts them), gems (found, the game's treasure) and Spyro 2 orbs.</summary>
    public static Dictionary<string, int> Totals(int dragons, int eggs, int gems, int orbs) => new()
    {
        [PowerRequirementKinds.Dragon.Id] = dragons, [PowerRequirementKinds.ThiefEgg.Id] = eggs, [PowerRequirementKinds.Gem.Id] = gems, [PowerRequirementKinds.Orb.Id] = orbs,
    };
}
