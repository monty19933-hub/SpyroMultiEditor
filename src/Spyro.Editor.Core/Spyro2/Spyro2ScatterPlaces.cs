using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;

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
    /// <param name="floor">The ground the object stood on: a place on its floor counts however far away it is (a person's
    /// script sends them right across a level: Elora of Autumn Plains 3,300 units, King Fromit of Sunny Beach 3,900).</param>
    public static List<int> Find(ReadOnlySpan<byte> data, int start, int end, Func<int, bool> pointer, (int X, int Y, int Z) home, Spyro2ScatterFloor? floor = null)
    {
        List<int> found = [];
        for (int k = start; k + 12 <= end; k += 4)
        {
            if (!Place(data, k)) continue;
            // (Two half words, 0 and a count, before a place: 65,536 looks like its x, King Fromit's route began with one.)
            if ((I32(data, k) & 0xFFFF) == 0 && k + 16 <= end && Place(data, k + 4)) continue;
            found.Add(k);
            k += 8;
        }
        // A route is a list of rows of sixteen bytes: the rows beside a place that lie near it belong to it, though they hang
        // in the air (the Flagkeeper of Scorch hops from pole to pole, 200 to 390 units up).
        if (floor is not null)
            for (int i = 0; i < found.Count; i++)
                foreach (int k in new[] { found[i] + RowBytes, found[i] - RowBytes })
                    if (k >= start && k + 12 <= end && found.All(f => Math.Abs(f - k) >= 12) && Row(data, k, found[i])) found.Add(k);
        found.Sort();
        return found;

        bool Row(ReadOnlySpan<byte> data, int k, int beside) => !pointer(k) && !pointer(k + 4) && !pointer(k + 8)
            && I32(data, k) is >= FarLeast and < FarMost && I32(data, k + 4) is >= FarLeast and < FarMost && I32(data, k + 8) is >= Least and < FarMost
            && Math.Abs(I32(data, k) - I32(data, beside)) < RowReach && Math.Abs(I32(data, k + 4) - I32(data, beside + 4)) < RowReach && Math.Abs(I32(data, k + 8) - I32(data, beside + 8)) < ReachUp;

        bool Place(ReadOnlySpan<byte> data, int k)
        {
            if (pointer(k) || pointer(k + 4) || pointer(k + 8)) return false;
            int x = I32(data, k), y = I32(data, k + 4), z = I32(data, k + 8);
            if (x < Least || y < Least || z < Least) return false;
            return Math.Abs(x - home.X) < Reach && Math.Abs(y - home.Y) < Reach && Math.Abs(z - home.Z) < ReachUp
                || floor is not null && x >= FarLeast && y >= FarLeast && x < FarMost && y < FarMost && z < FarMost && floor.Under(new(x / 16f, y / 16f, z / 16f), 48, 160) is not null;
        }
    }

    /// <summary>The least and the most of a far place's words (world units): inside the world, off its corner.</summary>
    private const int FarLeast = 8192, FarMost = 0x40000;
    /// <summary>A route's row (x, y, z and a word), and how far apart two rows of one route lie at most (1,024 units).</summary>
    private const int RowBytes = 16, RowReach = 16384;

    private static List<int> OwnedPlaces(Spyro2Level level, int cls, ReadOnlySpan<byte> data, int start, int end,
        Func<int, bool> pointer, (int X, int Y, int Z) home, Spyro2ScatterFloor? floor = null)
    {
        if (level.TemplateIndex != Spyro2GlimmerHunt.Level || cls is not (Spyro2GlimmerHunt.Lizard or Spyro2GlimmerHunt.Burrow))
            return Find(data, start, end, pointer, home, floor);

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

    /// <summary>How much of a person's round is kept when a new ground has no room for all of it, largest first.</summary>
    private static readonly float[] Shares = [1f, 0.85f, 0.7f, 0.55f, 0.4f, 0.3f, 0.2f, 0.12f, 0.06f, 0f];

    /// <summary>Like <see cref="Shift"/> for a person (or a part of a task that works on any ground) on a new ground: the
    /// places a script sends them to must have floor there too. Moved by the same step alone, they often lie in the sea or
    /// under a hill, and who is sent there is lost with what they give: Brother Ned of Colossus steps 750 units aside once
    /// the yeti is beaten, and stood at the bottom of the sea with the level's talisman (seen in the emulator, 2026-12-23;
    /// 49 of 79 people who keep places had one off the ground in that game). When one of the places is off the walk, all of
    /// them draw in towards the person by the same share until each, and every step to and between them, is on floor Spyro
    /// walks; their heights are the new floor's, plus as much as they stood over the old one. Places in the air (a camera's,
    /// a flight's) only draw in. Returns the share kept (1: they moved as they were).</summary>
    internal static float Fit(Spyro2Level level, int cls, byte[] block9, int ownAt, IReadOnlyList<int> starts, IReadOnlyCollection<int> fixups, int own,
        (int X, int Y, int Z) from, (int X, int Y, int Z) to, Spyro2ScatterFloor before, Spyro2ScatterFloor now, IReadOnlyDictionary<Spyro2ScatterFloor.Place, int> walk)
    {
        int end = starts.FirstOrDefault(s => s > own, -1);
        if (own <= ownAt || end < 0) return 1;
        var pointers = fixups as ISet<int> ?? fixups.ToHashSet();
        var places = OwnedPlaces(level, cls, block9, own - ownAt, end - ownAt, k => pointers.Contains(k + ownAt), from, before);
        if (places.Count == 0) return 1;
        Vector3f at = new(to.X / 16f, to.Y / 16f, to.Z / 16f), home = new(from.X / 16f, from.Y / 16f, from.Z / 16f);
        float stands = before.Under(home, 48, 400) is { } old ? home.Z - before.Point(old).Z : 0;
        // Each place from where the person stood, how high over the old floor (null: in the air, or over none), and whether
        // there was floor all round it (a cell counts as floor by its middle: at an edge the place itself may hang over it).
        var steps = places.Select(k =>
        {
            Vector3f p = new(I32(block9, k) / 16f, I32(block9, k + 4) / 16f, I32(block9, k + 8) / 16f);
            var f = before.Under(p, 48, 160);
            float? over = f is { } on ? p.Z - before.Point(on).Z : null;
            return (At: k, X: p.X - home.X, Y: p.Y - home.Y, Z: p.Z - home.Z, Over: over, Round: f is { } c && before.Openness(c, 1) >= 1);
        }).ToList();
        foreach (float share in Shares)
        {
            if (Drawn(share) is not { } put) continue;
            for (int i = 0; i < steps.Count; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(block9.AsSpan(steps[i].At), (int)MathF.Round(put[i].X * 16));
                BinaryPrimitives.WriteInt32LittleEndian(block9.AsSpan(steps[i].At + 4), (int)MathF.Round(put[i].Y * 16));
                BinaryPrimitives.WriteInt32LittleEndian(block9.AsSpan(steps[i].At + 8), (int)MathF.Round(put[i].Z * 16));
            }
            return share;
        }
        throw new InvalidOperationException("The last share always fits.");

        Vector3f[]? Drawn(float share)
        {
            var put = new Vector3f[steps.Count];
            Vector3f last = at;
            for (int i = 0; i < steps.Count; i++)
            {
                var s = steps[i];
                Vector3f p = new(at.X + s.X * share, at.Y + s.Y * share, at.Z + s.Z * share);
                if (share == 0 || s.X == 0 && s.Y == 0 && s.Z == 0) { put[i] = at; continue; }
                if (s.Over is not { } over) { put[i] = p; continue; }
                if (Walked(at, p) is not { } floor || Walked(last, p) is null) return null;
                if (s.Round && (now.Under(p with { Z = floor }, 40, 48) is not { } end || now.Openness(end, 1) < 1)) return null;
                // (As it was moved, when that already is on the floor: only what is wrong changes.)
                put[i] = share == 1 && Math.Abs(p.Z - floor - over) < 24 ? p : p with { Z = floor + over };
                last = put[i];
            }
            return put;
        }

        // The floor's height at the end of a straight way over floor Spyro walks, or null.
        float? Walked(Vector3f a, Vector3f b)
        {
            float length = MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)), z = a.Z - stands;
            int n = Math.Max(1, (int)MathF.Ceiling(length / 24));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                if (now.Under(new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, z), 40, 48) is not { } f || !walk.ContainsKey(f)) return null;
                z = now.Point(f).Z;
            }
            return z;
        }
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
