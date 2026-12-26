using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The other games' objectives that can be collected in Spyro: Year of the Dragon.</summary>
public enum YotdObjectiveKind
{
    /// <summary>Spyro the Dragon's crystal dragon: Spyro touches the statue to free it.</summary>
    Dragon,
    /// <summary>Spyro 2: Ripto's Rage!'s orb: collected on touch.</summary>
    Orb,
}

/// <summary>One objective as a built game holds it: its level (0-36), its collected bit there (<see cref="Bit"/>, 0-255, of
/// the level's 256 saved bits at 0x80071B90 + 32 x level) and its kind.</summary>
public sealed record YotdObjectivePlaced(int Level, int Bit, YotdObjectiveKind Kind);

/// <summary>The editor's code for <see cref="YearOfTheDragonObjectives"/> (Year of the Dragon, USA Rev 1), written only when
/// the game holds at least one dragon or orb (else every file is the release's). Measured on the game:
/// <list type="bullet">
/// <item><b>Where it lives.</b> Every level's code overlay (loaded at 0x800743B0, the whole WAD entry) carries the program at
/// its end, in whole 2,048-byte sectors added after the release's last one (<see cref="AddToOverlay"/>): past the overlay's
/// end word, so the game's unscrambling (0x8002CF50: from +0x1000 to that word) leaves it as written, and far past the start
/// the game checks against changed code (0x80074A2C-0x8007B874). The level's data loads after the grown overlay.</item>
/// <item><b>Collecting.</b> A dragon's or orb's class (one the level does not use) has the program's update in the overlay's
/// class table (the executable calls table[class] with the object for every active one, 0x80030450): when the object's
/// collected bit (its record's +0x50) is set it is put away (0x80055BA8, as a collected gem); an orb turns; when Spyro
/// (0x80070408) touches it its bit is set, it bursts into the sparkles a collected gem makes (the overlay's particle
/// function, its header word 5: kind 4, 12 of them), plays the gem's sound (0x8003BB74) and is gone. The bits are the ones
/// the game keeps for its gems (256 a level), saved with the game.</item>
/// <item><b>The Atlas.</b> The pause menu's Atlas is WAD entry 178: the game copies its code over the first 0x6F3C bytes of
/// the level's overlay while it is open (and puts them back after), so the program at the overlay's end stays where it is.
/// The Atlas's own code is patched in eight places to reach it through small trampolines put in the Atlas file's unused
/// header (0x80074400, before the checked start): they find the program from the level's overlay size in the game's WAD
/// table (0x8006DCCC + 16 x level) and its first word (<see cref="Magic"/>), and do what the game did when there is none.
/// The four calls of the level percentage (0x80038B68) count each dragon and orb as an egg (the game's own formula:
/// 100 x (gems + 100 x eggs) / (gem total + 100 x egg total)); the contents page's whole-game percentage does the same
/// (0x80077518); the contents page's "% complete" (0x800775EC) and a level page's (0x8007790C) are followed by the
/// dragons' and orbs' row (the whole game's, the level's): a picture and "found/placed" for each kind present. While the
/// game shows its epilogue hint under "% complete", the whole game's row stands on the left-hand page instead, under "Total"
/// (0x80076BE4).</item>
/// <item><b>Table.</b> Two bytes an objective (level | kind &lt;&lt; 6, its bit), ended by 0xFF 0xFF.</item>
/// </list></summary>
public static class YearOfTheDragonObjectiveCode
{
    public const uint OverlayBase = 0x800743B0;
    public const int AtlasEntry = 178, Sector = 2048;
    /// <summary>The program's first word ("OBJ1").</summary>
    public const uint Magic = 0x314A424F;
    private const uint PackedMagic = 0x324A424F; // OBJ2: table in the stock overlay's final sector
    public const int MaxObjectives = 400;

    // Game addresses (USA Rev 1).
    public const uint LevelIndex = 0x8006C66C, Bits = 0x80071B90, Spyro = 0x80070408, ParticleHook = 0x800743C4, ModelTable = 0x8006EF0C,
        PlaySound = 0x8003BB74, PutAway = 0x80055BA8, GemHundreds = 0x80067034, EggTotals = 0x8006705C, WadSizes = 0x8006DCCC;
    // The Atlas (WAD entry 178, loaded at OverlayBase).
    // Same planar distance routine as Spyro 2. Keeping it native also saves overlay space for the Atlas table.
    internal const uint PlanarDistance = 0x8004F358;
    internal const uint PlayModelSound = 0x8003BAE0;
    public const uint GamePercent = 0x80038B68, DrawText = 0x80076320, TextWidth = 0x80076540, Sprintf = 0x80059814;
    public static readonly uint[] PercentCalls = [0x80076FCC, 0x800770B4, 0x800771B4, 0x800778C8];
    public const uint ContentsSums = 0x80077518, ContentsComplete = 0x800775EC, LevelComplete = 0x8007790C, ContentsTotal = 0x80076BE4;
    /// <summary>Where the trampolines go in the Atlas file: its header's zeros (the file's first bytes that matter start at
    /// 0x80074570; the game checks from 0x80074A2C).</summary>
    public const uint TrampolineAt = 0x80074400, TrampolineEnd = 0x80074570;
    /// <summary>The level places the Atlas looks for the program in (the game's tables have 40: the release's 37 and the
    /// extra homeworld's three).</summary>
    public const int Places = 40;
    /// <summary>How the Atlas's counts are put together (for the game's sprintf, <see cref="Sprintf"/>) and the text itself, in
    /// the same header after the trampolines: only the Atlas draws them, and only while it is open.</summary>
    public const uint AtlasFormat = TrampolineEnd - 0x18, AtlasText = AtlasFormat + 8;
    internal static readonly byte[] AtlasData = [.. Encoding.ASCII.GetBytes("%d/%d\0\0\0")];
    /// <summary>The Atlas file's picture sheet (<see cref="SheetWords"/> x <see cref="SheetRows"/> words, loaded to texture
    /// memory at (512, 0)) and where it has room for the kinds' pictures.</summary>
    internal const int SheetOffset = 0x7468, SheetWords = 512, SheetRows = 128, SheetX = 512;
    internal static readonly GuidebookIcons.Place Pictures = new(944, 100);

