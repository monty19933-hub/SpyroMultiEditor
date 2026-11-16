using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A node of a Spyro 2 drawing tree (<see cref="Spyro2Visibility"/>): its cell (x, y, z in 128-unit steps and
/// its size in those steps), the sectors drawn while the camera is in it, and whether it has children.</summary>
public sealed record Spyro2VisibilityNode(int X, int Y, int Z, int Size, IReadOnlySet<int> Drawn, bool Leaf);

/// <summary>Block 2 of a Spyro 2 level's terrain file: which sectors the game draws from where (USA, 0x80048D18, called
/// with a0 = 0 each frame from 0x80023C04; with a0 = 1 the same code reads block 3 into a 64-entry table).
/// <list type="bullet">
/// <item>The block's data is an octree over the world (0-16,384 editor units each way), split seven times down to cells
/// of 128 units. The position it is walked with is the camera's (0x80067EB8: world units, taken &gt;&gt; 11).</item>
/// <item>A node is [size][child mask][16-bit offset from the node to its first child] then its lists, or [size][0] then
/// its lists when it has no children, or [size] then its lists at the seventh split's level; size counts the header. A
/// child's index is x * 4 + y * 2 + z (1 for the upper half of the cell along that axis); the present children are stored
/// one after another in index order, so the n-th is reached by adding the sizes of those before it.</item>
/// <item>The lists change the parent's set of drawn sectors (one byte per sector, 256 bytes at 0x1F800000, cleared at
/// the start): first sectors taken out, as long as each number is larger than the one before; then sectors added (any
/// order). 0xFF is skipped wherever it stands, so a node that only adds starts with 0xFF.</item>
/// <item>The walk descends while the camera's cell has a child; the set reached is drawn. A first data word of
/// 0xFFFFFFFF makes every sector drawn.</item>
/// </list>
/// Checked: Glimmer's block decodes into 5,569 nodes (4,471 leaves of 128 units) with 33 sectors drawn from the middle
/// leaf and 97 at most; every release level's block decodes (Icy Speedway has none: length 4).</summary>
public static class Spyro2Visibility
{
    public const int Depth = 7, CellUnits = 128, WorldUnits = CellUnits << Depth, MaxSectors = 250, MaxNodeBytes = 255;

    /// <summary>Every node of a block's data (after its length word), parent before children.</summary>
    public static List<Spyro2VisibilityNode> Decode(ReadOnlySpan<byte> data)
    {
        byte[] b = data.ToArray();
        List<Spyro2VisibilityNode> nodes = [];
        if (b.Length >= 4 && BinaryPrimitives.ReadUInt32LittleEndian(b) == uint.MaxValue)
        {
            nodes.Add(new(0, 0, 0, 1 << Depth, Enumerable.Range(0, 256).ToHashSet(), true));
            return nodes;
        }
        void Node(int at, int depth, int x, int y, int z, HashSet<int> parent)
        {
            if (at < 0 || at >= b.Length) throw new InvalidDataException("The level's drawing table is damaged.");
            int size = b[at], mask = depth == 0 ? 0 : b[at + 1], header = depth == 0 ? 1 : mask == 0 ? 2 : 4;
            if (size < header || at + size > b.Length) throw new InvalidDataException("The level's drawing table is damaged.");
            var set = new HashSet<int>(parent);
            int i = at + header, end = at + size, previous = -1;
            if (i < end && b[i] != 0xFF)
                while (i < end && b[i] != 0xFF && b[i] > previous) { set.Remove(b[i]); previous = b[i]; i++; }
            for (; i < end; i++) if (b[i] != 0xFF) set.Add(b[i]);
            nodes.Add(new(x, y, z, 1 << depth, set, mask == 0));
            if (mask == 0) return;
            int child = at + b[at + 2] + (b[at + 3] << 8), half = 1 << (depth - 1);
            for (int k = 0; k < 8; k++)
            {
                if ((mask & (1 << k)) == 0) continue;
                Node(child, depth - 1, x + ((k & 4) != 0 ? half : 0), y + ((k & 2) != 0 ? half : 0), z + ((k & 1) != 0 ? half : 0), set);
                child += b[child];
            }
        }
        Node(0, Depth, 0, 0, 0, []);
        return nodes;
    }

    /// <summary>The sectors drawn with the camera at <paramref name="at"/> (editor units), as the game walks the tree.</summary>
    public static IReadOnlySet<int> DrawnFrom(IReadOnlyList<Spyro2VisibilityNode> nodes, Vector3f at)
    {
        int cx = (int)MathF.Floor(at.X / CellUnits), cy = (int)MathF.Floor(at.Y / CellUnits), cz = (int)MathF.Floor(at.Z / CellUnits);
        Spyro2VisibilityNode? best = null;
        foreach (var n in nodes)
            if (cx >= n.X && cx < n.X + n.Size && cy >= n.Y && cy < n.Y + n.Size && cz >= n.Z && cz < n.Z + n.Size && (best is null || n.Size < best.Size)) best = n;
        return best?.Drawn ?? new HashSet<int>();
    }

    /// <summary>A sector as the tree builder sees it: its bounding sphere (editor units) and what drawing it costs (its
    /// far and near face counts).</summary>
    public readonly record struct Sector(Vector3f Centre, float Radius, int FarFaces, int NearFaces);

    /// <summary>The most a camera place may draw (the release's largest: Scorch draws 4,445 far faces and 6,407 near faces
    /// of 139 sectors from one place, Summer Forest 7,076 near faces), and how far a sector is drawn at most (the
    /// release draws sectors up to about 9,000 units away).</summary>
    public sealed record Budget(int FarFaces = 4400, int NearFaces = 7000, float Distance = 9000, int LeafUnits = 512);

    /// <summary>Builds block 2 (its length word included) for sectors <paramref name="sectors"/> inside
    /// <paramref name="lo"/>-<paramref name="hi"/> (editor units; cells outside it keep their parent's set): each cell draws
    /// the sectors nearest to it, nearest first, up to the budget's distance and face counts (sectors the cell's box
    /// touches always). Children equal to their parent are left out. When every sector fits the budget from everywhere
    /// the block is one node that draws them all.</summary>
    public static byte[] Build(IReadOnlyList<Sector> sectors, Vector3f lo, Vector3f hi, Budget? budget = null)
    {
        budget ??= new();
        if (sectors.Count is < 1 or > MaxSectors) throw new InvalidDataException($"A Spyro 2 level draws 1 to {MaxSectors} pieces of ground; this one would have {sectors.Count}.");
        int leafDepth = Math.Clamp((int)Math.Round(Math.Log2(budget.LeafUnits / (double)CellUnits)), 0, Depth);
        HashSet<int> Set(int x, int y, int z, int size)
        {
            float x0 = x * CellUnits, y0 = y * CellUnits, z0 = z * CellUnits, s = size * CellUnits;
            var order = sectors.Select((t, i) => (i, d: MathF.Max(0, BoxDistance(t.Centre, x0, y0, z0, s) - t.Radius))).OrderBy(p => p.d).ThenBy(p => p.i).ToList();
            HashSet<int> set = [];
            int far = 0, near = 0;
            foreach (var (i, d) in order)
            {
                var t = sectors[i];
                if (d > 0 && (d > budget.Distance || far + t.FarFaces > budget.FarFaces || near + t.NearFaces > budget.NearFaces)) continue;
                set.Add(i); far += t.FarFaces; near += t.NearFaces;
            }
            return set;
        }
        bool Inside(int x, int y, int z, int size)
        {
            float m = budget.LeafUnits;
            float x0 = x * CellUnits, y0 = y * CellUnits, z0 = z * CellUnits, s = size * CellUnits;
            return x0 <= hi.X + m && x0 + s >= lo.X - m && y0 <= hi.Y + m && y0 + s >= lo.Y - m && z0 <= hi.Z + m && z0 + s >= lo.Z - m;
        }
        // The tree as nested nodes: set, children by index.
        var root = new Tree(Set(0, 0, 0, 1 << Depth));
        void Grow(Tree node, int depth, int x, int y, int z)
        {
            if (depth <= leafDepth) return;
            int half = 1 << (depth - 1);
            for (int k = 0; k < 8; k++)
            {
                int nx = x + ((k & 4) != 0 ? half : 0), ny = y + ((k & 2) != 0 ? half : 0), nz = z + ((k & 1) != 0 ? half : 0);
                if (!Inside(nx, ny, nz, half)) continue;
                var child = new Tree(Set(nx, ny, nz, half));
                Grow(child, depth - 1, nx, ny, nz);
                if (child.Children.Count == 0 && child.Drawn.SetEquals(node.Drawn)) continue;
                node.Children[k] = child;
            }
        }
        Grow(root, Depth, 0, 0, 0);

        // Layout: a node's children are stored together (in index order) after all nodes of the level above it have
        // been placed (breadth first), so each node's offset to its first child is forward.
        List<byte> data = [];
        var queue = new Queue<(Tree Node, int Depth, HashSet<int> Parent)>();
        queue.Enqueue((root, Depth, []));
        // First pass: sizes and order; offsets patched after.
        List<(Tree Node, int At, int Depth)> placed = [];
        Dictionary<Tree, int> at = [];
        var order = new List<(Tree Node, int Depth, HashSet<int> Parent)>();
        // Breadth-first order with siblings contiguous.
        order.Add((root, Depth, []));
        for (int q = 0; q < order.Count; q++)
        {
            var (node, depth, _) = order[q];
            foreach (var (k, child) in node.Children.OrderBy(c => c.Key)) order.Add((child, depth - 1, node.Drawn));
        }
        foreach (var (node, depth, parent) in order)
        {
            byte[] lists = Lists(parent, node.Drawn);
            int header = depth == 0 ? 1 : node.Children.Count == 0 ? 2 : 4;
            if (header + lists.Length > MaxNodeBytes)
                throw new InvalidDataException("The ground has too many pieces drawn from one place for the game's drawing table (a place may add or take away about 250 pieces at a time). Make the level smaller or simpler.");
            at[node] = data.Count;
            data.Add((byte)(header + lists.Length));
            if (depth > 0) data.Add((byte)node.Children.Aggregate(0, (m, c) => m | (1 << c.Key)));
            if (header == 4) { data.Add(0); data.Add(0); }
            data.AddRange(lists);
        }
        byte[] result = new byte[4 + ((data.Count + 3) & ~3)];
        data.CopyTo(result, 4);
        foreach (var (node, _, _) in order)
        {
            if (node.Children.Count == 0) continue;
            int first = at[node.Children.OrderBy(c => c.Key).First().Value] - at[node];
            if (first is <= 0 or > 0xFFFF) throw new InvalidDataException("The level's drawing table would be larger than the game can address.");
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(4 + at[node] + 2), (ushort)first);
        }
        BinaryPrimitives.WriteInt32LittleEndian(result, result.Length);
        return result;
    }

    /// <summary>A node's lists: the sectors its parent draws that it does not (ascending), then those it adds; 0xFF
    /// starts the additions when there is nothing to take out or the first addition would continue the ascending run.</summary>
    public static byte[] Lists(IReadOnlySet<int> parent, IReadOnlySet<int> drawn)
    {
        var remove = parent.Where(s => !drawn.Contains(s)).Order().ToList();
        var add = drawn.Where(s => !parent.Contains(s)).Order().ToList();
        List<byte> r = [.. remove.Select(s => (byte)s)];
        if (add.Count > 0 && (remove.Count == 0 || add[0] > remove[^1])) r.Add(0xFF);
        r.AddRange(add.Select(s => (byte)s));
        return [.. r];
    }

    private static float BoxDistance(Vector3f p, float x0, float y0, float z0, float s)
    {
        float dx = MathF.Max(0, MathF.Max(x0 - p.X, p.X - (x0 + s))), dy = MathF.Max(0, MathF.Max(y0 - p.Y, p.Y - (y0 + s))), dz = MathF.Max(0, MathF.Max(z0 - p.Z, p.Z - (z0 + s)));
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private sealed class Tree(HashSet<int> drawn)
    {
        public HashSet<int> Drawn { get; } = drawn;
        public SortedDictionary<int, Tree> Children { get; } = [];
    }
}
