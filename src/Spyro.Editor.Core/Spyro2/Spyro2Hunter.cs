using System.Buffers.Binary;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Playing Spyro 2: Ripto's Rage! (USA) as Hunter or as Ripto (<see cref="Spyro2GameEdits.PlayAs"/>): he goes into the player's
/// file and every level's pieces of it (<see cref="HunterPlayer"/>), his pictures over Spyro's in every level's texture memory.
/// The last step of Create BIN, on the levels as written: nothing changes its size. The films keep their own Spyro.</summary>
public static class Spyro2Hunter
{
    /// <summary>The executable's table of the frames each animation goes round between (4 bytes an id), 0x80060334.</summary>
    public const int LoopTableOffset = 0x50B34;
    public const string NeedsDisc = "Hunter's model, his wings and his moves are read from your Spyro: Year of the Dragon disc: choose it on the Year of the Dragon tab first, or play as Spyro (Game › Who you play as).";

    public static bool Chosen(Spyro2Edits edits) => As(edits) != PlayAs.Spyro;
    /// <summary>Who this game is played as.</summary>
    public static PlayAs As(Spyro2Edits edits) => edits.WholeGame?.PlayAs ?? PlayAs.Spyro;
    /// <summary>Why the choice can't be built, in the owner's words (null: it can). Ripto is on the disc itself.</summary>
    public static string? Refusal(Spyro2Edits edits, string? yearOfTheDragon) => As(edits) == PlayAs.Hunter && yearOfTheDragon is not { Length: > 0 } ? NeedsDisc : null;
    private static PlayerFigure Figure(PlayAs who, Spyro2Disc disc, string? yearOfTheDragon) => who == PlayAs.Ripto ? Ripto.RiptoModel.Read(disc)
        : HunterModel.Read(new YearOfTheDragonDisc(yearOfTheDragon is { Length: > 0 } there ? there : throw new InvalidDataException(NeedsDisc)));

    /// <summary>What he strikes at when he runs into it: creatures and whatever holds gems, brought ones of the other games too.</summary>
    internal static IEnumerable<int> Strikes => Spyro2Classes.All.Where(c => c.Category is Spyro2ClassCategory.Enemy or Spyro2ClassCategory.Fodder or Spyro2ClassCategory.Container).Select(c => c.Id)
        .Concat(Enumerable.Range(Spyro2Spyro1Import.FirstClass, Spyro2Spyro1Import.LastClass - Spyro2Spyro1Import.FirstClass + 1)).Concat([.. Spyro2Containers.Shut, Spyro2Containers.HoppingVase]);
    /// <summary>What an arrow is aimed at (not at what no fire opens), and what it flies through.</summary>
    internal static IEnumerable<int> Aims => Strikes.Except(Spyro2Containers.Shut).Except(Spyro2Spyro1Import.ShutClasses);
    internal static IEnumerable<int> Passes => Spyro2Classes.All.Where(c => c.Category is Spyro2ClassCategory.Gem or Spyro2ClassCategory.Orb or Spyro2ClassCategory.Talisman or Spyro2ClassCategory.Npc
        or Spyro2ClassCategory.Portal).Select(c => c.Id);

    /// <summary>The player's file with Hunter and his bow in it, from the user's two discs, and where the bow's program starts in memory.</summary>
    public static (HunterPlayer Player, uint Bow) Player(Spyro2Disc disc, string? yearOfTheDragon) => Player(disc, Figure(PlayAs.Hunter, disc, yearOfTheDragon));

