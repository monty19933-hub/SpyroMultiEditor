using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Powers;

/// <summary>What a Year of the Dragon power-up or shrine gives and asks, kept with the object (<see cref="YotdForeignObject.Power"/>).</summary>
public sealed record YotdPowerSettings(PowerKind Kind, bool Shrine, int Seconds, int Enemies, PowerNeeds? Needs = null)
{
    public string Encode() => Shrine
        ? $"shrine;{PowerSupport.Id(Kind)};" + string.Join(";", (Needs ?? new()).Counts.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}={kv.Value}"))
        : $"gate;{PowerSupport.Id(Kind)};{Seconds};{Enemies}";

    public static YotdPowerSettings? Decode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var p = text.Trim().Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length < 2 || PowerSupport.FromId(p[1]) is not { } kind) return null;
        if (p[0] == "gate" && p.Length >= 4 && int.TryParse(p[2], out int s) && int.TryParse(p[3], out int e))
            return new(kind, false, Math.Clamp(s, 1, YotdPowers.MaxSeconds), Math.Clamp(e, 0, YotdPowers.MaxEnemies));
        if (p[0] != "shrine") return null;
        var needs = new PowerNeeds();
        foreach (var x in p.Skip(2))
        {
            var kv = x.Split('=');
            if (kv.Length == 2 && int.TryParse(kv[1], out int n) && n > 0) needs.Counts[kv[0]] = n;
        }
        return new(kind, true, 0, 0, needs);
    }

    public string Words() => Shrine
        ? $"Power shrine: {PowerSupport.Name(Kind)} for good, for {(Needs ?? new()).Words()}"
        : $"{PowerSupport.Name(Kind)} power-up for {Seconds} s" + (Enemies > 0 ? $", lit after {Enemies} enem{(Enemies == 1 ? "y" : "ies")} or animals defeated in the level" : ", lit from the start");
}

/// <summary>A power-up or shrine as a built game holds it (its level, a shrine's saved bit, kind and requirement set).</summary>
public sealed record YotdPowerPlaced(int Level, bool Shrine, PowerKind Kind, int Bit = -1, int Set = -1);

/// <summary>Power-ups and power shrines in Spyro: Year of the Dragon (USA Rev 1), measured 2026-11-30 (docs/research/power-ups-20261122.md):
/// <list type="bullet">
/// <item><b>The powers.</b> Spyro's timers (60 ticks a second) are kept by the executable in every level: invincibility
/// 0x800705D4 (red glow; works anywhere, seen in Sunny Villa), superflame 0x800705D8, superfly 0x800705C4 (+0x800705C8 on);
/// and the game's own "for good" flags 0x8006FC70 (invincibility) and 0x8006FC73 (superflame, kept over level changes).
/// Superflame's fireball is an object (class 0x1E3, spawned through the level's spawn hook) whose code only six levels'
/// programs have and whose model only four levels' main areas hold (<see cref="SuperflameLevels"/>; Bamboo Terrace's and
/// Fireworks Factory's only in a sub-area): where the model is missing the game stops drawing the first fireball (seen in
/// Sunny Villa with the code copied in, and in Bamboo Terrace's main area), so a superflame power-up goes only there, and
/// superflame for good is kept only where the area loaded holds the model (the keeper looks every frame). Superfly needs a flight pose Spyro's model has in Sunrise Spring only
/// (elsewhere the model code read address 0: the game stopped), so a superfly power-up goes only there and superfly is not
/// given for good.</item>
/// <item><b>Power-up</b> and <b>shrine</b>: objects of another game's look (Spyro 2's power-up gate, from the Spyro 2 disc:
/// <see cref="YearOfTheDragonForeign"/> writes them like the objectives) with the editor's code in the level's program
/// ("PWR1", in whole sectors before the objectives' program, past the overlay's end word: <see cref="YotdPowersBuild"/>).
/// A power-up lights (turns, sparkles) once the creatures defeated since Spyro came into the level reach its number and
/// gives its power for its time; a shrine lights once the whole game's dragons, orbs (the objectives' bits), gems
/// (0x80071AF0) and eggs (0x800703E0) reach its set, and walking in sets its saved bit (one of its level's 256: kept by the
/// memory card).</item>
/// <item><b>Keeping powers.</b> Each frame (the program takes over class 0x078's entry, an object every level spawns and
/// updates each frame, and goes on to its own code) the shrines' bits are read: invincibility for good sets 0x8006FC70,
/// superflame 0x8006FC73 where the level's code has superflame (where it has none the flag is cleared: no level ever
/// breathes superflame without it).</item>
/// <item><b>The metal chest</b> (<see cref="Box"/>): a gem holder whose flame and charge hits are cleared unless Spyro has
/// superflame or invincibility: only superflame, or a charge while invincible, breaks it.</item>
/// </list></summary>
public static class YotdPowers
{
    public const string GateId = "power-gate", ShrineId = "power-shrine";
    public const string LookLevel = "Dragon Shores";
    public const int LookClass = 460;
    public const int TicksPerSecond = 60, MaxSeconds = 600, MaxEnemies = 99;
    public const string NoSpyro2 = "The power-up's look comes from Spyro 2: Ripto's Rage!'s power-up gate. Choose your Spyro 2 disc (the Spyro 2 tab's \"Choose disc…\") to use it.";

