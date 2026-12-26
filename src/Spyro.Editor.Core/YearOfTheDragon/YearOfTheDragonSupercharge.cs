using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Year of the Dragon (USA Rev 1): the supercharge (states 61 and 25, <see cref="SuperchargeProgram"/>) in a level
/// whose own code has none.
/// <list type="bullet">
/// <item>Measured: on supercharge ground (kind type 2) a charging Spyro (state 13) gets the executable's flag 0x800705CC, and
/// his charge then goes into state 61 (and 25 for its jump); the states' cases are only in Molten Crater's and Icy Peak's
/// code. Forcing the flag in Molten Crater's main area put him in state 61 showing animation 61, which only the areas with
/// supercharge ground (their models) and the speedways carry: the game stopped drawing him. So the level needs the code and
/// both pieces.</item>
/// <item>The cases are Icy Peak's (<see cref="CodeDonor"/>: they reach nothing but their own function's end, the executable
/// and the overlay header's words every level has), copied into whole sectors added after the overlay's end word (stored
/// plain, outside the code the game checks); the header's five hooks (0x2C enter, 0x1C, 0x20, 0x28, 0x30) are sent to the
/// wrappers, which go on to the level's own functions for every other state (and to the sinking's wrappers when Create BIN
/// gave the level Spyro's sinking first).</item>
/// <item>Pieces 61 (6,084 bytes) and 25 (4,332 bytes) are brought from Mushroom Speedway's main area (<see cref="PieceDonor"/>,
/// the same pieces the supercharge areas load) into the main area's model list slot 0, before its end word.</item>
/// </list></summary>
public static class YearOfTheDragonSupercharge
{
    public const int CodeDonor = 10, PieceDonor = 5;
    public const uint StateWord = 0x80070450;
    public const int Sector = 2048;
    public static readonly IReadOnlyList<int> Pieces = [SuperchargeProgram.RunState, SuperchargeProgram.JumpState];
    /// <summary>The hooks' places in the overlay's header, in the program's order (the enter hook first).</summary>
    public static readonly IReadOnlyList<int> HeaderHooks = [0x2C, 0x1C, 0x20, 0x28, 0x30];
    private const uint Base = YearOfTheDragonForeignWriter.OverlayBase;

    private static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    /// <summary>A word of a level's code as the game holds it once loaded (the stored words from +0x1000 to the end word
    /// XORed back); null outside it.</summary>
    public static uint? Decoded(byte[] overlay, uint address)
    {
        if (address < Base || address + 4 > Base + (uint)overlay.Length) return null;
        int at = (int)(address - Base);
        uint w = U32(overlay, at), end = U32(overlay, 4);
        return at >= YearOfTheDragonForeignWriter.XorStart && address < end ? w ^ end : w;
    }

    /// <summary>Whether the level supercharges Spyro with its own code: its enter hook's switch has a case for state 61
    /// (Molten Crater, Icy Peak, and the speedways, which use it otherwise).</summary>
    public static bool Native(byte[] release)
    {
        if (release.Length < 0x40) return false;
        uint enter = U32(release, 0x2C);
        return StateCopy.Find(a => Decoded(release, a), enter) is { } sw && StateCopy.Has(sw, SuperchargeProgram.RunState);
    }

    public static bool Carries(byte[] overlay) => SuperchargeProgram.Find(overlay) >= 0;

    /// <summary>Whether a main area's new ground has supercharge ground (a random level's supercharge track).</summary>
    public static bool HasGround(YotdNewGround? ground) => ground?.Kinds is { } kinds && kinds.Any(k => k.Length >= 1 && k[0] == SuperchargeGround.KindType);

    /// <summary>The supercharge tracks of a main area's new ground (none without supercharge ground).</summary>
    public static List<SuperchargeGround.Run> Runs(YotdNewGround? ground, string name) =>
        HasGround(ground) ? SuperchargeGround.Runs(SuperchargeGround.Triangles(Spyro2Collision.Read(ground!.Collision, 0, name), [.. ground.Kinds!.Select(k => k[0])])) : [];

    /// <summary>Whether the level's edits need Spyro's supercharge brought: its main area's new ground has supercharge ground
    /// and its own code has no supercharge.</summary>
    public static bool Wanted(byte[] release, IEnumerable<YotdAreaEdits> edits) =>
        HasGround(edits.FirstOrDefault(e => e.Area == 0)?.NewGround) && !Native(release);

    /// <summary>Why a main area's metal chests can't all be broken (null: they can; <see cref="Generation.SuperchargeRules.HostedMetalChestBreakable"/>).</summary>
    public static string? ChestProblem(YearOfTheDragonLevel level, YotdAreaEdits? main)
    {
        if (main is null || !main.Foreign.Any(f => f.Kind == MetalChestKind)) return null;
        var runs = Runs(main.NewGround, level.Name);
        return main.Foreign.Where(f => f.Kind == MetalChestKind).Any(f => !Generation.SuperchargeRules.HostedMetalChestBreakable(runs, f.Position))
            ? $"{level.Name} has a metal chest no supercharge track leads to: only a supercharged Spyro breaks it" : null;
    }

