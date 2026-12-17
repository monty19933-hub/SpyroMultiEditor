using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The other games' objectives that can be collected in Spyro 2: Ripto's Rage!.</summary>
public enum Spyro2ObjectiveKind
{
    /// <summary>Spyro the Dragon's crystal dragon: Spyro touches the statue to free it.</summary>
    Dragon,
    /// <summary>Spyro: Year of the Dragon's dragon egg: collected on touch.</summary>
    YotdEgg,
    /// <summary>Spyro 2's own talisman of the level, placed as a collectible where its task needed the level's old ground
    /// (an all-new Random Game, <see cref="Spyro2Rewards"/>): Spyro touches it and the game counts the talisman exactly as
    /// its own end-of-level talk does (the level's talisman byte, the talisman count, saved with the game).</summary>
    Talisman,
}

/// <summary>One objective as a built game holds it: its level (0-28), its collected bit there (<see cref="Bit"/>, 0-255, in
/// the level's 256 saved bits) and its kind.</summary>
public sealed record Spyro2ObjectivePlaced(int Level, int Bit, Spyro2ObjectiveKind Kind);

/// <summary>Spyro the Dragon's dragons and Spyro: Year of the Dragon's eggs as Spyro 2 collectibles.
/// <para>In a level each is an object of a class of its own (<see cref="DragonClass"/>, <see cref="EggClass"/>; from the
/// classes no Spyro 2 level uses, the last two of <see cref="Spyro2Spyro1Import"/>'s range) drawn with its own game's model
/// converted to Spyro 2's (the dragon statue from the Spyro the Dragon disc, the egg from Year of the Dragon's Lost Fleet),
/// written as Spyro the Dragon objects are (<see cref="Spyro2Spyro1Import"/>, role <see cref="Spyro2Spyro1Role.Objective"/>).
/// Whether it was collected is one of the level's 256 bits the game saves with gems (0x8006AC84 + 32 x level, saved on the
/// memory card with the rest of the game): its own object number's when that is below 256, else the bit of an object
/// the game never remembers (a creature, a prop: their bits are never set) — <see cref="Spyro2ObjectivePlaced.Bit"/>,
/// kept in its record's +0x50. The record is a prop's the loader does not remember itself (+0x3B 127): the editor's code
/// hides a collected one in its first frame.</para>
/// <para>What it does is the editor's own code in the executable (<see cref="Spyro2ObjectiveExe"/>): each frame after the
/// level's own update, an egg turns, and when Spyro touches a dragon or an egg its bit is set, it bursts into the
/// sparkles a gem makes (particle kind 4) with the gem's sound and is gone. The Guidebook counts them: a level's
/// percentage in the contents list counts each as an orb does, the level's page shows the kinds it holds (found/placed),
/// and the world page shows the whole game's.</para></summary>
public static class Spyro2Objectives
{
    /// <summary>Spyro 2 classes (the last two of the classes no Spyro 2 level uses: <see cref="Spyro2Spyro1Import.LastClass"/>
    /// stops before them).</summary>
    public const int DragonClass = 249, EggClass = 250;
    /// <summary>The class of a talisman placed as a collectible (<see cref="Spyro2ObjectiveKind.Talisman"/>; the one before
    /// the dragons': <see cref="Spyro2Spyro1Import.LastClass"/> stops before it). It wears the level's own talisman picture
    /// from the Guidebook as a card (<see cref="Spyro2TalismanModel"/>); where the level's texture memory has no room for it,
    /// the level's own model of the reward's shine (<see cref="TalismanModelClass"/>), copied under its class.</summary>
    public const int TalismanClass = 248;
    /// <summary>The Spyro 2 class whose model a placed talisman wears: the bright shine the game makes when it hands out a
    /// reward (class 129; registered in every level that has orbs or a talisman, never placed).</summary>
    public const int TalismanModelClass = 129;
    /// <summary>The class number a placed talisman goes by in the edits (with its Objective flag; no Spyro the Dragon kind uses it).</summary>
    public const int TalismanId = 0x1F1;
    public const string TalismanName = "Talisman (placed where its task needed the old ground)";
    public const string TalismanNote = "The level's own talisman, placed as a collectible: when Spyro touches it the game counts it exactly as the end-of-level talk does (the Guidebook, the talisman count the boss doors ask for, the memory card).";
    /// <summary>The Spyro the Dragon class whose model a dragon wears (the crystal dragon statue).</summary>
    public const int DragonModelClass = 0x0FA;
    /// <summary>The class number an egg goes by in the edits (Spyro the Dragon host's egg, <see cref="ObjectiveCollectibles.EggClass"/>).</summary>
    public const int EggId = ObjectiveCollectibles.EggClass;
    /// <summary>The egg's model source in the edits (built from the Year of the Dragon disc).</summary>
    public const string EggSource = "objectives:yotd-egg";
    public const string DragonName = "Dragon (Spyro the Dragon, to free)", EggName = "Dragon egg (Year of the Dragon)";
    public const string DragonNote = "A crystal dragon from Spyro the Dragon. Spyro touches it to free the dragon. The rescue is counted right away. The original Artisans dialogue plays when the level and disc have room. The Guidebook shows the dragons of each level and of the whole game, they count toward the level's percentage (as an orb does), and the memory card remembers them.";
    public const string EggNote = "A dragon egg from Spyro: Year of the Dragon. When Spyro touches it, the shell rocks and a hatchling appears. The Guidebook counts the eggs of each level and of the whole game, they count toward the level's percentage (as an orb does), and the memory card remembers them.";
    public const string NoSpyro1 = "Dragons come from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first.";
    public const string NoYotd = "Year of the Dragon eggs come from your Spyro: Year of the Dragon disc: choose it first (Look › Music › \"Year of the Dragon disc…\" on Spyro the Dragon's tab).";

    public static readonly Spyro2Spyro1Kind Dragon = new(DragonModelClass, DragonName, Spyro2Spyro1Role.Objective);
    public static readonly Spyro2Spyro1Kind Egg = new(EggId, EggName, Spyro2Spyro1Role.Objective);
    /// <summary>The level's own talisman placed as a collectible (Spyro 2's; no other disc needed).</summary>
    public static readonly Spyro2Spyro1Kind Talisman = new(TalismanId, TalismanName, Spyro2Spyro1Role.Objective);
    /// <summary>The other games' objectives (the Add Object list's; a placed talisman is the Random Game's own).</summary>
    public static IReadOnlyList<Spyro2Spyro1Kind> Kinds { get; } = [Dragon, Egg];

    /// <summary>The objective kind an edits object stands for (its <see cref="Spyro2Spyro1Object.Objective"/> set), or null.</summary>
    public static Spyro2Spyro1Kind? KindFor(int cls) => cls switch { DragonModelClass => Dragon, EggId => Egg, TalismanId => Talisman, _ => null };
    public static Spyro2ObjectiveKind KindOf(Spyro2Spyro1Kind kind) => kind.Class switch { EggId => Spyro2ObjectiveKind.YotdEgg, TalismanId => Spyro2ObjectiveKind.Talisman, _ => Spyro2ObjectiveKind.Dragon };
    public static int ClassFor(Spyro2Spyro1Kind kind) => kind.Class switch { EggId => EggClass, TalismanId => TalismanClass, _ => DragonClass };
    public static bool IsClass(int spyro2Class) => spyro2Class is DragonClass or EggClass or TalismanClass;
    /// <summary>Whether a kind wears a model of the Spyro 2 level itself (the placed talisman), not one from another disc.</summary>
    public static bool IsOwnGame(Spyro2Spyro1Kind kind) => kind.Role == Spyro2Spyro1Role.Objective && kind.Class == TalismanId;
    public static string NameOf(Spyro2ObjectiveKind kind) => kind switch { Spyro2ObjectiveKind.Dragon => DragonName, Spyro2ObjectiveKind.Talisman => TalismanName, _ => EggName };
    public static ObjectiveKindInfo Ledger(Spyro2ObjectiveKind kind) => kind switch { Spyro2ObjectiveKind.Dragon => ObjectiveLedger.Dragon, Spyro2ObjectiveKind.Talisman => ObjectiveLedger.Talisman, _ => ObjectiveLedger.YotdEgg };

    /// <summary>Where the dragon's model comes from (the first Spyro the Dragon level that registers the statue), or null.</summary>
    public static string? DragonSource(UniversalSourceLibrary spyro1) => Spyro2Spyro1Import.ModelLevel(spyro1, DragonModelClass);

    /// <summary>Adds an objective of <paramref name="kind"/> to a level's Spyro the Dragon objects (its model source:
    /// <paramref name="dragonSource"/> for a dragon).</summary>
    public static Spyro2Spyro1Object Add(Spyro2Spyro1Edits edits, Spyro2ObjectiveKind kind, string dragonSource, Primitives.Vector3f position, int heading)
    {
        var o = edits.Add(kind switch { Spyro2ObjectiveKind.Dragon => DragonModelClass, Spyro2ObjectiveKind.Talisman => TalismanId, _ => EggId },
            kind switch { Spyro2ObjectiveKind.Dragon => dragonSource, Spyro2ObjectiveKind.Talisman => "", _ => EggSource }, position, heading);
        o.Objective = true;
        return o;
    }

    /// <summary>The objectives of a level's edits by kind (placed, in the edits).</summary>
    public static (int Dragons, int Eggs) In(Spyro2LevelEdits? edits) => In(edits, generatedOnly: false);

    public static (int Dragons, int Eggs) In(Spyro2LevelEdits? edits, bool generatedOnly)
    {
        if (edits?.FromSpyro1 is not { } s1) return (0, 0);
        var objectives = s1.Objects.Where(o => o.Objective == true && (!generatedOnly || o.Random == true));
        int d = objectives.Count(o => o.Class == DragonModelClass);
        int e = objectives.Count(o => o.Class == EggId);
        return (d, e);
    }

    // Year of the Dragon's egg (as the Spyro the Dragon host makes it): Lost Fleet's egg model with its pictures.
    /// <summary>The egg as a Spyro the Dragon model package and the texture image its faces point into (from the Year of
    /// the Dragon disc attached to <paramref name="spyro1"/>, <see cref="YotdIntoSpyro1.Attach"/>).</summary>
    public static (byte[] Package, byte[] Vram) EggModel(UniversalSourceLibrary spyro1)
    {
        var egg = ReadEggAssets(spyro1);
        return (egg.Package, egg.Vram);
    }

    internal static IReadOnlyList<(byte[] Descriptor, byte[] Sample)> EggSounds(UniversalSourceLibrary spyro1) =>
        ReadEggAssets(spyro1).Sounds;

    private sealed record EggAssets(byte[] Package, byte[] Vram, IReadOnlyList<(byte[] Descriptor, byte[] Sample)> Sounds);