    public static readonly YotdForeignKind Gate = new(GateId, "Power-up", YotdForeignGame.Spyro2, YotdForeignRole.Objective, LookClass, LookLevel,
        "Spyro 2's power-up gate. It lights (turns and sparkles) once Spyro has defeated the number of enemies and animals you choose in this level (0: lit from the start); walking through it gives its power for the seconds you choose.");
    public static readonly YotdForeignKind Shrine = new(ShrineId, "Power shrine", YotdForeignGame.Spyro2, YotdForeignRole.Objective, LookClass, LookLevel,
        "A shrine (Spyro 2's power-up gate's look) that stays still until the whole game's counts reach what you choose; then it turns and sparkles, and walking in gives its power for good: in every level, and kept by the memory card.");
    /// <summary>Spyro the Dragon's metal chest (class 0x191) as a gem holder whose flame and charge hits the program clears
    /// unless Spyro has superflame or invincibility (its timer, or for good), so only superflame or an invincible charge breaks it. (Spyro 2's Sunny Beach box stopped
    /// the game as it broke: its model has no broken pose for the holder's code.)</summary>
    public static readonly YotdForeignKind Box = new("power-chest", "Metal chest (only a power breaks it)", YotdForeignGame.SpyroTheDragon, YotdForeignRole.Holder, 0x191, "",
        "Spyro the Dragon's metal chest. Flame and a charge bounce off it; only superflame, or a charge while Spyro is invincible (a power-up's, or for good), breaks it, and its gems come out.");
    public static IReadOnlyList<YotdForeignKind> Kinds { get; } = [Gate, Shrine, Box];
    /// <summary>A power-up or a shrine (settings of its own).</summary>
    public static bool IsPower(string key) => key == Gate.Key || key == Shrine.Key;
    /// <summary>Anything of the powers' (a power-up, a shrine, the metal box).</summary>
    public static bool IsPowerKind(string key) => IsPower(key) || key == Box.Key;

