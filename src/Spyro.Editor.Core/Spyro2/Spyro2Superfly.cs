using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro 2 (USA): superfly in a level that has none of its own.
/// <para>The power-up gate (class 460, power 2) and Spyro's superfly time are in every level, but the flying itself is the
/// level's: the moment Spyro glides with the time running, the executable puts him in state 33 (34 and 35 follow from it),
/// whose cases are in the level's own four state hooks (<see cref="Spyro2SinkDeath.Hooks"/>) and whose animations are pieces
/// 33, 34 and 35 of his level-local ones. Read from the disc (2026-12-23), ten of the 29 levels have both
/// (<see cref="Native"/>) and the other nineteen neither. There the game stopped as soon as he glided (Robotica Farms, a gate
/// of a Random Game: it drew a pose whose address was other data, 0x800423C4), and a shrine that gives superfly for good
/// keeps the time full in every level.</para>
/// <list type="bullet">
/// <item>A level that needs it (it has a superfly gate, or the game has a superfly shrine) gets Glimmer's cases
/// (<see cref="SuperchargeProgram"/>, the way supercharge is brought) and the three pieces, about 8 KB of code and 9 KB of
/// data, when that leaves the level the memory every edit must leave.</item>
/// <item>Where it does not, nothing may start it: the level's superfly gates give nothing (<see cref="NoPower"/>), the shrines'
/// code leaves superfly alone there (<see cref="Powers.Spyro2Powers.Overlays"/>), Spyro glides as usual, and Create BIN says
/// where (<see cref="Given.Notes"/>).</item>
/// </list></summary>
public static class Spyro2Superfly
{
    /// <summary>Glimmer: the donor of the cases and the pieces.</summary>
    public const int DonorLevel = 1;
    /// <summary>The levels with superfly of their own (the cases in all four hooks, and the three pieces): Glimmer, the
    /// speedways, Crush's Dungeon, Crystal Glacier, Magma Cone, Metropolis, Ripto's Arena.</summary>
    public static readonly IReadOnlySet<int> Native = new HashSet<int> { 1, 7, 8, 11, 14, 17, 19, 24, 26, 28 };
    /// <summary>Spyro's flying states, and his pieces of the same numbers.</summary>
    public static readonly IReadOnlyList<int> States = [33, 34, 35];
    /// <summary>"SFL1": the program's first word; "SFL.": its last.</summary>
    public const uint Magic = 0x314C4653, EndMark = 0x2E4C4653;
    /// <summary>A power number the game's gate does nothing for.</summary>
    public const int NoPower = 6;
    private const int SuperflyPower = 2, PowerAt = 4 * Powers.Spyro2Powers.PowerWord;
    /// <summary>The game's power-up gates, a class for each level's look (460: Dragon Shores', the one the editor brings).</summary>
    private const int FirstGate = Powers.Spyro2Powers.GateClass, LastGate = 467;

    /// <summary>Whether Spyro can fly with a level's code: it has the states itself, or carries the program.</summary>
    public static bool CanFly(Spyro2Level level, byte[] overlay) => Native.Contains(level.TemplateIndex) || Carries(overlay);

    /// <summary>Whether a level's code carries the program.</summary>
    public static bool Carries(byte[] overlay) => SuperchargeProgram.Find(overlay, Magic) >= 0;

    /// <summary>Whether a level's data holds Spyro's three flying pieces.</summary>
    public static bool HasPieces(byte[] entry, string name)
    {
        var models = Spyro2LevelData.Subfile(entry, name)[2];
        var (pieces, end) = SinkProgram.Pieces(entry.AsSpan(models.Offset, models.Size), 0, models.Size);
        return end >= 0 && States.All(s => pieces.Any(p => p.Id == s));
    }

