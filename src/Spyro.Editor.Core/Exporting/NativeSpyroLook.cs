using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>What one level got from Spyro's look: its new overlay and data, Spyro 2's animations it carries, the bytes of
/// code and of the model, and the bytes of memory left.</summary>
public sealed record NativeSpyroLookInstall(byte[] Overlay, byte[] LevelData, IReadOnlyList<int> Animations, int CodeBytes, int PackageBytes,
    long BytesLeft)
{
    /// <summary>Where its parts are in memory: the controller's entry, the puppet's draw, the data (the row at
    /// <see cref="NativeSpyroLook.RowOffset"/>), the package; and the swim controller's mode word it reads (0: none).</summary>
    public (uint Entry, uint Draw, uint Data, uint Package, uint SwimMode) Addresses { get; init; }
    /// <summary>What the level's update binding points at now: the look's entry, or the save map's head in front of it
    /// (<see cref="NativeMobySaveMap.Head"/>) when the level's rows are saved through a map.</summary>
    public uint Update { get; init; }
}

/// <summary>Spyro's look, a whole-game option (Game tab, <see cref="SpyroLookSettings"/>): Spyro 2's own Spyro drawn in Spyro
/// the Dragon in his place, with Spyro 2's animations. Stage 1: while he swims (on the surface, still or swimming; under the
/// water, still, swimming or dashing) and while he hovers up with the flap. Everywhere else, and in the dragon rescues,
/// deaths, title and films, the game's own Spyro shows.
/// <list type="bullet">
/// <item>The executable: the gameplay renderer (USA 0x800196E4) skips Spyro's drawing while the hide flag 0x80075814 is set
/// (the game never sets it; level loads clear it). Its skip (0x800196F0) becomes a nop and its call (0x800196F8) goes to a
/// small routine in libgpu's unused ClearImage (0x8005F98C, the place Play as Crash uses, so the two exclude each other):
/// while the flag is set it jumps to the level's puppet draw, whose address the level writes into the routine's last word;
/// otherwise to Spyro's own drawing (0x80023AC4). Only the gameplay renderer is hooked: the rescue, death and other scenes
/// call Spyro's drawing themselves, and the game's Spyro shows there.</item>
/// <item>Each level: after its own code (at its copy buffer, which moves past it, as swimming's controller is added), a
/// controller chained before the level's update, the puppet's draw, its data, an object row of its own (outside the level's
/// object table) and Spyro 2's Spyro as an object package with the animations the level can show (the swims only where
/// the level swims). His pictures go into free texture memory of the level (the texture ownership scan's free places).
/// The controller relocates the package once a load (the game's 0x800133E0); every frame of play it picks the animation
/// from Spyro's movement (and the swim controller's mode), hides the game's Spyro, places the row where Spyro will be this
/// frame, facing his way, and advances its animation with the game's own routine (0x800522C0). The draw runs the game's
/// object pass on a list of just that row (0x8001F158, the list's 0x900-byte clear, 0x8001F798, the close-record end put
/// back), as Play as Crash draws him in a rescue. The row carries the basket's class (0xC2) for the object tables, and the
/// model table's entry for it points at the package only while the controller and the draw run (put back after), so no
/// class of the level is touched.</item>
/// </list></summary>
public static partial class NativeSpyroLook
{
    // ---- What shows ----
    /// <summary>The swims, in package order where the level swims (then the hover).</summary>
    public static readonly IReadOnlyList<int> SwimAnimations =
        [Spyro2SpyroModel.SurfaceIdle, Spyro2SpyroModel.SurfaceSwim, Spyro2SpyroModel.Dive, Spyro2SpyroModel.UnderwaterIdle, Spyro2SpyroModel.Dash];
    /// <summary>The ground speed (0x80078B70) above which he swims rather than floats on the surface (under water the buttons
    /// say: □ dashes, ✕ swims, neither drifts).</summary>
    public const int SurfaceMoving = 600;
    /// <summary>Spyro counts as on the swim floor while his position is less than this above it.</summary>
    public const int OnSurfaceHeight = 0x200;
    /// <summary>Under water: the lean (256 a turn, about 56 degrees) while his height changes by more than
    /// <see cref="LeanStep"/> a frame, reached by <see cref="LeanTurn"/> a frame.</summary>
    public const int Lean = 40, LeanStep = 6, LeanTurn = 4;
    /// <summary>A step of Spyro's position larger than this (a respawn, a scene placing him) is not carried forward.</summary>
    public const int PlaceStepLimit = 1000;

    /// <summary>One of Spyro the Dragon's animations (his body's, the game's state table's: animation = state up to 6, state + 1
    /// from 7) and Spyro 2's that shows for it, in step with his own.</summary>
    public sealed record Move(int Spyro1, int Spyro2, string What);
    /// <summary>The moves the look shows with Spyro 2's animations. Spyro 2 kept Spyro the Dragon's animation list and added
    /// its own (the swims, climbing, ...), so most moves have the same number in both games. Spyro the Dragon's other
    /// animations keep the game's own Spyro.</summary>
    public static readonly IReadOnlyList<Move> Moves =
    [
        new(0, 0, "standing"), new(1, 1, "starting to run"), new(2, 2, "running"), new(22, 22, "running (from a start)"),
        new(3, 3, "stopping"), new(4, 4, "state 4"), new(5, 5, "jumping"), new(6, 6, "falling"),
        new(7, 7, "flaming (standing; the flame plays on his head)"), new(8, 8, "a hit (state 7)"),
        new(10, 2, "rolling left (Spyro 2 has no roll: running)"), new(11, 2, "rolling right (Spyro 2 has no roll: running)"),
        new(12, 12, "charging"), new(13, 13, "bounced back"), new(14, 14, "state 13"), new(15, 15, "hurt"), new(16, 16, "gliding"),
        new(17, 17, "dropping out of a glide (Spyro 2's hover)"), new(18, 18, "lifted by a whirlwind"), new(19, 19, "state 18"),
        new(21, 21, "charge jump"), new(24, 24, "gliding slowly"), new(29, 29, "knocked down"), new(30, 30, "sinking"),
        new(31, 31, "losing a life"), new(32, 32, "losing a life, struck flat"), new(33, 33, "flying"), new(34, 34, "flying, speeding up"),
        new(35, 35, "flying, slowing"), new(40, 38, "waiting (sits and looks round)"),
    ];
    /// <summary>Spyro the Dragon's animations every level has (his shared package); a level's own are in its data.</summary>
    public static readonly IReadOnlyList<int> SharedAnimations = [0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15, 16, 17, 20, 21, 22, 24, 30, 31];
    private static readonly int[] FlightAnimations = [33, 34, 35];

    /// <summary>The animations Spyro the Dragon has in a level: his shared ones and the level's own (its data's player
    /// stream, header +0x50: records [id][length][animation], -1 ends).</summary>
    public static IReadOnlySet<int> LevelAnimations(byte[] levelData)
    {
        HashSet<int> result = [.. SharedAnimations];
        if (levelData.Length < 0x58) return result;
        int at = BinaryPrimitives.ReadInt32LittleEndian(levelData.AsSpan(0x50));
        for (int guard = 0; guard < 64 && at >= 0 && at + 8 <= levelData.Length; guard++)
        {
            int id = BinaryPrimitives.ReadInt32LittleEndian(levelData.AsSpan(at)), length = BinaryPrimitives.ReadInt32LittleEndian(levelData.AsSpan(at + 4));
            if (id is < 0 or >= 46 || length < 0x28 || at + 8L + length > levelData.Length) break;
            result.Add(id);
            at += 8 + length;
        }
        return result;
    }

    /// <summary>How much of Spyro 2's Spyro a level holds, best first: each level takes the first its memory has room for
    /// (the game blends between the frames kept, and the look keeps his place to a sixteenth of a frame).</summary>
    public enum LookPlan
    {
        /// <summary>Every move, every other frame of the longer ones.</summary>
        Smooth,
        /// <summary>Every move, every third frame of the longer ones.</summary>
        Lighter,
        /// <summary>Every move, every fourth frame of the longer ones.</summary>
        Lightest,
        /// <summary>The main moves (not <see cref="ExtraMoves"/>, which then show the game's own Spyro), every fourth frame.</summary>
        Main,
        /// <summary>Only the swims and the hover (stage 1), where the level swims or Hover is on.</summary>
        SwimsAndHover,
    }
    /// <summary>Spyro the Dragon's animations a <see cref="LookPlan.Main"/> level leaves to the game's own Spyro: zapped, bounced
    /// back, the charge's turn and stop, the whirlwind, 19, knocked down, sinking, struck flat and waiting.</summary>
    public static readonly IReadOnlySet<int> ExtraMoves = new HashSet<int> { 8, 13, 14, 18, 19, 29, 30, 32, 40 };

    /// <summary>The frames a move keeps in a plan: every <c>n</c>-th (the swims and the hover keep all theirs).</summary>
    public static int PlanStep(LookPlan plan, int frames) => plan switch
    {
        LookPlan.Smooth => frames > 12 ? 2 : 1,
        LookPlan.Lighter => frames > 8 ? 3 : frames > 4 ? 2 : 1,
        _ => frames > 8 ? 4 : frames > 4 ? 2 : 1,
    };

