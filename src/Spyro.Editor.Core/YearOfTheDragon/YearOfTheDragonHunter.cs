using System.Buffers.Binary;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Music;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Playing Spyro: Year of the Dragon (USA Rev 1) as Hunter (<see cref="YotdEdits.PlayAs"/>), from the same disc, or as Ripto, from the user's Spyro 2 disc:
/// he goes into the player's file and every level's pieces of it (<see cref="HunterPlayer"/>), his pictures over Spyro's in every
/// level's texture memory. The last step of Create BIN, on the levels as written: nothing changes its size.
/// <para>The game guards its own code with a checksum, so neither the executable nor the levels' code changes. His bow
/// (<see cref="HunterBow"/>) lies in the player's file, which stays in memory from the start of the game, and runs from two
/// words of every level's code header that the game calls through: the level's work after Spyro's update and its particles. The
/// program goes on to what the level had there.</para></summary>
public static class YearOfTheDragonHunter
{
    /// <summary>The player's file in WAD entry 0.</summary>
    public const int PackageEntry = 0, PackageOffset = 0x800, PackageBytes = 138992;
    /// <summary>The executable's table of the frames each animation goes round between (4 bytes an id).</summary>
    public const int LoopTableOffset = 0x58388;
    /// <summary>A level's code header: where it ends in memory, its particles, its work after Spyro's update.</summary>
    private const int EndWord = 4, ParticleWord = 0x14, FrameWord = 0x18;

    /// <summary>Why Ripto can't be built, in the owner's words.</summary>
    public const string NeedsDisc = "Ripto is read from your Spyro 2: Ripto's Rage! disc: choose it on the Spyro 2 tab first, or play as Spyro or Hunter (Game › Who you play as).";

    public static bool Chosen(YotdEdits edits) => edits.PlayAs != PlayAs.Spyro;
    /// <summary>Why the choice can't be built (null: it can). Hunter is on the disc itself.</summary>
    public static string? Refusal(YotdEdits edits) => edits.PlayAs == PlayAs.Ripto && edits.Discs?.Spyro2Image is not { Length: > 0 } ? NeedsDisc : null;
    private static PlayerFigure Figure(YotdEdits edits, YearOfTheDragonDisc disc) => Refusal(edits) is { } no ? throw new InvalidDataException(no)
        : edits.PlayAs == PlayAs.Ripto ? Ripto.RiptoModel.Read(new Spyro2.Spyro2Disc(edits.Discs!.Spyro2Image!)) : HunterModel.Read(disc);

    /// <summary>What he strikes at when he runs into it: creatures and whatever holds gems, brought ones of the other games too.</summary>
    internal static IEnumerable<int> Strikes => Classes("enemy", "fodder", "container").Concat(YearOfTheDragonForeign.FreeClasses).Concat([.. Shut, YearOfTheDragonHolders.HoppingVase, 0x0CF, 0x0D0]);
    /// <summary>What no fire opens: vases for a charge, headbash or stomp, strong and locked chests.</summary>
    private static readonly int[] Shut = [0x0C9, 0x0CA, 0x09A, YearOfTheDragonHolders.StrongChest, YearOfTheDragonHolders.LockedChest];
    /// <summary>What an arrow is aimed at (not at what no fire opens), and what it flies through.</summary>
    internal static IEnumerable<int> Aims => Strikes.Except(Shut).Except(YearOfTheDragonForeign.ShutClasses);
    internal static IEnumerable<int> Passes => Classes("gem", "egg", "character");
    private static IEnumerable<int> Classes(params string[] kinds) => Enumerable.Range(1, 767).Where(c => YearOfTheDragonClasses.Find(c) is { Known: true } k && kinds.Contains(k.Kind));