    /// <summary>The level's code with the program in whole sectors at its end and each hook sent to its wrapper (after the
    /// sinking's and the supercharge's: its wrappers go on to theirs); unchanged when it carries it already.</summary>
    public static byte[] AddToOverlay(byte[] overlay, Spyro2Level level, byte[] donor)
    {
        if (CanFly(level, overlay)) return overlay;
        if (overlay.Length % 2048 != 0) throw new InvalidDataException($"{level.Name}'s code is not a whole number of sectors.");
        var own = Spyro2SinkDeath.Hooks[level.TemplateIndex];
        uint at = Spyro2Overlay.Base + (uint)overlay.Length, donorEnd = Spyro2Overlay.Base + (uint)donor.Length;
        var (words, wrappers) = SuperchargeProgram.Assemble(
            a => a >= Spyro2Overlay.Base && a + 4 <= donorEnd ? BinaryPrimitives.ReadUInt32LittleEndian(donor.AsSpan((int)(a - Spyro2Overlay.Base))) : null,
            Spyro2Supercharge.HooksOf(overlay, own, DonorLevel, level.Name), Spyro2Supercharge.StateWord, at, Spyro2Overlay.Base, donorEnd,
            states: States, magic: Magic, endMark: EndMark);
        byte[] result = new byte[overlay.Length + (4 * words.Length + 2047) / 2048 * 2048];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        for (int k = 0; k < wrappers.Length; k++)
        {
            int hook = (int)(own[k] - Spyro2Overlay.Base);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(hook), 0x08000000u | ((wrappers[k] >> 2) & 0x03FFFFFF));
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(hook + 4), 0);
        }
        return result;
    }

    /// <summary>The level's data with the three pieces (null: its models are not laid out as the game's).</summary>
    public static byte[]? WithPieces(byte[] entry, byte[] donor, string name) => Spyro2Supercharge.WithPieces(entry, donor, name, DonorLevel, States);

    /// <summary>Where the level's superfly gates keep their power (offsets into its data; a gate taken out is none): the
    /// editor's, and copies of the game's own.</summary>
    public static IReadOnlyList<int> Gates(byte[] entry, Spyro2Level level)
    {
        var logic = Spyro2LevelData.Subfile(entry, level.Name)[3];
        List<int> list = [];
        foreach (var o in Spyro2LevelData.Parse(level, entry).Objects)
        {
            if (o.Removed || o.Class is < FirstGate or > LastGate) continue;
            long at = (long)o.PropertiesOffset + PowerAt;
            if (at + 4 <= logic.Size && BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(logic.Offset + (int)at)) == SuperflyPower) list.Add(logic.Offset + (int)at);
        }
        return list;
    }

    /// <summary>The level's data with its superfly gates giving nothing.</summary>
    public static byte[] WithoutPower(byte[] entry, Spyro2Level level)
    {
        var gates = Gates(entry, level);
        if (gates.Count == 0) return entry;
        byte[] result = (byte[])entry.Clone();
        foreach (int at in gates) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), NoPower);
        return result;
    }

    /// <summary>What <see cref="Give"/> wrote: the changed entries, the levels Spyro was given superfly in, those where he
    /// can't have it (<c>Gate</c>: a gate there gives nothing now), and what was done to a level's data (for data written again
    /// afterwards).</summary>
    public sealed class Given
    {
        public Dictionary<int, byte[]> Entries { get; } = [];
        public List<Spyro2Level> Flying { get; } = [];
        public List<(Spyro2Level Level, bool Gate)> Without { get; } = [];
        internal Dictionary<int, Func<byte[], byte[]>> Again { get; } = [];

        /// <summary>A level's data written again, with what was done to it here.</summary>
        internal byte[] Redo(Spyro2Level level, byte[] entry) => Again.TryGetValue(level.Index, out var f) ? f(entry) : entry;

        /// <summary>One line for Create BIN when there is a level superfly can't be used in.</summary>
        public IReadOnlyList<string> Notes => Without.Count == 0 ? [] :
        [
            $"Superfly can't be used in {Names([.. Without.Select(w => w.Level.Name)])}: there is no memory left there for Spyro's flying, so he glides as usual" +
            (Without.Where(w => w.Gate).Select(w => w.Level.Name).ToList() is { Count: > 0 } gates ? $" (the superfly power-up in {Names(gates)} gives nothing)." : "."),
        ];

        private static string Names(List<string> names) => names.Count == 1 ? names[0] : string.Join(", ", names.SkipLast(1)) + " and " + names[^1];
    }

    /// <summary>Superfly for every level that needs it: those with a superfly gate, and with <paramref name="forGood"/> (the
    /// game has a superfly shrine) all. After every other change to the levels' code but the shrines' own
    /// (<paramref name="later"/>: the bytes that will still take), so a level never goes without something else for it.
    /// <paramref name="discRoom"/>: the bytes the WAD may still grow by. <paramref name="only"/>: this level alone (an extra
    /// homeworld's place, its entries in <paramref name="replaced"/> under its template's).</summary>
    public static Given Give(Spyro2Disc disc, IReadOnlyDictionary<int, byte[]> replaced, bool forGood, int later, int discRoom, Spyro2Level? only = null)
    {
        var given = new Given();
        byte[]? exe = null, shared = null, donorCode = null, donorData = null;
        static int Align(int x) => (x + 2047) / 2048 * 2048;
        var levels = (only is not null ? [only] : Spyro2Levels.Read(disc))
            .Where(l => !Native.Contains(l.TemplateIndex) && (forGood || replaced.ContainsKey(l.DataEntry)))
            .Select(l => (Level: l, Entry: replaced.TryGetValue(l.DataEntry, out var e) ? e : Spyro2Levels.ReadEntry(disc, l)))
            .Select(x => (x.Level, x.Entry, Gate: Gates(x.Entry, x.Level).Count > 0));
        // (The levels with a gate first, should the disc not hold them all.)
        foreach (var (level, entry, gate) in levels.Where(x => forGood || x.Gate).OrderByDescending(x => x.Gate).ToList())
        {
            exe ??= disc.Executable(); shared ??= disc.WadEntry(0);
            donorCode ??= Spyro2Levels.ReadOverlay(disc, Spyro2Levels.All[DonorLevel]);
            donorData ??= Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[DonorLevel]);
            byte[] overlay = replaced.TryGetValue(level.OverlayEntry, out var o) ? o : Spyro2Levels.ReadOverlay(disc, level);
            byte[] code = AddToOverlay(overlay, level, donorCode), donor = donorData;
            byte[]? data = WithPieces(entry, donor, level.Name);
            int grows = data is null ? 0 : code.Length - overlay.Length + Align(data.Length) - Align(entry.Length);
            if (data is not null && grows <= discRoom && Spyro2Memory.Room(exe, shared, code.Length + Align(later), level, data) >= Spyro2LevelWriter.MemoryMargin)
            {
                given.Entries[level.OverlayEntry] = code; given.Entries[level.DataEntry] = data;
                given.Flying.Add(level);
                given.Again[level.Index] = again => WithPieces(again, donor, level.Name) ?? throw new InvalidDataException($"{level.Name}'s models are not laid out the way the editor expects.");
                discRoom -= grows;
                continue;
            }
            given.Without.Add((level, gate));
            if (!gate) continue;
            given.Entries[level.DataEntry] = WithoutPower(entry, level);
            given.Again[level.Index] = again => WithoutPower(again, level);
        }
        given.Without.Sort((a, b) => a.Level.Index.CompareTo(b.Level.Index));
        return given;
    }
}