    /// <summary>The animations a level's look shows (package order: the swims where it swims, the hover with Hover on, then
    /// the moves of the plan), and Spyro the Dragon's animations mapped to them (<see cref="MapBytes"/> bytes, 0xFF: his own).</summary>
    public static (List<int> Ids, byte[] Map) LevelMoves(IReadOnlySet<int> spyro1, IReadOnlyCollection<int> spyro2, bool swims, bool hover,
        LookPlan plan = LookPlan.Smooth)
    {
        List<int> ids = [];
        if (swims) ids.AddRange(SwimAnimations);
        if (hover) ids.Add(Spyro2SpyroModel.Hover);
        byte[] map = Enumerable.Repeat((byte)0xFF, MapBytes).ToArray();
        if (plan == LookPlan.SwimsAndHover) return (ids, map);
        // Flight only where he flies (elsewhere animation 34 is the hover's flap, NativeHoverFlap).
        bool flies = spyro1.Contains(FlightAnimations[0]);
        foreach (var move in Moves)
        {
            if (!spyro1.Contains(move.Spyro1) || !spyro2.Contains(move.Spyro2)) continue;
            if (FlightAnimations.Contains(move.Spyro1) && !flies) continue;
            if (plan == LookPlan.Main && ExtraMoves.Contains(move.Spyro1)) continue;
            int i = ids.IndexOf(move.Spyro2);
            if (i < 0) { i = ids.Count; ids.Add(move.Spyro2); }
            map[move.Spyro1] = (byte)i;
        }
        return (ids, map);
    }

    // ---- USA game addresses ----
    public const uint RendererCheck = 0x800196F0, RendererCall = 0x800196F8, SpyroDraw = 0x80023AC4, Host = 0x8005F98C;
    public const int HostWords = 39;
    public const uint HostPointer = Host + 4 * (HostWords - 1);
    private const string HostSha256 = "32024b6f678459d35b6bb04ac5f66ac4de3de53833ace02b0a503b86085d8217";
    private const uint RendererFirst = 0x800196E4;
    // The game's own nine words where the hook goes: known by length and hash only.
    private static readonly RetailBytes RendererPreimage = new RetailBytes(36, 0xB41F355EA9719EB5UL);
    internal const uint HideFlag = 0x80075814, GameState = 0x800757D8, MovementState = 0x80078AD0, SpyroPosition = 0x80078A58,
        SpyroFacing = 0x80078A66, GroundSpeed = 0x80078B70, Held = 0x80077380, ModelTable = 0x80076378, Relocate = 0x800133E0,
        Animate = 0x800522C0, ObjectList = 0x8006FCF4, ObjectPass = 0x8001F158, ListClear = 0x80016914, ObjectDraw = 0x8001F798,
        CloseRecordsEnd = 0x80075F00, HoverAnimationByte = 0x8006C480, PacketPointer = 0x800757B0;
    private const int ObjectListBytes = 0x900, ButtonSquare = 0x80, ButtonCross = 0x40, HoverState = 16, HoverFlap = 34;
    /// <summary>The class the puppet's row carries (Dark Hollow's basket): the object tables read their entries for it.</summary>
    public const int PuppetClass = UniversalCrashBoxes.BasketClass;
    /// <summary>The puppet's row: Dark Hollow's basket row (USA, row 61) with its own data, position, model and animation
    /// cleared and its +0x53 set to 0xFF, as Play as Crash's rows.</summary>
    private static readonly byte[] PuppetRow = Convert.FromHexString(
        "000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000C20000007D0000000000002000FF000000040000411000000000200010FF7F100000");

    // ---- Setting (an export scope, opened by Create BIN with the project's setting) ----
    private static Scope? s_scope;
    /// <summary>Whether the export in progress draws Spyro 2's Spyro.</summary>
    public static bool Enabled => Volatile.Read(ref s_scope) is { Someone: true };
    /// <summary>Opens the export scope with the project's look and the user's Spyro 2 disc (<see cref="Spyro2DiscLocator"/>).</summary>
    public static Scope Use(SpyroLook look, string? spyro2Disc, string? yearOfTheDragonDisc = null) =>
        new(look == SpyroLook.Spyro2 ? spyro2Disc : null, look == SpyroLook.Hunter ? yearOfTheDragonDisc : null, look == SpyroLook.Ripto ? spyro2Disc : null);
    /// <summary>Opens the export scope for playing as Hunter, from the user's Year of the Dragon disc.</summary>
    public static Scope UseHunter(string yearOfTheDragonDisc) => new(null, yearOfTheDragonDisc, null);
    /// <summary>Opens the export scope for playing as Ripto, from the user's Spyro 2 disc.</summary>
    public static Scope UseRipto(string spyro2Disc) => new(null, null, spyro2Disc);
    /// <summary>Whether the export in progress is played as Hunter.</summary>
    public static bool AsHunter => Volatile.Read(ref s_scope) is { HunterDisc: not null };
    /// <summary>Whether the export in progress is played as Ripto.</summary>
    public static bool AsRipto => Volatile.Read(ref s_scope) is { RiptoDisc: not null };
    /// <summary>Whether somebody with moves and a weapon of his own is played (Hunter or Ripto), not Spyro in another look.</summary>
    public static bool AsSomebody => Volatile.Read(ref s_scope) is { Somebody: true };
    /// <summary>Who takes Spyro's place in the export in progress, for its notes.</summary>
    public static string Who => AsHunter ? "Hunter" : AsRipto ? "Ripto" : "Spyro 2's Spyro";
    public sealed class Scope : IDisposable
    {
        private readonly Scope? _previous;
        internal string? Spyro2Disc { get; }
        internal string? HunterDisc { get; }
        internal string? RiptoDisc { get; }
        internal bool Somebody => HunterDisc != null || RiptoDisc != null;
        internal bool Someone => Spyro2Disc != null || Somebody;
        private PlayerFigure? _figure;
        /// <summary>Hunter or Ripto, read once an export.</summary>
        internal PlayerFigure Figure => _figure ??= RiptoDisc != null ? Spyro.Editor.Core.Ripto.RiptoModel.Read(new Spyro2Disc(RiptoDisc))
            : HunterModel.Read(new Spyro.Editor.Core.Music.YearOfTheDragonDisc(HunterDisc!));
        internal List<string> LevelsWithout { get; } = [];
        internal List<(string Level, int Bytes)> Costs { get; } = [];
        internal List<(string Level, NativeSpyroLookInstall Install)> Installed { get; } = [];
        internal List<string> Reasons { get; } = [];
        internal List<string> Plain { get; } = [];
        internal List<string> Small { get; } = [];
        internal List<(string Level, LookPlan Plan)> Plans { get; } = [];
        private Spyro2SpyroModel? _model;
        /// <summary>Spyro 2's Spyro with the pieces of <see cref="Spyro2SpyroModel.MoveLevels"/>, read once an export.</summary>
        internal Spyro2SpyroModel Model => _model ??= Spyro2SpyroModel.Read(new Spyro2Disc(Spyro2Disc!), Spyro2SpyroModel.MoveLevels);
        internal Dictionary<(string, bool), Spyro.Editor.Core.Crash.CrashSpyroModel.Result> Packages { get; } = [];
        /// <summary>Objects brought into a level (by its name) get free class numbers: which class each stands for.</summary>
        internal Dictionary<(string Level, int Class), int> BroughtIn { get; } = [];
        internal Scope(string? disc, string? hunterDisc, string? riptoDisc) { Spyro2Disc = disc; HunterDisc = hunterDisc; RiptoDisc = riptoDisc; _previous = Interlocked.Exchange(ref s_scope, this); }
        public void Dispose() => Interlocked.CompareExchange(ref s_scope, _previous, this);
    }
    /// <summary>Levels of the export in progress without room for the look (they keep the game's Spyro).</summary>
    public static IReadOnlyList<string> CurrentLevelsWithout => Volatile.Read(ref s_scope)?.LevelsWithout ?? [];
    /// <summary>Levels of the export in progress whose texture memory had no room for his pictures: there he has his colours
    /// painted on, without pictures.</summary>
    /// <summary>The levels whose texture memory took Hunter's or Ripto's pictures only at half size, some or "(all)".</summary>
    public static IReadOnlyList<string> CurrentSmallPictures => Volatile.Read(ref s_scope)?.Small ?? [];
    public static IReadOnlyList<string> CurrentPlainLevels => Volatile.Read(ref s_scope)?.Plain ?? [];
    /// <summary>Why each level of <see cref="CurrentLevelsWithout"/> went without (the owner's words).</summary>
    public static IReadOnlyList<string> CurrentReasons => Volatile.Read(ref s_scope)?.Reasons ?? [];
    /// <summary>Each level's install in the export in progress (tests and research).</summary>
    public static IReadOnlyList<(string Level, NativeSpyroLookInstall Install)> CurrentInstalls => Volatile.Read(ref s_scope)?.Installed ?? [];
    /// <summary>How much of Spyro 2's Spyro each level of the export in progress holds.</summary>
    public static IReadOnlyList<(string Level, LookPlan Plan)> CurrentPlans => Volatile.Read(ref s_scope)?.Plans ?? [];
    /// <summary>What the look took in each level of the export in progress (bytes of memory).</summary>
    public static IReadOnlyList<(string Level, int Bytes)> CurrentCosts => Volatile.Read(ref s_scope)?.Costs ?? [];