    /// <summary>The player's file with Hunter and his bow in it, and where the levels' two words point.</summary>
    /// <param name="levels">By level number: its code's end word and what its two header words call.</param>
    public static (HunterPlayer Player, uint Frame, uint Particles) Player(YearOfTheDragonDisc disc, PlayerFigure who, byte[] first, IReadOnlyList<(uint End, uint Frame, uint Particles)> levels)
    {
        byte[] exe = disc.Executable();
        if (first.Length < PackageOffset + PackageBytes || BinaryPrimitives.ReadInt32LittleEndian(first) != PackageOffset + PackageBytes)
            throw new InvalidDataException("Year of the Dragon's first file is not laid out as the game's.");
        uint[] steps = YearOfTheDragonModelPictures.ShiftTable(exe);
        var player = new HunterPlayer(who, first.AsSpan(PackageOffset, PackageBytes).ToArray(), steps,
            id => (exe[LoopTableOffset + 4 * id], exe[LoopTableOffset + 4 * id + 1]), HunterPlayer.FromYotd, yearOfTheDragon: true);
        uint package = HunterBow.YearOfTheDragon.Package;
        var sit = player.SitDown(package);
        var blow = player.Strikes(package);
        byte[] bow = HunterBow.Build(HunterBow.YearOfTheDragon, who, player.Free, steps, Aims, Passes, Strikes, player.Standing(package), sit, blow, radiusUnit: 8, levels, player.EyePlace);
        var (frame, particles) = HunterBow.Entries(bow);
        uint at = package + (uint)player.Free;
        player.Add(player.Free, bow);
        return (player, at + (uint)frame, at + (uint)particles);
    }

    /// <summary>What puts his face on the life counter in a level's picture memory, in place of Spyro's of the user's disc.</summary>
    public static HunterCounter Counter(YearOfTheDragonDisc disc, PlayerFigure hunter)
    {
        byte[] entry = disc.WadEntry(HunterFace.KnownLevel);
        return new(hunter, entry.AsSpan(YearOfTheDragonAreaData.Subfiles(entry, "the level the life counter is known by")[0].Offset, YearOfTheDragonAreaData.VramBytes), HunterFace.InYearOfTheDragon);
    }

    /// <summary>A level's data entry with his pieces, his pictures, the sound of his bow and his face on the life counter.</summary>
    public static byte[] Level(byte[] entry, string name, HunterPlayer player, HunterCounter counter)
    {
        byte[] result = (byte[])entry.Clone();
        var subs = YearOfTheDragonAreaData.Subfiles(result, name);
        player.Paint(result.AsSpan(subs[0].Offset, YearOfTheDragonAreaData.VramBytes));
        counter.Put(result.AsSpan(subs[0].Offset, YearOfTheDragonAreaData.VramBytes));
        player.Pieces(result.AsSpan(BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(YearOfTheDragonAreaData.RegistrationOffsets))), name);
        var table = YearOfTheDragonForeignWriter.LevelSounds(result, name);
        HunterSound.Put(player.Figure, result.AsSpan(subs[1].Offset + table.TableAt, subs[1].Size - table.TableAt),
            result.AsSpan(subs[0].Offset + YearOfTheDragonAreaData.VramBytes, subs[0].Size - YearOfTheDragonAreaData.VramBytes), sequel: true);
        return result;
    }

    /// <summary>A level's code with its two words on the bow's program (0: the level had nothing there, and keeps it).</summary>
    internal static byte[] Code(byte[] overlay, uint frame, uint particles)
    {
        byte[] result = (byte[])overlay.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(FrameWord), frame);
        if (Word(result, ParticleWord) != 0) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(ParticleWord), particles);
        return result;
    }

    private static uint Word(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    /// <summary>Every entry of the game being written that holds the player or calls his bow, by entry number.</summary>
    internal static void Apply(YearOfTheDragonDisc disc, YotdEdits edits, IReadOnlyList<YearOfTheDragonLevel> levels, Dictionary<int, byte[]> replaced)
    {
        byte[] Now(int entry) => replaced.TryGetValue(entry, out var written) ? written : disc.WadEntry(entry);
        // (The extra homeworld and its levels are the places after the game's own, in the same order.)
        List<(string Name, int Data, int Code)> places = [.. levels.OrderBy(l => l.Index).Select(l => (l.Name, l.WadEntry, l.WadEntry + 1))];
        for (int index = YearOfTheDragonNewWorld.HomeIndex; replaced.ContainsKey(YearOfTheDragonNewWorld.Rows(index).Code); index++)
        {
            var (data, code) = YearOfTheDragonNewWorld.Rows(index);
            if (places.Count == index) places.Add(("the extra homeworld", data, code));
        }
        var (player, frame, particles) = Player(disc, Figure(edits, disc), Now(PackageEntry), [.. places.Select(p => Now(p.Code)).Select(o => (Word(o, EndWord), Word(o, FrameWord), Word(o, ParticleWord)))]);
        byte[] first = (byte[])Now(PackageEntry).Clone();
        player.Package.CopyTo(first, PackageOffset);
        replaced[PackageEntry] = first;
        var counter = Counter(disc, player.Figure);
        foreach (var (name, data, code) in places)
        {
            replaced[data] = Level(Now(data), name, player, counter);
            replaced[code] = Code(Now(code), frame, particles);
        }
    }
}
