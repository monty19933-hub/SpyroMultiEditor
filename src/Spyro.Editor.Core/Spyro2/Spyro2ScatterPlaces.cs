using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The places a creature keeps in its own data (sub-file 3's block 9, from its record's +0x00 up to the next
/// object's data): its home (the exact place it stood, where fodder comes back to life: Glimmer's ladybirds) and the points
/// of its path (Glimmer's blue lizards run along eight (x, y, z, 0) points, its little red creatures along five). Seen in
/// the emulator (2026-11-15): a lizard moved without its path runs back to the old path as soon as Spyro comes near. So
/// a creature moved with <see cref="Spyro2ObjectChange.PlacesFollow"/> takes its places along: every aligned (x, y, z)
/// of world units in its own data, none of the three words a pointer (a fix-up), all three positive, within
/// <see cref="Reach"/> of where it stood across and <see cref="ReachUp"/> in height, is moved by as much as the creature.
/// (The narrower height reach keeps words that only look like places out: a lizard's 65536 before its points.)</summary>
public static class Spyro2ScatterPlaces
{
    /// <summary>World units (x and y; 2,048 editor units) and height (z; 512 editor units).</summary>
    public const int Reach = 32768, ReachUp = 8192;

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    /// <summary>Where the places lie in <paramref name="data"/> between <paramref name="start"/> and
    /// <paramref name="end"/> (offsets of their x words), for an object that stood at <paramref name="home"/>;
    /// <paramref name="pointer"/> tells the offsets of pointer words.</summary>
    public static List<int> Find(ReadOnlySpan<byte> data, int start, int end, Func<int, bool> pointer, (int X, int Y, int Z) home)
    {
        List<int> found = [];
        for (int k = start; k + 12 <= end; k += 4)
        {
            if (pointer(k) || pointer(k + 4) || pointer(k + 8)) continue;
            int x = I32(data, k), y = I32(data, k + 4), z = I32(data, k + 8);
            if (x <= 0 || y <= 0 || z <= 0) continue;
            if (Math.Abs(x - home.X) >= Reach || Math.Abs(y - home.Y) >= Reach || Math.Abs(z - home.Z) >= ReachUp) continue;
            found.Add(k);
            k += 8;
        }
        return found;
    }

    /// <summary>Moves the places of the object whose own data starts at <paramref name="own"/> (an offset in the object
    /// file) by <paramref name="to"/> − <paramref name="from"/> (world units). <paramref name="block9"/> is block 9 as
    /// bytes starting at <paramref name="ownAt"/>; <paramref name="starts"/> the objects' own-data starts in order (ending
    /// with the block's end); <paramref name="fixups"/> the file's pointer words. Returns how many places moved.</summary>
    internal static int Shift(byte[] block9, int ownAt, IReadOnlyList<int> starts, IReadOnlyCollection<int> fixups, int own, (int X, int Y, int Z) from, (int X, int Y, int Z) to)
    {
        int end = starts.FirstOrDefault(s => s > own, -1);
        if (own <= ownAt || end < 0) return 0;
        var pointers = fixups as ISet<int> ?? fixups.ToHashSet();
        var places = Find(block9, own - ownAt, end - ownAt, k => pointers.Contains(k + ownAt), from);
        foreach (int k in places)
        {
            BinaryPrimitives.WriteInt32LittleEndian(block9.AsSpan(k), I32(block9, k) + to.X - from.X);
            BinaryPrimitives.WriteInt32LittleEndian(block9.AsSpan(k + 4), I32(block9, k + 4) + to.Y - from.Y);
            BinaryPrimitives.WriteInt32LittleEndian(block9.AsSpan(k + 8), I32(block9, k + 8) + to.Z - from.Z);
        }
        return places.Count;
    }

    /// <summary>The places (world units) each placed object of a level's release keeps in its own data, by object index
    /// (objects with none are left out).</summary>
    public static Dictionary<int, List<(int X, int Y, int Z)>> Of(Spyro2Level level, byte[] entry)
    {
        var data = Spyro2LevelData.Parse(level, entry);
        var sub = Spyro2LevelData.Subfile(entry, level.Name)[3];
        byte[] logic = entry.AsSpan(sub.Offset, sub.Size).ToArray();
        var file = Spyro2LogicFile.Parse(logic, level.Name);
        var (ownAt, ownLength) = file.Block(Spyro2LogicFile.OwnDataBlock);
        int ownEnd = ownAt + ownLength;
        var starts = data.Objects.Select(o => (int)o.PropertiesOffset).Where(o => o > ownAt && o < ownEnd).Append(ownEnd).Distinct().Order().ToList();
        var pointers = file.Fixups.ToHashSet();
        var result = new Dictionary<int, List<(int, int, int)>>();
        foreach (var o in data.Objects)
        {
            int own = (int)o.PropertiesOffset;
            if (own <= ownAt || own >= ownEnd) continue;
            int end = starts.First(s => s > own);
            var places = Find(logic, own, end, pointers.Contains, o.WorldPosition);
            if (places.Count > 0) result[o.Index] = [.. places.Select(k => (I32(logic, k), I32(logic, k + 4), I32(logic, k + 8)))];
        }
        return result;
    }
}