    // Game addresses (USA Rev 1).
    public const uint OverlayBase = 0x800743B0, LevelIndex = 0x8006C66C, Bits = 0x80071B90, Spyro = 0x80070408, ParticleHook = 0x800743C4,
        ModelTable = 0x8006EF0C, PlaySound = 0x8003BB74, LogicFile = 0x800723A8, GemsFound = 0x80071AF0, EggBits = 0x800703E0;
    public const uint SuperflyTime = 0x800705C4, SuperflyOn = 0x800705C8, InvincibleTime = 0x800705D4, SuperflameTime = 0x800705D8,
        InvincibleFlag = 0x8006FC70, SuperflameFlag = 0x8006FC73;
    /// <summary>The program's first word ("PWR1").</summary>
    public const uint Magic = 0x31525750;
    /// <summary>The class every level spawns and updates each frame (the keeper rides on its entry).</summary>
    public const int KeeperClass = 0x078;
    /// <summary>Superflame's fireball (spawned by the breath; its code is in <see cref="SuperflameLevels"/> only).</summary>
    public const int FireballClass = 0x1E3;
    /// <summary>Touch box (world units across each way; below and above).</summary>
    public const int TouchHalf = 600, TouchBelow = 600, TouchAbove = 1400;
    public const int Sector = 2048, MaxShrines = 32, MaxGates = 16, MaxCreatures = 16;

    /// <summary>Superfly works only where Spyro's model has the flight pose (Sunrise Spring).</summary>
    public static readonly IReadOnlySet<int> SuperflyLevels = new HashSet<int> { 0 };
    /// <summary>The levels whose main area has superflame's fireball, its code and its model (class 0x1E3): Midday Garden,
    /// Charmed Ridge, Scorch's Pit, Super Bonus Round.</summary>
    public static readonly IReadOnlySet<int> SuperflameLevels = new HashSet<int> { 9, 22, 25, 36 };

    public static int DefaultSeconds(PowerKind kind) => kind switch { PowerKind.Superfly => 25, PowerKind.Invincibility => 20, _ => 30 };

    /// <summary>The gate's power number in the program (superflame 0, invincibility 1, superfly 2).</summary>
    public static int Code(PowerKind kind) => kind switch
    {
        PowerKind.Superflame => 0, PowerKind.Invincibility => 1, PowerKind.Superfly => 2, _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    // ---- Edits ----

    public static YotdForeignObject Add(YotdAreaEdits main, YotdPowerSettings settings, Primitives.Vector3f position, int heading = 0)
    {
        var o = main.AddForeign((settings.Shrine ? Shrine : Gate).Key, position, heading);
        o.Power = settings.Encode();
        return o;
    }

    public static YotdPowerSettings? SettingsOf(YotdForeignObject o) => IsPower(o.Kind)
        ? YotdPowerSettings.Decode(o.Power) ?? new(PowerKind.Superflame, o.Kind == Shrine.Key, DefaultSeconds(PowerKind.Superflame), 0, new())
        : null;

    public static string Words(YotdForeignObject o) => SettingsOf(o)?.Words() ?? "";

    /// <summary>Every power object of the game's edits (level, object).</summary>
    public static IEnumerable<(int Level, YotdForeignObject Object)> All(YotdEdits edits) =>
        edits.Areas.SelectMany(a => a.Foreign.Where(f => IsPower(f.Kind)).Select(f => (a.Level, f)));

    /// <summary>Why a power-up of <paramref name="kind"/> can't go in <paramref name="level"/> (null: it can).</summary>
    public static string? PlaceRefusal(PowerKind kind, int level) =>
        PowerSupport.PlaceRefusal(PowerGame.Yotd, kind, level);

    /// <summary>The whole game's collectibles a Year of the Dragon shrine can count: dragons and orbs placed as objectives, the
    /// game's gems (20,000) and eggs (150).</summary>
    public static Dictionary<string, int> Totals(YotdEdits edits)
    {
        var (dragons, orbs) = YearOfTheDragonObjectives.In(edits);
        return new() { [PowerRequirementKinds.Dragon.Id] = dragons, [PowerRequirementKinds.Orb.Id] = orbs, [PowerRequirementKinds.Gem.Id] = 20000, [PowerRequirementKinds.YotdEgg.Id] = 150 };
    }

    /// <summary>Why the edits' powers can't be built (null: they can).</summary>
    public static string? Refusal(YotdEdits edits)
    {
        var totals = Totals(edits);
        foreach (var (level, o) in All(edits))
        {
            var s = SettingsOf(o)!;
            string name = YearOfTheDragonLevels.All[level].Name;
            if (!s.Shrine && PlaceRefusal(s.Kind, level) is { } why) return $"{name}: {why}";
            if (s.Shrine && PowerSupport.ShrineRefusal(PowerGame.Yotd, s.Kind) is { } no) return $"{name}: {no}";
            if (s.Shrine && PowerRequirementKinds.Refusal(PowerGame.Yotd, s.Needs ?? new(), totals) is { } need) return $"{name}'s shrine: {need}";
        }
        return null;
    }

}

/// <summary>Gathers a build's power-ups and shrines level by level (<see cref="Level"/>, after the objectives gave their
/// bits), then gives every level's overlay its program (<see cref="GameCode"/>, before the objectives' own).</summary>
public sealed class YotdPowersBuild
{
    private sealed record GateEntry(int X, int Y, int Z, int Code, int Ticks, int Enemies);
    private sealed record ShrineEntry(int Level, int Bit, PowerKind Kind, PowerNeeds Needs);
    private readonly Dictionary<int, List<GateEntry>> _gates = [];
    private readonly Dictionary<int, List<int>> _creatures = [];
    private readonly Dictionary<int, IReadOnlyDictionary<string, int>> _classes = [];
    private readonly List<ShrineEntry> _shrines = [];
    private readonly Dictionary<int, byte[]> _written = [];
    private readonly HashSet<int> _boxes = [];