    /// <summary>Why a project's look can't be built, in the owner's words (null: it can).</summary>
    public static string? WhyNot(SpyroLook look, string? spyro2Disc, bool playsAsCrash, string? yearOfTheDragonDisc = null)
    {
        if (look == SpyroLook.Hunter)
            return string.IsNullOrEmpty(yearOfTheDragonDisc) || !File.Exists(yearOfTheDragonDisc)
                ? "Playing as Hunter needs your Spyro: Year of the Dragon (USA) disc: choose it in the Year of the Dragon tab first."
                : playsAsCrash ? "Playing as Hunter and Play as Crash both draw someone else in Spyro's place: choose one of them." : null;
        if (look == SpyroLook.Ripto)
            return string.IsNullOrEmpty(spyro2Disc) || !File.Exists(spyro2Disc)
                ? "Playing as Ripto needs your Spyro 2: Ripto's Rage! (USA) disc: choose it in the Spyro 2 tab first."
                : playsAsCrash ? "Playing as Ripto and Play as Crash both draw someone else in Spyro's place: choose one of them." : null;
        if (look != SpyroLook.Spyro2) return null;
        if (string.IsNullOrEmpty(spyro2Disc) || !File.Exists(spyro2Disc))
            return "Spyro's look needs your Spyro 2: Ripto's Rage! (USA) disc: choose it in the Spyro 2 tab first.";
        if (playsAsCrash) return "Spyro's look and Play as Crash both draw someone else in Spyro's place: choose one of them.";
        return null;
    }

    /// <summary>What Create BIN says about levels that hold only part of him (nothing when every level holds all his moves).</summary>
    public static string PartNote(IReadOnlyCollection<(string Level, LookPlan Plan)> plans)
    {
        var main = plans.Where(p => p.Plan == LookPlan.Main).Select(p => p.Level).ToList();
        var swims = plans.Where(p => p.Plan == LookPlan.SwimsAndHover).Select(p => p.Level).ToList();
        if (main.Count == 0 && swims.Count == 0) return "";
        List<string> parts = [];
        if (main.Count > 0) parts.Add($"only his main moves in {string.Join(", ", main)}");
        if (swims.Count > 0) parts.Add($"only his swims and hover in {string.Join(", ", swims)}");
        return $" {Who} has {string.Join(", and ", parts)} (no memory to spare there; the game's own Spyro does the rest).";
    }

    /// <summary>What Create BIN says about levels without room (nothing when every level had room).</summary>
    public static string NoRoomNote(IReadOnlyCollection<string> levels) => levels.Count == 0 ? ""
        : $" Spyro's look: no room for {Who} in {string.Join(", ", levels)}, so the game's own Spyro shows there" +
          (GameRam.Extended ? "." : " (the 8 MB memory setting gives every level room).");