    /// <summary>Touch box: Spyro within this many world units across of the object, and from below to above it.</summary>
    public const int TouchHalf = 420, TouchBelow = 500, TouchAbove = 1000;
    /// <summary>Sparkles (the level's particle function: kind, how many, colour) as a dragon or orb is collected; and an
    /// orb's turn an update and the sparkles where it lands from each bounce (<see cref="Objectives.Spyro2OrbLook"/>: Spyro 2
    /// throws a burst where its orb lands).</summary>
    public const int SparkleKind = 4, SparkleCount = 12, DragonSparkleColour = 3, OrbSparkleColour = 2, OrbTurn = Objectives.Spyro2OrbLook.Turn,
        BounceSparkles = 12, OrbLandingColour = 3;
    /// <summary>Collecting an orb hides it, plays its cue and starts a flash from the ball's centre.
    /// The flash lasts <see cref="GlowFrames"/> more updates. It uses gold trails where the level carries their code.
    /// The shared burst arguments also serve the small-memory sparkle effect and the dragon rescue.</summary>
    public const int GlowFrames = Objectives.Spyro2OrbLook.PickupFlashTicks - 1, GlowCount = 8, GlowColour = 3;
    /// <summary>The record byte that hides an object when zero (its drawing; Spyro 2's own orb clears it when collected),
    /// measured in Sunny Villa.</summary>
    public const int HideByte = 0x4C;
    /// <summary>The lines' colours (GPU words: the Atlas's own dark red of "% complete", and its gold of a finished line),
    /// how far a row's pictures are below "% complete", how far apart the two kinds are, and a count's top below its picture's.</summary>
    public const uint TextColour = 0x2020A0, DoneColour = 0x0D8CCC;
    public const int LineStep = 11, LevelLineStep = 11, RowStep = 90, NumberY = 4, ContentsCentre = 0x172;
    internal const uint Cursor = 0x8006C744, AddPrimitive = 0x8004E77C;
    /// <summary>When the Atlas shows its epilogue hint under the contents page's "% complete" (0x800775F4).</summary>
    public const uint EpilogueFlag = 0x8007166F, EpilogueCount = 0x8007AF1E;
    /// <summary>The row's place while that hint shows: the middle of the left-hand page, and how far below "Total" (its counts
    /// are then on the line of "% complete", the pictures end above the hint at <see cref="HintTop"/>).</summary>
    public const int TotalCentre = 0x8E, TotalStep = 14, HintTop = 196;

    /// <summary>The release Atlas's words where the editor hooks in.</summary>
    private static readonly IReadOnlyList<(uint Address, uint Word)> AtlasExpected =
    [
        (OverlayBase, 0xA), (OverlayBase + 4, 0x8007B2EC),
        (PercentCalls[0], Jal(GamePercent)), (PercentCalls[1], Jal(GamePercent)), (PercentCalls[2], Jal(GamePercent)), (PercentCalls[3], Jal(GamePercent)),
        (ContentsSums, 0x8FA90068), (ContentsSums + 4, 0x8FA80070), (ContentsComplete, Jal(DrawText)), (LevelComplete, Jal(DrawText)),
        (ContentsTotal, Jal(DrawText)), (ContentsTotal + 4, 0x34E720A0),
    ];