    /// <summary>The metal chest's key among the kinds of other games (Spyro the Dragon's metal chest).</summary>
    public const string MetalChestKind = YearOfTheDragonForeign.Spyro1Prefix + "metal-chest";

    /// <summary>Takes the metal chests out of a main area whose ground goes (only that ground's track leads to them) and
    /// brings back the baskets taken out for them, each with its gems and at its released place. A chest left behind by an
    /// older version, whose basket is back already, goes too. Returns how many went.</summary>
    public static int TakeOutChests(YotdAreaEdits main)
    {
        int gone = 0;
        foreach (var chest in main.Foreign.Where(f => f.Kind == MetalChestKind).ToArray())
        {
            // (Projects from before the chest named its basket: the one taken out at the chest's own place.)
            var basket = chest.Replaces is int own ? main.Find(own)
                : main.Objects.FirstOrDefault(c => c.Removed && c.Position is { } p && MathF.Abs(p.X - chest.Position.X) <= 24 && MathF.Abs(p.Y - chest.Position.Y) <= 24
                    && !main.Foreign.Any(f => f.Replaces == c.Index));
            if (basket is { Removed: true }) { basket.Removed = false; basket.Position = null; basket.Heading = null; basket.PlacesFollow = null; }
            main.Foreign.Remove(chest);
            gone++;
        }
        return gone;
    }