    private static EggAssets ReadEggAssets(UniversalSourceLibrary spyro1)
    {
        var yotd = YotdIntoSpyro1.DiscOf(spyro1) ?? throw new InvalidDataException(NoYotd);
        lock (EggCache)
        {
            if (EggCache.TryGetValue(yotd.ImagePath, out var hit)) return hit;
            var level = YearOfTheDragonModels.LostFleet(yotd);
            var art = new YearOfTheDragonSpyroModel.Art(level);
            var built = YearOfTheDragonSpyroModel.Build(level, ObjectiveCollectibles.EggYotdSet, "Year of the Dragon egg", [new(0, false)], ObjectiveCollectibles.EggSize,
                collision: false, art: art, soundSlots: ObjectiveCollectibles.EggSoundSlots);
            var slots = level.SoundSlots(ObjectiveCollectibles.EggYotdSet);
            var sounds = ObjectiveCollectibles.EggSoundSlots.Append(0).Select(i => level.SoundAsset(slots[i])).ToArray();
            return EggCache[yotd.ImagePath] = new(built.Package, art.Vram, sounds);
        }
    }
    private static readonly Dictionary<string, EggAssets> EggCache = [];

    /// <summary>The Spyro 2 game's weights per item in a level's percentage (0x8003CCB4: a gem 1, an orb 200, the
    /// talisman 500), extended: a dragon and a Year of the Dragon egg 200 each, as an orb.</summary>
    public static int Weight(ObjectiveKindInfo kind) => kind.Id switch
    {
        "gem" => 1, "orb" => 200, "talisman" => 500, "dragon" => 200, "yotd-egg" => 200, _ => 200,
    };

    /// <summary>A level's Guidebook percentage as the game works it out (<see cref="Spyro2ObjectiveExe"/> does this in
    /// the game): found x 100 / total over every kind present by <see cref="Weight"/>, integer division; at least 1
    /// once anything is found. Exactly 100 with everything found; never 100 with one missing. Spyro 2 has no kind counted
    /// above 100% (its skill points are a list of their own, not part of a percentage).</summary>
    public static int LevelPercent(IEnumerable<ObjectiveCount> counts)
    {
        long found = 0, total = 0;
        foreach (var c in counts)
        {
            if (c.Total < 0 || c.Found < 0 || c.Found > c.Total) throw new ArgumentException($"{c.Kind.Name}: {c.Found} of {c.Total}.");
            found += (long)Weight(c.Kind) * c.Found; total += (long)Weight(c.Kind) * c.Total;
        }
        if (total == 0) return 0;
        int pct = (int)(found * 100 / total);
        return pct == 0 && found > 0 ? 1 : pct;
    }
}

/// <summary>The editor's code and table for <see cref="Spyro2Objectives"/> (Spyro 2, USA), written only when the game holds at
/// least one dragon or egg (else the game is the release's).
/// <list type="bullet">
/// <item>Every level's code overlay carries the program (<see cref="AddToOverlay"/>, about 2.5 KB with its table, the overlay grown by whole 2,048-byte sectors: 4 KB): its
/// update function (called through 0x800670F0) returns into the editor's routine appended to it (its jr ra, or the jump to
/// the code other objects brought, becomes a jump there), which keeps the program's address in the executable's word
/// <see cref="Pointer"/> and runs the pass over the level's placed objects (0x80066F14, 0x58 bytes each, their count in
/// the word before) for the two classes, then returns as the update would have. (A first version ran a copy from the
/// bottom of the libraries' interrupt stack, 0x80065158: far textures came out garbled in Glimmer, so nothing of the
/// editor's lives there.)</item>
/// <item>The Guidebook (it opens only in a level, after its first frame) reaches the program through small trampolines in
/// the executable, put where the game's level percentage was (0x8003CCB4, 97 words; its one call, 0x8004F888, now asks the
/// editor's, which works out the game's own formula with the objectives counted as orbs): the contents list's percentage,
/// the level page's right half (0x8004FB48, its jr ra) and left half (0x8004F994) ending in the editor's row
/// "Dragons f/p  Eggs f/p" (only the kinds the level holds; in the row after the orbs, or for a speedway or a level with
/// four orbs at the foot of the left half), the world page's "Return" (0x8004F6B8) followed by the whole game's row above
/// "Select". With no
/// program's address kept, each does what the game did (the percentage 0, the rows nothing, Return drawn).</item>
/// <item>Table: two bytes an objective (level | kind &lt;&lt; 6, its bit), ended by 0xFF 0xFF.</item>
/// </list></summary>
public static class Spyro2ObjectiveExe
{
    public const uint ExeBase = 0x80010000;
    public const int Header = 0x800;
    /// <summary>The game's level percentage function (its words replaced by the editor's trampolines) and its length.</summary>
    public const uint GamePercentFunction = 0x8003CCB4;
    public const int GamePercentWords = 97;
    internal static uint HatchShellTilts => GamePercentFunction + (uint)(GamePercentWords * 4 - ((EggHatchAppearance.ShellTilts.Length + 3) & ~3));
    /// <summary>Where the program's address is kept (the first word of the trampolines' block; 0: none yet).</summary>
    public const uint Pointer = GamePercentFunction;
    public const int MaxObjectives = 180;
    /// <summary>A test address for the program (tests and labs assemble it here).</summary>
    public const uint TestBase = 0x80078000;

    // Game addresses (USA).
    public const uint PercentCall = 0x8004F888, LevelRightEnd = 0x80050044, LevelLeftEnd = 0x8004FB40, WorldReturnCall = 0x8004F6B8;
    /// <summary>The level's "Complete!" banner (drawn by 0x80053D28 while its timer at <see cref="CompleteTimer"/> runs): each
    /// frame the game starts it (0x80051EA8) when the level's gems are 400, every orb's bit is set (the mask table 0x800648D4)
    /// and its talisman is had; at <see cref="CompleteStart"/> it sets the timer to 1 and clears two of the banner's words,
    /// then goes on at <see cref="CompleteAfter"/>. The editor's code asks the level's dragons and eggs too.</summary>
    public const uint CompleteStart = 0x80051F38, CompleteAfter = 0x80051F64, CompleteTimer = 0x800676BC, CompleteWordA = 0x800676CC, CompleteWordB = 0x800676D0;
    /// <summary>The program's data starts with this word (its "Dragons" text: "Drag").</summary>
    internal const uint DataMark = 0x67617244;
    public const uint DrawElement = 0x8004E238, DrawText = 0x8004A59C, PlaySound = 0x80050720;
    internal const uint StopSound = 0x80050A40;
    public const uint Objects = 0x80066F14, Level = 0x80066F54, Spyro = 0x80069FF0, Bits = 0x8006AC84, ParticleGlobal = 0x800670FC, ModelTable = 0x80068C94;
    public const uint LevelGems = 0x8006AC04, GemHundreds = 0x800647F4, OrbCounts = 0x80064834, OrbBits = 0x80069FD0, LevelKinds = 0x80064994, Talismans = 0x8006B264;
    public const uint GuideLevel = 0x80069904, GameState = 0x800681C8;
    internal const int DialogueState = 1;
    /// <summary>What the game writes when a level's talisman is handed over (the talk's award, 0x80017040): the level's byte at
    /// <see cref="Talismans"/>, the count the boss doors read, "got this visit" and "the task is done" (the talkers' lines).</summary>
    public const uint TalismanCount = 0x80067108, TalismanThisVisit = 0x80066FF4, TalismanTaskDone = 0x80066F44;
    internal const uint ForwardSpeedTarget = 0x8006A0A4, ForwardSpeed = 0x8006A0A8;
    /// <summary>The program's SceneFacing routine: Spyro turns to the dragon or hatchling of a scene.</summary>
    private const string SceneTurn = "SceneTurnSpyro";
    /// <summary>The game's common sounds (a pointer; its byte 32 is the jingle of a reward handed over, 0x80016EB0).</summary>
    public const uint CommonSounds = 0x80067020;
    public const int RewardSound = 32, RewardSoundVolume = 128, TalismanSparkleColour = 2;
    /// <summary>Touch box: Spyro within this many world units across of the object, and from below to above it.</summary>
    public const int TouchHalf = 420, TouchBelow = 400, TouchAbove = 1000;
    /// <summary>The gem-collect sparkle (particle kind 4: count, colour).</summary>
    public const int SparkleKind = 4, SparkleCount = 12, DragonSparkleColour = 3, EggSparkleColour = 4;
    public const int TalismanTurn = 2;
    /// <summary>A placed talisman twinkles: <see cref="TwinkleCount"/> of the reward's sparkles each time its turn's bits
    /// under <see cref="TwinkleMask"/> come round to 0 (every 16 frames at <see cref="TalismanTurn"/> 2).</summary>
    public const int TwinkleMask = 0x1E, TwinkleCount = 2;
    /// <summary>Where the rows go: the level page's right half in the orbs' next row (two lines, the lower at y = 87 + 34 x
    /// orbs), or for a speedway or a level with four orbs one line at the foot of its left half (above "Return"; the middle
    /// says "No Talisman" or shows it), and the world page (above "Select": its "Return" y - 37).</summary>
    public const int RightX = 282, RightY0 = 87, RightStep = 34, LeftX = 36, LeftY = 187, WorldX = 34, WorldAbove = 37, TextColour = 8;
    /// <summary>Two lines are this far apart; the world page's row stays on one line up to this many characters (about 214
    /// pixels of the page's 216); the level page's always splits the kinds into two lines.</summary>
    public const int LineStep = 12, WorldOneLine = 21;

    /// <summary>The release's words where the editor hooks in: the four calls and ends, and the percentage function's first
    /// and last words (its block becomes the trampolines).</summary>
    private static readonly IReadOnlyList<(uint Address, uint Word)> Expected =
    [
        (PercentCall, Jal(GamePercentFunction)), (LevelRightEnd, 0x03E00008), (LevelRightEnd + 4, 0),
        (LevelLeftEnd, 0x03E00008), (LevelLeftEnd + 4, 0), (WorldReturnCall, Jal(DrawElement)),
        (GamePercentFunction, 0x27BDFFF8), (GamePercentFunction + 4, 0x00803021), (GamePercentFunction + 4 * GamePercentWords - 8, 0x03E00008),
        // The "Complete!" banner's start: sw v0,0(a1); lui at; sw zero,0x76CC(at); lui at; sw zero,0x76D0(at); j CompleteAfter.
        (CompleteStart, 0xACA20000), (CompleteStart + 4, 0x3C018006), (CompleteStart + 8, 0xAC2076CC), (CompleteStart + 12, 0x3C018006),
        (CompleteStart + 16, 0xAC2076D0), (CompleteStart + 20, J(CompleteAfter)),
    ];

