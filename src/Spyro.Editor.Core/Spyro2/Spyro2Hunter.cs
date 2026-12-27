using System.Buffers.Binary;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Playing Spyro 2: Ripto's Rage! (USA) as Hunter (<see cref="Spyro2GameEdits.PlayAsHunter"/>): he goes into the player's
/// file and every level's pieces of it (<see cref="HunterPlayer"/>), his pictures over Spyro's in every level's texture memory.
/// The last step of Create BIN, on the levels as written: nothing changes its size. The films keep their own Spyro.</summary>
public static class Spyro2Hunter
{
    /// <summary>The executable's table of the frames each animation goes round between (4 bytes an id), 0x80060334.</summary>
    public const int LoopTableOffset = 0x50B34;
    public const string NeedsDisc = "Hunter's model, his wings and his moves are read from your Spyro: Year of the Dragon disc: choose it on the Year of the Dragon tab first, or play as Spyro (Game › Who you play as).";

    public static bool Chosen(Spyro2Edits edits) => edits.WholeGame?.PlayAsHunter == true;

    /// <summary>What an arrow is aimed at (creatures and what holds gems, brought ones of the other games too), and what it flies through.</summary>
    internal static IEnumerable<int> Aims => Spyro2Classes.All.Where(c => c.Category is Spyro2ClassCategory.Enemy or Spyro2ClassCategory.Fodder or Spyro2ClassCategory.Container).Select(c => c.Id)
        .Concat(Enumerable.Range(Spyro2Spyro1Import.FirstClass, Spyro2Spyro1Import.LastClass - Spyro2Spyro1Import.FirstClass + 1));
    internal static IEnumerable<int> Passes => Spyro2Classes.All.Where(c => c.Category is Spyro2ClassCategory.Gem or Spyro2ClassCategory.Orb or Spyro2ClassCategory.Talisman or Spyro2ClassCategory.Npc
        or Spyro2ClassCategory.Portal).Select(c => c.Id);

    /// <summary>The player's file with Hunter and his bow in it, from the user's two discs, and where the bow's program starts in memory.</summary>
    public static (HunterPlayer Player, uint Bow) Player(Spyro2Disc disc, string? yearOfTheDragon)
    {
        if (yearOfTheDragon is not { Length: > 0 }) throw new InvalidDataException(NeedsDisc);
        byte[] entry = disc.WadEntry(Spyro2SpyroModel.PackageEntry), exe = disc.Executable();
        if (entry.Length < Spyro2SpyroModel.PackageOffset + Spyro2SpyroModel.PackageBytes) throw new InvalidDataException("Spyro 2's first file is too short to hold Spyro.");
        uint[] steps = Spyro2Models.ShiftTable(exe);
        var player = new HunterPlayer(HunterModel.Read(new YearOfTheDragonDisc(yearOfTheDragon)), entry.AsSpan(Spyro2SpyroModel.PackageOffset, Spyro2SpyroModel.PackageBytes).ToArray(),
            steps, id => (exe[LoopTableOffset + 4 * id], exe[LoopTableOffset + 4 * id + 1]), id => id);
        uint package = HunterBow.Spyro2.Package;
        var sit = player.SitDown(package);
        byte[] bow = HunterBow.Build(HunterBow.Spyro2, player.Free, steps, Aims, Passes, player.Standing(package), sit);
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
    public static HunterCounter Counter(Spyro2Disc disc, HunterModel hunter)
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
        HunterSound.Put(sounds.AsSpan(table.TableAt), result.AsSpan(subs[0].Offset + Spyro2SoundTable.BankOffset, subs[0].Size - Spyro2SoundTable.BankOffset), sequel: true);
        return result;
    }

    /// <summary>Every entry of the game being written that holds the player, by entry number; what the executable needs (<see cref="HunterBow.PatchExe"/>).</summary>
    internal static Func<byte[], byte[]> Apply(Spyro2Disc disc, string? yearOfTheDragon, Dictionary<int, byte[]> replaced, IReadOnlyList<byte[]>? world)
    {
        var (player, bow) = Player(disc, yearOfTheDragon);
        byte[] Now(int entry) => replaced.TryGetValue(entry, out var written) ? written : disc.WadEntry(entry);
        replaced[Spyro2SpyroModel.PackageEntry] = First(Now(Spyro2SpyroModel.PackageEntry), player);
        var counter = Counter(disc, player.Hunter);
        foreach (var level in Spyro2Levels.All) replaced[level.DataEntry] = Level(Now(level.DataEntry), level.Name, player, counter);
        // The extra homeworld's places: code, data, code, data...
        for (int i = 1; world != null && i < world.Count; i += 2) Level(world[i], "the new world", player, counter).CopyTo(world[i], 0);
        return exe => { byte[] result = (byte[])exe.Clone(); HunterBow.PatchExe(result, HunterBow.Spyro2, bow); return result; };
    }
}