    /// <summary>The same for anybody to play: <see cref="Ripto.RiptoModel"/> is on this disc itself.</summary>
    public static (HunterPlayer Player, uint Bow) Player(Spyro2Disc disc, PlayerFigure who)
    {
        byte[] entry = disc.WadEntry(Spyro2SpyroModel.PackageEntry), exe = disc.Executable();
        if (entry.Length < Spyro2SpyroModel.PackageOffset + Spyro2SpyroModel.PackageBytes) throw new InvalidDataException("Spyro 2's first file is too short to hold Spyro.");
        uint[] steps = Spyro2Models.ShiftTable(exe);
        var player = new HunterPlayer(who, entry.AsSpan(Spyro2SpyroModel.PackageOffset, Spyro2SpyroModel.PackageBytes).ToArray(),
            steps, id => (exe[LoopTableOffset + 4 * id], exe[LoopTableOffset + 4 * id + 1]), id => id);
        uint package = HunterBow.Spyro2.Package;
        var sit = player.SitDown(package);
        var blow = player.Strikes(package);
        byte[] bow = HunterBow.Build(HunterBow.Spyro2, who, player.Free, steps, Aims, Passes, Strikes, player.Standing(package), sit, blow, eyes: player.EyePlace);
        uint start = package + (uint)(player.Free + HunterBow.Entry(bow));
        player.Add(player.Free, bow);
        return (player, start);
    }

    /// <summary>WAD entry 0 with his file in the player's place.</summary>
    public static byte[] First(byte[] entry, HunterPlayer player)
    {
        byte[] result = (byte[])entry.Clone();
        player.Package.CopyTo(result, Spyro2SpyroModel.PackageOffset);
        return result;
    }

    /// <summary>What puts his face on the life counter in a level's picture memory, in place of Spyro's of the user's disc.</summary>
    public static HunterCounter Counter(Spyro2Disc disc, PlayerFigure hunter)
    {
        var level = Spyro2Levels.All[0];
        byte[] entry = disc.WadEntry(level.DataEntry);
        return new(hunter, entry.AsSpan(Spyro2LevelData.Subfile(entry, level.Name)[0].Offset, Spyro2LevelData.VramBytes), HunterFace.InSpyro2);
    }

    /// <summary>A level's data entry with his pieces, his pictures, the sound of his bow and his face on the life counter.</summary>
    public static byte[] Level(byte[] entry, string name, HunterPlayer player, HunterCounter counter)
    {
        byte[] result = (byte[])entry.Clone();
        var subs = Spyro2LevelData.Subfile(result, name);
        player.Paint(result.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes));
        counter.Put(result.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes));
        player.Pieces(result.AsSpan(subs[2].Offset, subs[2].Size), name);
        byte[] sounds = result.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        var table = Spyro2SoundTable.Read(sounds, result.AsSpan(subs[0].Offset, subs[0].Size).ToArray(), name);
        HunterSound.Put(player.Figure, sounds.AsSpan(table.TableAt), result.AsSpan(subs[0].Offset + Spyro2SoundTable.BankOffset, subs[0].Size - Spyro2SoundTable.BankOffset), sequel: true);
        return result;
    }

    /// <summary>Every entry of the game being written that holds the player, by entry number; what the executable needs (<see cref="HunterBow.PatchExe"/>).</summary>
    internal static Func<byte[], byte[]> Apply(Spyro2Disc disc, PlayAs who, string? yearOfTheDragon, Dictionary<int, byte[]> replaced, IReadOnlyList<byte[]>? world)
    {
        var (player, bow) = Player(disc, Figure(who, disc, yearOfTheDragon));
        byte[] Now(int entry) => replaced.TryGetValue(entry, out var written) ? written : disc.WadEntry(entry);
        replaced[Spyro2SpyroModel.PackageEntry] = First(Now(Spyro2SpyroModel.PackageEntry), player);
        var counter = Counter(disc, player.Figure);
        foreach (var level in Spyro2Levels.All) replaced[level.DataEntry] = Level(Now(level.DataEntry), level.Name, player, counter);
        // The extra homeworld's places: code, data, code, data...
        for (int i = 1; world != null && i < world.Count; i += 2) Level(world[i], "the new world", player, counter).CopyTo(world[i], 0);
        return exe => { byte[] result = (byte[])exe.Clone(); HunterBow.PatchExe(result, HunterBow.Spyro2, bow, HunterBow.Tint(player.Figure)); return result; };
    }
}