    public static int Offset(uint address) => (int)(address - ExeBase) + Header;
    private static uint Jal(uint target) => 0x0C000000u | ((target >> 2) & 0x03FFFFFF);
    private static uint J(uint target) => 0x08000000u | ((target >> 2) & 0x03FFFFFF);
    private static uint Word(byte[] exe, uint a) => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Offset(a)));

    /// <summary>Why <paramref name="placed"/> can't be written into this executable (null: it can).</summary>
    public static string? Refusal(byte[] exe, IReadOnlyCollection<Spyro2ObjectivePlaced> placed)
    {
        if (placed.Count > MaxObjectives) return $"A Spyro 2 game can hold at most {MaxObjectives} dragons and eggs in all (this one {placed.Count}).";
        if (placed.FirstOrDefault(p => p.Level is < 0 or >= 29 || p.Bit is < 0 or > 255) is { } bad)
            return $"A dragon or egg would use bit {bad.Bit} of level {bad.Level}: the game saves 256 a level.";
        // (A placed talisman is remembered by the level's talisman byte, not a bit.)
        if (placed.Where(p => p.Kind != Spyro2ObjectiveKind.Talisman).GroupBy(p => (p.Level, p.Bit)).FirstOrDefault(g => g.Count() > 1) is { } twice)
            return $"Two dragons or eggs of level {twice.Key.Level} would share its bit {twice.Key.Bit}.";
        if (placed.Where(p => p.Kind == Spyro2ObjectiveKind.Talisman).GroupBy(p => p.Level).FirstOrDefault(g => g.Count() > 1) is { } talismans)
            return $"Level {talismans.Key} would hold {talismans.Count()} placed talismans: each level has one.";
        if (exe.Length < Offset(0x80067000)) return "This is not the Spyro 2: Ripto's Rage! (USA) executable.";
        foreach (var (a, w) in Expected)
            if (Word(exe, a) != w) return "The Spyro 2 executable is not the release's where the dragons and eggs hook in.";
        if (placed.Any(p => p.Kind == Spyro2ObjectiveKind.YotdEgg)
            && (Word(exe, Spyro2HatchPrompt.DrawMoby) != Spyro2HatchPrompt.ClearVisibility
                || Word(exe, Spyro2HatchPrompt.DrawMoby + 4) != Spyro2HatchPrompt.ReadBounds))
            return "The Spyro 2 executable is not the release's where the egg camera hides the talk prompt.";
        return null;
    }

    /// <summary>The trampolines' block (at <see cref="GamePercentFunction"/>) and its labels.</summary>
    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Trampolines()
    {
        var offsets = Program([], TestBase).Labels.ToDictionary(kv => kv.Key, kv => kv.Value - TestBase);
        var asm = new NativeCaveAssembler();
        var t = asm.Code("Pointer");
        t.Word(0).Word(0); // Overlay pointer and hatch shot state.
        // Each: the program's address, or what the game did; then on into the program (a0-a3 and ra as the game set them).
        foreach (var (name, fallback) in new[] { ("Percent", 0), ("RightRow", 1), ("LeftRow", 1), ("WorldRow", 2), ("Complete", 3) })
        {
            t.Label("T" + name).LuiHi("t0", Pointer).LoLoad(0x23, "t0", "t0", Pointer).Nop().Beqz("t0", "T" + name + "None");
            // The banner's check runs every frame, the first frames of a level too, before its update has kept its own
            // program's address: only a program whose data begins where it should ("Drag") is the level's.
            if (fallback == 3) t.Nop().Lw("t1", (int)offsets["Dragons"], "t0").Lui("t2", (int)(DataMark >> 16)).Ori("t2", "t2", (int)(DataMark & 0xFFFF)).Bne("t1", "t2", "T" + name + "None").Nop();
            t.Addiu("t0", "t0", (int)offsets[name]).Jr("t0").Nop();
            t.Label("T" + name + "None");
            if (fallback == 0) t.Jr("ra").Move("v0", "zero");
            else if (fallback == 1) t.Jr("ra").Nop();
            else if (fallback == 2) t.J(DrawElement).Nop();
            // No program of the level's yet (its first frame): the banner waits a frame.
            else t.J(CompleteAfter).Nop();
        }
        Spyro2HatchPrompt.Emit(t);
        // The same hatch motion is read by every overlay. Keep one copy in the executable's reserved space.
        int tiltOffset = (int)(HatchShellTilts - GamePercentFunction);
        if (t.Length > tiltOffset) throw new InvalidOperationException("The Guidebook hooks overlap the egg poses.");
        while (t.Length < tiltOffset) t.Nop();
        t.Bytes(EggHatchAppearance.ShellTilts);
        t.Address = GamePercentFunction;
        Dictionary<string, uint> labels = new() { ["Pointer"] = GamePercentFunction };
        foreach (var (name, index) in t.Labels) labels[name] = GamePercentFunction + 4 * (uint)index;
        var words = t.Encode(labels);
        if (words.Length > GamePercentWords) throw new InvalidOperationException($"The trampolines take {words.Length} words.");
        return (words, labels);
    }

    /// <summary>The executable with the Guidebook's calls going through the trampolines into the program; the same array when
    /// the game holds no objectives. The program itself travels in the levels' overlays (<see cref="AddToOverlay"/>).</summary>
    public static byte[] Patch(byte[] exe, IReadOnlyCollection<Spyro2ObjectivePlaced> placed)
    {
        if (placed.Count == 0) return exe;
        if (Refusal(exe, placed) is { } why) throw new InvalidDataException(why);
        var (words, labels) = Trampolines();
        byte[] result = (byte[])exe.Clone();
        void Put(uint a, uint w) => BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(Offset(a)), w);
        for (int i = 0; i < GamePercentWords; i++) Put(GamePercentFunction + 4 * (uint)i, i < words.Length ? words[i] : 0);
        Put(PercentCall, Jal(labels["TPercent"]));
        Put(LevelRightEnd, J(labels["TRightRow"]));
        Put(LevelLeftEnd, J(labels["TLeftRow"]));
        Put(WorldReturnCall, Jal(labels["TWorldRow"]));
        // (Its delay slot, lui at, does no harm.)
        Put(CompleteStart, J(labels["TComplete"]));
        if (placed.Any(p => p.Kind == Spyro2ObjectiveKind.YotdEgg))
        {
            Put(Spyro2HatchPrompt.DrawMoby, J(labels["THatchPrompt"]));
            Put(Spyro2HatchPrompt.DrawMoby + 4, Spyro2HatchPrompt.ClearVisibility);
        }
        return result;
    }

    /// <summary>The largest base program for this many objectives, including the placed-talisman handler.</summary>
    public static int OverlayBytes(IReadOnlyCollection<Spyro2ObjectivePlaced> placed) => BaseBytes(placed, talisman: true);
    private const int RoutineWords = 12, SectorBytes = 2048;

    private static int BaseBytes(IReadOnlyCollection<Spyro2ObjectivePlaced> placed, bool talisman, bool hatchAudio = false) =>
        4 * (RoutineWords + Program([.. placed], TestBase, talisman: talisman, hatchAudio: hatchAudio).Words.Length);

    private static int Sectors(int bytes) => (bytes + SectorBytes - 1) / SectorBytes * SectorBytes;

    // The verified release overlays end in a return stub and its delay slot, then zero fill. Preserve both.
    // Appended code and its own zero-initialized storage belong to the other edit that added them.
    private static int RoutineStart(byte[] overlay, byte[]? release)
    {
        if (release is not null && overlay.AsSpan().SequenceEqual(release))
        {
            int used = Spyro2Memory.Kept(release);
            if (used >= 4 && used + 4 <= overlay.Length &&
                BinaryPrimitives.ReadUInt32LittleEndian(release.AsSpan(used - 4)) == 0x03E00008)
                return used + 4;
        }
        return (overlay.Length + 3) & ~3;
    }

    private static int OverlayLength(int originalBytes, int usedBytes) => Math.Max(Sectors(originalBytes), Sectors(usedBytes));

    internal static int BaseOverlayGrowth(byte[] overlay, byte[] release, int count, bool talisman, bool hatchAudio = false)
    {
        int bytes = BaseBytes(Spyro2GameCode.Placeholders(count), talisman, hatchAudio);
        return OverlayLength(overlay.Length, RoutineStart(overlay, release) + bytes) - overlay.Length;
    }

    internal static int GameplayVoiceGrowth(byte[] overlay, byte[] release, int count, bool talisman, bool hatchAudio, byte? localDeparture)
    {
        int words = Program(Spyro2GameCode.Placeholders(count), TestBase, talisman: talisman,
            gameplayVoice: true, localDeparture: localDeparture, hatchAudio: hatchAudio).Words.Length;
        return OverlayLength(overlay.Length, RoutineStart(overlay, release) + 4 * (RoutineWords + words)) - overlay.Length;
    }

    /// <summary>The modified overlays and any level data that holds a hatch camera, by WAD entry; refuses a level
    /// left without the memory for the program. <paramref name="replaced"/>: the entries other edits rewrote. <paramref name="refused"/>:
    /// told of each level left without the memory (the others go on) instead of the refusal; <paramref name="only"/>: that
    /// level alone.</summary>
    public static Dictionary<int, byte[]> Overlays(Spyro2Disc disc, IReadOnlyDictionary<int, byte[]> replaced, IReadOnlyCollection<Spyro2ObjectivePlaced> placed,
        Action<Spyro2Level, string>? refused = null, Spyro2Level? only = null, UniversalSourceLibrary? rescueSource = null,
        int shrineBytes = 0)
    {
        Dictionary<int, byte[]> result = [];
        if (placed.Count == 0) return result;
        byte[] exe = disc.Executable(), shared = disc.WadEntry(0);
        string? caption = placed.Any(p => p.Kind == Spyro2ObjectiveKind.Dragon) ? DragonRescueCaption.ForSource(rescueSource) : null;
        byte[]? counterArt = caption == null ? null : DragonRescueCounter.ForSource(rescueSource);
        int captionX = caption == null ? 256 : Spyro2RescueCamera.CaptionX(exe, caption);
        int hatchNameX = Spyro2RescueCamera.CaptionX(exe, EggHatchAppearance.HatchlingName);
        int shrineOverlayBytes = Sectors(shrineBytes);
        // (Only one level: also an extra homeworld's place, its entries in replaced under its template's.)
        foreach (var level in only is not null ? [only] : Spyro2Levels.Read(disc))
        {
            byte[] release = Spyro2Levels.ReadOverlay(disc, level);
            byte[] overlay = replaced.TryGetValue(level.OverlayEntry, out var o) ? o : release;
            byte[] entry = replaced.TryGetValue(level.DataEntry, out var e) ? e : Spyro2Levels.ReadEntry(disc, level);
            var subs = Spyro2LevelData.Subfile(entry, level.Name);
            var logic = Spyro2LogicFile.Parse(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), level.Name);
            int objectCount = logic.ObjectCount;
            var stockProgram = Spyro2Overlay.Parse(level, release);
            uint update = stockProgram.UpdateReturn;
            bool rescueCamera = placed.Any(p => p.Level == level.Index && p.Kind == Spyro2ObjectiveKind.Dragon);
            bool voiced = rescueCamera && caption != null && DragonRescueDialogue.ForSource(rescueSource) != null;
            byte? localDeparture = null;
            bool canFrameShortRescue = false;
            if (rescueCamera)
            {
                var dragonModel = Spyro2Models.Registered(entry).FirstOrDefault(r => r.Slot > 0 && r.Class == Spyro2Objectives.DragonClass);
                if (dragonModel.Slot > 0)
                {
                    var model = entry.AsSpan(dragonModel.EntryOffset);
                    canFrameShortRescue = Spyro2ShortRescueCamera.CanFrame(model);
                    if (voiced)
                        localDeparture = DragonRescueDialogue.LocalDeparture(model);
                }
            }
            bool hatchCamera = placed.Any(p => p.Level == level.Index && p.Kind == Spyro2ObjectiveKind.YotdEgg);
            bool hatchAudio = hatchCamera && Spyro2HatchAudio.HasHum(entry);
            bool talisman = placed.Any(p => p.Level == level.Index && p.Kind == Spyro2ObjectiveKind.Talisman);
            int at = RoutineStart(overlay, release);
            Func<uint, byte[]>? installDemoHatch = null;
            // Every scene variant turns Spyro to its dragon or egg (SceneFacing); only the barest leaves it out to fit.
            bool sceneTurn = rescueCamera || hatchCamera;
            byte[] Install(bool rescue = false, string? name = null, bool voice = false, bool hatch = false, int? eggNameX = null,
                bool gameplayVoice = false, bool rescuePortrait = false, bool departureEffects = true, byte[]? art = null,
                bool shortView = false, bool actorSight = false, bool? turn = null)
            {
                bool turned = turn ?? sceneTurn;
                byte[] Write(uint hatchAddress, bool maskSparx = true)
                {
                    byte[] image = AddToOverlayAt(overlay, update, placed, objectCount, at, talisman, rescue, name, captionX, voice,
                        hatch, eggNameX, gameplayVoice, rescuePortrait, departureEffects, art, localDeparture, hatchAudio,
                        shortView, hatchAddress, actorSight, maskSparx, turned);
                    if (maskSparx && (voice && rescue || rescuePortrait))
                        Spyro2SparxEffects.FollowDrawRange(stockProgram, image);
                    return image;
                }
                byte[] Variant()
                {
                    // This camera can share a pass with gameplay voice. The directed rescue variants already own their framing.
                    installDemoHatch = !hatch && !rescue && !rescuePortrait && !shortView ? address => Write(address) : null;
                    byte[] code = Write(0);
                    // Keep the shot and its dialogue if the extra code would require an unavailable sector.
                    return (voice && rescue || rescuePortrait) && !Fits(code) ? Write(0, maskSparx: false) : code;
                }
                byte[] chosen = Variant();
                // The scene's camera, words and sounds come before the turn: a level too full for both keeps the scene.
                if (turned && !Fits(chosen)) { turned = false; chosen = Variant(); }
                return chosen;
            }
            bool Fits(byte[] code) => Spyro2Memory.Room(exe, shared, code.Length + shrineOverlayBytes, level, entry) >= Spyro2LevelWriter.MemoryMargin;

            byte[] InstallScene(bool hatch, int? eggNameX = null)
            {
                byte[] WithActorSight(byte[] original, bool effects = true, byte[]? art = null)
                {
                    if (!voiced || !Fits(original)) return original;
                    byte[] candidate = Install(rescueCamera, caption, voiced, hatch, eggNameX,
                        departureEffects: effects, art: art, actorSight: true);
                    return Fits(candidate) ? candidate : original;
                }

                if (voiced && counterArt != null)
                {
                    byte[] withCounter = Install(rescueCamera, caption, voiced, hatch, eggNameX, art: counterArt);
                    if (Fits(withCounter)) return WithActorSight(withCounter, art: counterArt);
                }

                byte[] withEffects = Install(rescueCamera, caption, voiced, hatch, eggNameX);
                return voiced && !Fits(withEffects)
                    ? WithActorSight(Install(rescueCamera, caption, voiced, hatch, eggNameX, departureEffects: false), effects: false)
                    : WithActorSight(withEffects);
            }

            byte[] added = InstallScene(hatchCamera, hatchCamera ? hatchNameX : null);
            if (hatchCamera && !Fits(added))
                added = InstallScene(hatchCamera);
            if (hatchCamera && !Fits(added))
                added = InstallScene(false);
            if (voiced && !Fits(added))
                added = Install(rescuePortrait: true);
            // Keep the original dialogue timed to its animation when only the gameplay camera fits.
            if (voiced && !Fits(added))
                added = Install(gameplayVoice: true);
            if (voiced && !Fits(added))
                added = Install(rescueCamera, caption);
            if (rescueCamera && caption != null && !Fits(added))
                added = Install(rescueCamera);
            if (canFrameShortRescue && !Fits(added))
                added = Install(shortView: true);
            if (rescueCamera && !Fits(added))
                added = Install();
            if (hatchCamera && logic.DemoBytes > 4 && installDemoHatch is { } writeHatch && Fits(added))
            {
                int work = logic.FixupsAt + Spyro2Memory.WorkAfterFixups;
                uint address = Spyro2DemoHatchCamera.Address(entry, level.Name, added.Length + shrineOverlayBytes, work);
                byte[] withHooks = writeHatch(address);
                if (withHooks.Length != added.Length)
                {
                    address = Spyro2DemoHatchCamera.Address(entry, level.Name, withHooks.Length + shrineOverlayBytes, work);
                    withHooks = writeHatch(address);
                }
                if (Fits(withHooks) && Spyro2DemoHatchCamera.Attach(entry, level.Name, logic, address, hatchNameX) is { } withView
                    && Spyro2Memory.Room(exe, shared, withHooks.Length + shrineOverlayBytes, level, withView) >= Spyro2LevelWriter.MemoryMargin)
                {
                    result[level.DataEntry] = withView;
                    added = withHooks;
                }
            }
            if (Spyro2Memory.Room(exe, shared, added.Length, level, entry) < Spyro2LevelWriter.MemoryMargin)
            {
                string why = $"{level.Name} has no memory left for the dragons and eggs' code ({added.Length - overlay.Length:N0} bytes, which every level carries once the game holds any): take something out of {level.Name}, or bring fewer kinds into it.";
                if (refused is null) throw new InvalidDataException(why);
                refused(level, why);
                continue;
            }
            result[level.OverlayEntry] = added;
        }
        return result;
    }

    /// <summary>A level's overlay (<paramref name="overlay"/>: as the other edits left it) with the program appended (put
    /// together for its address there) and its update's return (<paramref name="updateReturn"/>: the release overlay's jr ra,
    /// which other edits may have made a jump to the code they brought) sent through the editor's routine: keep the
    /// program's address for the Guidebook, run its pass over the level's own objects (<paramref name="levelObjects"/>:
    /// how many it places, checked against the list the pass is given), then do what that instruction did.</summary>
    public static byte[] AddToOverlay(byte[] overlay, uint updateReturn, IReadOnlyCollection<Spyro2ObjectivePlaced> placed, int levelObjects, bool rescueCamera = false, string? rescueCaption = null, int captionX = 256, bool voiced = false, bool hatchCamera = false, int? hatchNameX = null) =>
        AddToOverlayAt(overlay, updateReturn, placed, levelObjects, RoutineStart(overlay, null),
            placed.Any(p => p.Kind == Spyro2ObjectiveKind.Talisman), rescueCamera, rescueCaption, captionX, voiced, hatchCamera, hatchNameX);

    private static byte[] AddToOverlayAt(byte[] overlay, uint updateReturn, IReadOnlyCollection<Spyro2ObjectivePlaced> placed,
        int levelObjects, int at, bool talisman, bool rescueCamera, string? rescueCaption, int captionX, bool voiced, bool hatchCamera, int? hatchNameX,
        bool gameplayVoice = false, bool rescuePortrait = false, bool departureEffects = true, byte[]? counterArt = null,
        byte? localDeparture = null, bool hatchAudio = false, bool shortRescueCamera = false, uint demoHatchAddress = 0,
        bool actorSight = false, bool maskSparx = true, bool sceneTurn = false)
    {
        if (levelObjects is < 1 or > 0x7FFF) throw new InvalidDataException($"A level with {levelObjects} placed objects is not laid out as the game's.");
        uint Word(uint a) => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)(a - Spyro2Overlay.Base)));
        uint ret = Word(updateReturn);
        bool jump = ret >> 26 == 2;
        if (ret != 0x03E00008 && !jump) throw new InvalidDataException("A level's program does not end its update as the editor expects.");
        uint routine = Spyro2Overlay.Base + (uint)at, blob = routine + 4 * RoutineWords;
        var (words, labels) = Program([.. placed], blob, rescueCamera, rescueCaption, captionX, voiced, hatchCamera, hatchNameX,
            talisman, gameplayVoice, rescuePortrait, departureEffects, counterArt, localDeparture, hatchAudio, shortRescueCamera,
            demoHatchAddress, actorSight, maskSparx, sceneTurn);
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Routine");
        c.Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        c.La("t0", blob).LuiHi("t1", Pointer).LoLoad(0x2B, "t0", "t1", Pointer);
        c.Jal(labels["Pass"]).Li("a0", levelObjects);
        c.Lw("ra", 16, "sp").Addiu("sp", "sp", 24);
        if (jump) c.Word(ret); else c.Jr("ra");
        c.Nop();
        c.Address = routine;
        var code = c.Encode(new Dictionary<string, uint>());
        if (code.Length != RoutineWords) throw new InvalidOperationException($"The routine is {code.Length} words.");
        // Whole 2,048-byte sectors, as the release's overlays and Spyro2CodeBundle's are: the level's data is loaded
        // straight after the overlay's size, and one not a whole number of sectors garbled Glimmer's ground and far
        // pillars (seen in the emulator with the program alone in an otherwise untouched Glimmer).
        byte[] result = new byte[OverlayLength(overlay.Length, at + 4 * (code.Length + words.Length))];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < code.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * i), code[i]);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * (code.Length + i)), words[i]);
        GuidebookIcons.Install(result, Spyro2Overlay.Base, labels["GuideDraw"],
            at + 4 * (code.Length + words.Length), result.Length, third: false);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan((int)(updateReturn - Spyro2Overlay.Base)), J(routine));
        return result;
    }

    /// <summary>The objectives a level's overlay carries (none when the editor added none).</summary>
    public static IReadOnlyList<Spyro2ObjectivePlaced> Read(byte[] overlay, uint updateReturn)
    {
        if (overlay.Length < (int)(updateReturn - Spyro2Overlay.Base) + 4) return [];
        uint w = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)(updateReturn - Spyro2Overlay.Base)));
        if (w >> 26 != 2) return [];
        uint routine = (Spyro2Overlay.Base & 0xF0000000) | ((w & 0x03FFFFFF) << 2);
        int blob = (int)(routine - Spyro2Overlay.Base) + 4 * RoutineWords;
        if (blob < 4 * RoutineWords || blob + 4 > overlay.Length) return [];
        var (empty, labels) = Program([], Spyro2Overlay.Base + (uint)blob);
        // Only the editor's routine and program (a jump there may be other edits' code).
        if (BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(blob - 4 * RoutineWords)) != 0x27BDFFE8 || BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(blob)) != empty[0]) return [];
        int count = (int)((labels["Count"] - Spyro2Overlay.Base - (uint)blob) / 4);
        int at = ObjectiveOverlayTable.Find(overlay, Spyro2Overlay.Base, blob, empty.AsSpan(count, 6));
        if (at < 0) return [];
        List<Spyro2ObjectivePlaced> result = [];
        for (int k = 0; k <= MaxObjectives && at + 2 * k + 1 < overlay.Length; k++)
        {
            byte a = overlay[at + 2 * k], b = overlay[at + 2 * k + 1];
            if (a == 0xFF) break;
            result.Add(new(a & 0x3F, b, (a >> 6) switch { 1 => Spyro2ObjectiveKind.YotdEgg, 2 => Spyro2ObjectiveKind.Talisman, _ => Spyro2ObjectiveKind.Dragon }));
        }
        return result;
    }

    /// <summary>The code and table, put together to run at <paramref name="at"/>, and their labels.</summary>
    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(IReadOnlyList<Spyro2ObjectivePlaced> placed,
        uint at, bool rescueCamera = false, string? rescueCaption = null, int captionX = 256, bool voiced = false,
        bool hatchCamera = false, int? hatchNameX = null, bool? talisman = null, bool gameplayVoice = false,
        bool rescuePortrait = false, bool departureEffects = true, byte[]? counterArt = null, byte? localDeparture = null, bool hatchAudio = false,
        bool shortRescueCamera = false, uint demoHatchAddress = 0, bool actorSight = false, bool maskSparx = true,
        bool sceneTurn = false)
    {
        bool placeTalisman = talisman ?? placed.Any(p => p.Kind == Spyro2ObjectiveKind.Talisman);
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Pass");
        if (!rescueCamera) rescueCaption = null;
        voiced &= rescueCamera && rescueCaption != null;
        gameplayVoice |= rescuePortrait;
        bool demoHatch = demoHatchAddress != 0;
        bool frameHatch = hatchCamera || demoHatch;
        bool framesRescue = rescueCamera || gameplayVoice || shortRescueCamera;
        string rescueStart = shortRescueCamera ? "ShortRescueStart" :
            gameplayVoice ? "RescueVoiceStart" : rescueCaption == null ? "RescueCameraStart" : "RescueSceneStart";
        string rescueTick = shortRescueCamera ? "ShortRescueTick" : rescuePortrait ? "RescuePortraitTick" :
            gameplayVoice ? "RescueVoiceTick" : rescueCaption == null ? "RescueCameraTick" : "RescueSceneTick";
        // ---- Pass: the level's placed objects (their count is the word before them), only while the game is being played
        // (state 0): while a level loads, the object list's address still names the last level's, whose memory the new
        // level's ground is filling (a Load Game run hid a "dragon" made of ground bytes and garbled Glimmer's ground).
        c.Addiu("sp", "sp", -48).Sw("ra", 40, "sp").Sw("s0", 36, "sp").Sw("s1", 32, "sp").Sw("s2", 28, "sp");
        c.LuiHi("t0", GameState).LoLoad(0x23, "t0", "t0", GameState).Nop()
            .Bnez("t0", hatchAudio ? "PassHatchMixInterrupted" : frameHatch ? "PassNativeScene" : "PassAbandon").Nop();
        c.LuiHi("t0", Objects).LoLoad(0x23, "s0", "t0", Objects);           // s0 = objects
        c.Move("s1", "zero").Beqz("s0", "PassAbandon").Nop().Lw("s2", -4, "s0").Nop();
        // Only this level's own list (its count as written, a0): while a level loads, the address may still name memory the
        // new level is filling.
        c.Bne("s2", "a0", "PassAbandon").Nop();
        c.Label("PassLoop");
        c.Word(R(17, 18, 8, 0, 0x2A)).Beqz("t0", "PassOut").Lbu("t1", 0x48, "s0");                                      // slt t0, s1, s2
        c.Lhu("t3", 0x36, "s0").Andi("t4", "t1", 0x80).Bnez("t4", "PassNext").Li("t5", Spyro2Objectives.DragonClass);
        c.Beq("t3", "t5", "PassMine").Li("t5", Spyro2Objectives.EggClass);
        c.Beq("t3", "t5", "PassMine").Li("t5", Spyro2Objectives.TalismanClass);
        c.Bne("t3", "t5", "PassNext").Nop();
        c.B(placeTalisman ? "PassTalisman" : "PassNext").Nop();
        c.Label("PassMine");
        // Its collected bit (+0x50): t1 the word's address, t3 the word, t5 the bit. Collected already: gone.
        c.Lbu("t7", 0x50, "s0").LuiHi("t0", Level).LoLoad(0x23, "t0", "t0", Level).La("t1", Bits);
        c.Sll("t0", "t0", 5).Addu("t1", "t1", "t0").Word(R(0, 15, 10, 5, 2)).Sll("t2", "t2", 2).Addu("t1", "t1", "t2");  // srl t2, t7, 5
        c.Lw("t3", 0, "t1").Andi("t4", "t7", 31).Li("t5", 1).Word(R(12, 13, 13, 0, 4));                                  // sllv t5, t5, t4
        c.Word(R(11, 13, 14, 0, 0x24)).Beqz("t6", "PassAlive").Nop();                                         // and t6, t3, t5
        // A collected egg or dragon may still be in its presentation: Spyro turns to it in every variant of the scene
        // (SceneFacing). The call keeps its two words in every overlay so the Guidebook entry points stay in place.
        if (sceneTurn) c.Jal(SceneTurn).Move("a0", "s0"); else c.Nop().Nop();
        c.Lhu("t2", 0x36, "s0").Lbu("t0", 0x48, "s0").Li("t3", Spyro2Objectives.EggClass);
        string hatchStep = hatchNameX.HasValue ? "PassHatchWithName" : frameHatch ? "PassHatchAfterDialogue" : "PassHatch";
        c.Beq("t2", "t3", hatchStep)
            .Li("t1", DragonRescueAppearance.State + DragonRescueAppearance.AppearAt - 1);
        c.Bne("t0", "t1", "PassDragon").La("t1", ModelTable);
        c.Sll("t2", "t2", 2).Addu("t2", "t1", "t2").Lw("t0", 0, "t2").Li("t3", 0xFF);
        c.Beqz("t0", "PassRevealFallback").Nop().Lbu("a0", 4, "t0").Nop();
        c.Bne("a0", "t3", "PassRevealPlay").Nop();
        c.Label("PassRevealFallback").Lw("t0", 4, "t1").Nop().Beqz("t0", "PassRevealEffects").Nop();
        c.Lbu("a0", 4, "t0").Nop().Beq("a0", "t3", "PassRevealEffects").Nop();
        c.Label("PassRevealPlay").Move("a1", "zero").Jal(PlaySound).Move("a2", "zero");
        c.Label("PassRevealEffects");
        // Capture the gameplay view on the shatter frame, after Spyro's approach has settled.
        // The optional camera keeps the Guidebook entry points at the same offsets.
        if (framesRescue) c.Jal(rescueStart).Move("a0", "s0"); else c.Nop().Nop();
        c.Li("a0", SparkleKind).Li("a3", DragonRescueAppearance.BreakColour).Jal("PassScatterStars").Li("a1", SparkleCount);
        c.B("PassDragon").Nop();
        c.Label("PassDragon");
        DragonRescueAppearance.EmitAdvance(c, "PassScene", voiced || gameplayVoice ? "PassVoiceState" : "PassGone", "PassNext", Spyro);
        c.Label("PassHatch");
        EggHatchAppearance.EmitAdvance(c, ModelTable + 4 * Spyro2Objectives.EggClass,
            "PassNext", "PassGone", "PassHatchDeparted", "PassHatchSound");
        c.Label("PassHatchDeparted").Sw("zero", 0x54, "s0");
        c.Label("PassGone").Li("t6", 0xFD).B("PassNext").Sb("t6", 0x48, "s0");
        // The shell keeps its placed angle until the hatchling faces the player.
        c.Label("PassAlive");
        c.Jal("PassTouching").Nop().Beqz("v0", "PassNext").Nop();
        // Set the saved bit immediately. An active rescue remains visible for a short presentation.
        c.Word(R(11, 13, 11, 0, 0x25)).Sw("t3", 0, "t1");                                                                 // or t3, t3, t5
        DragonRescueAppearance.EmitStart(c, ModelTable, "PassHideOnPickup", Spyro2Objectives.EggClass);
        c.B("PassPickupEffects").Nop();
        c.Label("PassHideOnPickup").Li("t6", 0xFD).Sb("t6", 0x48, "s0");
        c.Label("PassPickupEffects");
        c.Lhu("t3", 0x36, "s0").Li("t5", Spyro2Objectives.EggClass).Bne("t3", "t5", "PassSparkle").Li("a3", DragonSparkleColour);
        c.Lbu("t1", 0x48, "s0").Li("t5", EggHatchAppearance.State);
        c.Beq("t1", "t5", "PassSound").Li("a3", EggSparkleColour);
        c.Label("PassSparkle").Li("a0", SparkleKind).Jal("PassScatterStars").Li("a1", SparkleCount);
        c.Label("PassSound");
        c.Lhu("t2", 0x36, "s0").Lbu("t0", 0x48, "s0").Li("t3", Spyro2Objectives.EggClass);
        c.Beq("t2", "t3", "PassEggSound").Li("t1", DragonRescueAppearance.State);
        c.Beq("t0", "t1", "PassNext").La("t1", ModelTable);
        c.B("PassGemSound").Nop();
        c.Label("PassEggSound").Li("t1", EggHatchAppearance.State)
            .Beq("t0", "t1", "PassStartEggSound").Nop();
        c.La("t1", ModelTable).Sll("t2", "t2", 2);
        c.Addu("t0", "t1", "t2").Lw("t0", 0, "t0").Li("t3", 0xFF);
        c.Beqz("t0", "PassGemSound").Nop().Lbu("a0", 4, "t0").Nop().Bne("a0", "t3", "PassPlaySound").Nop();
        c.Label("PassGemSound");
        c.Lw("t0", 4, "t1").Li("t3", 0xFF);
        c.Beqz("t0", "PassNext").Nop().Lbu("a0", 4, "t0").Nop().Beq("a0", "t3", "PassNext").Nop();
        c.Label("PassPlaySound");
        c.Move("a1", "s0").Jal(PlaySound).Move("a2", "zero");
        c.Label("PassNext");
        c.Addiu("s0", "s0", 0x58).B("PassLoop").Addiu("s1", "s1", 1);
        c.Label("PassOut");
        if (hatchNameX.HasValue) c.Jal("PassDrawHatchName").Li("a0", 1);
        else if (demoHatch) c.Jal("PassTickDemoHatch").Li("a0", 1);
        else if (framesRescue || hatchCamera) c.Jal(rescueTick).Li("a0", 1);
        else c.Nop().Nop();
        c.B(hatchAudio ? "PassHatchMixPlaying" : "PassReturn").Nop();
        c.Label("PassAbandon");
        if (demoHatch) c.Jal("PassTickDemoHatch").Move("a0", "zero");
        else if (framesRescue || hatchCamera)
            c.Jal(hatchCamera ? "HatchCameraInterrupt" : rescueTick).Move("a0", "zero");
        else c.Nop().Nop();
        c.Label("PassReturn");
        c.Lw("ra", 40, "sp").Lw("s0", 36, "sp").Lw("s1", 32, "sp").Lw("s2", 28, "sp").Jr("ra").Addiu("sp", "sp", 48);

        EmitEggSound(c);
        c.Label("PassEggShellStar").Lw("t0", 0x14, "s0").Sw("ra", 20, "sp").Sw("t0", 24, "sp");
        c.Addiu("t0", "t0", EggHatchAppearance.ShellStarLift).Li("a0", 1).Li("a1", EggHatchAppearance.ShellStarKind);
        c.Li("a3", EggHatchAppearance.ShellStarPalette).Jal("PassScatterStars").Sw("t0", 0x14, "s0");
        c.Lw("ra", 20, "sp").Lw("t0", 24, "sp").Jr("ra").Sw("t0", 0x14, "s0");
        c.Label("PassScatterStars").LuiHi("t0", ParticleGlobal).LoLoad(0x23, "t9", "t0", ParticleGlobal).Move("a2", "s0");
        c.Beqz("t9", "PassHatchSilent").Nop().Jr("t9").Nop();

        // The egg, dragon and talisman use the same pickup bounds. Preserve the caller's saved-bit and talisman pointers.
        c.Label("PassTouching").La("t0", Spyro).Lw("t6", 0, "t0");
        for (int axis = 0; axis < 3; axis++)
        {
            int low = axis < 2 ? TouchHalf : TouchBelow;
            int span = axis < 2 ? 2 * TouchHalf : TouchBelow + TouchAbove;
            c.Lw("t7", 0x0C + 4 * axis, "s0").Nop().Subu("t6", "t6", "t7").Addiu("t6", "t6", low);
            if (axis < 2)
                c.Sltiu("t6", "t6", span).Beqz("t6", "PassOutside").Lw("t6", 4 * (axis + 1), "t0");
            else
                c.Jr("ra").Sltiu("v0", "t6", span);
        }
        c.Label("PassOutside").Jr("ra").Move("v0", "zero");

        // ---- Count(a0 level or -1 for every level, a1 kind) -> v0 found, v1 placed. Leaf: t0-t7.
        c.Label("Count");
        c.La("t0", "Table").Move("v0", "zero").Move("v1", "zero");
        c.Label("CountLoop");
        c.Lbu("t1", 0, "t0").Lbu("t2", 1, "t0").Li("t3", 0xFF).Beq("t1", "t3", "CountDone").Andi("t4", "t1", 0x3F);
        c.Word(R(0, 9, 13, 6, 2)).Bne("t5", "a1", "CountNext").Nop();                                                    // srl t5, t1, 6
        c.Word(R(4, 0, 14, 0, 0x2A)).Bnez("t6", "CountAny").Nop();                                                       // slt t6, a0, zero
        c.Bne("t4", "a0", "CountNext").Nop();
        c.Label("CountAny");
        c.Addiu("v1", "v1", 1).Sll("t6", "t4", 5).La("t7", Bits).Addu("t6", "t6", "t7");
        c.Word(R(0, 10, 15, 5, 2)).Sll("t7", "t7", 2).Addu("t6", "t6", "t7").Lw("t6", 0, "t6").Andi("t7", "t2", 31);   // srl t7, t2, 5
        c.Srlv("t6", "t6", "t7").Andi("t6", "t6", 1).Addu("v0", "v0", "t6");
        c.Label("CountNext");
        c.B("CountLoop").Addiu("t0", "t0", 2);
        c.Label("CountDone");
        c.Jr("ra").Nop();

        // ---- LeftSide(a0 level) -> v0 1 when the level page's right half has no free row for the lines: a speedway (its
        // right half is laid out lower, kind % 10 = 5) or a level with four orbs.
        c.Label("LeftSide");
        c.La("t0", LevelKinds).Addu("t0", "t0", "a0").Lbu("t1", 0, "t0").Li("t2", 10).Nop();
        c.Word(R(9, 10, 0, 0, 0x1B)).Mfhi("t1");                                                                         // divu t1, t2
        c.La("t0", OrbCounts).Addu("t0", "t0", "a0").Lbu("t3", 0, "t0").Li("v0", 1);
        c.Addiu("t1", "t1", -5).Beqz("t1", "LeftSideOut").Sltiu("t3", "t3", 4).Word(R(11, 0, 2, 0, 0x27));               // nor v0, t3, zero
        c.Andi("v0", "v0", 1);
        c.Label("LeftSideOut");
        c.Jr("ra").Nop();

        // ---- Percent(a0 level) -> v0: the game's own formula (0x8003CCB4, whose place the trampolines took): gems found
        // x 100 / the level's total (its hundreds byte x 100), an orb 200 each, the talisman 500 where it counts; the
        // objectives 200 each as an orb; at least 1 once anything is found.
        c.Label("Percent");
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp");
        c.Move("s0", "a0").Jal("Count").Move("a1", "zero").Move("s1", "v0").Move("s2", "v1");
        c.Move("a0", "s0").Jal("Count").Li("a1", 1).Addu("s1", "s1", "v0").Addu("s2", "s2", "v1");
        c.Sll("t0", "s0", 2).LuiHi("t1", LevelGems).Addu("t1", "t1", "t0").LoLoad(0x23, "a1", "t1", LevelGems);              // a1 = found
        c.LuiHi("t1", GemHundreds).Addu("t1", "t1", "s0").LoLoad(0x24, "t2", "t1", GemHundreds).Li("t3", 100).Nop();
        c.Word(R(10, 11, 0, 0, 0x18)).Mflo("t4").Nop().Nop();                                                             // t4 = total
        c.LuiHi("t1", OrbCounts).Addu("t1", "t1", "s0").LoLoad(0x24, "t5", "t1", OrbCounts);
        c.LuiHi("t1", OrbBits).Addu("t1", "t1", "s0").LoLoad(0x24, "t6", "t1", OrbBits).Move("t7", "zero");
        c.Label("PercentOrb");
        c.Word(R(15, 13, 24, 0, 0x2A)).Beqz("t8", "PercentOrbsDone").Nop();                                               // slt t8, t7, t5
        c.Srlv("t9", "t6", "t7").Andi("t9", "t9", 1).Beqz("t9", "PercentOrbNext").Nop().Addiu("a1", "a1", 200);
        c.Label("PercentOrbNext");
        c.B("PercentOrb").Addiu("t7", "t7", 1);
        c.Label("PercentOrbsDone");
        c.Li("t3", 200).Word(R(13, 11, 0, 0, 0x18)).Mflo("t8").Nop().Nop().Addu("t4", "t4", "t8");                       // mult t5, 200
        c.LuiHi("t1", LevelKinds).Addu("t1", "t1", "s0").LoLoad(0x24, "t2", "t1", LevelKinds).Li("t3", 10).Nop();
        c.Word(R(10, 11, 0, 0, 0x1B)).Mfhi("t2").Nop().Nop();                                                             // t2 = kind % 10
        c.Addiu("t5", "t2", -1).Sltiu("t5", "t5", 4).Beqz("t5", "PercentBoss").Nop();
        c.Slti("t5", "s0", 21).Bnez("t5", "PercentTalisman").Nop();
        c.Label("PercentBoss");
        c.Li("t5", 6).Bne("t2", "t5", "PercentOurs").Nop();
        c.Label("PercentTalisman");
        c.LuiHi("t1", Talismans).Addu("t1", "t1", "s0").LoLoad(0x24, "t2", "t1", Talismans).Addiu("t4", "t4", 500);
        c.Beqz("t2", "PercentOurs").Nop().Addiu("a1", "a1", 500);
        c.Label("PercentOurs");
        c.Li("t3", 200).Word(R(17, 11, 0, 0, 0x18)).Mflo("t8").Nop().Nop().Addu("a1", "a1", "t8");                      // mult s1, 200
        c.Word(R(18, 11, 0, 0, 0x18)).Mflo("t8").Nop().Nop().Addu("t4", "t4", "t8");                                      // mult s2, 200
        c.Move("v0", "zero").Beqz("t4", "PercentOut").Nop();
        c.Li("t3", 100).Word(R(5, 11, 0, 0, 0x18)).Mflo("t8").Nop().Nop();                                                 // mult a1, 100
        c.Word(R(24, 12, 0, 0, 0x1A)).Mflo("v0").Nop().Nop();                                                             // div t8, t4
        c.Bnez("v0", "PercentOut").Nop().Beqz("a1", "PercentOut").Nop().Li("v0", 1);
        c.Label("PercentOut");
        c.Lw("ra", 32, "sp").Lw("s0", 28, "sp").Lw("s1", 24, "sp").Lw("s2", 20, "sp").Jr("ra").Addiu("sp", "sp", 40);

        // ---- Append a string: a0 cursor, a1 text -> v0 cursor. Leaf.
        c.Label("AppendText");
        c.Lbu("t0", 0, "a1").Nop().Beqz("t0", "AppendTextDone").Nop();
        c.Sb("t0", 0, "a0").Addiu("a0", "a0", 1).B("AppendText").Addiu("a1", "a1", 1);
        c.Label("AppendTextDone");
        c.Jr("ra").Move("v0", "a0");
        // ---- Append a number below 1000: a0 cursor, a1 n -> v0 cursor. Leaf.
        c.Label("AppendNumber");
        c.Move("v0", "a0").Li("t0", 100).Li("t1", 10);
        c.Word(R(5, 8, 0, 0, 0x1B)).Mflo("t3").Mfhi("t4").Nop().Nop();                                                    // divu a1, 100
        c.Word(R(12, 9, 0, 0, 0x1B)).Mflo("t5").Mfhi("t6");                                                               // divu t4, 10
        c.Sltiu("t2", "a1", 100).Bnez("t2", "NumberTens").Addiu("t3", "t3", 48).Sb("t3", 0, "v0").Addiu("v0", "v0", 1);
        c.Label("NumberTens");
        c.Sltiu("t2", "a1", 10).Bnez("t2", "NumberUnits").Addiu("t5", "t5", 48).Sb("t5", 0, "v0").Addiu("v0", "v0", 1);
        c.Label("NumberUnits");
        c.Addiu("t6", "t6", 48).Sb("t6", 0, "v0").Jr("ra").Addiu("v0", "v0", 1);

        // ---- Row(a0 level or -1, a1 kinds: 1 dragons, 2 eggs, 3 both) -> v0 length of "Dragons f/p  Eggs f/p" in Text
        // (of the kinds asked for, those present only).
        c.Label("Row");
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp").Sw("s3", 16, "sp").Sw("s4", 36, "sp");
        c.Move("s0", "a0").Move("s4", "a1").La("s1", "Text");
        foreach (var (kind, name) in new[] { (0, "Dragons"), (1, "Eggs") })
        {
            string skip = $"RowSkip{kind}";
            c.Andi("t0", "s4", 1 << kind).Beqz("t0", skip).Nop();
            c.Move("a0", "s0").Jal("Count").Li("a1", kind).Move("s2", "v0").Beqz("v1", skip).Move("s3", "v1");
            if (kind > 0)
            {
                c.La("t0", "Text").Beq("s1", "t0", $"RowFirst{kind}").Nop();
                c.La("a1", "Gap").Move("a0", "s1").Jal("AppendText").Nop().Move("s1", "v0");
                c.Label($"RowFirst{kind}");
            }
            c.La("a1", name).Move("a0", "s1").Jal("AppendText").Nop().Move("s1", "v0");
            c.Move("a0", "s1").Jal("AppendNumber").Move("a1", "s2").Li("t0", '/').Sb("t0", 0, "v0").Addiu("s1", "v0", 1);
            c.Move("a0", "s1").Jal("AppendNumber").Move("a1", "s3").Move("s1", "v0");
            c.Label(skip);
        }
        c.Sb("zero", 0, "s1").La("t0", "Text").Subu("v0", "s1", "t0");
        c.Lw("ra", 32, "sp").Lw("s0", 28, "sp").Lw("s1", 24, "sp").Lw("s2", 20, "sp").Lw("s3", 16, "sp").Lw("s4", 36, "sp").Jr("ra").Addiu("sp", "sp", 40);

        // ---- Draw(a0 x, a1 y): Text with the Guidebook's small font (0x8004A59C: text, x, y, colour, wide spaces 0).
        c.Label("Draw");
        c.Addiu("sp", "sp", -32).Sw("ra", 24, "sp").Sw("zero", 16, "sp");
        c.Move("a2", "a1").Move("a1", "a0").La("a0", "Text").Label("GuideDraw").Jal(DrawText).Li("a3", TextColour);
        c.Lw("ra", 24, "sp").Nop().Jr("ra").Addiu("sp", "sp", 32);

        // ---- Lines(a0 level or -1, a1 x, a2 y, a3 the most characters on one line): the row at (x, y) when it fits on one
        // line, else the dragons' line LineStep above y and the eggs' at y.
        c.Label("Lines");
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp").Sw("s3", 16, "sp");
        c.Move("s0", "a0").Move("s1", "a1").Move("s2", "a2").Move("s3", "a3");
        c.Move("a0", "s0").Jal("Row").Li("a1", 3).Beqz("v0", "LinesOut").Nop();
        c.Word(R(19, 2, 8, 0, 0x2A)).Bnez("t0", "LinesTwo").Nop();                                                         // slt t0, s3, v0
        c.Move("a0", "s1").Jal("Draw").Move("a1", "s2").B("LinesOut").Nop();
        c.Label("LinesTwo");
        c.Move("a0", "s0").Jal("Row").Li("a1", 1).Beqz("v0", "LinesEggs").Nop();
        c.Move("a0", "s1").Jal("Draw").Addiu("a1", "s2", -LineStep);
        c.Label("LinesEggs");
        c.Move("a0", "s0").Jal("Row").Li("a1", 2).Beqz("v0", "LinesOut").Nop();
        c.Move("a0", "s1").Jal("Draw").Move("a1", "s2");
        c.Label("LinesOut");
        c.Lw("ra", 32, "sp").Lw("s0", 28, "sp").Lw("s1", 24, "sp").Lw("s2", 20, "sp").Lw("s3", 16, "sp").Jr("ra").Addiu("sp", "sp", 40);

        // ---- RightRow: the level page's right half ended (its jr ra); its two lines (the kinds apart: the page is narrow)
        // in the row after the orbs, when there is one.
        c.Label("RightRow");
        c.Addiu("sp", "sp", -32).Sw("ra", 24, "sp").Sw("s0", 20, "sp");
        c.LuiHi("t0", GuideLevel).LoLoad(0x23, "s0", "t0", GuideLevel).Nop();
        c.Jal("LeftSide").Move("a0", "s0").Bnez("v0", "RightOut").Nop();
        c.La("t1", OrbCounts).Addu("t1", "t1", "s0").Lbu("t2", 0, "t1").Li("t3", RightStep).Nop();
        c.Word(R(10, 11, 0, 0, 0x18)).Mflo("a2").Addiu("a2", "a2", RightY0);                                             // mult t2, 34
        c.Move("a0", "s0").Li("a1", RightX).Jal("Lines").Move("a3", "zero");
        c.Label("RightOut");
        c.Lw("ra", 24, "sp").Lw("s0", 20, "sp").Jr("ra").Addiu("sp", "sp", 32);

        // ---- LeftRow: the level page's left half ended; when its right half has no free row, the line goes at the foot of
        // the left half, above "Return".
        c.Label("LeftRow");
        c.Addiu("sp", "sp", -32).Sw("ra", 24, "sp").Sw("s0", 20, "sp");
        c.LuiHi("t0", GuideLevel).LoLoad(0x23, "s0", "t0", GuideLevel).Nop();
        c.Jal("LeftSide").Move("a0", "s0").Beqz("v0", "LeftOut").Nop();
        c.Move("a0", "s0").Li("a1", LeftX).Li("a2", LeftY).Jal("Lines").Li("a3", 99);
        c.Label("LeftOut");
        c.Lw("ra", 24, "sp").Lw("s0", 20, "sp").Jr("ra").Addiu("sp", "sp", 32);

        // ---- WorldRow: replaces the world page's "Return" element call (a0-a3 as given); the whole game's row above "Select"
        // (two lines when it is long).
        c.Label("WorldRow");
        c.Addiu("sp", "sp", -32).Sw("ra", 24, "sp").Sw("s0", 20, "sp").Move("s0", "a1");
        c.Jal(DrawElement).Nop();
        c.Li("a0", -1).Li("a1", WorldX).Addiu("a2", "s0", -WorldAbove).Jal("Lines").Li("a3", WorldOneLine);
        c.Lw("ra", 24, "sp").Lw("s0", 20, "sp").Jr("ra").Addiu("sp", "sp", 32);

        // ---- Complete: jumped to where the game starts the level's "Complete!" banner (a0 the level, a1 the banner's timer,
        // v0 1): it starts only when the level's dragons and eggs are all found too; then on where the game goes on.
        c.Label("Complete");
        c.Addiu("sp", "sp", -32).Sw("ra", 24, "sp").Sw("s0", 20, "sp").Sw("a1", 16, "sp").Move("s0", "a0");
        c.Jal("Count").Move("a1", "zero").Bne("v0", "v1", "CompleteOut").Nop();
        c.Move("a0", "s0").Jal("Count").Li("a1", 1).Bne("v0", "v1", "CompleteOut").Nop();
        c.Lw("a1", 16, "sp").Li("v0", 1).Sw("v0", 0, "a1");
        c.LuiHi("t0", CompleteWordA).LoLoad(0x2B, "zero", "t0", CompleteWordA).LoLoad(0x2B, "zero", "t0", CompleteWordB);
        c.Label("CompleteOut");
        c.Lw("ra", 24, "sp").Lw("s0", 20, "sp").Addiu("sp", "sp", 32).J(CompleteAfter).Nop();

        // ---- Data: words, so the table's address depends only on the code.
        var d = asm.Data("Data");
        d.Label("Dragons").Bytes(Encoding.ASCII.GetBytes("Dragons \0\0\0\0"));
        d.Label("Eggs").Bytes(Encoding.ASCII.GetBytes("Eggs \0\0\0"));
        d.Label("Gap").Bytes(Encoding.ASCII.GetBytes("  \0\0"));
        d.Label("Text").Bytes(new byte[32]);
        byte[] table = new byte[2 * (MaxObjectives + 1)];
        Array.Fill(table, (byte)0xFF);
        for (int i = 0; i < placed.Count; i++)
        {
            table[2 * i] = (byte)(placed[i].Level | placed[i].Kind switch { Spyro2ObjectiveKind.YotdEgg => 0x40, Spyro2ObjectiveKind.Talisman => 0x80, _ => 0 });
            table[2 * i + 1] = (byte)placed[i].Bit;
        }
        // Only the used part (and its end mark) is written; the rest of the room stays zero.
        d.Label("Table").Bytes(table.AsSpan(0, 2 * placed.Count + 2));

        if (rescueCamera || hatchCamera)
        {
            var camera = asm.Code("RescueCameraCode");
            Spyro2RescueCamera.Emit(camera, asm.Data("RescueCameraStorage"), rescueCaption, captionX, voiced, hatchCamera, departureEffects,
                counterArt, localDeparture, actorSight, maskSparx);
            if (hatchCamera)
            {
                camera.Label("PassStartHatchCamera").Jal("HatchCameraStart").Move("a0", "s0").J("PassNext").Nop();
                camera.Label("PassHatchAfterDialogue").Jal("HatchCameraResume").Move("a0", "s0").J("PassHatch").Nop();
                camera.Label("PassNativeScene").Li("t1", DialogueState).Bne("t0", "t1", "PassAbandon").Nop();
                camera.Label("PassNativeDialogue").Jal("HatchCameraInterrupt").Li("a0", 1).J("PassReturn").Nop();
                FixedDragonRescueCamera.EmitHatchInterruption(camera, rescueTick);
            }
        }
        if (gameplayVoice)
            Spyro2RescueCamera.EmitVoice(asm.Code("RescueVoiceCode"), asm.Data("RescueVoiceStorage"), cinematicControls: false,
                localDeparture);
        if (rescuePortrait)
            Spyro2RescuePortrait.Emit(asm.Code("RescuePortraitCode"), asm.Data("RescuePortraitStorage"), maskSparx);
        if (shortRescueCamera)
            Spyro2ShortRescueCamera.Emit(asm.Code("ShortRescueCode"), asm.Data("ShortRescueStorage"));
        if (demoHatch)
            Spyro2DemoHatchCamera.EmitOverlayHooks(asm.Code("DemoHatchHooks"), demoHatchAddress, framesRescue ? rescueTick : null);
        if (hatchNameX is int nameX)
        {
            // Out-of-line so the Guidebook trampolines keep their shared offsets across all level overlays.
            var nameCode = asm.Code("HatchCaptionCode");
            nameCode.Label("PassHatchWithName");
            if (hatchCamera) nameCode.Jal("HatchCameraResume").Move("a0", "s0");
            if (EggHatchAppearance.UsesLongClock)
                EggHatchAppearance.ReadLongClock(nameCode, "s0", "t0", "t1", "PassNameAdvance");
            else
                nameCode.Lbu("t0", 0x48, "s0").Nop().Addiu("t0", "t0", -EggHatchAppearance.State);
            nameCode.Sltiu("t0", "t0", EggHatchAppearance.MaxPhaseTicks).Beqz("t0", "PassNameAdvance").La("t1", Spyro);
            for (int axis = 0; axis < 3; axis++)
            {
                const int sceneRadius = 1800;
                nameCode.Lw("t0", 4 * axis, "t1").Lw("t2", 0x0C + 4 * axis, "s0").Nop().Subu("t0", "t0", "t2");
                nameCode.Addiu("t0", "t0", sceneRadius).Sltiu("t0", "t0", 2 * sceneRadius + 1).Beqz("t0", "PassNameAdvance").Nop();
            }
            nameCode.La("t0", "HatchCaptionState").Sw("s0", 0, "t0");
            nameCode.Label("PassNameAdvance").J("PassHatch").Nop();

            nameCode.Label("PassDrawHatchName").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
            if (framesRescue || hatchCamera) nameCode.Jal(rescueTick).Nop();
            nameCode.La("t1", "HatchCaptionState").Lw("t2", 0, "t1").Nop().Beqz("t2", "PassNameDone").Sw("zero", 0, "t1");
            nameCode.Lbu("t0", 0x48, "t2").Nop().Sltiu("t0", "t0", 0x80).Beqz("t0", "PassNameDone").Nop();
            if (rescueCaption != null)
                nameCode.La("t0", "RescueCaptionState").Lw("t0", 0, "t0").Nop().Bnez("t0", "PassNameDone").Nop();
            nameCode.Jal("HatchCaption").Move("a0", "t2");
            nameCode.Label("PassNameDone").Lw("ra", 16, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);

            Spyro2RescueCamera.EmitHatchlingName(nameCode, asm.Data("HatchCaptionStorage"), nameX);
        }
        // The level holds a dragon or an egg: Spyro turns to it once he stands still, and a dragon to him.
        if (sceneTurn)
            SceneFacing.EmitTurn(asm.Code("SceneTurnCode"), SceneFacing.Spyro2, SceneTurn, "HatchCollectorYaw",
                Spyro2Objectives.DragonClass, DragonRescueAppearance.State + DragonRescueAppearance.AppearAt);
        // Keep the Guidebook entry points at their common offsets across overlays.
        var hatchFacing = asm.Code("HatchCollectorYaw");
        foreach (uint word in EggHatchAppearance.CollectorYaw(Spyro, Spyro2RescueCamera.WorldAngle)) hatchFacing.Word(word);
        // Clear the incoming slide once when an animated shell is collected. This also
        // leaves room for the hatchling when the level has to keep its gameplay camera.
        hatchFacing.Label("PassHatchSettle").LuiHi("t0", ForwardSpeedTarget)
            .LoLoad(0x2B, "zero", "t0", ForwardSpeedTarget)
            .J(frameHatch ? "PassStartHatchCamera" : "PassNext").LoLoad(0x2B, "zero", "t0", ForwardSpeed);

        if (placeTalisman) EmitTalisman(asm.Code("TalismanPickup"));
        if (hatchAudio) Spyro2HatchAudio.Emit(asm.Code("HatchAudio"), frameHatch);

        uint next = at;
        foreach (var block in asm.Blocks)
        {
            block.Address = next;
            next += (uint)block.Length;
        }
        Dictionary<string, uint> labels = [];
        foreach (var b in asm.Blocks)
        {
            labels.Add(b.Name, b.Address);
            foreach (var (name, index) in b.Labels) labels.Add(name, b.Address + 4 * (uint)index);
        }
        uint[] words = asm.Blocks.SelectMany(b => b.Encode(labels)).ToArray();
        return (words, labels);
    }

    private static void EmitEggSound(NativeCaveAssembler.Block c)
    {
        const uint eggModel = ModelTable + 4 * Spyro2Objectives.EggClass;
        const int humField = 4 + ObjectiveCollectibles.EggHumSlot;
        const int hatchVoice = 4;

        c.Label("PassStartEggSound").Li("a0", ObjectiveCollectibles.EggHumSlot).Jal("PassHatchLookup").Li("a2", hatchVoice);
        c.J("PassHatchSettle").Nop();

        // The crack replaces the collection hum. Both cues use the original positional voice mode.
        c.Label("PassHatchSound").Move("a2", "zero");
        c.Label("PassHatchLookup").LuiHi("t0", eggModel).LoLoad(0x23, "t0", "t0", eggModel).Li("t1", 0xFF);
        c.Beqz("t0", "PassHatchSilent").Addu("t3", "t0", "a0").Lbu("t8", 4, "t3");
        c.Bnez("a0", "PassHatchPlay").Lbu("t2", humField, "t0");
        // The scan and the native stop routine preserve t1, t7, t8 and a2.
        c.Move("t7", "ra").Beq("t2", "t1", "PassHatchPlay").Li("a2", hatchVoice);
        c.Jal("PassStopEggHum").Move("a0", "zero").Move("ra", "t7");
        c.Label("PassHatchPlay").Beq("t8", "t1", "PassHatchSilent").Move("a0", "t8").J(PlaySound).Move("a1", "s0");
        // Match the sound and emitting actor. The mixer can steal and reuse voice numbers while the shell rocks.
        const uint voices = Spyro2HatchAudio.Voices;
        c.Label("PassStopEggHum").LuiHi("t0", voices);
        c.Label("PassFindEggHum").LoLoad(0x24, "t3", "t0", voices).LoLoad(0x24, "t4", "t0", voices + 1);
        c.Addiu("t3", "t3", -1).Sltiu("t3", "t3", 2)
            .Beqz("t3", "PassNextVoice").LoLoad(0x23, "t5", "t0", voices + Spyro2HatchAudio.VoiceSource);
        c.Bne("t4", "t2", "PassNextVoice").Xor("t5", "t5", "s0").Bnez("t5", "PassNextVoice").Nop();
        c.J(StopSound).Nop();
        c.Label("PassNextVoice").Addiu("a0", "a0", 1).Sltiu("t3", "a0", Spyro2HatchAudio.VoiceCount);
        c.Bnez("t3", "PassFindEggHum").Addiu("t0", "t0", Spyro2HatchAudio.VoiceBytes);
        c.Label("PassHatchSilent").Jr("ra").Nop();
    }

    /// <summary>An R-type instruction (rs, rt, rd, shift, function).</summary>
    private static uint R(int rs, int rt, int rd, int sh, int fn) => ((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | ((uint)sh << 6) | (uint)fn;
    private static void EmitTalisman(NativeCaveAssembler.Block c)
    {
        // A placed talisman: gone when the level's talisman is had (its byte, 0x8006B264 + level); it turns; touched, the
        // game's own award is written (0x80017040: the byte, the count, "got this visit"), with "the task is done" (so
        // the level's talkers say their thanks), the sparkles and the reward's jingle.
        c.Label("PassTalisman");
        c.LuiHi("t0", Level).LoLoad(0x23, "t0", "t0", Level).La("t1", Talismans).Addu("t1", "t1", "t0").Lbu("t2", 0, "t1").Nop();
        c.Beqz("t2", "PassTalismanAlive").Li("t6", 0xFD).B("PassNext").Sb("t6", 0x48, "s0");
        c.Label("PassTalismanAlive");
        c.Lbu("t6", 0x46, "s0").Nop().Addiu("t6", "t6", TalismanTurn).Sb("t6", 0x46, "s0");
        // It twinkles: a few of the reward's sparkles every TwinkleFrames frames (the turn's low bits come round).
        c.Andi("t7", "t6", TwinkleMask).Bnez("t7", "PassTalismanTouch").Nop();
        c.Li("a0", SparkleKind).Li("a1", TwinkleCount).Jal("PassScatterStars").Li("a3", TalismanSparkleColour);
        c.LuiHi("t0", Level).LoLoad(0x23, "t0", "t0", Level).La("t1", Talismans).Addu("t1", "t1", "t0");
        c.Label("PassTalismanTouch");
        c.Jal("PassTouching").Nop().Beqz("v0", "PassNext").Nop();
        c.Li("t6", 1).Sb("t6", 0, "t1");
        c.LuiHi("t0", TalismanCount).LoLoad(0x23, "t2", "t0", TalismanCount).Nop().Addiu("t2", "t2", 1).LoLoad(0x2B, "t2", "t0", TalismanCount);
        c.LuiHi("t0", TalismanThisVisit).LoLoad(0x28, "t6", "t0", TalismanThisVisit);
        c.LuiHi("t0", TalismanTaskDone).LoLoad(0x28, "t6", "t0", TalismanTaskDone);
        c.Li("t6", 0xFD).Sb("t6", 0x48, "s0");
        c.Li("a0", SparkleKind).Li("a1", SparkleCount).Jal("PassScatterStars").Li("a3", TalismanSparkleColour);
        c.LuiHi("t0", CommonSounds).LoLoad(0x23, "t0", "t0", CommonSounds).Nop();
        c.Beqz("t0", "PassNext").Nop().Lbu("a0", RewardSound, "t0").Move("a1", "zero");
        c.Jal(PlaySound).Li("a2", RewardSoundVolume);
        c.B("PassNext").Nop();
    }
}

/// <summary>Assembler shorthands the objectives' program uses.</summary>
internal static class Spyro2ObjectiveAsm
{
}