    private static uint Jal(uint target) => 0x0C000000u | ((target >> 2) & 0x03FFFFFF);
    private static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
    private static void Put(byte[] b, int at, uint w) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), w);

    /// <summary>Why <paramref name="placed"/> can't be written (null: it can).</summary>
    public static string? Refusal(IReadOnlyCollection<YotdObjectivePlaced> placed)
    {
        if (placed.Count > MaxObjectives) return $"A Year of the Dragon game can hold at most {MaxObjectives} dragons and orbs in all (this one {placed.Count}).";
        if (placed.FirstOrDefault(p => p.Level is < 0 or >= YearOfTheDragonLevels.Count || p.Bit is < 0 or > 255) is { } bad)
            return $"A dragon or orb would use bit {bad.Bit} of level {bad.Level}: the game saves 256 a level.";
        if (placed.GroupBy(p => (p.Level, p.Bit)).FirstOrDefault(g => g.Count() > 1) is { } twice)
            return $"Two dragons or orbs of level {twice.Key.Level} would share its bit {twice.Key.Bit}.";
        return null;
    }

    /// <summary>Why the Atlas file can't take the editor's hooks (null: it can).</summary>
    public static string? AtlasRefusal(byte[] atlas)
    {
        if (atlas.Length < (int)(TrampolineEnd - OverlayBase) || atlas.Length < (int)(LevelComplete - OverlayBase) + 4) return "This is not the Year of the Dragon (USA) Atlas.";
        foreach (var (a, w) in AtlasExpected)
            if (U32(atlas, (int)(a - OverlayBase)) != w) return "The Year of the Dragon Atlas is not the release's where the dragons and orbs hook in.";
        for (uint a = TrampolineAt; a < TrampolineEnd; a += 4)
            if (U32(atlas, (int)(a - OverlayBase)) != 0) return "The Year of the Dragon Atlas's header is not empty where the editor's trampolines go.";
        return null;
    }

    /// <summary>The bytes the program takes at the end of every level's overlay (whole sectors) for these objectives.</summary>
    public static int BlockBytes(IReadOnlyList<YotdObjectivePlaced> placed) => BlockBytes(placed.Count);

    // The room kept for the code: never less than it took with the Atlas's words in it, so that a campaign of 50 objectives or
    // more keeps the second sector its rescues' sight check lives in.
    private static readonly int RoutineBytes = Math.Max(1944, Program([], 0x80100000, tableAt: 0x80090000, crystalOpening: 0x80101000).Words.Length * 4);

    internal static int BlockBytes(int count) => PaddedBytes(RoutineBytes + TableBytes(count));

    internal static int BlockBytesFor(byte[] overlay, int count, int room)
    {
        if (count == 0) return 0;
        int regular = BlockBytes(count);
        return regular > Sector && room < regular && PackedTableAt(overlay, count) != 0 ? Sector : regular;
    }

    internal static int TableBytes(int count) => (2 * count + 5) & ~3;

    private static int PaddedBytes(int bytes) => (bytes + Sector - 1) / Sector * Sector;

    private const int MeshFooterBytes = 8;
    private const uint MeshMagic = 0x3148534D; // MSH1

    internal static int CompactMeshSpace(IReadOnlyList<YotdObjectivePlaced> placed)
    {
        int bytes = RoutineBytes + TableBytes(placed.Count);
        return PaddedBytes(bytes) - bytes - YearOfTheDragonRescueCamera.CompactMeshActorBytes - MeshFooterBytes;
    }

    internal static int CompactActorOffset(IReadOnlyList<YotdObjectivePlaced> placed, int boundsBytes = 0)
    {
        int bytes = RoutineBytes + TableBytes(placed.Count);
        int actorBytes = boundsBytes == 0 ? YearOfTheDragonRescueCamera.CompactActorBytes
            : YearOfTheDragonRescueCamera.CompactMeshActorBytes + ((boundsBytes + 3) & ~3) + MeshFooterBytes;
        int tail = PaddedBytes(bytes) - actorBytes;
        return tail >= bytes ? tail : 0;
    }

    internal static byte[] ReadActorBounds(byte[] overlay, int objectives)
    {
        if (overlay.Length - objectives < Sector || U32(overlay, overlay.Length - MeshFooterBytes) != MeshMagic
            || !YearOfTheDragonRescueCamera.CompactVoice(overlay, objectives)
            || !YearOfTheDragonRescueCamera.HasActorSight(overlay, objectives))
            return [];
        uint bytes = U32(overlay, overlay.Length - 4);
        if (bytes < YearOfTheDragonActorBounds.HeaderBytes || bytes > Sector - MeshFooterBytes) return [];
        int at = overlay.Length - MeshFooterBytes - (((int)bytes + 3) & ~3);
        var table = overlay.AsSpan(at, (int)bytes);
        return YearOfTheDragonActorBounds.ValidTable(table) ? table.ToArray() : [];
    }

    internal static int PackedTableAt(byte[] overlay, int count)
    {
        int bytes = TableBytes(count);
        int start = YearOfTheDragonRescueCamera.UncheckedTailAt(overlay, bytes);
        if (start < 0) return 0;
        // Leave space at the beginning of the padding for the level's rescue camera.
        int at = PaddedBytes(start) - bytes;
        return overlay.AsSpan(at, bytes).IndexOfAnyExcept((byte)0) < 0 ? at : 0;
    }

    internal static byte[] WithPackedTable(byte[] overlay, IReadOnlyList<YotdObjectivePlaced> placed, int at)
    {
        if (at <= 0 || at != PackedTableAt(overlay, placed.Count))
            throw new InvalidOperationException("The objective table exceeds the verified padding.");
        byte[] result = (byte[])overlay.Clone();
        Table(placed).CopyTo(result, at);
        return result;
    }

    internal static int ReadPackedTableAt(byte[] overlay, int objectives)
    {
        if (U32(overlay, objectives) != PackedMagic) return 0;
        uint pointer = U32(overlay, objectives + Sector - 4);
        int offset = (int)(pointer - OverlayBase);
        int start = YearOfTheDragonRescueCamera.UncheckedTailAt(overlay, 4);
        int end = PaddedBytes(start);
        return start >= 0 && offset >= start && offset <= end - 2 && end <= objectives ? offset : 0;
    }

    private static readonly uint CountOffset = Program([], OverlayBase).Labels["Count"] - OverlayBase;
    internal static uint CountAddress(uint at) => at + CountOffset;

    /// <summary>A level's overlay (<paramref name="overlay"/>: as the other edits left it, a whole number of sectors) with the
    /// program appended in whole sectors (put together for its address there), and the class table entries of
    /// <paramref name="classes"/> (the level's dragon and orb classes) set to its updates.</summary>
    public static byte[] AddToOverlay(byte[] overlay, string name, IReadOnlyList<YotdObjectivePlaced> placed,
        IReadOnlyDictionary<YotdObjectiveKind, int> classes, bool rescueCamera = false, string? rescueCaption = null,
        bool voiced = false, bool orbTrails = false, bool orbHud = false, bool departureEffects = false, byte[]? counterArt = null,
        byte? localDeparture = null, bool compactVoice = false, bool compactHud = false, bool compactShots = false,
        bool rescueActorSight = false, int packedTableAt = 0, ReadOnlySpan<byte> actorBounds = default,
        bool standOff = false, Action<int>? needResidentStandOff = null, bool standOffSector = false)
    {
        if (overlay.Length % Sector != 0) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        if (U32(overlay, 4) > OverlayBase + (uint)overlay.Length) throw new InvalidDataException($"{name}'s code is not laid out as the game's.");
        if (packedTableAt != 0) overlay = WithPackedTable(overlay, placed, packedTableAt);
        uint standOffAt = 0;
        if (standOff && standOffSector && classes.ContainsKey(YotdObjectiveKind.Dragon)) (overlay, standOffAt) = YearOfTheDragonStandOff.AddSector(overlay);
        uint orbFlash = 0, orbIdle = 0, orbLanding = 0, orbResume = 0, cameraStart = 0, voicePutAway = 0, crystalOpening = 0;
        if (orbTrails && classes.ContainsKey(YotdObjectiveKind.Orb))
            (overlay, orbFlash, orbIdle, orbLanding, orbResume) = YearOfTheDragonOrbTrails.AddToOverlay(overlay);
        if (orbHud && classes.ContainsKey(YotdObjectiveKind.Orb))
            (overlay, orbFlash) = YearOfTheDragonOrbHud.AddToOverlay(overlay, orbFlash);
        bool compactActors = rescueActorSight && compactVoice && compactShots && packedTableAt == 0;
        if (!compactActors || !actorBounds.IsEmpty &&
            (actorBounds.Length > CompactMeshSpace(placed) || !YearOfTheDragonActorBounds.ValidTable(actorBounds)))
            actorBounds = default;
        int compactActorOffset = compactActors ? CompactActorOffset(placed, actorBounds.Length) : 0;
        uint[] actorCode = [];
        List<(int From, int To)> spaces = [];
        if (rescueCamera && classes.ContainsKey(YotdObjectiveKind.Dragon))
            (overlay, cameraStart, voicePutAway, actorCode, crystalOpening) = YearOfTheDragonRescueCamera.AddToOverlay(overlay, rescueCaption,
                voiced && rescueCaption != null, departureEffects, counterArt, localDeparture, compactVoice, compactHud, compactShots,
                rescueActorSight, compactActorOffset, actorBounds, (from, to) => spaces.Add((from, packedTableAt > from ? Math.Min(to, packedTableAt) : to)));
        uint at = OverlayBase + (uint)overlay.Length;
        uint tableAt = packedTableAt == 0 ? 0 : OverlayBase + (uint)packedTableAt;
        var (words, labels) = Program(placed, at, cameraStart, voicePutAway, orbFlash, orbIdle, orbLanding, tableAt, crystalOpening);
        int block = packedTableAt == 0 ? BlockBytes(placed) : Sector;
        if (packedTableAt != 0 && words.Length * 4 > Sector - 4)
            throw new InvalidOperationException("The objective program overlaps its packed-table pointer.");
        byte[] result = new byte[overlay.Length + block];
        overlay.CopyTo(result, 0);
        if (orbResume != 0) Put(result, (int)(orbResume - OverlayBase), labels["UpdateOut"]);
        for (int i = 0; i < words.Length; i++) Put(result, overlay.Length + 4 * i, words[i]);
        if (packedTableAt != 0) Put(result, result.Length - 4, tableAt);
        if (actorCode.Length > 0)
        {
            if (compactActorOffset < words.Length * 4 || compactActorOffset + actorCode.Length * 4 > block)
                throw new InvalidOperationException("The compact rescue's sightline check exceeds the unused objective space.");
            for (int i = 0; i < actorCode.Length; i++) Put(result, overlay.Length + compactActorOffset + 4 * i, actorCode[i]);
            if (!actorBounds.IsEmpty)
            {
                Put(result, result.Length - MeshFooterBytes, MeshMagic);
                Put(result, result.Length - 4, (uint)actorBounds.Length);
            }
        }
        if (standOff && classes.ContainsKey(YotdObjectiveKind.Dragon))
        {
            // The space after the table, before any actor program or footer, is free too.
            int update = (int)(labels["UpdateDragon"] - OverlayBase);
            spaces.Add((overlay.Length + 4 * words.Length, actorCode.Length > 0 ? overlay.Length + compactActorOffset : result.Length - (packedTableAt == 0 ? 0 : 4)));
            if (standOffAt != 0) StandOffFirst(result, update, standOffAt);
            else if (YearOfTheDragonStandOff.Place(result, spaces) is var spot && spot > 0)
            {
                YearOfTheDragonStandOff.Write(result, spot, OverlayBase + (uint)spot);
                StandOffFirst(result, update, OverlayBase + (uint)spot);
            }
            else needResidentStandOff?.Invoke(update);
        }
        if (classes.Count == 0) return result;
        var entries = classes.ToDictionary(kv => kv.Value, kv => labels[kv.Key == YotdObjectiveKind.Dragon ? "UpdateDragon" : "UpdateOrb"]);
        return YearOfTheDragonForeignWriter.WithClassTable(result, name, entries);
    }

    /// <summary>The objectives an overlay carries (none when the editor added none): the program is the last whole sectors,
    /// its first word <see cref="Magic"/>.</summary>
    public static IReadOnlyList<YotdObjectivePlaced> Read(byte[] overlay) => ReadBlock(overlay)?.Placed ?? [];

    internal static (int Start, IReadOnlyList<YotdObjectivePlaced> Placed)? ReadBlock(byte[] overlay)
    {
        for (int start = overlay.Length - Sector; start >= Sector; start -= Sector)
        {
            uint tag = U32(overlay, start);
            if (tag is not (Magic or PackedMagic)) continue;
            var (empty, labels) = Program([], OverlayBase + (uint)start);
            if (U32(overlay, start + 4) != empty[1] && !StandsOff(overlay, start)) continue;
            int count = (int)((labels["Count"] - OverlayBase - (uint)start) / 4);
            int table = tag == PackedMagic ? ReadPackedTableAt(overlay, start)
                : Objectives.ObjectiveOverlayTable.Find(overlay, OverlayBase, start, empty.AsSpan(count, 6));
            if (table <= 0) continue;
            int end = tag == PackedMagic ? PaddedBytes(table) : overlay.Length;
            List<YotdObjectivePlaced> result = [];
            for (int k = 0; k <= MaxObjectives && table + 2 * k + 1 < end; k++)
            {
                byte a = overlay[table + 2 * k], b = overlay[table + 2 * k + 1];
                if (a == 0xFF) return (start, result);
                result.Add(new(a & 0x3F, b, (a >> 6) == 1 ? YotdObjectiveKind.Orb : YotdObjectiveKind.Dragon));
            }
        }
        return null;
    }

    /// <summary>Whether the program at <paramref name="start"/> sends its dragons through <see cref="YearOfTheDragonStandOff"/>.</summary>
    internal static bool StandsOff(byte[] overlay, int start, uint routine) => StandsOff(overlay, start) && U32(overlay, start + 4) == JumpTo(routine);
    private static uint JumpTo(uint address) => 0x08000000u | address >> 2 & 0x03FFFFFF;
    internal static bool StandsOff(byte[] overlay, int start) => U32(overlay, start + 4) >> 26 == 2 && U32(overlay, start + 8) == GoOnAt(start + 4);
    /// <summary>ori t9, zero, words from the overlay's start to Update (after UpdateDragon's two words and UpdateOrb's one).</summary>
    private static uint GoOnAt(int updateDragon) => 0x34190000u | (uint)((updateDragon + 12) / 4);

    /// <summary>A level's UpdateDragon (<paramref name="at"/> in its overlay) sent through the stand-off at <paramref name="routine"/>
    /// first: its two words (a branch to Update, t9 = 0) become a jump that leaves the game's return address alone and tells the
    /// routine, which every level may share, where this level's Update is. (A call would not do: its delay slot already reads the
    /// new return address.)</summary>
    internal static void StandOffFirst(byte[] overlay, int at, uint routine)
    {
        var (empty, _) = Program([], OverlayBase);
        if (U32(overlay, at) != empty[1] || U32(overlay, at + 4) != empty[2]) throw new InvalidOperationException("Unexpected dragon update.");
        if ((at + 12) / 4 > 0xFFFF) throw new InvalidOperationException("The dragon update is too far into the level's code.");
        Put(overlay, at, JumpTo(routine));
        Put(overlay, at + 4, GoOnAt(at));
    }

    /// <summary>The Atlas (WAD entry 178) with its eight hooks sent through the trampolines into the program of
    /// <paramref name="blockBytes"/> bytes at the end of the level's overlay.</summary>
    public static byte[] PatchAtlas(byte[] atlas, int blockBytes) => PatchAtlas(atlas, blockBytes, null);

    /// <summary>The same with the kinds' <paramref name="pictures"/> (<see cref="GuidebookIcons.Block"/>) on its picture sheet.</summary>
    internal static byte[] PatchAtlas(byte[] atlas, int blockBytes, byte[]? pictures)
    {
        if (AtlasRefusal(atlas) is { } why) throw new InvalidDataException(why);
        var (words, labels) = Trampolines(blockBytes);
        byte[] result = (byte[])atlas.Clone();
        for (int i = 0; i < words.Length; i++) Put(result, (int)(TrampolineAt - OverlayBase) + 4 * i, words[i]);
        AtlasData.CopyTo(result, (int)(AtlasFormat - OverlayBase));
        if (pictures != null)
        {
            if (atlas.Length < SheetOffset + 2 * SheetWords * SheetRows) throw new InvalidDataException("This is not the Year of the Dragon (USA) Atlas.");
            GuidebookIcons.Stamp(result, SheetOffset + 2 * (Pictures.Y * SheetWords + Pictures.X - SheetX), 2 * SheetWords, pictures);
        }
        foreach (uint call in PercentCalls) Put(result, (int)(call - OverlayBase), Jal(labels["TPercent"]));
        Put(result, (int)(ContentsSums - OverlayBase), Jal(labels["TContents"]));
        Put(result, (int)(ContentsComplete - OverlayBase), Jal(labels["TContentsLine"]));
        Put(result, (int)(LevelComplete - OverlayBase), Jal(labels["TLevelLine"]));
        Put(result, (int)(ContentsTotal - OverlayBase), Jal(labels["TTotalLine"]));
        return result;
    }

    /// <summary>The trampolines (at <see cref="TrampolineAt"/>) and their labels. Each puts what the game did in t4 and the
    /// program's entry in t5, then Find works out the level's program (t7-t9) and goes there, or to t4.</summary>
    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Trampolines(int blockBytes)
    {
        var entry = Program([], 0x80100000).Labels.ToDictionary(kv => kv.Key, kv => kv.Value - 0x80100000);
        var asm = new NativeCaveAssembler();
        var t = asm.Code("Trampolines");
        void Hook(string name, uint fallback, string target)
        {
            t.Label(name).LuiHi("t4", fallback).LoLoad(0x09, "t4", "t4", fallback).J("Find").Li("t5", (int)entry[target]);
        }
        Hook("TPercent", GamePercent, "Percent");
        Hook("TContentsLine", DrawText, "ContentsLine");
        Hook("TLevelLine", DrawText, "LevelLine");
        Hook("TTotalLine", DrawText, "TotalLine");
        t.Label("TContents").La("t4", "ContentsNone").J("Find").Li("t5", (int)entry["AddTotals"]);
        // The contents page's sums as the game had them (its next instruction uses t1: the load is done first).
        t.Label("ContentsNone").Lw("t1", 0x68, "sp").Nop().Jr("ra").Nop();
        // Find: the level's overlay size (the game's WAD table), its last BlockBytes, the program's first word.
        t.Label("Find").LuiHi("t9", LevelIndex).LoLoad(0x23, "t9", "t9", LevelIndex).Nop();
        // Every place the game's tables have (40: the extra homeworld and its levels, 37-39, carry the program too).
        t.Sltiu("t8", "t9", Places).Beqz("t8", "FindNone").Sll("t9", "t9", 4);
        t.LuiHi("t8", WadSizes).Addu("t8", "t8", "t9").LoLoad(0x23, "t8", "t8", WadSizes);
        uint start = OverlayBase - (uint)blockBytes;
        t.LuiHi("t9", start).LoLoad(0x09, "t9", "t9", start).Addu("t9", "t9", "t8");
        t.Lw("t8", 0, "t9").Lui("t7", (int)(Magic >> 16)).Ori("t7", "t7", (int)(Magic & 0xFFFF));
        if (blockBytes > Sector)
        {
            t.Beq("t8", "t7", "FindFound").Nop().Addiu("t9", "t9", blockBytes - Sector);
            t.Lw("t8", 0, "t9").Lui("t7", (int)(PackedMagic >> 16)).Ori("t7", "t7", (int)(PackedMagic & 0xFFFF));
        }
        t.Bne("t8", "t7", "FindNone").Nop();
        t.Label("FindFound").Addu("t9", "t9", "t5").Jr("t9").Nop();
        t.Label("FindNone").Jr("t4").Nop();
        t.Address = TrampolineAt;
        Dictionary<string, uint> labels = [];
        foreach (var (name, index) in t.Labels) labels[name] = TrampolineAt + 4 * (uint)index;
        var words = t.Encode(labels);
        if (TrampolineAt + 4 * (uint)words.Length > AtlasFormat) throw new InvalidOperationException($"The trampolines take {words.Length} words.");
        return (words, labels);
    }

    /// <summary>The program and table, put together to run at <paramref name="at"/>, and their labels.</summary>
    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(IReadOnlyList<YotdObjectivePlaced> placed, uint at,
        uint cameraStart = 0, uint voicePutAway = 0, uint orbFlash = 0, uint orbIdle = 0, uint orbLanding = 0,
        uint tableAt = 0, uint crystalOpening = 0)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Program");
        c.Word(tableAt == 0 ? Magic : PackedMagic);

        // ---- UpdateDragon / UpdateOrb (a0: the object; the class table's entries): t9 = the kind.
        c.Label("UpdateDragon").B("Update").Li("t9", 0);
        c.Label("UpdateOrb").Li("t9", 1);
        c.Label("Update");
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp").Sw("s3", 16, "sp");
        c.Move("s0", "a0").Move("s3", "t9");
        // s1: the bit's word (0x80071B90 + 32 x level + 4 x (bit / 32)), t4 its value, s2: its mask.
        c.Lbu("t0", 0x50, "s0").LuiHi("t1", LevelIndex).LoLoad(0x23, "t1", "t1", LevelIndex).La("s1", Bits);
        c.Sll("t1", "t1", 5).Addu("s1", "s1", "t1").YSrl("t2", "t0", 5).Sll("t2", "t2", 2).Addu("s1", "s1", "t2");
        c.Lw("t4", 0, "s1").Andi("t3", "t0", 31).Li("s2", 1).YSllv("s2", "s2", "t3");
        c.YAnd("t5", "t4", "s2").Bnez("t5", "UpdateCollected").LuiHi("a1", Spyro);
        const int radius = Objectives.Spyro2OrbLook.ContactRadius, centre = Objectives.Spyro2OrbLook.Centre;
        c.Beqz("s3", "UpdateDragonTouch").LoLoad(0x09, "a1", "a1", Spyro);
        c.Jal(PlanarDistance).Addiu("a0", "s0", 0xC);
        c.Sltiu("v0", "v0", radius).Beqz("v0", "UpdateOrbMove").Lw("t0", 0x14, "s0");
        c.Lw("t1", 8, "a1");
        c.Addiu("t0", "t0", centre - radius + 1).Subu("t1", "t1", "t0");
        c.Sltiu("v0", "t1", 2 * radius - 1).Bnez("v0", "UpdateCredit").Nop();
        c.Label("UpdateOrbMove");
        // The native search returns its latest collision through its query scratch.
        Objectives.Spyro2OrbLook.EmitBounce(c, "OrbBounce", "s0", YearOfTheDragonSinkDeath.Game.FindFloor);
        c.Li("t5", Objectives.Spyro2OrbLook.Resting);
        string orbTurned = orbIdle == 0 ? "UpdateOut" : "UpdateOrbIdle";
        c.Bne("t8", "t5", orbTurned).LuiHi("t0", ParticleHook);
        c.LoLoad(0x23, "t9", "t0", ParticleHook).Li("a1", BounceSparkles);
        c.Beqz("t9", "UpdateBounceCue").Li("a0", SparkleKind);
        c.Li("a3", OrbLandingColour);
        if (orbLanding == 0) c.YJalr("t9").Move("a2", "s0");
        else c.Jal(orbLanding).Move("a2", "s0");
        c.Label("UpdateBounceCue").Move("a0", "s0").Li("a1", Objectives.Spyro2OrbLook.LandingSoundSlot);
        c.Jal(PlayModelSound).Move("a2", "zero");
        c.B(orbTurned).Nop();
        c.Label("UpdateDragonTouch");
        // d = spyro - object on each axis; inside when (d + low) < (low + high), unsigned.
        c.Lw("v0", 0, "a1").Lw("v1", 4, "a1").Lw("a0", 8, "a1").Lw("t5", 0x0C, "s0").Lw("t6", 0x10, "s0").Lw("t7", 0x14, "s0");
        c.Subu("v0", "v0", "t5").Addiu("v0", "v0", TouchHalf).Sltiu("v0", "v0", 2 * TouchHalf).Beqz("v0", "UpdateOut").Subu("v1", "v1", "t6");
        c.Addiu("v1", "v1", TouchHalf).Sltiu("v1", "v1", 2 * TouchHalf).Beqz("v1", "UpdateOut").Subu("a0", "a0", "t7");
        c.Addiu("a0", "a0", TouchBelow).Sltiu("a0", "a0", TouchBelow + TouchAbove).Beqz("a0", "UpdateOut").Nop();
        // Credit the pickup immediately. A rescue with animation holds its sound until the crystal breaks.
        c.Label("UpdateCredit").YOr("t4", "t4", "s2").Sw("t4", 0, "s1"); // The native distance leaf preserves t4.
        c.Label("UpdatePickupSound").Lhu("t0", 0x36, "s0").La("t1", ModelTable).Sll("t0", "t0", 2).Addu("t0", "t0", "t1").Lw("t0", 0, "t0").Li("t2", 0xFF);
        c.Beqz("t0", "UpdateGemSound").Move("a1", "s0");
        c.Bnez("s3", "UpdateModelCue").Nop();
        c.Beqz("s2", "UpdateModelCue").Li("t6", 2);
        c.Lw("t3", 0, "t0").Nop().Bne("t3", "t6", "UpdateModelCue").Li("t6", Objectives.DragonRescueAppearance.State);
        c.B(crystalOpening == 0 ? "UpdateGlowAt" : "UpdateCrystalOpening").Sb("t6", 0x48, "s0");
        c.Label("UpdateModelCue").Lbu("a0", 4, "t0").Nop().Bne("a0", "t2", "UpdatePlay").Nop();
        c.Label("UpdateGemSound");
        c.Lw("t0", 4, "t1").Nop().Beqz("t0", "UpdateSounded").Nop().Lbu("a0", 4, "t0").Nop().Beq("a0", "t2", "UpdateSounded").Nop();
        // The donor orb uses flag 0x80 to keep its pickup cue at full volume during an interruption.
        c.Label("UpdatePlay").Jal(PlaySound).Sll("a2", "s3", 7);
        c.Label("UpdateSounded");
        c.Beqz("s2", "UpdateCrystalBreak").Li("t6", Objectives.Spyro2OrbLook.FlashState + GlowFrames);
        // Only the orb uses the fade state. A dragon with no rescue animation retires on its next update.
        c.Beqz("s3", "UpdateGlowAt").Sb("zero", HideByte, "s0");
        // The hidden orb remains at the centre of the last visible model throughout the flash.
        c.Lw("t0", 0x14, "s0").Sb("t6", 0x48, "s0");
        c.Addiu("t0", "t0", centre).B("UpdateGlowAt").Sw("t0", 0x14, "s0");
        // Its bit set: only an orb carrying the live flash state continues to glow.
        // A saved orb loads with its original object's state and goes straight to removal.
        c.Label("UpdateCollected").Lbu("t0", 0x48, "s0");
        c.Bnez("s3", "UpdateOrbCollected").Li("t1", Objectives.DragonRescueAppearance.State + Objectives.DragonRescueAppearance.AppearAt - 1);
        // s2 is only needed for credit. Zero here selects the reveal path after the shared sound call.
        c.Beq("t0", "t1", "UpdatePickupSound").Move("s2", "zero");
        c.Label("UpdateRescue");
        Objectives.DragonRescueAppearance.EmitAdvance(c, "UpdateRescueScene", "UpdateGone", "UpdateOut", Spyro);
        c.Label("UpdateOrbCollected").Addiu("t7", "t0", -Objectives.Spyro2OrbLook.FlashState - 1);
        c.Sltiu("t7", "t7", GlowFrames).Beqz("t7", "UpdateGone").Addiu("t6", "t0", -1);
        c.Sb("t6", 0x48, "s0");
        c.Label("UpdateGlowAt");
        c.Li("a3", GlowColour).Beqz("s3", "UpdateGlowSpawn").Li("a1", GlowCount);
        c.Li("a1", Objectives.Spyro2OrbLook.PickupFlashSparks);
        c.Label("UpdateGlowSpawn");
        // Keep the objective and Atlas entry offsets fixed across every level's overlay.
        if (orbFlash != 0)
            c.Li("a0", SparkleKind).Move("a2", "s0").La("t1", "Count").Jal(orbFlash).Move("t0", "s3").Nop();
        else
        {
            c.LuiHi("t0", ParticleHook).LoLoad(0x23, "t9", "t0", ParticleHook).Li("a0", SparkleKind);
            c.Beqz("t9", "UpdateAfterGlow").Move("a2", "s0");
            c.YJalr("t9").Nop();
        }
        c.Label("UpdateAfterGlow").Beqz("s2", "UpdateRescue").Nop();
        c.B("UpdateOut").Nop();
        c.Label("UpdateGone").Jal(voicePutAway == 0 ? PutAway : voicePutAway).Move("a0", "s0");
        c.Label("UpdateOut");
        c.Lw("ra", 32, "sp").Lw("s0", 28, "sp").Lw("s1", 24, "sp").Lw("s2", 20, "sp").Lw("s3", 16, "sp").Jr("ra").Addiu("sp", "sp", 40);

        c.Label("UpdateCrystalBreak");
        if (cameraStart != 0) c.Jal(cameraStart).Move("a0", "s0");
        else c.Nop().Nop();
        c.Li("a1", SparkleCount).B("UpdateGlowSpawn").Li("a3", Objectives.DragonRescueAppearance.BreakColour);

        // ---- Count(a0 level or -1 for every level, a1 kind or -1 for both) -> v0 found, v1 placed. Leaf: t0-t7.
        c.Label("Count");
        c.La("t0", "Table").Move("v0", "zero").Move("v1", "zero");
        c.Label("CountLoop");
        c.Lbu("t1", 0, "t0").Lbu("t2", 1, "t0").Li("t3", 0xFF).Beq("t1", "t3", "CountDone").Andi("t4", "t1", 0x3F);
        c.YBltz("a1", "CountKindAny").YSrl("t5", "t1", 6).Bne("t5", "a1", "CountNext").Nop();
        c.Label("CountKindAny");
        c.YBltz("a0", "CountAny").Sll("t6", "t4", 5).Bne("t4", "a0", "CountNext").Nop();
        c.Label("CountAny");
        c.Addiu("v1", "v1", 1).La("t7", Bits).Addu("t6", "t6", "t7");
        c.YSrl("t7", "t2", 5).Sll("t7", "t7", 2).Addu("t6", "t6", "t7").Lw("t6", 0, "t6").Andi("t7", "t2", 31);
        c.Srlv("t6", "t6", "t7").Andi("t6", "t6", 1).Addu("v0", "v0", "t6");
        c.Label("CountNext").B("CountLoop").Addiu("t0", "t0", 2);
        c.Label("CountDone").Jr("ra").Nop();

        // ---- Percent(a0 level, a1 gems found, a2 eggs found) -> v0: the game's formula (0x80038B68) with each dragon and
        // orb an egg: 100 x (gems + 100 x eggs) / (gem total + 100 x egg total); at least 1 once anything is found.
        c.Label("Percent");
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp");
        c.Move("s0", "a0").Move("s1", "a1").Move("s2", "a2");
        c.Jal("Count").Li("a1", -1);
        c.Addu("s2", "s2", "v0");
        c.La("t0", EggTotals).Addu("t0", "t0", "s0").Lbu("t1", 0, "t0");
        c.La("t0", GemHundreds).Addu("t0", "t0", "s0").Lbu("t2", 0, "t0");
        // Cancel the percentage's factor of 100 against the gem total's units (hundreds).
        c.Li("t3", 100).Mult("s2", "t3");
        c.Addu("t2", "t2", "t1").Addu("t2", "t2", "v1").YMflo("t5").Addu("t5", "t5", "s1");
        c.Beqz("t2", "PercentOut").Move("v0", "zero");
        c.YDiv("t5", "t2").YMflo("v0");
        c.Bnez("v0", "PercentOut").Nop().YSlt("v0", "zero", "t5");
        c.Label("PercentOut");
        c.Lw("ra", 32, "sp").Lw("s0", 28, "sp").Lw("s1", 24, "sp").Lw("s2", 20, "sp").Jr("ra").Addiu("sp", "sp", 40);

        // ---- AddTotals: the contents page's sums (its frame at sp): the whole game's dragons and orbs as eggs, found
        // (t1 = eggs found + them) and placed (0x58: eggs placed + them). t0 is the game's and kept.
        c.Label("AddTotals");
        c.Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Sw("t0", 20, "sp");
        c.Li("a0", -1).Jal("Count").Li("a1", -1);
        c.Lw("t1", 24 + 0x68, "sp").Lw("t2", 24 + 0x58, "sp").Lw("ra", 16, "sp");
        c.Addu("t1", "t1", "v0").Addu("t2", "t2", "v1").Sw("t2", 24 + 0x58, "sp");
        c.Lw("t0", 20, "sp").Jr("ra").Addiu("sp", "sp", 24);

        // ---- Rows (GuidebookIcons): each kind's picture and its count, put together with the game's sprintf and drawn with the
        // Atlas's font (0x80076320: text, x, y, colour): its dark red, or its gold when all are found.
        GuidebookIcons.Emit(c, Cursor, AddPrimitive, RowStep, (Pictures, Pictures), n =>
        {
            n.Lw("a2", GuidebookIcons.Found, "sp").Lw("a3", GuidebookIcons.Placed, "sp").La("a0", AtlasText).LuiHi("a1", AtlasFormat).Jal(Sprintf).LoLoad(0x09, "a1", "a1", AtlasFormat);
            n.Lw("t0", GuidebookIcons.Found, "sp").Lw("t1", GuidebookIcons.Placed, "sp").La("a3", TextColour).La("a0", AtlasText).Bne("t0", "t1", "RowsText").Addiu("a1", "s1", GuidebookIcons.NumberX);
            n.La("a3", DoneColour);
            n.Label("RowsText").Jal(DrawText).Addiu("a2", "s2", NumberY);
        });

        // ---- ContentsLine and TotalLine: the contents page's "% complete" and the left-hand page's "Total" (a0-a3 as the game
        // gave them), then the whole game's row: under "% complete", centred on its page, or, when the game's epilogue hint takes
        // that place (0x800775F4: the flag 0x8007166F and 0x8007AF1E of 10 or more), under "Total" on the left-hand page. Each
        // page draws its own: the left one's frame comes after the right one's text, and a turning page bends what it drew.
        c.Label("TotalLine").Li("t0", 1).Li("t1", TotalCentre).B("BookLine").Addiu("t2", "a2", TotalStep);
        c.Label("ContentsLine").Move("t0", "zero").Li("t1", ContentsCentre).Addiu("t2", "a2", LineStep);
        c.Label("BookLine").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("t0", 24, "sp").Sw("t1", 20, "sp").Jal(DrawText).Sw("t2", 16, "sp");
        c.LuiHi("t0", EpilogueFlag).LoLoad(0x24, "t0", "t0", EpilogueFlag).LuiHi("t1", EpilogueCount).LoLoad(0x21, "t1", "t1", EpilogueCount).Lw("t2", 24, "sp");
        // t1: 1 when the hint shows (the flag is set and the count is not below 10), as t2 is on the left-hand page.
        c.Sltu("t0", "zero", "t0").Slti("t1", "t1", 10).YSlt("t1", "t1", "t0").Bne("t1", "t2", "BookLineDone").Lw("a1", 20, "sp");
        c.Lw("a2", 16, "sp").Li("a0", -1).Jal("Rows").Move("a3", "zero");
        c.Label("BookLineDone").Lw("ra", 28, "sp").Nop().Jr("ra").Addiu("sp", "sp", 32);

        // ---- LevelLine: a level page's "% complete" (a0-a3 as the game gave them; its level in s3), then the level's line
        // under it, from the same left edge.
        c.Label("LevelLine");
        c.Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("a1", 24, "sp");
        c.Jal(DrawText).Sw("a2", 20, "sp");
        c.Lw("a1", 24, "sp").Lw("a2", 20, "sp").Move("a0", "s3").Li("a3", 1).Addiu("a2", "a2", LevelLineStep).Lw("ra", 28, "sp").J("Rows").Addiu("sp", "sp", 32);

        // Keep the Atlas's entry offsets shared with levels that have a short rescue or no camera.
        if (crystalOpening != 0)
        {
            c.Label("UpdateCrystalOpening").Jal(crystalOpening).Move("a0", "s0");
            c.B("UpdateGlowAt").Nop();
        }

        c.Address = at;
        var data = asm.Data("Data");
        if (tableAt == 0)
        {
            data.Label("Table").Bytes(Table(placed));
            data.Address = at + (uint)c.Length;
        }
        Dictionary<string, uint> labels = [];
        if (tableAt != 0) labels.Add("Table", tableAt);
        if (orbIdle != 0) labels.Add("UpdateOrbIdle", orbIdle);
        foreach (var b in asm.Blocks)
        {
            labels.Add(b.Name, b.Address);
            foreach (var (name, index) in b.Labels) labels.Add(name, b.Address + 4 * (uint)index);
        }
        uint[] words = [.. c.Encode(labels), .. data.Encode(labels)];
        return (words, labels);
    }

    private static byte[] Table(IReadOnlyList<YotdObjectivePlaced> placed)
    {
        byte[] table = new byte[2 * placed.Count + 2];
        Array.Fill(table, (byte)0xFF);
        for (int i = 0; i < placed.Count; i++)
        {
            table[2 * i] = (byte)(placed[i].Level | (placed[i].Kind == YotdObjectiveKind.Orb ? 0x40 : 0));
            table[2 * i + 1] = (byte)placed[i].Bit;
        }
        return table;
    }
}