    public bool Any => _gates.Count > 0 || _shrines.Count > 0 || _boxes.Count > 0;

    /// <summary>Whether a level with no memory left may go without the program: it has no power-up, shrine or metal chest of its
    /// own, and no shrine gives a superflame for good. (The game puts out what makes Spyro invincible as a level loads, but keeps
    /// the superflame's mark, 0x8006FC73: 0x80054FE8. Only this program takes the mark away in a level without the fireball's
    /// model, where the first flame would stop the game: with such a shrine every level needs it. A power-up's superflame sets the
    /// timer only, and that the game clears as the next level loads: seen from Charmed Ridge, left with 15 s to go.)</summary>
    internal bool MayGoWithout(int level) => _shrines.All(s => s.Kind != PowerKind.Superflame && s.Level != level) && !_gates.ContainsKey(level) && !_boxes.Contains(level);

    /// <summary>The levels <see cref="GameCode"/> left without the program, in words (empty: every level has it, or none misses it).</summary>
    public IReadOnlyList<string> Notes { get; private set; } = [];

    /// <summary>The words of a refusal that taking the superflame shrine out answers.</summary>
    public const string ForGoodEverywhere = "a superflame kept for good needs that code in every level";
    public IReadOnlyList<YotdPowerPlaced> Placed =>
        [.. _gates.SelectMany(g => g.Value.Select(e => new YotdPowerPlaced(g.Key, false, e.Code switch { 1 => PowerKind.Invincibility, 2 => PowerKind.Superfly, _ => PowerKind.Superflame }))),
         .. _shrines.Select(s => new YotdPowerPlaced(s.Level, true, s.Kind, s.Bit))];

