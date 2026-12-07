using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The places a creature keeps in its own data (sub-file 3's block 9, from its record's +0x00 up to the next
/// object's data): its home (the exact place it stood, where fodder comes back to life: Glimmer's ladybirds) and the points
/// of its path (Glimmer's blue lizards run along eight (x, y, z, 0) points, its little red creatures along five). Seen in
/// the emulator (2026-11-15): a lizard moved without its path runs back to the old path as soon as Spyro comes near. So
/// a creature moved with <see cref="Spyro2ObjectChange.PlacesFollow"/> takes its places along: every aligned (x, y, z)
/// of world units in its own data, none of the three words a pointer (a fix-up), all three at least <see cref="Least"/>,
/// within <see cref="Reach"/> of where it stood across and <see cref="ReachUp"/> in height, is moved by as much as the
/// creature. (The narrower height reach keeps words that only look like places out: a lizard's 65536 before its points.
/// The least word keeps out small numbers near the world's corner: Crystal Glacier's green bug near (1,528, 1,649) keeps
/// (48, 67, 2), the numbers of other objects it looks after; moved as a place they became object numbers far past the
/// level's last and the game stopped as the level started, seen in the emulator, 2026-11-22.)</summary>
public static class Spyro2ScatterPlaces
{
    /// <summary>World units (x and y; 2,048 editor units) and height (z; 512 editor units).</summary>
    public const int Reach = 32768, ReachUp = 8192;
    /// <summary>The least word of a place (world units; 16 editor units). The release's places all lie farther from the
    /// world's corner (their least word is 2,058, Zephyr's armadillos' height); what passed the reaches with a smaller one
    /// was always counts and numbers: Crystal Glacier's (48, 67, 2), (11891, 1, 255), (65526, 17224, 1) and
    /// (47892, 15360, 4), Zephyr's (119521, 7680, 11), Robotica Farms' (255, 255, 255).</summary>
    public const int Least = 256;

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
            if (x < Least || y < Least || z < Least) continue;
            if (Math.Abs(x - home.X) >= Reach || Math.Abs(y - home.Y) >= Reach || Math.Abs(z - home.Z) >= ReachUp) continue;
            found.Add(k);
            k += 8;
        }
        return found;
    }

    private static List<int> OwnedPlaces(Spyro2Level level, int cls, ReadOnlySpan<byte> data, int start, int end,
        Func<int, bool> pointer, (int X, int Y, int Z) home)
    {
        if (level.TemplateIndex != Spyro2GlimmerHunt.Level || cls is not (Spyro2GlimmerHunt.Lizard or Spyro2GlimmerHunt.Burrow))
            return Find(data, start, end, pointer, home);

        // A burrow can share the next lizard's data. The lizard owns the route. Moving a burrow
        // must never shift that route a second time or translate a different lizard's waypoints.
        if (cls == Spyro2GlimmerHunt.Burrow || end - start < 40) return [];
        int points = I32(data, start + 28) & 0xFFFF;
        if (points is < 1 or > 5 || end - start < 40 + points * 16) return [];
        List<int> owned = [];
        for (int i = 0; i < points; i++)
        {
            int at = start + 40 + i * 16;
            if (pointer(at) || pointer(at + 4) || pointer(at + 8)) return [];
            owned.Add(at);
        }
        return owned;
    }

    /// <summary>Moves the places of the object whose own data starts at <paramref name="own"/> (an offset in the object
    /// file) by <paramref name="to"/> − <paramref name="from"/> (world units). <paramref name="block9"/> is block 9 as
    /// bytes starting at <paramref name="ownAt"/>; <paramref name="starts"/> the objects' own-data starts in order (ending
    /// with the block's end); <paramref name="fixups"/> the file's pointer words. Returns how many places moved.</summary>
    internal static int Shift(Spyro2Level level, int cls, byte[] block9, int ownAt, IReadOnlyList<int> starts, IReadOnlyCollection<int> fixups, int own,
        (int X, int Y, int Z) from, (int X, int Y, int Z) to)
    {
        int end = starts.FirstOrDefault(s => s > own, -1);
        if (own <= ownAt || end < 0) return 0;
        var pointers = fixups as ISet<int> ?? fixups.ToHashSet();
        var places = OwnedPlaces(level, cls, block9, own - ownAt, end - ownAt, k => pointers.Contains(k + ownAt), from);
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
            var places = OwnedPlaces(level, o.Class, logic, own, end, pointers.Contains, o.WorldPosition);
            if (places.Count > 0) result[o.Index] = [.. places.Select(k => (I32(logic, k), I32(logic, k + 4), I32(logic, k + 8)))];
        }
        return result;
    }
}