/// <summary>Assembler shorthands the objectives' program uses (R-type words the assembler has no name for).</summary>
internal static class YotdObjectiveAsm
{
    private static int R(string name) => NativeCaveAssembler.Reg[name];
    private static NativeCaveAssembler.Block Rr(NativeCaveAssembler.Block b, string rs, string rt, string rd, int sh, int fn) =>
        b.Word(((uint)R(rs) << 21) | ((uint)R(rt) << 16) | ((uint)R(rd) << 11) | ((uint)sh << 6) | (uint)fn);
    public static NativeCaveAssembler.Block YSrl(this NativeCaveAssembler.Block b, string rd, string rt, int sh) => Rr(b, "zero", rt, rd, sh, 0x02);
    public static NativeCaveAssembler.Block YSllv(this NativeCaveAssembler.Block b, string rd, string rt, string rs) => Rr(b, rs, rt, rd, 0, 0x04);
    public static NativeCaveAssembler.Block YAnd(this NativeCaveAssembler.Block b, string rd, string rs, string rt) => Rr(b, rs, rt, rd, 0, 0x24);
    public static NativeCaveAssembler.Block YOr(this NativeCaveAssembler.Block b, string rd, string rs, string rt) => Rr(b, rs, rt, rd, 0, 0x25);
    public static NativeCaveAssembler.Block YSlt(this NativeCaveAssembler.Block b, string rd, string rs, string rt) => Rr(b, rs, rt, rd, 0, 0x2A);
    public static NativeCaveAssembler.Block YDiv(this NativeCaveAssembler.Block b, string rs, string rt) => Rr(b, rs, rt, "zero", 0, 0x1A);
    public static NativeCaveAssembler.Block YDivu(this NativeCaveAssembler.Block b, string rs, string rt) => Rr(b, rs, rt, "zero", 0, 0x1B);
    public static NativeCaveAssembler.Block YMflo(this NativeCaveAssembler.Block b, string rd) => Rr(b, "zero", "zero", rd, 0, 0x12);
    public static NativeCaveAssembler.Block YJalr(this NativeCaveAssembler.Block b, string rs) => Rr(b, rs, "zero", "ra", 0, 0x09);
    /// <summary>bltz rs, label (REGIMM, rt 0).</summary>
    public static NativeCaveAssembler.Block YBltz(this NativeCaveAssembler.Block b, string rs, string label) => Branch(b, 1, rs, 0, label);
    /// <summary>blez rs, label (opcode 6).</summary>
    public static NativeCaveAssembler.Block YBlez(this NativeCaveAssembler.Block b, string rs, string label) => Branch(b, 6, rs, 0, label);
    private static NativeCaveAssembler.Block Branch(NativeCaveAssembler.Block b, int op, string rs, int rt, string label)
    {
        b.Beq(rs, "zero", label);
        var items = b.Items;
        items[^1] = items[^1] with { Word = ((uint)op << 26) | ((uint)R(rs) << 21) | ((uint)rt << 16) };
        return b;
    }
    /// <summary>bgez rs, label (REGIMM, rt 1).</summary>
    public static NativeCaveAssembler.Block YBgez(this NativeCaveAssembler.Block b, string rs, string label)
    {
        b.Beq(rs, "zero", label);
        // Same fix-up as beq (offset), with the REGIMM opcode and rt = 1 in place of beq's.
        var items = b.Items;
        var last = items[^1];
        items[^1] = last with { Word = (1u << 26) | ((uint)R(rs) << 21) | (1u << 16) };
        return b;
    }
}