    /// <summary>The level as written with its shrines given saved bits (none of the level's, nor the objectives'), its gates'
    /// settings and its creature classes gathered.</summary>
    public YotdLevelWriteResult Level(YearOfTheDragonLevel level, YotdLevelWriteResult written, IEnumerable<YotdAreaEdits> levelEdits)
    {
        var result = written;
        var kinds = written.Foreign?.Kinds ?? [];
        var gateClass = kinds.FirstOrDefault(k => k.Kind == YotdPowers.Gate.Key)?.Class;
        var shrineClass = kinds.FirstOrDefault(k => k.Kind == YotdPowers.Shrine.Key)?.Class;
        var boxClass = kinds.FirstOrDefault(k => k.Kind == YotdPowers.Box.Key)?.Class;
        if (boxClass is not null) _boxes.Add(level.Index);
        if (gateClass is not null || shrineClass is not null || boxClass is not null)
        {
            var main = levelEdits.FirstOrDefault(e => e.Area == 0);
            var objects = (main?.Foreign ?? []).Where(f => YotdPowers.IsPower(f.Kind)).ToList();
            _classes[level.Index] = new Dictionary<string, int>
            {
                [YotdPowers.Gate.Key] = gateClass ?? 0, [YotdPowers.Shrine.Key] = shrineClass ?? 0,
                [YotdPowers.Box.Key] = kinds.FirstOrDefault(k => k.Kind == YotdPowers.Box.Key)?.Class ?? 0,
            };
            byte[] entry = (byte[])written.Entry.Clone();
            var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
            var (offset, size) = subs[3];
            byte[] logic = entry.AsSpan(offset, size).ToArray();
            var file = YearOfTheDragonLogicFile.Parse(logic, level.Name);
            var (at, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
            // Bits: the level's own, its dragonfly eggs', the objectives' (their records' +0x50), then from 255 down.
            var used = YearOfTheDragonObjectives.UsedBits(level, entry);
            used.UnionWith(written.DragonflyBits);
            var objectiveClasses = YearOfTheDragonObjectives.ClassesOf(written.Foreign).Values.ToHashSet();
            List<int> creatures = [];
            for (int i = 0; i < file.ObjectCount; i++)
            {
                int r = offset + at + 8 + i * YotdAreaObject.RecordBytes;
                int cls = BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(r + 0x36));
                if (entry[r + 0x48] == YearOfTheDragonLevelWriter.RemovedState) continue;
                if (objectiveClasses.Contains(cls)) used.Add(entry[r + 0x50]);
                if (YearOfTheDragonClasses.Find(cls).Kind is "enemy" or "fodder" && !creatures.Contains(cls)) creatures.Add(cls);
            }
            foreach (var k in kinds.Where(k => k.Kind != YotdPowers.Gate.Key && k.Kind != YotdPowers.Shrine.Key))
                if (YearOfTheDragonForeign.Find(k.Kind)?.KindWord is "enemy" or "fodder" && !creatures.Contains(k.Class)) creatures.Add(k.Class);
            _creatures[level.Index] = [.. creatures.Take(YotdPowers.MaxCreatures)];
            int next = 255;
            for (int i = 0; i < file.ObjectCount; i++)
            {
                int r = offset + at + 8 + i * YotdAreaObject.RecordBytes;
                int cls = BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(r + 0x36));
                if (entry[r + 0x48] == YearOfTheDragonLevelWriter.RemovedState || cls != gateClass && cls != shrineClass) continue;
                int x = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(r + 0x0C)), y = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(r + 0x10)),
                    z = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(r + 0x14));
                // Its settings: the power object put nearest this record.
                var o = objects.Where(f => (f.Kind == YotdPowers.Gate.Key) == (cls == gateClass))
                    .OrderBy(f => Math.Abs(f.Position.X * 16 - x) + Math.Abs(f.Position.Y * 16 - y) + Math.Abs(f.Position.Z * 16 - z)).FirstOrDefault();
                var s = o is null ? null : YotdPowers.SettingsOf(o);
                if (s is null) continue;
                objects.Remove(o!);
                if (cls == gateClass)
                {
                    if (YotdPowers.PlaceRefusal(s.Kind, level.Index) is { } why) throw new InvalidDataException($"{level.Name}: {why}");
                    // The gate counts the level's creatures it knows: none known, it can only be lit from the start.
                    if (s.Enemies > 0 && (!_creatures.TryGetValue(level.Index, out var known) || known.Count == 0))
                        throw new InvalidDataException($"{level.Name}: a power-up lights after its number of creatures is beaten, and none of {level.Name}'s creatures is one the editor knows yet. Add a creature from another game (Add Object), or set the power-up's creatures to 0 so it is lit from the start.");
                    if (!_gates.TryGetValue(level.Index, out var list)) _gates[level.Index] = list = [];
                    if (list.Count >= YotdPowers.MaxGates) throw new InvalidDataException($"{level.Name} can hold at most {YotdPowers.MaxGates} power-ups.");
                    list.Add(new(x, y, z, YotdPowers.Code(s.Kind), Math.Clamp(s.Seconds, 1, YotdPowers.MaxSeconds) * YotdPowers.TicksPerSecond, Math.Clamp(s.Enemies, 0, YotdPowers.MaxEnemies)));
                }
                else
                {
                    if (PowerSupport.ShrineRefusal(PowerGame.Yotd, s.Kind) is { } no) throw new InvalidDataException($"{level.Name}: {no}");
                    while (next >= 0 && used.Contains(next)) next--;
                    if (next < 0) throw new InvalidDataException($"{level.Name} has no spare bit left to remember a power shrine (each needs one of the level's 256).");
                    if (_shrines.Count >= YotdPowers.MaxShrines) throw new InvalidDataException($"A Year of the Dragon game can hold at most {YotdPowers.MaxShrines} power shrines.");
                    entry[r + 0x50] = (byte)next;
                    _shrines.Add(new(level.Index, next, s.Kind, s.Needs ?? new()));
                    used.Add(next--);
                }
            }
            result = written with { Entry = entry };
        }
        _written[level.WadEntry] = result.Entry;
        if (result.Overlay is { } overlay) _written[level.WadEntry + 1] = overlay;
        return result;
    }

    /// <summary>Every level's overlay with the program (none when the game holds no power-up, shrine or metal chest), by WAD
    /// entry. A level left without the memory for it goes without where it may (<see cref="MayGoWithout"/>, told in
    /// <see cref="Notes"/>), else it is refused. <paramref name="objectives"/>: the game's dragons and orbs (their
    /// bits count for a shrine's needs).</summary>
    public Dictionary<int, byte[]> GameCode(YearOfTheDragonDisc disc, IReadOnlyList<YotdObjectivePlaced> objectives)
    {
        Dictionary<int, byte[]> result = [];
        Notes = [];
        List<string> without = [];
        if (!Any) return result;
        byte[] exe = disc.Executable(), shared = disc.WadEntry(0);
        List<PowerNeeds> sets = [];
        List<(int Level, int Bit, int Code, int Set)> shrines = [];
        foreach (var s in _shrines)
        {
            int at = sets.FindIndex(x => x.Words() == s.Needs.Words());
            if (at < 0) { at = sets.Count; sets.Add(s.Needs); }
            shrines.Add((s.Level, s.Bit, s.Kind == PowerKind.Invincibility ? 1 : 0, at));
        }
        foreach (var level in YearOfTheDragonLevels.Read(disc))
        {
            int overlayEntry = level.WadEntry + 1;
            byte[] overlay = _written.TryGetValue(overlayEntry, out var o) ? o : disc.WadEntry(overlayEntry);
            byte[] entry = _written.TryGetValue(level.WadEntry, out var e) ? e : YearOfTheDragonLevels.ReadEntry(disc, level);
            var table = YearOfTheDragonForeignWriter.ClassTable(overlay, level.Name, out _);
            byte[] added = AddToOverlay(overlay, level, table, table[YotdPowers.FireballClass] != 0, shrines, sets, objectives);
            if (YearOfTheDragonMemory.Room(exe, shared, added.Length, level, entry) < YearOfTheDragonLevelWriter.MemoryMargin)
            {
                if (MayGoWithout(level.Index)) { without.Add(level.Name); continue; }
                bool everywhere = _shrines.Any(s => s.Kind == PowerKind.Superflame);
                throw new InvalidDataException($"{level.Name} has no memory left for the power-ups' code (2 KB{(everywhere ? "; " + ForGoodEverywhere : "")}): take something out of {level.Name}{(everywhere ? ", or the superflame shrine out of the game" : "")}.");
            }
            result[overlayEntry] = added;
        }
        // (Nothing is missed there but what a shrine gives for good.)
        if (without.Count > 0 && _shrines.Count > 0)
            Notes = [$"What a power shrine gives for good doesn't work in {string.Join(", ", without)}: {(without.Count == 1 ? "that level has" : "those levels have")} no memory left for the power-ups' code"];
        return result;
    }

    /// <summary>A level's overlay with the program appended in whole sectors (past its end word) and its class table
    /// pointed at it: the power-up's, shrine's and metal chest's classes, and the keeper on class 0x078.</summary>
    private byte[] AddToOverlay(byte[] overlay, YearOfTheDragonLevel level, uint[] table, bool superflameHere,
        IReadOnlyList<(int Level, int Bit, int Code, int Set)> shrines, IReadOnlyList<PowerNeeds> sets, IReadOnlyList<YotdObjectivePlaced> objectives)
    {
        if (overlay.Length % YotdPowers.Sector != 0) throw new InvalidDataException($"{level.Name}'s code is not a whole number of sectors.");
        uint at = YotdPowers.OverlayBase + (uint)overlay.Length;
        uint keeperNext = table[YotdPowers.KeeperClass];
        if (keeperNext == 0) throw new InvalidDataException($"{level.Name}'s code has no object the power-ups' keeper can ride on (class 0x078).");
        var gates = _gates.TryGetValue(level.Index, out var g) ? g : [];
        var creatures = _creatures.TryGetValue(level.Index, out var c) ? c : [];
        int boxClass = _classes.TryGetValue(level.Index, out var bc) ? bc[YotdPowers.Box.Key] : 0;
        uint lockNext = boxClass > 0 ? table[boxClass] : 0;
        if (boxClass > 0 && lockNext == 0) throw new InvalidDataException($"{level.Name}'s metal box has no gem holder's code to run.");
        var (words, labels) = YotdPowerCode.Program(at, gates.Select(x => (x.X, x.Y, x.Z, x.Code, x.Ticks, x.Enemies)).ToList(), creatures, shrines, sets, objectives, keeperNext, superflameHere, lockNext);
        byte[] code = new byte[words.Length * 4];
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan(4 * i), words[i]);
        int block = (code.Length + YotdPowers.Sector - 1) / YotdPowers.Sector * YotdPowers.Sector;
        byte[] result = new byte[overlay.Length + block];
        overlay.CopyTo(result, 0);
        code.CopyTo(result, overlay.Length);
        Dictionary<int, uint> entries = new() { [YotdPowers.KeeperClass] = labels["Keeper"] };
        if (_classes.TryGetValue(level.Index, out var cls))
        {
            if (cls[YotdPowers.Gate.Key] is > 0 and int gc) entries[gc] = labels["UpdateGate"];
            if (cls[YotdPowers.Shrine.Key] is > 0 and int sc) entries[sc] = labels["UpdateShrine"];
            if (cls[YotdPowers.Box.Key] is > 0 and int xc) entries[xc] = labels["UpdateLock"];
        }
        return YearOfTheDragonForeignWriter.WithClassTable(result, level.Name, entries);
    }

    /// <summary>The power-ups' and shrines' program an overlay carries (null: none).</summary>
    public static bool Carries(byte[] overlay)
    {
        for (int start = overlay.Length - YotdPowers.Sector; start >= YotdPowers.Sector; start -= YotdPowers.Sector)
            if (BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(start)) == YotdPowers.Magic) return true;
        return false;
    }
}