    /// <summary>The guard a metal chest's class runs instead of the basket's code (the class table's entry for it): a
    /// basket breaks when its hit word (+0x18, which Spyro's flame or charge sets before it runs) is not zero (measured:
    /// Sunny Villa's basket code, 0x80077C2C); while Spyro is not supercharged (state 61, or 25 its jump) the guard clears
    /// that word first, so a flame or a charge bounces off and only a supercharged Spyro breaks it.</summary>
    internal static uint[] Guard(uint at, uint basket)
    {
        var asm = new Exporting.NativeCaveAssembler();
        var c = asm.Code("MetalChest");
        c.LuiHi("t0", StateWord).LoLoad(0x23, "t0", "t0", StateWord).Li("t1", SuperchargeProgram.RunState).Beq("t0", "t1", "Go")
            .Li("t1", SuperchargeProgram.JumpState).Beq("t0", "t1", "Go").Nop();
        c.Sw("zero", 0x18, "a0");
        c.Label("Go").J(basket).Nop();
        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (n, index) in c.Labels) labels[n] = at + 4 * (uint)index;
        return c.Encode(labels);
    }

    /// <summary>The level's code with each metal chest class (<paramref name="chests"/>: its class) run through
    /// <see cref="Guard"/> (in a sector added at the end; the class table's entries changed).</summary>
    public static byte[] GuardChests(byte[] overlay, string name, IReadOnlyCollection<int> chests)
    {
        if (chests.Count == 0) return overlay;
        if (overlay.Length % Sector != 0) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        var table = YearOfTheDragonForeignWriter.ClassTable(overlay, name, out _);
        var words = new List<uint> { GuardMagic };
        var entries = new Dictionary<int, uint>();
        uint at = Base + (uint)overlay.Length;
        foreach (int cls in chests.Distinct())
        {
            if (table[cls] == 0) throw new InvalidDataException($"{name}'s metal chest has no code to guard.");
            entries[cls] = at + 4 * (uint)words.Count;
            words.AddRange(Guard(entries[cls], table[cls]));
        }
        byte[] result = new byte[overlay.Length + (4 * words.Count + Sector - 1) / Sector * Sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Count; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        return YearOfTheDragonForeignWriter.WithClassTable(result, name, entries);
    }

    /// <summary>"MCH1": the first word of the metal chests' guards.</summary>
    public const uint GuardMagic = 0x3148434D;

    /// <summary>The classes the level's metal chests were given (from the objects of other games written into it).</summary>
    public static IReadOnlyList<int> ChestClasses(YotdForeignReport? report) =>
        report is null ? [] : [.. report.Kinds.Where(k => k.Kind == MetalChestKind).Select(k => k.Class)];

    /// <summary>Data the copied cases may read that every level's code holds alike: the overlay's header words (the particle
    /// routine's pointer 0x800743C4 and the like).</summary>
    private static bool Header(uint a) => a >= Base && a < Base + 0x40;

    /// <summary>The level's code with the program in whole sectors added at its end and the header's hooks sent to the
    /// wrappers (unchanged when it carries it already). <paramref name="donor"/>: Icy Peak's code as released.</summary>
    public static byte[] AddToOverlay(byte[] overlay, string name, byte[] donor)
    {
        if (Carries(overlay)) return overlay;
        if (overlay.Length % Sector != 0 || overlay.Length < 0x40) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        var hooks = new List<SuperchargeProgram.Hook>();
        foreach (int offset in HeaderHooks)
        {
            uint own = U32(overlay, offset), from = U32(donor, offset);
            if (own != 0 && (own < Base || own >= Base + (uint)overlay.Length))
                throw new InvalidDataException($"{name}'s code does not name its state hooks where the editor expects.");
            hooks.Add(new(from, offset == 0x2C, own));
        }
        uint at = Base + (uint)overlay.Length;
        var (words, wrappers) = SuperchargeProgram.Assemble(a => Decoded(donor, a), hooks, StateWord, at, Base, Base + (uint)donor.Length, Header);
        byte[] result = new byte[overlay.Length + (4 * words.Length + Sector - 1) / Sector * Sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        for (int k = 0; k < HeaderHooks.Count; k++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(HeaderHooks[k]), wrappers[k]);
        return result;
    }

    /// <summary>The level's data with pieces 61 and 25 (from <paramref name="source"/>, Mushroom Speedway's data) in its main
    /// area's model list slot 0 before the end word; the entry unchanged when it carries both; null when a list is not laid
    /// out as the game's.</summary>
    public static byte[]? WithPieces(byte[] entry, byte[] source, string name)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, name);
        var regs = YearOfTheDragonAreaData.Registered(entry, YearOfTheDragonAreaData.RegistrationOffsets, YearOfTheDragonAreaData.RegistrationClasses);
        var (o2, s2) = subs[2];
        if (regs.Count == 0 || regs[0].Class != 0 || regs[0].Offset < o2 + 4 || regs[0].Offset >= o2 + s2) return null;
        var ssubs = YearOfTheDragonAreaData.Subfiles(source, YearOfTheDragonLevels.All[PieceDonor].Name);
        var sregs = YearOfTheDragonAreaData.Registered(source, YearOfTheDragonAreaData.RegistrationOffsets, YearOfTheDragonAreaData.RegistrationClasses);
        if (sregs.Count == 0 || sregs[0].Class != 0) return null;
        var (pieces, end) = SuperchargeProgram.Missing(entry, regs[0].Offset, o2 + s2, source, sregs[0].Offset, ssubs[2].Offset + ssubs[2].Size, Pieces);
        if (end < 0)
            return SinkProgram.Pieces(entry, regs[0].Offset, o2 + s2) is { End: >= 0 } list && Pieces.All(id => list.Pieces.Any(p => p.Id == id)) ? entry : null;
        int endRel = end - o2, n = pieces.Length;
        byte[] sub2 = entry.AsSpan(o2, s2).ToArray();
        byte[] newSub2 = [.. sub2.AsSpan(0, endRel), .. pieces, .. sub2.AsSpan(endRel)];
        int first = BinaryPrimitives.ReadInt32LittleEndian(sub2);
        if (first > endRel) BinaryPrimitives.WriteInt32LittleEndian(newSub2, first + n);
        byte[] rebuilt = YearOfTheDragonLevelWriter.Relayout(entry, subs, new Dictionary<int, byte[]> { [2] = newSub2 }, name);
        for (int i = 0; i < YearOfTheDragonAreaData.Registrations; i++)
        {
            int at = YearOfTheDragonAreaData.RegistrationOffsets + 4 * i, old = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at));
            if (old > end && old < o2 + s2) BinaryPrimitives.WriteInt32LittleEndian(rebuilt.AsSpan(at), BinaryPrimitives.ReadInt32LittleEndian(rebuilt.AsSpan(at)) + n);
        }
        return rebuilt;
    }

    /// <summary>The level's code and data with the supercharge; refuses (in words) a level left without the memory.</summary>
    public static (byte[] Overlay, byte[] Entry) Apply(YearOfTheDragonLevel level, byte[] overlay, byte[] entry, byte[] codeDonor, byte[] pieceDonor, Func<int, byte[], int> room)
    {
        byte[] code = AddToOverlay(overlay, level.Name, codeDonor);
        byte[] data = WithPieces(entry, pieceDonor, level.Name)
            ?? throw new InvalidDataException($"{level.Name}'s models are not laid out the way the editor expects, so it can't be given Spyro's supercharge.");
        int left = room(code.Length, data);
        if (left < YearOfTheDragonLevelWriter.MemoryMargin)
            throw new InvalidDataException($"{level.Name} has no memory left for Spyro's supercharge (its code and his supercharged run and jump take {code.Length - overlay.Length + data.Length - entry.Length:N0} bytes; {Math.Max(0, left):N0} are free): take the supercharge track or the metal chest out of {level.Name}, or make its random level smaller.");
        return (code, data);
    }
}