    // ---- Executable ----
    private static int Off(uint address) => checked((int)(address - UniversalExeBindings.ExeBase));
    private static uint Word(byte[] exe, uint address) => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(address)));
    private static void Put(byte[] exe, uint address, uint word) => BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(address)), word);

    /// <summary>The routine at <see cref="Host"/>; its last word (<see cref="HostPointer"/>) is the level's puppet draw.</summary>
    internal static uint[] HostCode()
    {
        static uint I(int op, int rs, int rt, int imm) => UniversalMips.EncodeI(op, rs, rt, imm);
        const int T0 = 8, T1 = 9, T3 = 11;
        uint[] code =
        [
            I(15, 0, T0, UniversalMips.Hi(HideFlag)),          // 0  lui t0
            I(35, T0, T1, UniversalMips.Lo(HideFlag)),         // 1  lw t1, the hide flag
            I(15, 0, T3, UniversalMips.Hi(HostPointer)),       // 2  lui t3
            I(35, T3, T3, UniversalMips.Lo(HostPointer)),      // 3  lw t3, the level's draw
            I(4, T1, 0, 10 - 5),                               // 4  beq t1, zero, 10: the game's Spyro
            0,                                                 // 5
            I(4, T3, 0, 10 - 7),                               // 6  beq t3, zero, 10
            0,                                                 // 7
            (uint)(T3 << 21) | 8,                              // 8  jr t3: the puppet (it returns to the renderer)
            0,                                                 // 9
            UniversalMips.EncodeJ(2, SpyroDraw),               // 10 j Spyro's drawing
            0,                                                 // 11
        ];
        var w = new uint[HostWords];
        code.CopyTo(w, 0);
        return w;
    }

    public static bool IsInstalled(byte[] exe) => Word(exe, RendererCall) == UniversalMips.EncodeJ(3, Host);

    /// <summary>Installs the renderer hook (again: no change). Refuses an executable that differs from the USA game there,
    /// or carries Play as Crash's hook.</summary>
    public static void PatchExe(byte[] exe)
    {
        if (Word(exe, SpyroDraw) != 0x3C018007)
            throw new InvalidDataException("Spyro's look and Play as Crash both draw someone else in Spyro's place: choose one of them.");
        uint[] host = HostCode();
        if (AsSomebody) TalkHost().CopyTo(host, TalkHostAt);
        if (IsInstalled(exe))
        {
            for (int i = 0; i < HostWords - 1; i++)
                if (Word(exe, Host + 4 * (uint)i) != host[i]) throw new InvalidDataException("The executable's Spyro's look hook differs from this editor's.");
            if (Word(exe, RendererCheck) != 0) throw new InvalidDataException("The executable's Spyro's look hook differs from this editor's.");
            if (AsSomebody) PatchHunter(exe);
            return;
        }
        if (!RendererPreimage.MatchesAt(exe, Off(RendererFirst)))
                throw new InvalidDataException("The executable's gameplay renderer differs from the USA game's, which Spyro's look hooks.");
        if (Convert.ToHexStringLower(SHA256.HashData(exe.AsSpan(Off(Host), 4 * HostWords))) != HostSha256)
            throw new InvalidDataException("The executable differs from the USA game where Spyro's look keeps its routine.");
        for (int i = 0; i < HostWords; i++) Put(exe, Host + 4 * (uint)i, host[i]);
        Put(exe, RendererCheck, 0);
        Put(exe, RendererCall, UniversalMips.EncodeJ(3, Host));
        if (AsSomebody) PatchHunter(exe);
    }

    // ---- A level's code ----
    private const int Zero = 0, At = 1, V0 = 2, V1 = 3, A0 = 4, A1 = 5, A2 = 6, A3 = 7, T0 = 8, T1 = 9, T2 = 10, T3 = 11, T4 = 12, T5 = 13,
        T6 = 14, T7 = 15, S0 = 16, S1 = 17, S2 = 18, S3 = 19, T8 = 24, T9 = 25, Sp = 29, Ra = 31;
    // Data (after the code): relocated?, the package, the saved model entry, the saved close-record end, Spyro's position last
    // frame, the two-entry list (the row, 0), then the row.
    /// <summary>The first word of the look's code in a level (lui zero, 0x534C: does nothing): a level that has the look.</summary>
    public const uint EntryMarker = 0x3C00534C;

    /// <summary>Whether the level (its update binding in <paramref name="exe"/>) already has the look.</summary>
    public static bool Carries(byte[] exe, int levelId, byte[] overlay)
    {
        if (!UniversalExeBindings.Read(exe, levelId).TryGetValue(UniversalExeBindings.UpdateGlobal, out var update)) return false;
        long at = (long)NativeMobySaveMap.Behind(overlay, update.Value) - UniversalOverlay.Base;
        return at >= 0 && at + 4 <= overlay.Length && BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)at)) == EntryMarker;
    }

    /// <summary>The puppet's row in the look's data.</summary>
    public const int RowOffset = 40;
    internal const int DRelocated = 0, DPackage = 4, DSavedModel = 8, DSavedEnd = 12, DPackets = 16, DHeight = 24, DLean = 28, DList = 32, DRow = 40,
        DataBytes = DRow + 0x58;

    private sealed class Asm
    {
        public readonly UniversalAsmPart Part = new();
        public void I(int op, int rs, int rt, int imm) => Part.Emit(UniversalMips.EncodeI(op, rs, rt, imm));
        public void R(int rs, int rt, int rd, int sh, int fn) => Part.Emit(((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | ((uint)sh << 6) | (uint)fn);
        public void L(string name) => Part.Label(name);
        public void Nop() => Part.Emit(0);
        public void Li(int r, int v)
        {
            if (v is >= short.MinValue and <= short.MaxValue) I(9, Zero, r, v);
            else { I(15, 0, r, (int)((uint)v >> 16)); I(13, r, r, v & 0xFFFF); }
        }
        public void La(int r, uint address) { I(15, 0, r, UniversalMips.Hi(address)); I(9, r, r, UniversalMips.Lo(address)); }
        public void LaLabel(int r, string label)
        {
            Part.Emit(UniversalMips.EncodeI(15, 0, r, 0), new(UniversalFixKind.LabelAddrHi, Label: label));
            Part.Emit(UniversalMips.EncodeI(9, r, r, 0), new(UniversalFixKind.LabelAddrLo, Label: label));
        }
        public void Lw(int rt, int rs, int off) { I(35, rs, rt, off); Nop(); }
        public void Lbu(int rt, int rs, int off) { I(36, rs, rt, off); Nop(); }
        public void LwAbs(int rt, uint address) { I(15, 0, At, UniversalMips.Hi(address)); I(35, At, rt, UniversalMips.Lo(address)); Nop(); }
        public void LbuAbs(int rt, uint address) { I(15, 0, At, UniversalMips.Hi(address)); I(36, At, rt, UniversalMips.Lo(address)); Nop(); }
        public void SwAbs(int rt, uint address) { I(15, 0, At, UniversalMips.Hi(address)); I(43, At, rt, UniversalMips.Lo(address)); }
        public void Sw(int rt, int rs, int off) => I(43, rs, rt, off);
        public void Sb(int rt, int rs, int off) => I(40, rs, rt, off);
        public void Br(int op, int rs, int rt, string label) { Part.Emit(UniversalMips.EncodeI(op, rs, rt, 0), new(UniversalFixKind.BranchLabel, Label: label)); Nop(); }
        public void Beq(int rs, int rt, string l) => Br(4, rs, rt, l);
        public void Bne(int rs, int rt, string l) => Br(5, rs, rt, l);
        public void Bgez(int rs, string l) => Br(1, rs, 1, l);
        public void Bltz(int rs, string l) => Br(1, rs, 0, l);
        public void J(string label) { Part.Emit(UniversalMips.EncodeJ(2, 0), new(UniversalFixKind.JumpLabel, Label: label)); Nop(); }
        public void Jal(string label) { Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: label)); Nop(); }
        public void Call(uint target) { Part.Emit(UniversalMips.EncodeJ(3, target)); Nop(); }
        public void Subu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x23);
        public void Addu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x21);
        public void Slt(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x2A);
        public void Move(int rd, int rs) => R(rs, Zero, rd, 0, 0x21);
        public void Ret() { Part.Emit(UniversalMips.JrRa); Nop(); }
    }

    /// <summary>A level's map from Spyro the Dragon's animations to the package's: one byte per animation id, 0xFF where the
    /// game's own Spyro shows.</summary>
    public const int MapBytes = 64;
    /// <summary>Spyro the Dragon's animation fields (USA): three parts, each a current and a next animation, their frames
    /// and a blend phase (0-15). The body: 0x80078A70/71, frames 0x80078A76/77, phase 0x80078A7C; the head 0x80078A72/73,
    /// 0x80078A78/79, 0x80078A7D (his flame plays on the head while the body goes on); a third part follows the body.</summary>
    internal const uint SpyroAnimation = 0x80078A70;
    private const int FlameAnimation = 7;
    /// <summary>The body's animations during which a flame shows Spyro 2's flame (he stands); moving, the body's shows.</summary>
    private static readonly int[] FlameStanding = [0, 3, 40];
    private const int OwnTiming = 1, HeadTiming = 2;

    /// <summary>The level's code at <paramref name="at"/> (8-aligned): an entry chained before the level's update
    /// <paramref name="levelUpdate"/>, the controller, the puppet's draw, the data with the row, then (8-aligned) the
    /// package. <paramref name="ids"/>: Spyro 2's animation of each package animation. <paramref name="swimMode"/> and
    /// <paramref name="swimFloor"/>: the swim controller's mode and swim-floor words (0: the level does not swim).
    /// <paramref name="map"/>: Spyro the Dragon's animation (<see cref="MapBytes"/> bytes) to the package's, shown in
    /// step with his own (none: only the swims and the hover).
    /// <list type="bullet">
    /// <item>The controller (the level's update, in play): relocates the package once a load, sets the hide flag and points
    /// the executable's routine at the draw.</item>
    /// <item>The draw (the gameplay renderer, in place of Spyro's own drawing): in play, paused, in the inventory and while
    /// he loses a life, it picks Spyro 2's animation from Spyro's (the swims and the hover by his movement, at their own
    /// speed; everything else by his animation, frame for frame: his current and next animation, frames and blend become
    /// the row's, scaled to Spyro 2's frame counts), places the row where Spyro is, facing his way, and draws it with the
    /// game's object pass. Where nothing is picked, and in the scenes that draw Spyro themselves, it goes on to Spyro's
    /// own drawing.</item>
    /// </list>
    /// Returns the bytes and the entry's, the draw's, the data's and the package's addresses.</summary>
    public static (byte[] Bytes, uint Entry, uint Draw, uint Data, uint Package) LevelCode(uint at, uint levelUpdate, byte[] package,
        IReadOnlyList<int> ids, uint swimMode, uint swimFloor, byte[]? map = null) => LevelCode(at, levelUpdate, package, ids, swimMode, swimFloor, map, null);

    /// <summary>The same with Hunter's own moves (<paramref name="hunter"/>: playing as Hunter; none: Spyro 2's Spyro).</summary>
    internal static (byte[] Bytes, uint Entry, uint Draw, uint Data, uint Package) LevelCode(uint at, uint levelUpdate, byte[] package,
        IReadOnlyList<int> ids, uint swimMode, uint swimFloor, byte[]? map, HunterParts? hunter)
    {
        if ((at & 7) != 0) throw new ArgumentException("The look's code starts 8-aligned.", nameof(at));
        map ??= Enumerable.Repeat((byte)0xFF, MapBytes).ToArray();
        if (map.Length != MapBytes || map.Any(m => m != 0xFF && m >= ids.Count))
            throw new ArgumentException("The look's animation map names an animation the package does not have.", nameof(map));
        var a = new Asm();
        a.L("entry");
        a.Part.Emit(EntryMarker);                                                    // lui zero, "SL": marks the look's code
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x24); a.Sw(A0, Sp, 0x10); a.Sw(A1, Sp, 0x14); a.Sw(A2, Sp, 0x18); a.Sw(A3, Sp, 0x1C);
        a.Jal("look");
        a.Lw(Ra, Sp, 0x24); a.I(35, Sp, A0, 0x10); a.I(35, Sp, A1, 0x14); a.I(35, Sp, A2, 0x18); a.I(35, Sp, A3, 0x1C);
        if (hunter == null) { a.Part.Emit(UniversalMips.EncodeJ(2, levelUpdate)); a.I(9, Sp, Sp, 0x28); }
        else
        {
            // The bow after the level's own update: only then does the game's list of near objects hold (the drawing uses its
            // memory for something else), and what the arrow hits is answered next tick, as with the game's own flame.
            a.Call(levelUpdate); a.Sw(V0, Sp, 0x20);
            a.LwAbs(T0, GameState); a.Bne(T0, Zero, "entry_done"); a.Jal("bow");
            a.L("entry_done");
            a.Lw(V0, Sp, 0x20); a.Lw(Ra, Sp, 0x24); a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x28);
        }

        // The controller (s0 the data): in play, the package relocated once, the hide flag and the routine's draw set.
        a.L("look");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, 0x18); a.Sw(S0, Sp, 0x10);
        a.LaLabel(S0, "data");
        a.LwAbs(T0, GameState); a.Bne(T0, Zero, "look_done");                       // play only
        a.Lw(T0, S0, DRelocated); a.Bne(T0, Zero, "look_ready");
        a.L("package_ref"); a.I(15, 0, A0, 0); a.I(9, A0, A0, 0);                  // la a0, the package (filled in below)
        a.Call(Relocate);
        a.Sw(V0, S0, DPackage); a.Li(T0, 1); a.Sw(T0, S0, DRelocated);
        a.L("look_ready");
        a.Li(T0, 1); a.SwAbs(T0, HideFlag);
        a.LaLabel(T0, "draw"); a.SwAbs(T0, HostPointer);
        a.L("look_done");
        a.Lw(Ra, Sp, 0x18); a.Lw(S0, Sp, 0x10);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);

        // pick: v0 = the package animation to show, or -1; v1 = how it is timed (0 Spyro's body, 1 its own, 2 his head).
        a.L("pick");
        EmitPick(a, ids, swimMode, swimFloor, map, hunter);
        a.Ret();
        if (hunter != null) EmitBow(a, hunter, swimMode);

        // swap / unswap: the model table's entry for the row's class points at the package (s0 the data).
        a.L("swap");
        a.La(T0, ModelTable + 4 * PuppetClass); a.Lw(T1, T0, 0); a.Sw(T1, S0, DSavedModel); a.Lw(T1, S0, DPackage); a.Sw(T1, T0, 0);
        a.Ret();
        a.L("unswap");
        a.La(T0, ModelTable + 4 * PuppetClass); a.Lw(T1, S0, DSavedModel); a.Sw(T1, T0, 0);
        a.Ret();

        // sync: the row's animation in step with Spyro's (s1 the pick, s2 the row, s3 the timing: body or head).
        EmitSync(a);

        // The puppet's draw, from the renderer's hook (ra: back into the renderer).
        a.L("draw");
        a.I(9, Sp, Sp, -0x30); a.Sw(Ra, Sp, 0x28); a.Sw(S0, Sp, 0x10); a.Sw(S1, Sp, 0x14); a.Sw(S2, Sp, 0x18); a.Sw(S3, Sp, 0x1C);
        a.LaLabel(S0, "data");
        a.I(9, S0, S2, DRow);
        a.Lw(T0, S0, DRelocated); a.Beq(T0, Zero, "draw_original");
        if (hunter != null) EmitTalkBegin(a);
        // In play (0), paused (2, 3, 6) and losing a life (4, 5); not loading (1) nor in the scenes with their own drawing.
        a.LwAbs(T0, GameState);
        if (hunter != null) { a.Li(T1, RescueState); a.Beq(T0, T1, "draw_state"); }
        a.I(11, T0, T1, 7); a.Beq(T1, Zero, "draw_original");
        a.Li(T1, 1); a.Beq(T0, T1, "draw_original");
        a.L("draw_state");
        a.Jal("pick");
        a.Bltz(V0, "draw_original");
        a.Move(S1, V0); a.Move(S3, V1);
        // Where Spyro is, turned as he is (his roll, pitch and facing: banking in flight).
        a.La(T0, SpyroPosition);
        foreach (int axis in new[] { 0, 4, 8 }) { a.Lw(T1, T0, axis); a.Sw(T1, S2, 0xC + axis); }
        a.LbuAbs(T1, SpyroFacing); a.Sb(T1, S2, 0x46);
        a.LbuAbs(T1, SpyroFacing - 2); a.Sb(T1, S2, 0x44);
        // Under water he leans into his way up or down, as Spyro 2 pitches him (it leans him up to 70 degrees as he dives):
        // nose down while he goes deeper, up while he rises, level otherwise, turning a little each frame of play.
        {
            int[] under = [.. new[] { Spyro2SpyroModel.Dive, Spyro2SpyroModel.UnderwaterIdle, Spyro2SpyroModel.Dash }
                .Select(id => ids.ToList().IndexOf(id)).Where(i => i >= 0)];
            a.LwAbs(T0, GameState); a.Bne(T0, Zero, "lean_apply");
            a.LwAbs(T1, SpyroPosition + 8); a.Lw(T2, S0, DHeight); a.Sw(T1, S0, DHeight); a.Subu(T4, T1, T2);  // t4: his height's step
            a.Move(T5, Zero);                                                                                   // t5: the lean to reach
            if (under.Length > 0)
            {
                a.Li(T1, OwnTiming); a.Bne(S3, T1, "lean_level");
                foreach (int i in under) { a.Li(T1, i); a.Beq(S1, T1, "lean_under"); }
                a.J("lean_level");
                a.L("lean_under");
                a.I(10, T4, T1, -LeanStep); a.Beq(T1, Zero, "lean_notdown"); a.Li(T5, -Lean); a.L("lean_notdown");
                a.Li(T6, LeanStep); a.Slt(T1, T6, T4); a.Beq(T1, Zero, "lean_notup"); a.Li(T5, Lean); a.L("lean_notup");
                a.L("lean_level");
            }
            a.I(32, S0, T6, DLean); a.Nop();                                                                    // lb t6, the lean now
            a.Subu(T1, T5, T6);
            a.I(10, T1, T2, -LeanTurn); a.Beq(T2, Zero, "lean_notless"); a.I(9, T6, T6, -LeanTurn); a.J("lean_store"); a.L("lean_notless");
            a.Li(T2, LeanTurn); a.Slt(T2, T2, T1); a.Beq(T2, Zero, "lean_reach"); a.I(9, T6, T6, LeanTurn); a.J("lean_store");
            a.L("lean_reach"); a.Move(T6, T5);
            a.L("lean_store"); a.Sb(T6, S0, DLean);
            a.L("lean_apply");
            a.I(32, S0, T6, DLean); a.Nop(); a.LbuAbs(T7, SpyroFacing - 1); a.Addu(T6, T6, T7); a.Sb(T6, S2, 0x45);   // his pitch and the lean
        }
        // The animation: the swims and the hover at their own speed (advanced by the game's step in play), the rest in step
        // with Spyro's own.
        if (hunter != null)
        {
            a.Li(T0, DrivenTiming); a.Bne(S3, T0, "draw_notdriven"); EmitHunterDriven(a, hunter); a.J("draw_now");
            a.L("draw_notdriven");
        }
        a.Li(T0, OwnTiming); a.Bne(S3, T0, "draw_synced");
        a.Lbu(T0, S2, 0x3D); a.Beq(T0, S1, "own_same");
        if (hunter != null) EmitHunterChange(a, hunter);
        else { a.Sb(S1, S2, 0x3C); a.Sb(S1, S2, 0x3D); a.Sb(Zero, S2, 0x3E); a.Li(T1, 1); a.Sb(T1, S2, 0x3F); a.Sb(Zero, S2, 0x40);
        a.LaLabel(T1, "speeds"); a.Addu(T1, T1, S1); a.Lbu(T1, T1, 0); a.Sb(T1, S2, 0x41); }
        a.L("own_same");
        if (hunter != null) EmitHunterSpeed(a);
        a.LwAbs(T0, GameState);
        if (hunter != null) { a.Li(T1, RescueState); a.Beq(T0, T1, "own_step"); }
        a.Bne(T0, Zero, "own_inside");
        a.L("own_step");
        a.Jal("swap");
        a.I(9, S0, A0, DList); a.Move(A1, Zero); a.Call(Animate);
        a.Jal("unswap");
        // The game's step into another movement goes one frame on without asking whether there is one (its own always start at
        // the first): legs taken over at the last frame would show what lies behind the movement, and crash the drawing.
        a.L("own_inside");
        a.Lbu(T0, S2, 0x3D); a.LaLabel(T1, "frames2"); a.Addu(T1, T1, T0); a.Lbu(T1, T1, 0);
        a.Lbu(T0, S2, 0x3F); a.R(T0, T1, At, 0, 0x2B); a.Bne(At, Zero, "draw_now"); a.Sb(Zero, S2, 0x3F);
        a.J("draw_now");
        a.L("draw_synced");
        a.Jal("sync");
        a.L("draw_now");
        // Spyro's own drawing still runs for what it does besides drawing him (his head's place, which his flame starts
        // from; the stars over a hurt or dazed head): his body's faces it adds (Gouraud polygons, GPU codes 0x30-0x3F) are
        // emptied again: each such packet it wrote (from the packet pointer before to the one after) gets a word count
        // of 0, so the GPU's list passes over it. Its other packets (the stars) stay.
        if (hunter != null) { UnlessTalk(a, "draw_his"); a.J("empty_done"); a.L("draw_his"); }
        a.LwAbs(T0, PacketPointer); a.Sw(T0, S0, DPackets);
        a.Call(SpyroDraw);
        a.Lw(T0, S0, DPackets); a.LwAbs(T1, PacketPointer);
        a.L("empty_next");
        a.R(T0, T1, T2, 0, 0x2B); a.Beq(T2, Zero, "empty_done");                  // sltu: below the pointer after?
        a.Lbu(T3, T0, 3); a.Beq(T3, Zero, "empty_skip");                          // its word count (0: a bare link)
        a.Lbu(T4, T0, 7); a.I(12, T4, T4, 0xF0); a.Li(T5, 0x30); a.Bne(T4, T5, "empty_skip");
        a.Sb(Zero, T0, 3);
        a.L("empty_skip");
        a.R(0, T3, T3, 2, 0); a.Addu(T0, T0, T3); a.I(9, T0, T0, 4); a.J("empty_next");
        a.L("empty_done");
        // The game's object pass on a list of just the row (the close-record end put back after).
        a.LwAbs(T7, CloseRecordsEnd); a.Sw(T7, S0, DSavedEnd);
        a.Jal("swap");
        a.La(A1, ObjectList);
        a.I(9, S0, T0, DRow); a.Sw(T0, A1, 0);
        if (hunter != null) EmitHunterRows(a, hunter);
        a.Part.Emit(UniversalMips.EncodeJ(3, ObjectPass)); a.Sw(Zero, A1, 4);      // the list: the row, then the end
        a.La(A0, ObjectList); a.Move(A1, Zero); a.Part.Emit(UniversalMips.EncodeJ(3, ListClear)); a.Li(A2, ObjectListBytes);
        a.Call(ObjectDraw);
        a.Jal("unswap");
        a.Lw(T7, S0, DSavedEnd); a.SwAbs(T7, CloseRecordsEnd);
        if (hunter != null) EmitTalkEnd(a);
        a.Lw(Ra, Sp, 0x28); a.Lw(S0, Sp, 0x10); a.Lw(S1, Sp, 0x14); a.Lw(S2, Sp, 0x18); a.Lw(S3, Sp, 0x1C);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x30);
        // The game's own Spyro: on to his drawing, which returns into the renderer.
        a.L("draw_original");
        a.Lw(Ra, Sp, 0x28); a.Lw(S0, Sp, 0x10); a.Lw(S1, Sp, 0x14); a.Lw(S2, Sp, 0x18); a.Lw(S3, Sp, 0x1C);
        a.Part.Emit(UniversalMips.EncodeJ(2, SpyroDraw)); a.I(9, Sp, Sp, 0x30);

        // Tables: the animations' own speeds (header +0xC) and stored frames (header +0), and the map.
        int Header(int i) => BinaryPrimitives.ReadInt32LittleEndian(package.AsSpan(0x38 + 4 * i));
        void Bytes(string label, IEnumerable<byte> values)
        {
            var list = values.ToList();
            while (list.Count % 4 != 0) list.Add(0);
            a.L(label);
            for (int i = 0; i < list.Count; i += 4) a.Part.Emit((uint)(list[i] | list[i + 1] << 8 | list[i + 2] << 16 | list[i + 3] << 24));
        }
        var speeds = ids.Select((_, i) => package[Header(i) + 0xC]).ToList();
        Bytes("speeds", speeds);
        Bytes("frames2", ids.Select((_, i) => (byte)Math.Min(255, (int)BinaryPrimitives.ReadUInt16LittleEndian(package.AsSpan(Header(i))))));
        Bytes("map", map);
        if (hunter != null)
        {
            Bytes("own", hunter.Own); Bytes("paces", hunter.Paces); Bytes("least", hunter.Least);
            Bytes("shot", ShotTicks.SelectMany(t => new[] { t.Frame, t.Blend }));
            EmitTargets(a, hunter);
            EmitHunterData(a, hunter);
        }

        a.L("data");
        byte[] data = new byte[DataBytes];
        PuppetRow.CopyTo(data, DRow);
        data[DRow + 0x41] = speeds[0];
        for (int i = 0; i < DataBytes; i += 4) a.Part.Emit(BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i)));
        var (code, labels) = UniversalBehaviorBundleBuilder.Assemble([a.Part], at);
        uint dataAt = labels["data"];
        BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan((int)(dataAt - at) + DList), dataAt + DRow);
        int packageOffset = (code.Length + 7) & ~7;
        uint packageAt = at + (uint)packageOffset;
        int reference = (int)(labels["package_ref"] - at);
        BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan(reference), UniversalMips.EncodeI(15, 0, A0, UniversalMips.Hi(packageAt)));
        BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan(reference + 4), UniversalMips.EncodeI(9, A0, A0, UniversalMips.Lo(packageAt)));
        byte[] all = new byte[packageOffset + package.Length];
        code.CopyTo(all, 0); package.CopyTo(all, packageOffset);
        return (all, labels["entry"], labels["draw"], dataAt, packageAt);
    }

    /// <summary>pick: v0 = the package animation to show now, or -1 for the game's own Spyro; v1 = how it is timed
    /// (t registers only).</summary>
    private static void EmitPick(Asm a, IReadOnlyList<int> ids, uint swimMode, uint swimFloor, byte[] map, HunterParts? hunter = null)
    {
        int Index(int id) { for (int i = 0; i < ids.Count; i++) if (ids[i] == id) return i; return -1; }
        if (hunter != null) EmitHunterPick(a, hunter, swimMode);
        a.LwAbs(T0, MovementState);
        a.Li(V1, OwnTiming);
        if (swimMode != 0 && Index(Spyro2SpyroModel.Dive) >= 0)
        {
            a.LwAbs(T2, swimMode);                                             // the swim mode: 1 on the surface, 2 under water
            a.LwAbs(T3, GroundSpeed);
            a.Li(T1, 2); a.Bne(T2, T1, "pick_notunder");
            // Under the water (the glide states 15 and 23).
            a.I(9, T0, T1, -15); a.Beq(T1, Zero, "pick_under");
            a.I(9, T0, T1, -23); a.Bne(T1, Zero, "pick_hover");
            a.L("pick_under");
            // What the swim controller makes of the buttons (it has taken them from the game by now, and lets a stroke end):
            // □ swims fast, ✕ swims; neither, he drifts (his speed only slowly falls), except while the dive takes him down.
            a.LwAbs(T4, swimMode + NativeSwimming.UnderThrustOffset);
            a.I(12, T4, T1, ButtonSquare); a.Li(V0, Index(Spyro2SpyroModel.Dash)); a.Bne(T1, Zero, "pick_done");
            a.I(12, T4, T1, ButtonCross); a.Li(V0, Index(Spyro2SpyroModel.Dive)); a.Bne(T1, Zero, "pick_done");
            a.LwAbs(T4, swimMode + NativeSwimming.TimerOffset); a.I(10, T4, T1, NativeSwimming.PlungeFrames + 1); a.Bne(T1, Zero, "pick_done");
            a.Li(V0, Index(Spyro2SpyroModel.UnderwaterIdle)); a.J("pick_done");
            a.L("pick_notunder");
            a.Li(T1, 1); a.Bne(T2, T1, "pick_hover");
            // On the surface: not in the air (5, 6, 15, 16, 23: a jump out), close above the swim floor. (Every ground state:
            // the swim controller's float and swim take his standing, waiting, stopping and walking states, 0-4, 18, 21, 39.)
            foreach (int air in new[] { 5, 6, 15, 16, 23 }) { a.I(9, T0, T1, -air); a.Beq(T1, Zero, "pick_hover"); }
            a.LwAbs(T4, SpyroPosition + 8); a.LwAbs(T5, swimFloor); a.Subu(T4, T4, T5);
            a.I(10, T4, T1, OnSurfaceHeight); a.Beq(T1, Zero, "pick_hover");
            a.I(10, T3, T1, SurfaceMoving); a.Li(V0, Index(Spyro2SpyroModel.SurfaceSwim)); a.Beq(T1, Zero, "pick_done");
            a.Li(V0, Index(Spyro2SpyroModel.SurfaceIdle)); a.J("pick_done");
        }
        a.L("pick_hover");
        if (Index(Spyro2SpyroModel.Hover) >= 0)
        {
            a.Li(T1, HoverState); a.Bne(T0, T1, "pick_moves");
            a.LbuAbs(T1, HoverAnimationByte); a.Li(T2, HoverFlap); a.Bne(T1, T2, "pick_moves");
            a.Li(V0, Index(Spyro2SpyroModel.Hover)); a.J("pick_done");
        }
        a.L("pick_moves");
        a.Move(V1, Zero);
        if (map[FlameAnimation] != 0xFF && hunter == null)
        {
            // Flaming while he stands (the flame plays on his head): Spyro 2's flame, in step with the head.
            a.LbuAbs(T1, SpyroAnimation + 3); a.Li(T2, FlameAnimation); a.Bne(T1, T2, "pick_body");
            a.LbuAbs(T1, SpyroAnimation + 1);
            foreach (int stand in FlameStanding) { a.Li(T2, stand); a.Beq(T1, T2, "pick_flame"); }
            a.J("pick_body");
            a.L("pick_flame");
            a.Li(V0, map[FlameAnimation]); a.Li(V1, HeadTiming); a.J("pick_done");
        }
        // Everything else: the body's next animation, through the map.
        a.L("pick_body");
        a.LbuAbs(T1, SpyroAnimation + 1);
        a.I(11, T1, T2, MapBytes); a.Beq(T2, Zero, "pick_none");
        a.LaLabel(T2, "map"); a.Addu(T2, T2, T1); a.Lbu(V0, T2, 0);
        if (hunter != null) { a.LaLabel(T2, "own"); a.Addu(T2, T2, V0); a.Lbu(V1, T2, 0); }
        a.Li(T3, 0xFF); a.Bne(V0, T3, "pick_done");
        a.L("pick_none");
        a.Li(V0, -1);
        a.L("pick_done");
    }

    /// <summary>sync: the row's current and next animation, frames and blend from Spyro's (his body's, or his head's for
    /// the flame), each frame scaled from his animation's frame count (his package's header) to the package's. One
    /// animation going on frame by frame keeps its place to a sixteenth of a frame, so a shorter Spyro 2 animation still
    /// moves smoothly.</summary>
    private static void EmitSync(Asm a)
    {
        int n = 0;
        // dst = the frames of Spyro's animation in register anim (his package, class 0's model; 1 when he has none).
        void Frames1(int anim, int dst)
        {
            string zero = $"f1zero{n}", ok = $"f1ok{n}"; n++;
            a.LwAbs(dst, ModelTable);
            a.R(0, anim, At, 2, 0); a.Addu(dst, dst, At); a.Lw(dst, dst, 0x38);
            a.Beq(dst, Zero, zero);
            a.I(37, dst, dst, 0); a.Nop();                                    // lhu: the header's frame count
            a.Bne(dst, Zero, ok);
            a.L(zero); a.Li(dst, 1);
            a.L(ok);
        }
        void Frames2(int index, int dst) { a.LaLabel(dst, "frames2"); a.Addu(dst, dst, index); a.Lbu(dst, dst, 0); }
        void Scale(int frame, int n2, int n1, int dst)                         // dst = frame * n2 / n1, below n2
        {
            string ok = $"scaleok{n}"; n++;
            a.R(frame, n2, 0, 0, 0x19); a.R(0, 0, dst, 0, 0x12); a.Nop(); a.Nop();   // multu, mflo
            a.R(dst, n1, 0, 0, 0x1B); a.R(0, 0, dst, 0, 0x12); a.Nop(); a.Nop();     // divu, mflo
            a.R(dst, n2, At, 0, 0x2B); a.Bne(At, Zero, ok); a.I(9, n2, dst, -1); a.L(ok);
        }
        a.L("sync");
        a.La(T0, SpyroAnimation);
        a.Lbu(T9, T0, 0xC);                                                   // the body's blend
        a.Li(T1, HeadTiming); a.Bne(S3, T1, "sync_fields");
        a.Lbu(T9, T0, 0xD);                                                   // the head's
        a.I(9, T0, T0, 2);
        a.L("sync_fields");
        a.Lbu(A0, T0, 0); a.Lbu(A1, T0, 1); a.Lbu(A2, T0, 6); a.Lbu(A3, T0, 7);  // current, next, their frames
        a.Move(T5, S1);                                                       // the next animation's: the pick
        // The current animation's (one the map does not have: the next's, at its frame).
        a.I(11, A0, T1, MapBytes); a.Beq(T1, Zero, "sync_alone");
        a.LaLabel(T1, "map"); a.Addu(T1, T1, A0); a.Lbu(T4, T1, 0);
        a.Li(T1, 0xFF); a.Bne(T4, T1, "sync_have");
        a.L("sync_alone");
        a.Move(T4, T5); a.Move(A0, A1); a.Move(A2, A3);
        a.L("sync_have");
        a.Bne(A0, A1, "sync_cross");
        a.I(9, A2, T1, 1); a.Bne(T1, A3, "sync_cross");
        // One animation, frame by frame: its place in sixteenths of a frame, scaled.
        Frames1(A0, T8); Frames2(T4, T7);
        a.R(0, A2, T6, 4, 0); a.Addu(T6, T6, T9);                            // frame * 16 + blend
        a.R(T6, T7, 0, 0, 0x19); a.R(0, 0, T6, 0, 0x12); a.Nop(); a.Nop();
        a.R(T6, T8, 0, 0, 0x1B); a.R(0, 0, T6, 0, 0x12); a.Nop(); a.Nop();
        a.R(0, T6, T1, 4, 2);                                                 // srl: its frame
        a.I(12, T6, T2, 15); a.R(0, T2, T2, 2, 0);                            // its blend (0-60)
        a.R(T1, T7, At, 0, 0x2B); a.Bne(At, Zero, "sync_inside"); a.I(9, T7, T1, -1); a.L("sync_inside");
        a.I(9, T1, T3, 1); a.R(T3, T7, At, 0, 0x2B); a.Bne(At, Zero, "sync_store1"); a.Move(T3, T1);
        a.L("sync_store1");
        a.Sb(T4, S2, 0x3C); a.Sb(T4, S2, 0x3D); a.Sb(T1, S2, 0x3E); a.Sb(T3, S2, 0x3F); a.Sb(T2, S2, 0x40);
        a.Ret();
        // Two animations (or a loop's turn): each frame scaled, the blend as his.
        a.L("sync_cross");
        Frames1(A0, T8); Frames2(T4, T7); Scale(A2, T7, T8, T1);
        Frames1(A1, T8); Frames2(T5, T7); Scale(A3, T7, T8, T3);
        a.R(0, T9, T2, 2, 0);
        a.Sb(T4, S2, 0x3C); a.Sb(T5, S2, 0x3D); a.Sb(T1, S2, 0x3E); a.Sb(T3, S2, 0x3F); a.Sb(T2, S2, 0x40);
        a.Ret();
    }

    /// <summary>Adds the look to one level of the game Create BIN makes: its pictures into the level's free texture memory
    /// (<paramref name="protectedVram"/>: the places the level's own things read), its code and model after the level's code,
    /// the level's update binding in <paramref name="exe"/> to its entry and the copy buffer past it. Refuses, in the owner's
    /// words, a level that would no longer fit the game's memory (or its texture memory).</summary>
    public static NativeSpyroLookInstall Install(byte[] exe, int levelId, byte[] overlay, byte[] levelData, string levelName,
        CrashSpyroModelPackage model, IEnumerable<(long Offset, int Length)> protectedVram)
    {
        var bindings = UniversalExeBindings.Read(exe, levelId);
        var ov = new UniversalOverlay(overlay, bindings);
        uint copy = ov.CopyBuffer, update = ov.Update;
        if (update < UniversalOverlay.Base || update >= copy || copy - UniversalOverlay.Base > overlay.Length)
            throw new InvalidDataException($"{levelName}'s own code is not laid out as Create BIN makes it, so Spyro's look can't be added.");
        // His pictures, into the level's free texture memory.
        byte[] data = levelData.ToArray();
        byte[] package = model.Package.ToArray();
        var dest = new UniversalLevelData(data);
        bool textured = UniversalAssetImport.TextureDescriptorOffsets(package).Count > 0;
        try { if (textured) UniversalAssetImport.ImportTextures(package, model.Vram, dest.Vram(), new UniversalVramAllocator(protectedVram)); }
        catch (InvalidDataException e)
        {
            throw new NoPictureRoomException($"{levelName} has no room in its texture memory for {Who}'s pictures ({e.Message}).");
        }
        var hunter = model.Hunter;
        if (hunter?.Glow is { } glow)
        {
            // Where the level has the colours of his eyes now.
            byte[] vram = dest.Vram().ToArray();
            int Place(int field) => BinaryPrimitives.ReadUInt16LittleEndian(package.AsSpan(field + 2));
            int clut = UniversalAssetImport.TextureDescriptorOffsets(package).Select(Place).Distinct().First(c => vram.AsSpan((c >> 6) * 1024 + (c & 63) * 32 - 1024, GlowingEyes.PaletteBytes).SequenceEqual(glow.Own));
            hunter = hunter with { EyePlace = ((clut & 63) * 16, clut >> 6) };
        }
        var (bytes, bound, newCopy, bytesOfCode, entry, draw, dataAt, packageAt) = LayCode(overlay, update, copy, package, model.Animations, model.SwimMode, model.SwimFloor, model.Map, hunter);
        var after = new UniversalLevelData(data);
        if (!GameRam.Fits(after, newCopy))
            throw new InvalidDataException($"{levelName} has no room for {Who}: he needs {bytesOfCode.Length:N0} bytes and the level would then be " +
                $"{GameRam.Shortfall(after, newCopy):N0} bytes over the {(GameRam.Extended ? "8 MB layout's" : "PlayStation's")} memory.");
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.UpdateGlobal], bound);
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.CopyBufferGlobal], newCopy);
        return new(bytes, data, model.Animations, bytesOfCode.Length - package.Length, package.Length, -GameRam.Shortfall(after, newCopy))
            { Addresses = (entry, draw, dataAt, packageAt, model.SwimMode), Update = bound };
    }

    /// <summary>The level's code with the look's code after it (<see cref="Install"/> without the pictures, the memory check and the
    /// executable): the new overlay, what the update binding is to point at, the new copy buffer, the look's code and where its
    /// parts are (<see cref="LevelCode"/>). The update keeps what the game finds through it: the sign marker 12 bytes before
    /// it, and the save map's head at it (a level whose rows are saved through a map, <see cref="NativeMobySaveMap.Head"/>:
    /// without it the level's collected bits land on their physical rows and the inventory's orb/egg column counts none).</summary>
    public static (byte[] Overlay, uint Update, uint CopyBuffer, byte[] Code, uint Entry, uint Draw, uint Data, uint Package) LayCode(byte[] overlay,
        uint update, uint copy, byte[] package, IReadOnlyList<int> animations, uint swimMode, uint swimFloor, byte[]? map = null) =>
        LayCode(overlay, update, copy, package, animations, swimMode, swimFloor, map, null);

    private static (byte[] Overlay, uint Update, uint CopyBuffer, byte[] Code, uint Entry, uint Draw, uint Data, uint Package) LayCode(byte[] overlay,
        uint update, uint copy, byte[] package, IReadOnlyList<int> animations, uint swimMode, uint swimFloor, byte[]? map, HunterParts? hunter)
    {
        byte[] code = [];
        uint entry = 0, draw = 0, data = 0, packageAt = 0;
        var laid = NativeLevelProgram.Lay(overlay, update, copy, at =>
        {
            (code, entry, draw, data, packageAt) = LevelCode(at, update, package, animations, swimMode, swimFloor, map, hunter);
            return (code, entry);
        });
        return (laid.Overlay, laid.Update, laid.CopyBuffer, code, entry, draw, data, packageAt);
    }

    /// <summary>A level's texture memory has no room for his pictures (the look then paints his colours on).</summary>
    public sealed class NoPictureRoomException(string message) : Exception(message);

    /// <summary>Spyro 2's Spyro as the package a level gets, with the animations it can show, his pictures' image, and the
    /// swim controller's words to read (0 where the level does not swim).</summary>
    /// <paramref name="Map"/>: Spyro the Dragon's animations to the package's (<see cref="LevelMoves"/>; none: the swims and the
    /// hover only).
    public sealed record CrashSpyroModelPackage(byte[] Package, byte[] Vram, IReadOnlyList<int> Animations, uint SwimMode, uint SwimFloor,
        byte[]? Map = null)
    {
        /// <summary>Hunter's own moves, when he is the one played.</summary>
        internal HunterParts? Hunter { get; init; }
    }

    /// <summary>His pictures' image with Spyro's colours (part key: colour, Spyro the Dragon's parts) on his Spyro 2 palettes
    /// (<see cref="Spyro2SpyroColours"/>, the same parts); his own image when there are none.</summary>
    public static byte[] Pictures(byte[] vram, IReadOnlyDictionary<string, (byte R, byte G, byte B)> colours)
    {
        if (colours.Count == 0) return vram;
        byte[] palettes = Spyro2SpyroColours.Recolour(Spyro2SpyroColours.Read(vram),
            colours.ToDictionary(c => c.Key, c => new Spyro.Editor.Core.Primitives.ColorRgba(c.Value.R, c.Value.G, c.Value.B)));
        byte[] result = vram.ToArray();
        int bytes = palettes.Length / Spyro2SpyroColours.PaletteCount;
        for (int k = 0; k < Spyro2SpyroColours.PaletteCount; k++)
            palettes.AsSpan(k * bytes, bytes).CopyTo(result.AsSpan(Spyro2SpyroColours.VramOffset(k)));
        return result;
    }

    /// <summary>The places of a level's texture memory its own things read (the texture ownership scan of the level as it
    /// is now); where the scan can't read the level (a level the original game does not have), every byte that is not zero.</summary>
    public static IReadOnlyList<(long Offset, int Length)> ProtectedVram(string originalUSA, LevelDefinition level, byte[] levelData)
    {
        try
        {
            return [.. NativeTexturePageOwnershipScanner.ScanExcludingResidentClasses(originalUSA, level, new HashSet<int>(), levelData)
                .ProtectedRanges.Select(r => ((long)r.Offset, r.Length))];
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException or IndexOutOfRangeException)
        {
            return NonZeroVram(levelData);
        }
    }

    /// <summary>Every byte of a level's texture memory that is not zero (a level the scan can't read: the new world's).</summary>
    public static IReadOnlyList<(long Offset, int Length)> NonZeroVram(byte[] levelData)
    {
        var vram = new UniversalLevelData(levelData).Vram();
        List<(long, int)> taken = [];
        for (int i = 0; i < vram.Length;)
        {
            if (vram[i] == 0) { i++; continue; }
            int s = i; while (i < vram.Length && vram[i] != 0) i++;
            taken.Add((s, i - s));
        }
        return taken;
    }

    /// <summary>The export step: with the look on, every listed level gets it (the most of Spyro 2's moves its memory has room
    /// for, <see cref="LookPlan"/>; its swims where it swims, the hover flap where Hover is on), the executable its hook. Levels
    /// without room keep the game's Spyro and are noted in the scope. Nothing happens with the look off.</summary>
    public static Task ApplyForExportAsync(string originalUSA, IDictionary<int, byte[]> replacements, Func<int, byte[]> entryBytes,
        byte[] exe, IEnumerable<LevelDefinition> levels, CancellationToken token = default) => Task.Run(() =>
    {
        if (Volatile.Read(ref s_scope) is not { Someone: true } scope) return;
        bool any = false;
        foreach (var level in levels)
        {
            token.ThrowIfCancellationRequested();
            if (level.SourceWadEntry < 1) continue;
            byte[] Current(int entry) => replacements.TryGetValue(entry, out var bytes) ? bytes : entryBytes(entry);
            byte[] overlay = Current(level.SourceWadEntry - 1), data = Current(level.SourceWadEntry);
            if (Carries(exe, level.LevelId, overlay)) { any = true; continue; }                // an earlier step added it
            uint CopyBuffer() => UniversalExeBindings.Read(exe, level.LevelId)[UniversalExeBindings.CopyBufferGlobal].Value;
            uint copy = CopyBuffer();
            var installed = InstallBest(scope, exe, level.LevelId, level.Key, level.DisplayName, overlay, data, ProtectedVram(originalUSA, level, data));
            if (installed == null) continue;
            GameRam.Current?.AddedByChoice(level.LevelId, (long)UniversalMobyComposer.RuntimeEnd(new UniversalLevelData(installed.LevelData), CopyBuffer()) -
                UniversalMobyComposer.RuntimeEnd(new UniversalLevelData(data), copy));
            replacements[level.SourceWadEntry - 1] = installed.Overlay;
            replacements[level.SourceWadEntry] = installed.LevelData;
            any = true;
        }
        if (!any) return;
        PatchExe(exe);
        // His face turns on the life counter in every level: the shared models'.
        if (scope.Somebody)
            replacements[HunterHead.SharedEntry] = HunterHead.Put(replacements.TryGetValue(HunterHead.SharedEntry, out var shared) ? shared : entryBytes(HunterHead.SharedEntry), scope.Figure);
    }, token);

    /// <summary>Notes the class numbers a level's brought objects got (<paramref name="level"/>: its name), and what they stand for.</summary>
    internal static void NoteClasses(string level, IEnumerable<(int Class, int Original)> classes)
    {
        if (Volatile.Read(ref s_scope) is not { Somebody: true } scope) return;
        foreach (var (c, original) in classes) scope.BroughtIn[(level, c)] = original;
    }

    /// <summary>A level of the new world (slots 70-74, NativeNewWorldExport) with the look, on its template's bindings in
    /// <paramref name="exe"/> (the level window keeps them per level); null with the look off or without room (noted in the
    /// scope). The executable's hook is the finished game's (<see cref="PatchExe"/>).</summary>
    public static NativeSpyroLookInstall? ApplyToWorldLevel(byte[] exe, int templateLevelId, string name, byte[] overlay, byte[] data) =>
        Volatile.Read(ref s_scope) is { Someone: true } scope && !Carries(exe, templateLevelId, overlay)
            ? InstallBest(scope, exe, templateLevelId, "", name, overlay, data, NonZeroVram(data)) : null;

    /// <summary>One level's look: the first <see cref="LookPlan"/> its memory has room for (his pictures where its texture
    /// memory has room, painted otherwise). Records it in the scope; null (and the reason noted) when nothing fits.</summary>
    private static NativeSpyroLookInstall? InstallBest(Scope scope, byte[] exe, int levelId, string key, string name, byte[] overlay, byte[] data,
        IReadOnlyList<(long Offset, int Length)> protectedVram)
    {
        if (scope.Somebody) return InstallHunter(scope, exe, levelId, name, overlay, data, protectedVram);
        var model = scope.Model;
        var available = model.Available.ToHashSet();
        bool hover = NativeHover.Enabled;
        var swim = NativeSwimming.InstalledController(exe, levelId, overlay);
        var spyro1 = LevelAnimations(data);
        int ownTimed = (swim != null ? SwimAnimations.Count : 0) + (hover ? 1 : 0);
        // Spyro's colours (Game Settings), the level's own when it has some: his Spyro 2 palettes take them too.
        var colours = NativeSpyroColours.Current is { } paint
            ? paint.Levels.TryGetValue(key, out var own) ? own : paint.Colours
            : new Dictionary<string, (byte R, byte G, byte B)>();
        string look = string.Join(";", colours.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value.R},{c.Value.G},{c.Value.B}"));
        string? reason = null;
        foreach (var plan in Enum.GetValues<LookPlan>())
        {
            var (ids, map) = LevelMoves(spyro1, available, swim != null, hover, plan);
            if (ids.Count == 0) continue;
            CrashSpyroModelPackage Package(bool textured)
            {
                var cacheKey = (string.Join(",", ids) + "|" + ownTimed + "|" + plan + "|" + look, textured);
                if (!scope.Packages.TryGetValue(cacheKey, out var built))
                    scope.Packages[cacheKey] = built = model.Package([.. ids.Select((id, i) => new Spyro2SpyroModel.Pick(id, i < ownTimed ? 1 : PlanStep(plan, model.Frames(id).Count)))],
                        Pictures(model.Vram, colours), textured: textured);
                return new(built.Package, built.Vram, ids, swim?.Mode ?? 0, swim?.Floor ?? 0, map);
            }
            byte[] tryExe = exe.ToArray();
            try
            {
                NativeSpyroLookInstall installed;
                bool plain = false;
                try { installed = Install(tryExe, levelId, overlay, data, name, Package(true), protectedVram); }
                catch (NoPictureRoomException)
                {
                    // His pictures don't fit the level's texture memory: his colours painted on, without pictures.
                    tryExe = exe.ToArray();
                    installed = Install(tryExe, levelId, overlay, data, name, Package(false), protectedVram);
                    plain = true;
                }
                tryExe.CopyTo(exe, 0);
                if (plain) scope.Plain.Add(name);
                scope.Costs.Add((name, installed.CodeBytes + installed.PackageBytes));
                scope.Installed.Add((name, installed));
                scope.Plans.Add((name, plan));
                return installed;
            }
            catch (Exception e) when (e is InvalidDataException or NoPictureRoomException) { reason ??= e.Message; }
        }
        if (reason != null) { scope.LevelsWithout.Add(name); scope.Reasons.Add(reason); }
        return null;
    }
}
