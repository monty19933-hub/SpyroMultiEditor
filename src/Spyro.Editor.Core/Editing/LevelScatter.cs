using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Editing;

/// <summary>Random objects for a level you built, placed the way the game's levels place theirs: the way out at the far
/// end, dragons spread through the rooms, an egg thief with room to run, enemies waiting in the rooms beyond the first
/// (facing the way Spyro comes in) and on the paths between, animals grazing in little groups, baskets and chests by
/// the walls and in far corners, an extra life and a locked chest tucked away with its key somewhere else, and gems in
/// trails along the way, in rings in the open and on the ledges and lookouts. The gems, with what the chests and
/// enemies give, come to exactly the treasure asked for. Nothing is put inside a tower or against a
/// wall, nor in a homeworld's doorways or on the floor in front of them. Every press of Randomize is another seed,
/// so another arrangement; the same seed gives the same one. Like <see cref="LevelFill"/> it reads the level's floor,
/// so it works on any built level.</summary>
public static class LevelScatter
{
    /// <summary>What a placed thing is.</summary>
    public enum Kind
    {
        Dragon, Exit, Thief, Enemy, Animal,
        /// <summary>A basket or vase: flame or charge opens it.</summary>
        Basket,
        /// <summary>A strong chest: only a charge opens it.</summary>
        StrongChest,
        /// <summary>A chest that takes three flames.</summary>
        FlameChest,
        Firework, SpringChest, LifeChest, LockedChest, Key, Egg,
        /// <summary>A tree or a cactus: on open ground or along the foot of a wall.</summary>
        Tree,
        /// <summary>A torch, lamp post or lantern that stands on the floor: along the edges of paths and floors.</summary>
        Light,
        /// <summary>A torch or lamp that hangs on a wall, over head height.</summary>
        WallLight,
        /// <summary>Flowers, grass: little clusters on open ground and by the walls, most of them near the start.</summary>
        Plant,
        /// <summary>A metal chest: only a supercharged Spyro breaks it. Put only at the foot of a generated level's
        /// supercharge track (its design spot), never anywhere else.</summary>
        MetalChest,
    }

    /// <summary>The chests <see cref="Make"/> may use (the level's object set has them).</summary>
    public static readonly IReadOnlyList<Kind> Chests = [Kind.Basket, Kind.StrongChest, Kind.FlameChest, Kind.Firework, Kind.SpringChest, Kind.LifeChest, Kind.LockedChest, Kind.MetalChest];

    /// <summary>How much to place. <paramref name="Treasure"/>: the level's gems in all, counted as the game counts them
    /// (red 1, green 2, blue 5, gold 10, pink 25), with what chests and enemies give. <paramref name="MaxObjects"/>: the
    /// level's free save rows (every object takes one, a dragon three).</summary>
    public sealed record Request(long Seed, int Enemies, int Animals, int Treasure, int MaxObjects)
    {
        /// <summary>Save rows used by an enemy and the objects that must come with it.</summary>
        public int EnemySaveRows { get; init; } = 1;
        public GemTrail? OriginalTrail { get; init; }
        public int Dragons { get; init; }
        public IReadOnlyList<Universal.NativeDragonRescueCamera.Stage> RescueStages { get; init; } = [];
        /// <summary>One entry per egg thief: the number of points its run has.</summary>
        public IReadOnlyList<int> ThiefRoutes { get; init; } = [];
        public IReadOnlyList<ThiefCourse?> ThiefCourses { get; init; } = [];
        public bool Exit { get; init; }
        /// <summary>The kinds of chest to use (<see cref="Chests"/>); a locked chest comes with its key.</summary>
        public IReadOnlySet<Kind> ChestKinds { get; init; } = new HashSet<Kind>();
        public int Eggs { get; init; }
        /// <summary>How hard the arrangement is: harder ones have enemies closer to where Spyro comes into a room and more
        /// of them together, more of the treasure behind enemies and chests, and the best gems at the hardest places.
        /// (How many enemies and animals, and whether there is an extra life, is the caller's to choose.)</summary>
        public LevelDifficulty Difficulty { get; init; } = LevelDifficulty.Medium;
        /// <summary>Scenery to place, by kind (<see cref="Kind.Tree"/>, <see cref="Kind.Light"/>,
        /// <see cref="Kind.WallLight"/>, <see cref="Kind.Plant"/>): how many of each at most.</summary>
        public int GuidePosts { get; init; }
        public IReadOnlyDictionary<Kind, int> Scenery { get; init; } = new Dictionary<Kind, int>();
        /// <summary>Teal gems (50) and rainbow gems (100) take a part of the treasure: one or a few of each, alone at
        /// the level's hardest places (<see cref="Plan.HighGems"/>).</summary>
        public bool TealGems { get; init; }
        public bool RainbowGems { get; init; }
    }

    /// <summary>The value of a teal gem and of a rainbow gem.</summary>
    public const int Teal = 50, Rainbow = 100;

    /// <summary>How many teal and rainbow gems a level of this treasure gets when they are asked for: a rare few, worth
    /// about three tenths of the treasure together. Teal alone: one for every 170 or so, four at most, from a treasure
    /// of 100. Rainbow alone: one for every 330 or so, three at most, from 200. Both: one of each from 300 (a teal one
    /// only from 150), a second rainbow from 800, up to three teal. None in a level too poor for one.</summary>
    public static (int Teal, int Rainbow) HighGemsFor(int treasure, bool teal, bool rainbow)
    {
        treasure = Math.Max(0, treasure);
        if (teal && rainbow)
        {
            if (treasure < 150) return (0, 0);
            if (treasure < 300) return (1, 0);
            int rainbows = Math.Clamp(treasure / 400, 1, 2);
            return (Math.Clamp((int)(treasure * 0.375 - rainbows * Rainbow) / Teal, 1, 3), rainbows);
        }
        if (teal) return (treasure < 100 ? 0 : Math.Clamp((int)(treasure * 0.3) / Teal, 1, 4), 0);
        if (rainbow) return (0, treasure < 200 ? 0 : Math.Clamp((int)(treasure * 0.3) / Rainbow, 1, 3));
        return (0, 0);
    }

    /// <summary>One placed thing: where, which way it faces, what it gives when opened or beaten (gems, 0: nothing), and
    /// for a thief its run.</summary>
    public sealed record Item(Kind Kind, Vector3f Position, int Yaw, int Reward = 0)
    {
        public IReadOnlyList<Vector3f>? Route { get; init; }
        public bool Guide { get; init; }
    }

    public sealed record Plan(IReadOnlyList<Item> Items, IReadOnlyList<(Vector3f Position, int Value)> Gems, int Rooms, IReadOnlyList<string> Notes)
    {
        /// <summary>The level's floors, to check creatures' routes against (<see cref="LevelFill.FitRoute"/>).</summary>
        public LevelFill.FloorGrid? Grid { get; init; }
        public IEnumerable<Item> Of(Kind kind) => Items.Where(i => i.Kind == kind);
        /// <summary>How hard each gem's place is to reach (one weight per gem of <see cref="Gems"/>), for
        /// <see cref="Mix"/> when the gems must come to another total after all.</summary>
        public IReadOnlyList<double> GemHardness { get; init; } = [];
        /// <summary>The group each gem lies in (one number per gem of <see cref="Gems"/>): a group's gems are one
        /// colour where the total allows (<see cref="Values"/>).</summary>
        public IReadOnlyList<int> GemGroups { get; init; } = [];
        /// <summary>Gem groups whose height was planned for collecting during a dive.</summary>
        public IReadOnlySet<int> UnderwaterGemGroups { get; init; } = new HashSet<int>();
        /// <summary>Teal (50) and rainbow (100) gems, each alone at one of the level's hardest places. They are not
        /// among <see cref="Gems"/>.</summary>
        public IReadOnlyList<(Vector3f Position, int Value)> HighGems { get; init; } = [];
        /// <summary>The gems the plan comes to: loose ones, the teal and rainbow ones, and what chests and enemies give.</summary>
        public int Treasure => Gems.Sum(g => g.Value) + HighGems.Sum(g => g.Value) + Items.Sum(i => i.Reward);
    }

    /// <summary>A stretch of open floor: its cells, the most open one (its middle), where the walk from the start first
    /// reaches it (its way in), and how far that walk is.</summary>
    private sealed class Room
    {
        public readonly List<LevelFill.FloorGrid.Place> Cells = [];
        public LevelFill.FloorGrid.Place Middle, Entry;
        public int Depth;
        public Vector3f MiddlePoint, EntryPoint;
    }

    /// <summary>The level's upright faces (walls, towers, trunks, the sides of rocks): what stands on a floor without
    /// being one. The floor grid sees only floors, so the ground under a tower looks as open as a meadow.</summary>
    internal sealed class Uprights
    {
        private readonly record struct Tri(Vector3f A, Vector3f B, Vector3f C, float Nx, float Ny, bool Sided);
        private readonly Dictionary<(int, int), List<(float Lo, float Hi)>> _spans = [];
        private readonly Dictionary<(int, int), List<(float Lo, float Hi)>> _collision = [];
        private readonly Dictionary<int, List<Tri>> _rows = [], _columns = [];
        private readonly Dictionary<Vector3f, bool> _inside = [];
        private const float Band = 64, Reach = 700;

        public Uprights(SceneDocument scene)
        {
            var own = new Dictionary<(int, int), (float Lo, float Hi)>();
            foreach (var surface in scene.Surfaces) Add(surface.Vertices, surface);
            foreach (var face in scene.CollisionFaces ?? []) Add(face.Vertices, null);
            void Add(Vector3f[] v, AuthoredSurface? s)
            {
                for (int t = 1; t + 1 < v.Length; t++)
                {
                    Vector3f a = v[0], b = v[t], c = v[t + 1];
                    float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
                    float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                    float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (len < 1 || Math.Abs(nz) / len >= 0.6f) continue;
                    // Every column of the floor grid the face passes through, and how high it stands there.
                    own.Clear();
                    int steps = Math.Max(1, (int)MathF.Ceiling(Math.Max(MathF.Sqrt(ux * ux + uy * uy + uz * uz), MathF.Sqrt(vx * vx + vy * vy + vz * vz)) / 12));
                    for (int i = 0; i <= steps; i++)
                        for (int j = 0; i + j <= steps; j++)
                        {
                            float f = (float)i / steps, g = (float)j / steps, z = a.Z + f * uz + g * vz;
                            var key = ((int)MathF.Floor((a.X + f * ux + g * vx) / LevelFill.Cell), (int)MathF.Floor((a.Y + f * uy + g * vy) / LevelFill.Cell));
                            own[key] = own.TryGetValue(key, out var span) ? (Math.Min(span.Lo, z), Math.Max(span.Hi, z)) : (z, z);
                        }
                    foreach (var (key, span) in own)
                    {
                        if (!_spans.TryGetValue(key, out var list)) _spans[key] = list = [];
                        list.Add(span);
                        if (s?.NoCollision != true)
                        {
                            if (!_collision.TryGetValue(key, out var obstacles)) _collision[key] = obstacles = [];
                            obstacles.Add(span);
                        }
                    }
                    if (s == null) continue;
                    int side = s.TwoSided ? 0 : s.FrontReversed ? -1 : 1;
                    var tri = new Tri(a, b, c, side * nx, side * ny, side != 0);
                    void Index(Dictionary<int, List<Tri>> bands, float lo, float hi)
                    {
                        for (int k = (int)MathF.Floor(lo / Band); k <= (int)MathF.Floor(hi / Band); k++)
                        {
                            if (!bands.TryGetValue(k, out var list)) bands[k] = list = [];
                            list.Add(tri);
                        }
                    }
                    Index(_rows, Math.Min(a.Y, Math.Min(b.Y, c.Y)), Math.Max(a.Y, Math.Max(b.Y, c.Y)));
                    Index(_columns, Math.Min(a.X, Math.Min(b.X, c.X)), Math.Max(a.X, Math.Max(b.X, c.X)));
                }
            }
        }

        // The walk crosses only collidable geometry. A decorative skyline does not seal
        // a path and a thin, invisible collision face still stops a glide.
        internal bool Blocks(int x, int y, float z)
        {
            if (_collision.TryGetValue((x, y), out var walls))
                foreach (var wall in walls)
                    if (wall.Hi > z + 14 && wall.Lo < z + 80) return true;
            return false;
        }

        /// <summary>Whether something upright stands at <paramref name="p"/> or right next to it, from Spyro's knees to
        /// over his head (the wall below a ledge he stands on does not count).</summary>
        public bool Near(Vector3f p)
        {
            int x = (int)MathF.Floor(p.X / LevelFill.Cell), y = (int)MathF.Floor(p.Y / LevelFill.Cell);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (_spans.TryGetValue((x + dx, y + dy), out var list) && list.Any(e => e.Hi > p.Z + 14 && e.Lo < p.Z + 100)) return true;
            return false;
        }

        /// <summary>Whether <paramref name="p"/> is inside something solid (a tower, a rock): looking north, south, east
        /// and west from there, the nearest wall shows its back.</summary>
        public bool Inside(Vector3f p)
        {
            if (_inside.TryGetValue(p, out bool known)) return known;
            float z = p.Z + 40;
            int behind = 0;
            foreach (var (alongX, sign) in new[] { (true, 1f), (true, -1f), (false, 1f), (false, -1f) })
            {
                float u = alongX ? p.Y : p.X, from = alongX ? p.X : p.Y, best = Reach;
                bool back = false;
                if (!(alongX ? _rows : _columns).TryGetValue((int)MathF.Floor(u / Band), out var tris)) continue;
                foreach (var t in tris)
                {
                    // The face seen along the ray (is the ray's line inside it?), then how far along the ray it stands.
                    float au = alongX ? t.A.Y : t.A.X, bu = (alongX ? t.B.Y : t.B.X) - au, cu = (alongX ? t.C.Y : t.C.X) - au;
                    float bz = t.B.Z - t.A.Z, cz = t.C.Z - t.A.Z, d = bu * cz - cu * bz;
                    if (Math.Abs(d) < 0.001f) continue;
                    float f = ((u - au) * cz - cu * (z - t.A.Z)) / d, g = (bu * (z - t.A.Z) - (u - au) * bz) / d;
                    if (f < 0 || g < 0 || f + g > 1) continue;
                    float aw = alongX ? t.A.X : t.A.Y, bw = alongX ? t.B.X : t.B.Y, cw = alongX ? t.C.X : t.C.Y;
                    float along = (aw + f * (bw - aw) + g * (cw - aw) - from) * sign;
                    if (along <= 0 || along >= best) continue;
                    best = along;
                    back = t.Sided && (alongX ? t.Nx : t.Ny) * sign > 0;
                }
                if (back) behind++;
            }
            return _inside[p] = behind >= 3;
        }

        /// <summary>Whether a wall rises within <paramref name="cells"/> grid cells of <paramref name="p"/> (the game's
        /// gems and chests mostly lie within a hundred units of one).</summary>
        public bool Within(Vector3f p, int cells)
        {
            int x = (int)MathF.Floor(p.X / LevelFill.Cell), y = (int)MathF.Floor(p.Y / LevelFill.Cell);
            for (int dx = -cells; dx <= cells; dx++)
                for (int dy = -cells; dy <= cells; dy++)
                    if (dx * dx + dy * dy <= cells * cells + cells && _spans.TryGetValue((x + dx, y + dy), out var list) && list.Any(e => e.Hi > p.Z + 30 && e.Lo < p.Z + 90)) return true;
            return false;
        }

        /// <summary>The nearest wall that stands over a place's floor (rising 60 units or more over it) within
        /// <paramref name="reach"/>: how far and where (the middle of its grid column), or null. With
        /// <paramref name="ray"/>: only walls within about thirty degrees of that direction.</summary>
        public (float D, float X, float Y)? Nearest(Vector3f p, float reach, (float X, float Y)? ray = null)
        {
            int x = (int)MathF.Floor(p.X / LevelFill.Cell), y = (int)MathF.Floor(p.Y / LevelFill.Cell), r = (int)MathF.Ceiling(reach / LevelFill.Cell);
            (float D, float X, float Y)? best = null;
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (!_spans.TryGetValue((x + dx, y + dy), out var list) || !list.Any(e => e.Hi >= p.Z + 60 && e.Lo <= p.Z + 50)) continue;
                    float wx = (x + dx + 0.5f) * LevelFill.Cell, wy = (y + dy + 0.5f) * LevelFill.Cell, vx = wx - p.X, vy = wy - p.Y, d = MathF.Sqrt(vx * vx + vy * vy);
                    if (d > reach || best is { } b && d >= b.D) continue;
                    if (ray is { } q && (d < 1 || (vx * q.X + vy * q.Y) / d < 0.86f)) continue;
                    best = (d, wx, wy);
                }
            return best;
        }

        /// <summary>A wall right beside a place on the floor that rises from Spyro's knees to well over his head: the
        /// point on it nearest the place (about; at the place's height), or null. The place itself must be clear.</summary>
        public Vector3f? WallBeside(Vector3f p)
        {
            int x = (int)MathF.Floor(p.X / LevelFill.Cell), y = (int)MathF.Floor(p.Y / LevelFill.Cell);
            if (_spans.TryGetValue((x, y), out var here) && here.Any(e => e.Hi > p.Z + 14 && e.Lo < p.Z + 100)) return null;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                // One upright face tall enough in the next column that way, or the one after it.
                for (int step = 1; step <= 2; step++)
                {
                    if (!_spans.TryGetValue((x + dx * step, y + dy * step), out var list)) continue;
                    if (!list.Any(e => e.Lo < p.Z + 50 && e.Hi > p.Z + 190)) break;
                    // The near side of that column: the wall passes through it.
                    float reach = (step - 0.5f) * LevelFill.Cell + 6;
                    var at = new Vector3f((x + 0.5f) * LevelFill.Cell + dx * reach, (y + 0.5f) * LevelFill.Cell + dy * reach, p.Z);
                    return Inside(at) ? null : at;
                }
            }
            return null;
        }

        /// <summary>Free of walls: not in one, not against one. <paramref name="small"/>: a gem, which may lie right at
        /// a wall's foot (only where it lies itself must be clear).</summary>
        public bool Open(Vector3f p, bool small = false) => !(small ? At(p) : Near(p)) && !Inside(p);

        /// <summary>A wall where <paramref name="p"/> is or within about a gem's width of it.</summary>
        private bool At(Vector3f p)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    float reach = dx != 0 && dy != 0 ? 17 : 24;
                    if (_spans.TryGetValue(((int)MathF.Floor((p.X + dx * reach) / LevelFill.Cell), (int)MathF.Floor((p.Y + dy * reach) / LevelFill.Cell)), out var list) &&
                        list.Any(e => e.Hi > p.Z + 14 && e.Lo < p.Z + 100)) return true;
                }
            return false;
        }
    }

    private static float Dist2(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z) / 4;
    private static double Range(LevelRandom rnd, double a, double b) => a + (b - a) * rnd.NextDouble();
    // The same amount of treasure can lead Spyro through many small reds
    // or a handful of valuable gems. Learn the host slot's loose denominations
    // separately from chests and enemy drops. No positions are copied.
    public sealed class GemTrail
    {
        private readonly int[] sorted;
        public double Share { get; }
        public double Mean { get; }

        private GemTrail(int[] source, int total)
        {
            sorted = source;
            Mean = source.Average();
            Share = source.Sum() / (double)total;
        }

        public static GemTrail? Measure(IEnumerable<int> classes, int total)
        {
            if (total <= 0 || !LevelFeel.On) return null;
            int[] values = [.. classes.Select(c => Scene.GemValue.TryFromIdByte(c, out var g) ? g.Value : 0)
                .Where(v => v != 0).Order()];
            return values.Length >= 5 && values.Sum() <= total ? new GemTrail(values, total) : null;
        }

        public static GemTrail? From(Universal.UniversalLevelData data, RandomGameSlot slot)
        {
            if (slot.Role is not (RandomGameRole.Level or RandomGameRole.Homeworld or RandomGameRole.Boss)) return null;
            return Measure(Enumerable.Range(0, data.Scene().RowCount)
                .Select(row => (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(data.Row(row).AsSpan(0x36))), slot.Treasure);
        }

        internal int[] Match(int n, int total)
        {
            // Sample the full distribution even in a reduced slot. If the actual
            // drops changed, use the smallest denomination adjustments that pay
            // the difference, keeping trail positions wherever possible.
            if (n <= 0 || total <= 0) return new int[n];
            var preferred = Enumerable.Range(0, n).Select(i => sorted[(2 * i + 1) * sorted.Length / (2 * n)]).ToArray();
            if (preferred.Sum() == total) return preferred;
            return FitPlacedTreasure(preferred, n, total, preserveTrail: true);
        }
    }

    public static readonly int[] Colours = [1, 2, 5, 10, 25];

    /// <summary>The game's own figures, measured over its thirty levels on foot (study/objects.py): of a level's
    /// treasure 31% lies loose, 46% is in chests and 23% comes from enemies; for every hundred of treasure a level has
    /// about ten chests (with the extra lives and the locked chest), seven enemies and sixteen loose gems worth a little over two apiece (62% red, 24% green, 10%
    /// blue, 3% gold, 1% pink).</summary>
    public const double LooseShare = 0.31, ChestsPerHundred = 9.2, EnemiesPerHundred = 6.7, LooseGemValue = 2.13;

    /// <summary>Where along the walk from the start the game's levels have their things: the share of each kind in each
    /// tenth of the walk (to its 98th hundredth), pooled over Spyro the Dragon's 24 levels on foot (study/insomniac.py,
    /// 2026-11-21). The game spreads its treasure along the whole walk and rewards the far end as well as the middle;
    /// little lies right by the start and its dragons stand from the middle on.</summary>
    public static readonly double[] GemsAlong = [0.04, 0.09, 0.09, 0.11, 0.10, 0.10, 0.13, 0.10, 0.08, 0.14],
        ChestsAlong = [0.03, 0.06, 0.11, 0.09, 0.10, 0.13, 0.13, 0.16, 0.10, 0.09],
        EnemiesAlong = [0.03, 0.09, 0.09, 0.12, 0.09, 0.18, 0.11, 0.10, 0.11, 0.09],
        DragonsAlong = [0.01, 0.05, 0.05, 0.10, 0.18, 0.10, 0.18, 0.15, 0.12, 0.07],
        ThingsAlong = [0.035, 0.08, 0.10, 0.11, 0.10, 0.14, 0.12, 0.12, 0.10, 0.105];

    /// <summary>Where along Random objects' own walk the dragons go since 2026-11-30, so that measured with the study's
    /// walk (which also jumps and glides, and so shortens the way to many places) they stand as deep as the game's:
    /// 0.59 of the way along (median of its levels on foot), where <see cref="DragonsAlong"/> gave 0.54. Bigger rooms
    /// counted for more too (open floor squared), and big rooms lie early in a level.</summary>
    public static readonly double[] DragonsDeep = [0.0, 0.02, 0.03, 0.07, 0.13, 0.12, 0.18, 0.17, 0.16, 0.12];

    /// <summary>The way out stands at least this far from the start as the crow flies where the level allows (the game's
    /// nearest Return Home is 1,119 units from the start).</summary>
    public const float ExitFromStart = 1100;
    /// <summary>An egg or orb lies at least this far from the start as the crow flies where the level allows (the other two games' new
    /// levels keep theirs 1,000 away, too).</summary>
    public const float RewardFromStart = 1000;

    /// <summary>The enemies a level of this treasure has in the game, more or fewer by the difficulty.</summary>
    public static int EnemiesFor(int treasure, LevelDifficulty difficulty) => Math.Clamp((int)Math.Round(Math.Max(0, treasure) / 100.0 * difficulty switch
    {
        LevelDifficulty.Easy => 4.5, LevelDifficulty.Hard => 9.5, LevelDifficulty.Kaizo => 13, _ => EnemiesPerHundred,
    }), 3, 40);

    /// <summary>The animals for Sparx (a level of the game has about five): plenty when easy, none in Kaizo.</summary>
    public static int AnimalsFor(LevelDifficulty difficulty) => difficulty switch { LevelDifficulty.Easy => 8, LevelDifficulty.Hard => 3, LevelDifficulty.Kaizo => 0, _ => 5 };

    /// <summary>Which of a level's kinds of enemy lives where: for each place, the number of the kind its area belongs to (the
    /// first is met first), so an area has one kind, two where areas meet.</summary>
    public static int[] CreatureAreas(IReadOnlyList<Vector3f> places, Vector3f start, int kinds) => EncounterLayout.Areas(places, start, kinds);

    /// <summary>What a kind of chest, or an enemy, gives in the game: gems and how often (of a hundred).</summary>
    private static IReadOnlyList<(int Gems, double Weight)> Gives(Kind kind) => kind switch
    {
        Kind.Basket => [(1, 4), (2, 45), (5, 38), (10, 11), (25, 2)],
        Kind.StrongChest => [(1, 3), (2, 44), (5, 42), (10, 10), (25, 1)],
        Kind.SpringChest => [(1, 3), (2, 26), (5, 42), (10, 24), (25, 5)],
        Kind.FlameChest => [(1, 8), (2, 23), (5, 35), (10, 32), (25, 2)],
        Kind.Firework => [(1, 6), (2, 3), (5, 44), (10, 25), (25, 22)],
        Kind.LockedChest => [(2, 40), (5, 30), (10, 10), (25, 20)],
        // (A metal chest is the reward at the end of a supercharge run: the better gems.)
        Kind.MetalChest => [(5, 30), (10, 45), (25, 25)],
        _ => [(1, 20), (2, 35), (5, 35), (10, 10)],
    };

    /// <param name="hints">Good places for gems the level's maker left (<see cref="SceneDocument.GemSpots"/>: a generated
    /// level's paths, ledges, lookouts and stepping stones; an imported level's own gem places).</param>
    /// <param name="occupied">Objects already in the level, kept clear.</param>
    public static Plan Make(SceneDocument scene, Request request, IReadOnlyList<Vector3f>? hints = null, IReadOnlyList<Vector3f>? occupied = null)
    {
        var grid = new LevelFill.FloorGrid(scene);
        var upright = grid.Walls;
        Dictionary<LevelFill.FloorGrid.Place, LevelFill.FloorGrid.Place>? parents = LevelFeel.On && request.Exit ? [] : null;
        var connected = grid.RewardWalk(scene.Spawn, scene.Swimming, parents);
        var swimRoute = scene.Swimming ? connected : null;
        // Use land Spyro can reach and leave. Keep the swim surfaces separately for validating dive rewards.
        var walk = swimRoute?.Where(p => !grid.IsWater(p.Key)).ToDictionary() ?? connected;
        List<string> notes = [];
        if (walk.Count == 0) return new([], [], 0, ["No floor under the start, so nothing was placed."]) { Grid = grid };
        var rnd = new LevelRandom(request.Seed);
        var spawn = scene.Spawn;
        float cell = LevelFill.Cell;
        // In a fixed order (the walk's own order differs from run to run), so a seed always gives the same level.
        // Things stand on level floor only (the walk itself runs over slopes too).
        var order = walk.Keys.Where(grid.IsLevel).OrderBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Layer).ToList();
        if (order.Count == 0) return new([], [], 0, ["No level floor to stand things on, so nothing was placed."]) { Grid = grid };
        var open = order.ToDictionary(c => c, c => grid.Openness(c, 8));
        var point = order.ToDictionary(c => c, grid.Point);
        var byColumn = order.GroupBy(c => (c.X, c.Y)).ToDictionary(g => g.Key, g => g.ToList());
        int far = walk.Values.Max();
        // How far along the walk from the start a place lies, in tenths of the level's walk (to its 98th hundredth, so a
        // stray far corner does not stretch it). Things are placed so that each tenth gets the share of them the game's
        // levels have there (GemsAlong and the rest), however much floor the tenth has: a wide first room does not gather
        // the level's treasure, and the far end is rewarded.
        var walkOrder = order.Select(c => walk[c]).Order().ToList();
        int walkReach = Math.Max(1, walkOrder[(int)(0.98 * (walkOrder.Count - 1))]);
        int Tenth(LevelFill.FloorGrid.Place c) => Math.Min(9, (int)(10.0 * walk[c] / walkReach));
        // A weight for each of <from> so that picks among them fall in the tenths of the walk as <profile> has them.
        Func<LevelFill.FloorGrid.Place, double> Along(IEnumerable<LevelFill.FloorGrid.Place> from, double[] profile)
        {
            var count = new int[10];
            foreach (var c in from) count[Tenth(c)]++;
            return c => profile[Tenth(c)] / Math.Max(1, count[Tenth(c)]);
        }
        // How far a place is from the start as the crow flies, as a share of the level's reach (the game's own levels,
        // measured this way: animals at 0.43, enemies and chests at 0.5, the best gems at 0.6 to 0.8).
        float reachAway = Math.Max(1, order.Max(c => MathF.Sqrt((point[c].X - spawn.X) * (point[c].X - spawn.X) + (point[c].Y - spawn.Y) * (point[c].Y - spawn.Y))));
        double Away(Vector3f p) => Math.Sqrt((p.X - spawn.X) * (p.X - spawn.X) + (p.Y - spawn.Y) * (p.Y - spawn.Y)) / reachAway;
        IEnumerable<LevelFill.FloorGrid.Place> Around(LevelFill.FloorGrid.Place c)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0 || !byColumn.TryGetValue((c.X + dx, c.Y + dy), out var list)) continue;
                    foreach (var n in list) if (Math.Abs(point[n].Z - point[c].Z) <= 40) yield return n;
                }
        }

        // Raised places: floor that stands half a jump or more over the middle height of the floor about it (a ledge,
        // a terrace, a hilltop), and perches: small pieces of floor at a level of their own (the top of a flight of
        // steps, an islet, a ledge reached by a glide). A quarter of the game's gems and chests are on such places,
        // and most of its keys.
        var heights = new Dictionary<(int, int), List<float>>();
        foreach (var c in order)
        {
            var key = (c.X >> 3, c.Y >> 3);
            if (!heights.TryGetValue(key, out var list)) heights[key] = list = [];
            list.Add(point[c].Z);
        }
        var middle = heights.ToDictionary(h => h.Key, h => { h.Value.Sort(); return (Z: h.Value[h.Value.Count / 2], N: h.Value.Count); });
        var about = new Dictionary<(int, int), float>();
        foreach (var key in middle.Keys)
        {
            // The middle height of the floor within about six hundred units, by the middles of the squares round it.
            var near = new List<(float Z, int N)>();
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                    if (middle.TryGetValue((key.Item1 + dx, key.Item2 + dy), out var m)) near.Add(m);
            near.Sort((a, b) => a.Z.CompareTo(b.Z));
            int half = near.Sum(m => m.N) / 2, run = 0;
            float z = near[^1].Z;
            foreach (var m in near) { run += m.N; if (run > half) { z = m.Z; break; } }
            about[key] = z;
        }
        var high = order.Where(c => point[c].Z - about[(c.X >> 3, c.Y >> 3)] >= 50).ToHashSet();
        var perch = new HashSet<LevelFill.FloorGrid.Place>();
        // The middle of each perch (its most open place): where a key, a chest or the level's best gem goes.
        List<LevelFill.FloorGrid.Place> perchSpots = [];
        {
            var seen = new HashSet<LevelFill.FloorGrid.Place>();
            foreach (var start in order)
            {
                if (!seen.Add(start)) continue;
                List<LevelFill.FloorGrid.Place> piece = [start];
                for (int k = 0; k < piece.Count; k++)
                    foreach (var n in Around(piece[k]))
                        if (Math.Abs(point[n].Z - point[piece[k]].Z) <= 12 && seen.Add(n)) piece.Add(n);
                if (piece.Count >= 240) continue;
                perch.UnionWith(piece);
                var best = piece.Where(c => walk[c] > 16).OrderByDescending(c => open[c]).ThenBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Layer).Cast<LevelFill.FloorGrid.Place?>().FirstOrDefault();
                if (best is { } spot && open[spot] >= 1 && piece.Count >= 8) perchSpots.Add(spot);
            }
        }
        var raised = order.Where(c => (high.Contains(c) || perch.Contains(c)) && open[c] >= 1 && walk[c] > 10).ToList();
        // Rooms: stretches of floor open at least four cells all round, joined cell to cell.
        var rooms = new List<Room>();
        var roomOf = new Dictionary<LevelFill.FloorGrid.Place, Room>();
        foreach (var start in order)
        {
            if (open[start] < 4 || roomOf.ContainsKey(start)) continue;
            var room = new Room();
            var queue = new Queue<LevelFill.FloorGrid.Place>();
            queue.Enqueue(start); roomOf[start] = room;
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                room.Cells.Add(c);
                foreach (var n in Around(c))
                    if (open[n] >= 4 && !roomOf.ContainsKey(n)) { roomOf[n] = room; queue.Enqueue(n); }
            }
            if (room.Cells.Count < 30) { foreach (var c in room.Cells) roomOf.Remove(c); continue; }
            room.Cells.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Layer.CompareTo(b.Layer));
            float mx = room.Cells.Average(c => point[c].X), my = room.Cells.Average(c => point[c].Y);
            room.Middle = room.Cells.OrderByDescending(c => open[c]).ThenBy(c => (point[c].X - mx) * (point[c].X - mx) + (point[c].Y - my) * (point[c].Y - my)).First();
            room.Entry = room.Cells.OrderBy(c => walk[c]).First();
            room.Depth = walk[room.Middle];
            room.MiddlePoint = point[room.Middle]; room.EntryPoint = point[room.Entry];
            rooms.Add(room);
        }
        rooms.Sort((a, b) => a.Depth.CompareTo(b.Depth));
        var first = rooms.Count == 0 ? null : rooms.MinBy(r => Dist2(r.MiddlePoint, spawn));
        if (rooms.Count == 0) notes.Add("The level has no open floor to speak of, so things stand where they fit.");
        // A room's fringe: the floor between its open middle and its walls.
        var fringe = new Dictionary<LevelFill.FloorGrid.Place, Room>();
        var spread = new Queue<(LevelFill.FloorGrid.Place Cell, int Steps)>();
        foreach (var room in rooms) foreach (var c in room.Cells) spread.Enqueue((c, 0));
        while (spread.Count > 0)
        {
            var (c, steps) = spread.Dequeue();
            var room = roomOf.TryGetValue(c, out var own) ? own : fringe[c];
            if (steps >= 6) continue;
            foreach (var n in Around(c))
                if (!roomOf.ContainsKey(n) && !fringe.ContainsKey(n)) { fringe[n] = room; spread.Enqueue((n, steps + 1)); }
        }
        // Where a walk ends (a far corner, the top of a ledge), the floor by rooms' walls, and small rooms off the way (nooks).
        var ends = order.Where(c => open[c] >= 1 && walk[c] > 30 && Around(c).All(n => walk[n] <= walk[c])).ToList();
        var edges = order.Where(c => open[c] is 1 or 2 && fringe.ContainsKey(c) && walk[c] > 24).ToList();
        var nooks = rooms.Where(r => r != first && r.Cells.Count < 260).ToList();
        // The floor by the walls: within about a hundred units of a wall that rises beside it (where the level has few
        // such walls, as islands do, the floor near its edges as well).
        var byWall = order.Where(c => open[c] >= 1 && walk[c] > 10 && upright.Within(point[c], 3)).ToList();
        if (byWall.Count < 60) byWall = [.. byWall.Concat(edges).Distinct()];
        var nearWall = byWall.ToHashSet();
        // Right by them: about two steps from the wall, where most of the game's chests stand.
        var hardBy = byWall.Where(c => upright.Within(point[c], 2)).ToList();
        if (hardBy.Count < 40) hardBy = byWall;

        // A maker's place, on the plain floor under it (none there: not used).
        Vector3f? OnFloor(Vector3f g)
        {
            var floors = grid.Floors(g.X, g.Y).Where(f => f.Plain && Math.Abs(f.Z - g.Z) <= 120).ToList();
            if (floors.Count == 0) return null;
            var at = g with { Z = floors.MinBy(f => Math.Abs(f.Z - g.Z)).Z };
            return walk.ContainsKey(grid.Nearest(at)) ? at : null;
        }
        var places0 = hints?.Select(OnFloor).Where(p => p != null).Select(p => p!.Value).ToList() ?? [];
        List<Vector3f> taken = [.. occupied ?? [], spawn];
        // A homeworld's doorways: nothing stands in one, nor on the floor in front of it and just behind it, where Spyro
        // walks in and comes back out; enemies keep well away from them altogether.
        List<Vector3f> doorways = [];
        foreach (var door in scene.Portals ?? [])
        {
            var (fx, fy) = DoorwayShapes.Facing(door.Heading);
            for (float t = -360; t <= 720; t += 120) doorways.Add(new(door.Position.X - (float)fx * t, door.Position.Y - (float)fy * t, door.Position.Z));
        }
        taken.AddRange(doorways);
        // Supercharge tracks (a generated level's design): the run-in at the top, the track and the way into its vault
        // are kept clear, so Spyro can charge straight down it into the metal chest at its foot.
        var tracks = (scene.Design ?? []).Where(s => s.Kind == SuperchargeRules.TrackSpot).OrderBy(s => s.Room)
            .Select(t => (Top: t, Chest: (scene.Design ?? []).FirstOrDefault(c => c.Kind == SuperchargeRules.ChestSpot && c.Room == t.Room)))
            .Where(t => t.Chest != null).ToList();
        foreach (var (top, foot) in tracks)
        {
            float tx = foot!.At.X - top.At.X, ty = foot.At.Y - top.At.Y, length = MathF.Sqrt(tx * tx + ty * ty);
            for (float s = -120; s < length; s += 90)
            {
                float t = Math.Clamp(s / Math.Max(1, length), 0, 1);
                taken.Add(new(top.At.X + tx * s / Math.Max(1, length), top.At.Y + ty * s / Math.Max(1, length), top.At.Z + (foot.At.Z - top.At.Z) * t));
            }
        }
        bool OffDoorways(Vector3f p) => doorways.All(q => Dist2(q, p) >= 560 * 560);
        // Off the supercharge tracks' way down (as the crow flies): nothing but the metal chest stands there.
        bool OffTracks(Vector3f p, float d) => tracks.All(t =>
        {
            float tx = t.Chest!.At.X - t.Top.At.X, ty = t.Chest.At.Y - t.Top.At.Y, l2 = tx * tx + ty * ty;
            float s = l2 <= 0 ? 0 : Math.Clamp(((p.X - t.Top.At.X) * tx + (p.Y - t.Top.At.Y) * ty) / l2, 0, 1);
            float ex = t.Top.At.X + tx * s - p.X, ey = t.Top.At.Y + ty * s - p.Y;
            return ex * ex + ey * ey >= d * d;
        });
        // Teal and rainbow gems lie alone: nothing else is put within a few steps of one.
        List<(Vector3f Position, int Value)> highGems = [];
        var chases = new ChaseLanes();
        bool Clear(Vector3f p, float d, bool small = false) => (small || chases.Clear(p, 128)) &&
            taken.All(t => Dist2(t, p) >= d * d) && upright.Open(p, small) &&
            highGems.All(g => (g.Position.X - p.X) * (g.Position.X - p.X) + (g.Position.Y - p.Y) * (g.Position.Y - p.Y) >= 180 * 180);
        bool ClearWalk(Vector3f a, Vector3f b) => WalkLane(a, b, false);
        bool WalkLane(Vector3f a, Vector3f b, bool chase)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(dx * dx + dy * dy) / 16));
            float last = a.Z;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps, z = a.Z + (b.Z - a.Z) * t;
                float x = a.X + dx * t, y = a.Y + dy * t;
                if (grid.FloorNear(x, y, z + 20) is not { } h || MathF.Abs(z - h) > (chase ? 20 : 24) ||
                    MathF.Abs(last - h) > 24 || !grid.Floors(x, y).Any(f => f.Plain && MathF.Abs(f.Z - h) < 4)) return false;
                var at = new Vector3f(x, y, h);
                if (!walk.ContainsKey(grid.Nearest(at)) || !upright.Open(at, true)) return false;
                // The runner interpolates between waypoints. A low roof or the
                // neighbouring storey can be clear at foot height alone.
                if (chase)
                {
                    var path = new Vector3f(x, y, z);
                    if (!walk.ContainsKey(grid.Nearest(path)) || !upright.Open(path, true)
                        || !grid.Floors(x, y).Any(f => f.Plain && MathF.Abs(f.Z - z) <= 20)) return false;
                }
                last = h;
            }
            return Math.Abs(last - b.Z) <= (chase ? 18 : 6);
        }
        T? Pick<T>(IReadOnlyList<T> items, Func<T, double> weight) where T : struct =>
            items.Count == 0 ? null : rnd.Pick<T>([.. items.Select(i => (i, Math.Max(0.0001, weight(i))))]);
        List<Item> items = [];
        Vector3f Arrival(Vector3f at, Vector3f entry)
        {
            if (ClearWalk(at, entry) || CellNear(at) is not { } here) return entry;
            // Follow the descending distance field until the trail bends out of view.
            // A doorway beyond the bend is a poor aiming point for a guard.
            Vector3f? last = null;
            for (int n = 0; n < 6; n++)
            {
                var next = Around(here).Where(q => walk[q] < walk[here]).OrderBy(q => walk[q])
                    .ThenByDescending(q => open[q]).FirstOrDefault(q => ClearWalk(at, point[q]), here);
                if (next == here) break;
                last = point[next];
                here = next;
            }
            return last ?? entry;
        }
        Item Put(Kind kind, Vector3f p, Vector3f facing, int reward = 0)
        {
            if (kind == Kind.Enemy) facing = Arrival(p, facing);
            var item = new Item(kind, p, LevelFill.Facing(p, facing), reward);
            items.Add(item); taken.Add(p);
            return item;
        }
        int rows = request.MaxObjects;
        int enemyRows = Math.Max(1, request.EnemySaveRows);
        int total = Math.Max(0, request.Treasure);
        // Teal and rainbow gems take their part of the treasure first; everything else shares out the rest.
        var (teals, rainbows) = HighGemsFor(total, request.TealGems, request.RainbowGems);
        while (teals * Teal + rainbows * Rainbow > total) { if (teals > 0) teals--; else rainbows--; }
        if (rows < 20) (teals, rainbows) = (0, 0);
        total -= teals * Teal + rainbows * Rainbow;
        bool Accessible(Vector3f p)
        {
            var cell = grid.Nearest(p);
            return walk.ContainsKey(cell) && MathF.Abs(grid.Point(cell).Z - p.Z) <= 48;
        }
        // A metal chest at the foot of each supercharge track, first of all: the track is there for it.
        foreach (var (top, foot) in tracks)
        {
            if (!request.ChestKinds.Contains(Kind.MetalChest)) { notes.Add("The level's supercharge track has no metal chest at its foot (none to place)."); break; }
            if (rows <= 0) break;
            if (!SuperchargeRules.MetalChestBreakable(scene, foot!.At) || !Accessible(top.At) || !Accessible(foot.At))
            {
                notes.Add("Treasure for an unusable supercharge chest was placed with the other gems.");
                continue;
            }
            Put(Kind.MetalChest, foot.At, top.At); rows--;
        }
        // How far enemies keep from a room's way in and from the start, how far apart guards stand on the paths, how many
        // wait together in a room, how much of the treasure enemies and chests hold, and how much better the gems at
        // hard places are.
        var (enemyGap, startGap, guardGap, together, looseShare, bias) = request.Difficulty switch
        {
            LevelDifficulty.Easy => (260f, 560f, 480f, 3, 0.4, 0.8),
            LevelDifficulty.Hard => (190f, 480f, 340f, 5, 0.26, 1.3),
            LevelDifficulty.Kaizo => (150f, 440f, 280f, 6, 0.2, 1.6),
            _ => (220f, 520f, 420f, 4, LooseShare, 1.0),
        };
        // How much of everything: what was asked for while the level's save rows hold it, else everything in proportion
        // (fewer objects then carry the same treasure). A dragon takes three rows, a locked chest and its key four.
        var trail = request.OriginalTrail;
        // The save-row fit for encounters is independent of the number of
        // low-value gems. Use the extra rows left after those encounters.
        int wantChests = (int)Math.Round(total / 100.0 * ChestsPerHundred);
        int wantGems = (int)Math.Round(total * looseShare / LooseGemValue);
        if (trail != null)
            looseShare = Math.Clamp(trail.Share * looseShare / LooseShare, 0.06, 0.72);
        int fixedRows = (request.Exit ? 1 : 0) + request.ThiefRoutes.Count + 3 * request.Dragons + request.Eggs + (request.ChestKinds.Contains(Kind.LifeChest) ? 1 : 0) + (request.ChestKinds.Contains(Kind.LockedChest) ? 4 : 0);
        double wantAll = (double)request.Enemies * enemyRows + request.Animals + wantChests + wantGems;
        double fit = wantAll <= 0 ? 1 : Math.Clamp((rows - fixedRows) / wantAll, 0, 1);
        if (fit < 1)
        {
            wantChests = (int)(wantChests * fit);
            if (fit < 0.75) notes.Add($"The level has save rows for about {(int)Math.Round(fit * 100)}% of what a level of the game with this treasure holds, so there is less of everything and each thing gives more.");
        }

        // The way out: far along the walk, but the game's levels come round to it near where Spyro started (measured:
        // Return Home lies three quarters of the way along the walk, yet only a third of the level's breadth from the
        // start), so of the rooms well along the walk the one that comes back nearest the start, on the side of it
        // nearer the start - yet never right by it (the game's nearest is 1,100 units away as the crow flies).
        LevelFill.FloorGrid.Place? home = null;
        if (request.Exit && rows > 0)
        {
            Room? last = null;
            if (rooms.Count > 0)
            {
                int deepest = rooms.Max(r => r.Depth);
                double Back(Room r) => r.Depth / (double)Math.Max(1, deepest) - 1.4 * Away(r.MiddlePoint);
                var along = rooms.Where(r => r.Depth >= 0.55 * deepest && Dist2(r.MiddlePoint, spawn) >= ExitFromStart * ExitFromStart).OrderByDescending(Back).ThenBy(r => r.Depth).ToList();
                if (along.Count == 0) along = [.. rooms.Where(r => r.Depth >= 0.55 * deepest).OrderByDescending(Back).ThenBy(r => r.Depth)];
                last = along.Count > 1 && rnd.Chance(0.25) ? along[1] : along.Count > 0 ? along[0] : rooms[^1];
            }
            var cells = (last?.Cells ?? order).Where(c => open[c] >= 3 && Clear(point[c], 260)).ToList();
            if (cells.Count == 0) cells = [.. order.Where(c => open[c] >= 2 && walk[c] >= far * 0.8 && OffTracks(point[c], 240))];
            int deep = cells.Count == 0 ? 0 : cells.Max(c => walk[c]);
            var farSide = cells.Where(c => walk[c] >= deep - 14).ToList();
            if (farSide.Any(c => Dist2(point[c], spawn) >= ExitFromStart * ExitFromStart)) farSide.RemoveAll(c => Dist2(point[c], spawn) < ExitFromStart * ExitFromStart);
            // A broad first room can span several branches. Its near edge should not
            // offer a shortcut straight home. Keep the loop back, but only after a real walk.
            if (parents != null)
            {
                bool Late(LevelFill.FloorGrid.Place c) => walk[c] >= 0.66 * walkReach && Dist2(point[c], spawn) >= ExitFromStart * ExitFromStart &&
                    open[c] >= 3 && OffTracks(point[c], 240) && Clear(point[c], 260);
                var late = farSide.Where(Late).ToList();
                if (late.Count == 0) late = [.. order.Where(Late)];
                if (late.Count > 0) farSide = late;
            }
            if (Pick(farSide, c => open[c] / (0.25 + Away(point[c]))) is { } spot)
            {
                home = spot;
                var entry = last?.EntryPoint ?? spawn;
                if (parents != null)
                {
                    var here = spot;
                    for (int i = 0; i < 7 && parents.TryGetValue(here, out var back) && point.TryGetValue(back, out var at)
                        && ClearWalk(point[spot], at); i++) { entry = at; here = back; }
                }
                Put(Kind.Exit, point[spot], entry); rows--;
            }
            else notes.Add("No open floor for Return Home.");
        }

        // An egg thief: roomy open ground past the first room, with a loop to run.
        for (int index = 0; index < request.ThiefRoutes.Count; index++)
        {
            int nodes = request.ThiefRoutes[index];
            if (rows <= 0) break;
            var roomy = order.Where(c => open[c] >= 6 && (first == null || !first.Cells.Contains(c) || rooms.Count == 1) && Clear(point[c], 520)).ToList();
            if (roomy.Count == 0) roomy = [.. order.Where(c => open[c] >= 4 && Clear(point[c], 400))];
            if (Pick(roomy, c => open[c]) is not { } spot) { notes.Add("No room for an egg thief's run."); break; }
            var p = point[spot];
            float radius = Math.Clamp(open[spot] * cell * 0.8f, 96, 320);
            double turn = rnd.NextDouble() * 6.2832;
            var course = request.ThiefCourses.ElementAtOrDefault(index);
            List<Vector3f> route;
            if (LevelFeel.On && nodes > 0)
            {
                // Try separate clearings before shrinking a chase. Keep the seeded choice
                // first and avoid spending the search on neighbouring tiles in one room.
                var sites = roomy.OrderByDescending(c => open[c]).Prepend(spot)
                    .Where(c => OffTracks(point[c], 112)).DistinctBy(c => (c.X >> 3, c.Y >> 3, c.Layer))
                    .Take(10).Select(c => point[c]).ToList();
                if (course is { Points.Count: >= 8 })
                {
                    // Across all the clearings, take a few open approaches at each
                    // depth. Sorting by X alone clustered the candidates on one bank.
                    var pools = roomy.Where(c => OffTracks(point[c], 112)).GroupBy(Tenth)
                        .Select(g => g.OrderByDescending(c => open[c]).ThenBy(c => Dist2(point[c], p))
                            .DistinctBy(c => (c.X >> 3, c.Y >> 3, c.Layer)).Take(8));
                    sites.AddRange(pools.SelectMany(c => c).Select(c => point[c]).Except(sites).ToArray());
                }
                if (ThiefCourse.Fit(course, nodes, sites, turn, grid,
                    (a, b) => WalkLane(a, b, chase: true), q => OffTracks(q, 112) && Clear(q, 110) && Dist2(q, spawn) >= 340 * 340) is not { } courseFit)
                {
                    notes.Add("No clear route for the egg thief. Try a larger layout.");
                    break;
                }
                (p, route) = courseFit;
            }
            else route = Enumerable.Range(0, Math.Max(1, nodes)).Select(i =>
            {
                double a = turn + 6.2832 * i / Math.Max(1, nodes);
                float x = p.X + radius * (float)SpyroPlanner.Cos(a), y = p.Y + radius * (float)SpyroPlanner.Sin(a);
                return grid.FloorNear(x, y, p.Z) is { } z && upright.Open(new(x, y, z)) ? new Vector3f(x, y, z) : p;
            }).ToList();
            items.Add(new Item(Kind.Thief, p, LevelFill.Facing(p, spawn)) { Route = route });
            taken.Add(p); rows--;
            if (LevelFeel.On && nodes > 0)
            {
                // Include the approach, even for a one-point dash. The samples below
                // retain the wider personal space needed by dragons and large enemies.
                int startIndex = course?.First ?? 0;
                chases.Add(p, [route[(uint)startIndex < route.Count ? startIndex : 0]]);
                if (route.Count > 1) chases.Add(route[^1], route);
                for (int j = 0; j < route.Count; j++)
                {
                    var a = route[j];
                    var b = route[(j + 1) % route.Count];
                    int n = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(Dist2(a, b)) / 84));
                    for (int k = 0; k < n; k++)
                    {
                        float t = k / (float)n;
                        taken.Add(new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t));
                    }
                }
            }
        }

        // Dragons: one to a room while there are rooms, in the open with space for the rescue; from the middle of the
        // walk on, as the game's stand (DragonsAlong: hardly any near the start), and as a rule off the level's ways
        // (three in four of the game's stand aside from the way through), so freeing one is a little detour.
        if (request.Dragons > 0)
        {
            var wayPoints = scene.Ways?.SelectMany(w => w).ToList() ?? [];
            bool OnWay(Vector3f p) => wayPoints.Any(q => Math.Abs(q.Z - p.Z) < 120 && (q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y) < 200 * 200);
            var freed = new HashSet<Room>();
            var stages = new Dictionary<LevelFill.FloorGrid.Place, int>();
            int Stage(LevelFill.FloorGrid.Place candidate)
            {
                if (stages.TryGetValue(candidate, out int known)) return known;
                var p = point[candidate];
                return stages[candidate] = RewardLandmarks.StageRoom(p, (x, y) =>
                    grid.Floors(x, y).Any(f => f.Plain && Math.Abs(f.Z - p.Z) <= 26));
            }
            for (int n = 0; n < request.Dragons && rows >= 3; n++)
            {
                var spare = rooms.Where(r => !freed.Contains(r)).ToList();
                var cells = (spare.Count > 0 ? spare.SelectMany(r => r.Cells) : order).Where(c => open[c] >= 5 && Clear(point[c], 360)).ToList();
                if (cells.Count == 0) cells = [.. order.Where(c => open[c] >= 4 && Clear(point[c], 300))];
                if (cells.Count > 0)
                {
                    int best = cells.Max(Stage);
                    if (best < 16)
                    {
                        var wide = order.Where(c => open[c] >= 4 && Clear(point[c], 300) && Stage(c) > best).ToList();
                        if (wide.Count > 0) { cells = wide; best = cells.Max(Stage); }
                    }
                    cells.RemoveAll(c => Stage(c) < best);
                }
                bool deep = LevelFeel.On;
                var along = Along(cells, deep ? DragonsDeep : DragonsAlong);
                LevelFill.FloorGrid.Place? PickDragon() => Pick(cells, c => along(c) * open[c] * (deep ? 1 : open[c]) * (OnWay(point[c]) ? 0.35 : 1));
                if (PickDragon() is not { } spot) { notes.Add($"Only room for {n} of {request.Dragons} dragons."); break; }
                // (A statue whose scene stands Spyro far off, up to 417 units, can find no floor there whichever way it faces:
                // a spot where it does then, anywhere if none of these has one.)
                if (n < request.RescueStages.Count && !Stands(spot))
                {
                    var stage = request.RescueStages[n];
                    var picked = spot;
                    var here = cells.Where(MayStand).ToList();
                    cells = here.Count > 0 ? here : [.. order.Where(c => open[c] >= 4 && Clear(point[c], 300) && MayStand(c))];
                    along = Along(cells, deep ? DragonsDeep : DragonsAlong);
                    for (int tries = 0; ; tries++)
                    {
                        if (tries == 16 || PickDragon() is not { } other) { spot = picked; break; }
                        if (Stands(spot = other)) break;
                        cells.Remove(other);
                    }
                    bool MayStand(LevelFill.FloorGrid.Place c) => Enumerable.Range(0, 32).Any(i => stage.Stands(8 * i, (dx, dy) => Level(point[c], dx, dy)));
                }
                bool Level(Vector3f at, float dx, float dy) => grid.Floors(at.X + dx, at.Y + dy).Any(f => f.Plain && Math.Abs(f.Z - at.Z) <= 26);
                bool Stands(LevelFill.FloorGrid.Place c) => request.RescueStages[n].Stands(Turned(point[c], LevelFill.Facing(point[c], roomOf.GetValueOrDefault(c)?.EntryPoint ?? spawn)),
                    (dx, dy) => Level(point[c], dx, dy));
                var room = roomOf.GetValueOrDefault(spot);
                if (room != null) freed.Add(room);
                var centre = point[spot];
                var dragon = Put(Kind.Dragon, centre, room?.EntryPoint ?? spawn);
                if (n < request.RescueStages.Count) items[^1] = dragon with { Yaw = Turned(centre, dragon.Yaw) };
                int Turned(Vector3f centre, int preferred)
                {
                    bool Walk(float dx, float dy)
                    {
                        var at = new Vector3f(centre.X + dx, centre.Y + dy, centre.Z);
                        var floors = grid.Floors(at.X, at.Y);
                        return floors.Any(f => f.Plain && Math.Abs(f.Z - at.Z) <= 26) &&
                            !floors.Any(f => f.Z > at.Z + 26 && f.Z < at.Z + 180) && upright.Open(at);
                    }
                    bool View(float dx, float dy, float height)
                    {
                        var at = new Vector3f(centre.X + dx, centre.Y + dy, centre.Z + height);
                        return !grid.Floors(at.X, at.Y).Any(f => f.Z >= at.Z - 12 && f.Z <= at.Z + 120) &&
                            upright.Open(new(at.X, at.Y, at.Z - 40), true);
                    }
                    return request.RescueStages[n].Fit(preferred, Walk, View);
                }
                rows -= 3;
            }
        }

        // Reserve a guide before ordinary scenery or bonus treasure spends the last free row.
        // Use the approach side of a broad walk near the start, with clear space to flame it.
        int spareForGuide = rows - request.Eggs - (int)Math.Ceiling(total / 10.0);
        if (request.GuidePosts > 0 && spareForGuide > 0)
        {
            var guides = order.Where(c => open[c] >= 3 && Dist2(point[c], spawn) is >= 300 * 300 and <= 1200 * 1200 &&
                    Math.Abs(point[c].Z - spawn.Z) < 100 && Clear(point[c], 225) &&
                    OffDoorways(point[c]) && OffTracks(point[c], 200))
                .OrderBy(c => walk[c] + Math.Abs(Math.Sqrt(Dist2(point[c], spawn)) - 540) / cell)
                .ThenByDescending(c => open[c]);
            foreach (var guide in guides)
            {
                // Follow the last few steps back around a bend. A direct line to the start
                // can have a wall between the player and the front of the sign.
                var back = guide;
                for (int n = 0; n < 4; n++)
                {
                    var next = Around(back).Where(q => walk[q] < walk[back]).OrderBy(q => walk[q])
                        .ThenByDescending(q => open[q]).FirstOrDefault(back);
                    if (next == back) break;
                    back = next;
                }
                var at = point[guide];
                var from = back == guide ? spawn : point[back];
                float angle = MathF.Atan2(from.Y - at.Y, from.X - at.X);
                Vector3f? stance = null;
                for (int d = 16; d <= 80; d += 16)
                {
                    stance = OnFloor(at with { X = at.X + d * MathF.Cos(angle), Y = at.Y + d * MathF.Sin(angle) });
                    if (stance is not { } step || MathF.Abs(step.Z - at.Z) > 24 || !Clear(step, 110)) { stance = null; break; }
                }
                if (stance is not { } stand || !ClearWalk(at, stand)) continue;
                var item = Put(Kind.Light, at, stand);
                items[^1] = item with { Guide = true };
                taken.Add(stand);
                rows--;
                break;
            }
        }

        // The crossover collectibles use reachable reward landmarks after the main encounters are arranged.
        // Hold their rows here so an encounter or optional high-value gem cannot spend them first.
        int rewardRows = Math.Clamp(request.Eggs, 0, Math.Max(0, rows));
        rows -= rewardRows;

        // Teal and rainbow gems: each alone at one of the level's hardest places, chosen before anything else takes
        // them: on a perch (the top of a climb, a ledge only a glide reaches, an islet), high up, far from the start,
        // at the end of a way. The game keeps its rarest gems at such places (measured: its pink gems lie at 0.8 of the
        // level's reach from the start, every one of them off the walked way).
        if (teals + rainbows > 0)
        {
            var endsHere = ends.ToHashSet();
            var spots = perchSpots.Concat(order.Where(c => high.Contains(c) && open[c] >= 2 && (c.X + c.Y) % 3 == 0)).Concat(endsHere).Distinct()
                .Where(c => Away(point[c]) * reachAway >= 520 && walk[c] >= far * 0.4 && OffDoorways(point[c]) && upright.Open(point[c])).ToList();
            if (spots.Count < 4) spots = [.. order.Where(c => open[c] >= 1 && walk[c] >= far * 0.5 && Away(point[c]) * reachAway >= 520 && upright.Open(point[c]) && OffDoorways(point[c]))];
            // (Far along the walk counts for more since levels have side branches: a perch or a dead end near the start is
            // no place for the rarest gem.)
            double Hard(LevelFill.FloorGrid.Place c) => (perch.Contains(c) ? 3 : 0) + (high.Contains(c) ? 1.5 : 0) + 3.4 * Away(point[c]) + (endsHere.Contains(c) ? 1 : 0) + 2.4 * walk[c] / (double)far;
            foreach (int value in Enumerable.Repeat(Rainbow, rainbows).Concat(Enumerable.Repeat(Teal, teals)))
            {
                if (rows <= 0) break;
                // The hardest place left that is well away from the others; among near equals the seed chooses.
                var free = spots.Where(c => Clear(point[c], 200) && highGems.All(g => Dist2(g.Position, point[c]) >= 700 * 700)).ToList();
                if (free.Count == 0) free = [.. spots.Where(c => Clear(point[c], 200) && highGems.All(g => Dist2(g.Position, point[c]) >= 300 * 300))];
                // The level has no such place left: the farthest open floor will do.
                if (free.Count == 0) free = [.. order.Where(c => open[c] >= 1 && (c.X + c.Y) % 2 == 0 && Away(point[c]) * reachAway >= 520 && OffDoorways(point[c]) && Clear(point[c], 160) && highGems.All(g => Dist2(g.Position, point[c]) >= 300 * 300))];
                // No place for it: its part of the treasure goes back to the rest.
                if (free.Count == 0) { notes.Add($"No place for a {(value == Rainbow ? "rainbow" : "teal")} gem."); total += value; continue; }
                double top = free.Max(Hard);
                var spot = rnd.Pick([.. free.Where(c => Hard(c) >= top - 0.45).OrderBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Layer)]);
                highGems.Add((point[spot], value)); taken.Add(point[spot]); rows--;
            }
        }

        // A generated level's design (where ways come into rooms, the rooms' meeting places, the tops of climbs): the
        // game's levels set their objects up by it. Guards stand a few steps inside a way into a room, facing it, so
        // Spyro meets them as he comes in; some rooms have a treasure camp, a pile of chests against the wall farthest
        // from the ways in with a guard in front of it; the tops of climbs hold gems. Levels without one (imported,
        // hand-built) are filled as before.
        LevelFill.FloorGrid.Place? CellNear(Vector3f p, float dz = 30)
        {
            LevelFill.FloorGrid.Place? best = null; float bestD = float.MaxValue;
            int cx = (int)MathF.Floor(p.X / cell), cy = (int)MathF.Floor(p.Y / cell);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (byColumn.TryGetValue((cx + dx, cy + dy), out var list))
                        foreach (var c in list)
                        {
                            if (Math.Abs(point[c].Z - p.Z) > dz) continue;
                            float d = Dist2(point[c], p);
                            if (d < bestD) { bestD = d; best = c; }
                        }
            return best;
        }
        var design = scene.Design ?? [];
        var hubs = design.Where(s => s.Kind == "hub").GroupBy(s => s.Room).ToDictionary(g => g.Key, g => g.First());
        var mouthsOf = design.Where(s => s.Kind is "mouth" or "door" or "start").GroupBy(s => s.Room).ToDictionary(g => g.Key, g => g.ToList());
        var camps = new List<(Vector3f At, Vector3f Hub, int Room)>();
        // (The game's own arrangements, below, are what stand by the walls now; RANDOM_OBJECTS_CAMPS=1 brings the
        // made-up treasure camps back for comparison.)
        bool madeUpCamps = Environment.GetEnvironmentVariable("RANDOM_OBJECTS_CAMPS") == "1";
        foreach (var (room, hub) in hubs.Where(h => h.Key != 0).OrderBy(h => h.Key))
        {
            if (!madeUpCamps) break;
            if (camps.Count >= Math.Max(1, (hubs.Count - 1) / 2) || !rnd.Chance(0.75)) continue;
            var ins = mouthsOf.GetValueOrDefault(room, []);
            // Against a wall, on the room's floor round its meeting place, as far as can be from its ways in.
            var wall = hardBy.Where(c => Dist2(point[c], hub.At) <= 700 * 700 && Math.Abs(point[c].Z - hub.At.Z) <= 20 && OffDoorways(point[c]) &&
                Dist2(point[c], spawn) >= 600 * 600 && Clear(point[c], 260)).ToList();
            if (wall.Count == 0) continue;
            double Far(LevelFill.FloorGrid.Place c) => ins.Count == 0 ? Math.Sqrt(Dist2(point[c], hub.At)) : ins.Min(m => Math.Sqrt(Dist2(point[c], m.At)));
            var best = wall.OrderByDescending(Far).ThenBy(c => c.X).ThenBy(c => c.Y).Take(4).ToList();
            var at = point[rnd.Pick(best)];
            if (camps.Any(k => Dist2(k.At, at) < 700 * 700)) continue;
            camps.Add((at, hub.At, room));
        }
        // Enemies: in the rooms (the first one too where it is big, well away from where Spyro arrives), in ones,
        // twos and threes (now and then a pack) a few steps apart, facing the way in; a room at a time in an order of
        // the seed's, big rooms more than one group; then the odd one standing guard on a path.
        var beyond = rooms.Where(r => r != first || rooms.Count > 1 && r.Cells.Count >= 900).ToList();
        if (beyond.Count == 0 && first != null) beyond = [first];
        // A room's floor out to its walls (enemies stand nearer the walls than the middle).
        var fringeOf = fringe.GroupBy(f => f.Value).ToDictionary(g => g.Key, g => g.Select(f => f.Key).OrderBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Layer).ToList());
        // With part of the treasure in teal and rainbow gems there is less for enemies to carry: somewhat fewer of them.
        double rest = request.Treasure > 0 ? Math.Max(0.6, total / (double)request.Treasure) : 1;
        int enemies = Math.Min((int)Math.Round(request.Enemies * fit * rest), Math.Max(0, rows / 3 / enemyRows));
        int guardsPlaced = 0;
        if (enemies > 0 && design.Count > 0)
        {
            // Guards at the ways in (not in the room Spyro starts in, nor at a homeworld's doorways).
            double share = request.Difficulty switch { LevelDifficulty.Easy => 0.35, LevelDifficulty.Hard => 0.75, LevelDifficulty.Kaizo => 0.9, _ => 0.55 };
            var mouths = design.Where(s => s.Kind == "mouth" && s.Room != 0).OrderBy(s => s.At.X).ThenBy(s => s.At.Y).ToList();
            rnd.Shuffle(mouths);
            int guardMost = (int)Math.Round(enemies * 0.45);
            void Guard(Vector3f at, Vector3f facing)
            {
                if (guardsPlaced >= enemies || CellNear(at) is not { } c || open[c] < 1 || !Clear(point[c], 130) ||
                    Dist2(point[c], spawn) < startGap * startGap || !OffDoorways(point[c])) return;
                Put(Kind.Enemy, point[c], facing); guardsPlaced++;
            }
            foreach (var m in mouths)
            {
                if (guardsPlaced >= guardMost) break;
                if (!rnd.Chance(share)) continue;
                float dx = m.Toward.X - m.At.X, dy = m.Toward.Y - m.At.Y, l = MathF.Sqrt(dx * dx + dy * dy);
                if (l < 1) continue;
                (float ux, float uy) = (dx / l, dy / l);
                float inside = (float)Range(rnd, 220, 320);
                if (rnd.Chance(0.6)) Guard(new(m.At.X + ux * inside - uy * (float)Range(rnd, -60, 60), m.At.Y + uy * inside + ux * (float)Range(rnd, -60, 60), m.At.Z), m.At);
                else foreach (int s in new[] { -1, 1 })
                    {
                        float side = s * (float)Range(rnd, 80, 120);
                        Guard(new(m.At.X + ux * inside - uy * side, m.At.Y + uy * inside + ux * side, m.At.Z), m.At);
                    }
            }
            // A guard in front of each treasure camp, between it and the room's meeting place.
            foreach (var k in camps)
            {
                float dx = k.Hub.X - k.At.X, dy = k.Hub.Y - k.At.Y, l = MathF.Sqrt(dx * dx + dy * dy);
                if (l < 1) continue;
                int n = request.Difficulty is LevelDifficulty.Hard or LevelDifficulty.Kaizo ? 2 : 1;
                for (int i = 0; i < n; i++)
                {
                    float off = n == 1 ? 0 : (i == 0 ? -1 : 1) * 110f, d = Math.Min(l * 0.6f, (float)Range(rnd, 190, 260));
                    Guard(new(k.At.X + dx / l * d - dy / l * off, k.At.Y + dy / l * d + dx / l * off, k.At.Z), k.Hub);
                }
            }
        }
        // The game's own arrangements (RetailArrangements): little groups of gems, chests, enemies and animals exactly as
        // the game's levels have them, each stood at a place of the kind it has in the game: in a corner, by a wall, on
        // a narrow way, out in the open or on a raised place, measured from the wall's foot as in the game. Two in
        // three go in corners and on raised places, as the game's do; the open floor between them stays empty. Groups
        // keep well apart so each reads as its own. What is still wanted after them is placed as before.
        // Trails: runs of four to seven gems along the level's ways (its paths between rooms and trodden paths, where the
        // maker knows them; else lines that follow the walk on from the start), each gem on the way about a hundred
        // apart, as the game leads Spyro on along its paths. About a third of the loose gems (with the game's own groups'
        // lines, two in five of the level's gems lie in lines, as in the game's levels), in the stretches of the walk the
        // game's gems fill most and these least so far. Laid before the game's arrangements, which then keep clear of them.
        List<List<Vector3f>> trailRuns = [];
        {
            (float X, float Y)? Back(LevelFill.FloorGrid.Place c)
            {
                var b = Around(c).Where(x => walk[x] < walk[c]).OrderBy(x => walk[x]).ThenBy(x => x.X).ThenBy(x => x.Y).Cast<LevelFill.FloorGrid.Place?>().FirstOrDefault();
                if (b is not { } bb) return null;
                float dx = point[bb].X - point[c].X, dy = point[bb].Y - point[c].Y, l = MathF.Sqrt(dx * dx + dy * dy);
                return l <= 0 ? null : (dx / l, dy / l);
            }
            IReadOnlyList<Vector3f[]> WalkLines()
            {
                List<Vector3f[]> lines = [];
                var from = order.Where(c => open[c] >= 2 && walk[c] > 8 && (c.X + c.Y) % 5 == 0).ToList();
                rnd.Shuffle(from);
                foreach (var c0 in from.Take(30))
                {
                    List<Vector3f> line = [point[c0]];
                    var c = c0;
                    for (int k = 0; k < 8; k++)
                    {
                        if (Back(c) is not { } back) break;
                        var last = line[^1];
                        float x = last.X - back.X * 110, y = last.Y - back.Y * 110;
                        if (CellNear(new Vector3f(x, y, last.Z), 24) is not { } next || walk[next] <= walk[c]) break;
                        line.Add(new Vector3f(x, y, point[next].Z)); c = next;
                    }
                    if (line.Count >= 4) lines.Add([.. line]);
                }
                return lines;
            }
            int TenthOf(Vector3f p) => CellNear(p, 40) is { } c ? Tenth(c) : -1;
            var trailWays = scene.Ways is { Count: > 0 } known ? known : WalkLines();
            // The exit approach and guarded formations already draw lines of
            // gems. Reserve a larger share for knots on ledges and in alcoves.
            // Keep enough for both an approach and a trail on a small map.
            int target = (int)Math.Round(0.34 * Math.Max(0, total) * looseShare / LooseGemValue), laid = 0;
            if (LevelFeel.On && design.Count > 0)
                target = Math.Min(target, Math.Max(8, (int)Math.Round(0.23 * wantGems)));
            var have = new double[10];
            // When a path is drawn on the terrain, fund a full line on it first.
            // Without one, guide the first climb before inventing flat trails.
            bool guided = false;
            void GuideClimbs()
            {
                if (guided || !LevelFeel.On || design.Count == 0) return;
                guided = true;
                foreach (var run in StairTrails.Find(grid, order, spawn, Math.Min(target - laid, StairTrails.Budget(wantGems)),
                    p => Dist2(p, spawn) >= 450 * 450 && Clear(p, 84, small: true) && OffDoorways(p) && OffTracks(p, 120)))
                {
                    trailRuns.Add([.. run]);
                    laid += run.Length;
                    foreach (var p in run) { taken.Add(p); if (TenthOf(p) is int t and >= 0) have[t]++; }
                }
            }
            if (scene.Ways is not { Count: > 0 }) GuideClimbs();
            // Lead into Return Home along the last continuous stretch. Do not bridge
            // a gap with a line of gems or consume a dead end's reward allowance.
            if (parents != null && home is { } finish && target >= 6 && target - laid >= 3)
            {
                List<Vector3f> approach = [];
                var previous = point[finish];
                var cursor = finish;
                while (approach.Count < Math.Min(4, target - laid) && parents.TryGetValue(cursor, out var back) && point.TryGetValue(back, out var p))
                {
                    cursor = back;
                    if (Dist2(p, previous) < (approach.Count == 0 ? 160 * 160 : 88 * 88)) continue;
                    if (Dist2(p, previous) > 208 * 208 || !ClearWalk(p, previous) || !Clear(p, 84, small: true)
                        || !OffDoorways(p) || !OffTracks(p, 120) || Dist2(p, spawn) < 450 * 450 || approach.Any(q => Dist2(q, p) < 80 * 80)) break;
                    approach.Add(p);
                    previous = p;
                }
                if (approach.Count >= 3)
                {
                    trailRuns.Add(approach);
                    laid += approach.Count;
                    foreach (var p in approach) { taken.Add(p); if (TenthOf(p) is int t and >= 0) have[t]++; }
                }
            }
            var starts = new List<(int Way, int At, int Tenth)>();
            for (int w = 0; w < trailWays.Count; w++)
                for (int k = 0; k + 3 < trailWays[w].Length; k++)
                    if (Dist2(trailWays[w][k], spawn) >= 450 * 450 && OffDoorways(trailWays[w][k]) && TenthOf(trailWays[w][k]) is int t and >= 0) starts.Add((w, k, t));
            bool Spaced(Vector3f p) => trailRuns.All(r => r.All(q => Dist2(q, p) >= 190 * 190));
            for (int tries = 0; laid + 3 <= target && starts.Count > 0 && tries < 200; tries++)
            {
                var (w, k, _) = rnd.Pick<(int Way, int At, int Tenth)>([.. starts.Select(st => (st, 0.02 + Math.Max(0, GemsAlong[st.Tenth] * target - have[st.Tenth])))]);
                int n = Math.Min(target - laid, rnd.Pick<int>([(4, 40.0), (5, 30.0), (6, 20.0), (7, 10.0)]));
                int step = rnd.Chance(0.5) ? 1 : -1;
                List<Vector3f> run = [];
                for (int i = 0; run.Count < n && k + i * step >= 0 && k + i * step < trailWays[w].Length; i++)
                {
                    var q = trailWays[w][k + i * step];
                    if (grid.FloorNear(q.X, q.Y, q.Z + 30) is not { } z || Math.Abs(z - q.Z) > 20 || !grid.Floors(q.X, q.Y).Any(f => f.Plain && Math.Abs(f.Z - z) < 4)) break;
                    var p = new Vector3f(q.X, q.Y, z);
                    if (!Clear(p, 84, small: true) || !Spaced(p) || Dist2(p, spawn) < 300 * 300 ||
                        run.Count > 0 && (Dist2(run[^1], p) is < 46 * 46 or > 180 * 180 || !ClearWalk(run[^1], p))) break;
                    run.Add(p);
                }
                if (run.Count < 3) { starts.RemoveAll(st => st.Way == w && st.At == k); continue; }
                starts.RemoveAll(st => st.Way == w && Math.Abs(st.At - k) <= n + 2);
                trailRuns.Add(run); laid += run.Count;
                foreach (var p in run) { taken.Add(p); if (TenthOf(p) is int t and >= 0) have[t]++; }
                GuideClimbs();
            }
            GuideClimbs();
            if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "along") Console.Error.WriteLine($"  trails {laid}/{target} in {trailRuns.Count} runs, ways {trailWays.Count}");
        }
        int arrangedEnemies = 0, arrangedChests = 0, arrangedAnimals = 0;
        List<(Vector3f P, double Hard, int Group)> arrangedGems = [];
        if (design.Count > 0 && !madeUpCamps)
        {
            int enemy0 = Math.Max(0, enemies - guardsPlaced), enemyLeft = enemy0;
            int chest0 = Math.Max(0, Math.Min(wantChests, rows - 1 - enemies * enemyRows)), chestLeft = chest0;
            int animal0 = Math.Min((int)Math.Round(request.Animals * fit), Math.Max(0, rows / 4)), animalLeft = animal0;
            // (The trails' gems are already laid.)
            int gem0 = Math.Max(0, Math.Min(wantGems - trailRuns.Sum(r => r.Count), 140)), gemLeft = gem0;
            Kind? ChestOf(char k)
            {
                var want = k switch { 'S' => Kind.StrongChest, 'F' => Kind.FlameChest, 'W' => Kind.Firework, 'P' => Kind.SpringChest, _ => Kind.Basket };
                if (request.ChestKinds.Contains(want)) return want;
                foreach (var other in new[] { Kind.Basket, Kind.StrongChest, Kind.SpringChest, Kind.FlameChest })
                    if (request.ChestKinds.Contains(other)) return other;
                return null;
            }
            // Places a few steps apart, each with its kind and the wall it is by (its foot, and the way out from it).
            var spotsAt = new Dictionary<RetailArrangements.Where, List<(Vector3f P, float FootX, float FootY, float OutX, float OutY, bool Wall)>>();
            var tenthAt = new Dictionary<Vector3f, int>();
            foreach (var where in Enum.GetValues<RetailArrangements.Where>()) spotsAt[where] = [];
            foreach (var c in order)
            {
                if (c.X % 3 != 0 || c.Y % 3 != 0 || open[c] < 1 || walk[c] <= 10) continue;
                var q = point[c];
                if (!OffDoorways(q) || Dist2(q, spawn) < 300 * 300) continue;
                var near = upright.Nearest(q, 360);
                float ox = 1, oy = 0, fx = q.X, fy = q.Y;
                bool wall = near is { D: > 1 };
                if (near is { D: > 1 } w) { ox = (q.X - w.X) / w.D; oy = (q.Y - w.Y) / w.D; fx = w.X; fy = w.Y; }
                RetailArrangements.Where at;
                if (high.Contains(c) || perch.Contains(c)) at = RetailArrangements.Where.Raised;
                else if (near is { D: <= 190 })
                    at = upright.Nearest(q, 230, (-oy, ox)) != null || upright.Nearest(q, 230, (oy, -ox)) != null ? RetailArrangements.Where.Corner : RetailArrangements.Where.Wall;
                else if (wall && upright.Nearest(q, 460, (ox, oy)) != null || !wall && !roomOf.ContainsKey(c) && open[c] <= 4) at = RetailArrangements.Where.Way;
                else at = RetailArrangements.Where.Open;
                spotsAt[at].Add((q, fx, fy, ox, oy, wall));
                tenthAt[q] = Tenth(c);
            }
            List<Vector3f> anchors = [];
            int group = 0;
            const float GroupsApart = 420;
            // One arrangement at one place, turned one way: where each of its objects would stand (null: not there).
            List<(RetailArrangements.Member M, Vector3f P)>? Fit(RetailArrangements.Arrangement a, (Vector3f P, float FootX, float FootY, float OutX, float OutY, bool Wall) spot, bool mirror, double turn)
            {
                bool fromWall = a.FromWall && spot.Wall;
                float ox = spot.OutX, oy = spot.OutY;
                if (!fromWall) { ox = (float)SpyroPlanner.Cos(turn); oy = (float)SpyroPlanner.Sin(turn); }
                float tx = -oy, ty = ox, baseX = fromWall ? spot.FootX : spot.P.X, baseY = fromWall ? spot.FootY : spot.P.Y;
                double middle = fromWall ? 0 : a.FromWall ? a.MiddleV : 0;
                List<(RetailArrangements.Member, Vector3f)> stood = [];
                int wanted = 0;
                foreach (var m in a.Members)
                {
                    // Not wanted any more (the level has its enemies, its chests): the arrangement stands without it.
                    bool want = m.Kind switch { 'E' => enemyLeft > 0, 'A' => animalLeft > 0, 'g' => gemLeft > 0, _ => chestLeft > 0 && ChestOf(m.Kind) != null };
                    if (!want) continue;
                    wanted++;
                    float u = mirror ? -m.U : m.U, v = (float)(m.V - middle);
                    float x = baseX + u * tx + v * ox, y = baseY + u * ty + v * oy;
                    if (grid.FloorNear(x, y, spot.P.Z + 30) is not { } z || Math.Abs(z - spot.P.Z) > 24) continue;
                    var at = new Vector3f(x, y, z);
                    if (!walk.ContainsKey(grid.Nearest(at))) continue;
                    bool free = m.Kind switch
                    {
                        'E' => Clear(at, 118) && OffDoorways(at) && Dist2(at, spawn) >= startGap * startGap,
                        'g' => Clear(at, 84, small: true),
                        _ => Clear(at, 90) && OffDoorways(at),
                    };
                    if (!free || stood.Any(o => Dist2(o.Item2, at) < (m.Kind == 'E' || o.Item1.Kind == 'E' ? 112 * 112 : 60 * 60))) continue;
                    stood.Add((m, at));
                }
                // Most of it must stand, or it is not the game's arrangement any more.
                return wanted > 0 && stood.Count >= Math.Max(1, (int)Math.Ceiling(0.7 * wanted)) &&
                    EncounterLayout.Together(stood, ClearWalk) ? stood : null;
            }
            var share = new (RetailArrangements.Where, double)[]
            {
                (RetailArrangements.Where.Corner, 35), (RetailArrangements.Where.Raised, 33), (RetailArrangements.Where.Open, 15),
                (RetailArrangements.Where.Wall, 12), (RetailArrangements.Where.Way, 5),
            };
            int ArrangementRoom() => rows - arrangedEnemies * enemyRows - arrangedChests - arrangedAnimals - arrangedGems.Count;
            for (int tries = 0; tries < 700 && enemyLeft + chestLeft + gemLeft + animalLeft > 0 && ArrangementRoom() > 8; tries++)
            {
                var kinds = share.Where(k => spotsAt[k.Item1].Count > 0).ToList();
                if (kinds.Count == 0) break;
                var where = rnd.Pick<RetailArrangements.Where>(kinds);
                var spots = spotsAt[where];
                // Along the walk as the game's things lie (ThingsAlong), however much floor each stretch has.
                var inTenth = new int[10];
                foreach (var o in spots) inTenth[tenthAt[o.P]]++;
                var spot = rnd.Pick<(Vector3f P, float FootX, float FootY, float OutX, float OutY, bool Wall)>([.. spots.Select(o => (o, ThingsAlong[tenthAt[o.P]] / inTenth[tenthAt[o.P]]))]);
                // An arrangement that brings what the level still wants.
                double Need(char k) => k switch
                {
                    'E' => enemyLeft / (double)Math.Max(1, enemy0), 'A' => animalLeft / (double)Math.Max(1, animal0),
                    'g' => gemLeft / (double)Math.Max(1, gem0), _ => chestLeft / (double)Math.Max(1, chest0),
                };
                bool narrow = where == RetailArrangements.Where.Way || tenthAt[spot.P] == 0;
                int roomFor = Math.Min(enemyLeft, ArrangementRoom() / enemyRows);
                var pool = RetailArrangements.By[where].Select(a => (a,
                    EncounterLayout.RoomWeight(a.EnemyCount, roomFor, together, narrow) *
                    (Math.Min(chestLeft, a.ChestCount) switch { >= 4 => 3.0, >= 2 => 1.5, _ => 1 }) *
                    (0.02 + Math.Pow(a.Members.Sum(m => Need(m.Kind)) / a.Members.Length, 2)))).ToList();
                var arrangement = rnd.Pick<RetailArrangements.Arrangement>(pool);
                List<(RetailArrangements.Member M, Vector3f P)>? stood = null;
                foreach (bool mirror in rnd.Chance(0.5) ? new[] { false, true } : new[] { true, false })
                {
                    double turn = EncounterLayout.Turn(arrangement.Members.Select(m => (m.Kind, m.U, m.V)), mirror,
                        Facing(grid.Nearest(spot.P)), spot.P, where == RetailArrangements.Where.Way, rnd.NextDouble() * 6.2832);
                    stood = Fit(arrangement, spot, mirror, turn);
                    if (stood != null) break;
                }
                if (stood == null) continue;
                int id = group++;
                foreach (var (m, at) in stood)
                {
                    switch (m.Kind)
                    {
                        case 'E':
                            if (enemyLeft <= 0 || ArrangementRoom() < enemyRows) break;
                            // Facing where Spyro comes from: the room's way in.
                            Put(Kind.Enemy, at, roomOf.TryGetValue(grid.Nearest(at), out var its) ? its.EntryPoint : spawn);
                            enemyLeft--; arrangedEnemies++;
                            break;
                        case 'A':
                            if (animalLeft <= 0) break;
                            items.Add(new Item(Kind.Animal, at, rnd.Next(256))); taken.Add(at);
                            animalLeft--; arrangedAnimals++;
                            break;
                        case 'g':
                            if (gemLeft <= 0) break;
                            // The game's better gems mark the harder places.
                            double hard = (m.Value switch { >= 25 => 3.2, >= 10 => 2.7, >= 5 => 2.2, >= 2 => 1.5, _ => 1.0 }) * (where == RetailArrangements.Where.Raised ? 1.25 : 1);
                            arrangedGems.Add((at, hard, id)); taken.Add(at);
                            gemLeft--;
                            break;
                        default:
                            if (chestLeft <= 0 || ChestOf(m.Kind) is not { } chestKind) break;
                            // A chest faces out from the wall it stands by.
                            Put(chestKind, at, spot.Wall ? new Vector3f(at.X + spot.OutX * 300, at.Y + spot.OutY * 300, at.Z) : spawn);
                            chestLeft--; arrangedChests++;
                            break;
                    }
                }
                anchors.Add(spot.P);
                // Groups keep apart: the places near this one are used up.
                foreach (var list in spotsAt.Values) list.RemoveAll(o => Dist2(o.P, spot.P) < GroupsApart * GroupsApart);
            }
            guardsPlaced += arrangedEnemies;
            if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "arrange")
                Console.Error.WriteLine($"arranged {anchors.Count} groups: {arrangedEnemies}/{enemy0} enemies, {arrangedChests}/{chest0} chests, {arrangedAnimals}/{animal0} animals, {arrangedGems.Count}/{gem0} gems");
            // (Since 2026-11-30: every kind of chest asked for is in the level, also where the game's groups took all the
            // chests and none of them a strong one: one of their baskets is a strong chest then.)
            if (LevelFeel.On && request.ChestKinds.Contains(Kind.StrongChest) && !items.Any(i => i.Kind == Kind.StrongChest) && items.FindIndex(i => i.Kind == Kind.Basket) is int basket and >= 0)
                items[basket] = items[basket] with { Kind = Kind.StrongChest };
        }
        if (enemies > 0 && beyond.Count > 0)
        {
            int left = enemies - guardsPlaced, forPaths = (int)Math.Round(left * 0.2);
            for (int round = 0; left > forPaths && round < 4; round++)
            {
                var turn = beyond.ToList();
                rnd.Shuffle(turn);
                for (int k = turn.Count - 1; k >= 0 && left > forPaths; k--)
                {
                    var room = turn[k];
                    // A second group only in a big room.
                    if (round > 0 && room.Cells.Count < 500 * round) continue;
                    // Rooms early on the walk have fewer groups than the game's later ones (EnemiesAlong).
                    if (!rnd.Chance(Math.Clamp(EnemiesAlong[Tenth(room.Middle)] / 0.12, 0.25, 1))) continue;
                    int want = Math.Min(left - forPaths, Math.Min(together + 1, rnd.Pick<int>([(1, 34.0), (2, 30.0), (3, 18.0), (4, 9.0), (5, 5.0), (6, 4.0)])));
                    // Not in the doorway: Spyro gets to step in first.
                    var cells = room.Cells.Concat(fringeOf.GetValueOrDefault(room, [])).Where(c => open[c] >= 2 && Dist2(point[c], room.EntryPoint) >= enemyGap * enemyGap && Dist2(point[c], spawn) >= startGap * startGap && OffDoorways(point[c])).ToList();
                    LevelFill.FloorGrid.Place? anchor = null;
                    for (int n = 0; n < want; n++)
                    {
                        // The first of a group well clear of other groups; the rest a few steps from it.
                        var near = anchor is { } a ? cells.Where(c => Dist2(point[c], point[a]) <= 250 * 250 && Clear(point[c], 118) && ClearWalk(point[c], point[a])).ToList() : [.. cells.Where(c => Clear(point[c], 330))];
                        var along = Along(near, EnemiesAlong);
                        if (Pick(near, c => (nearWall.Contains(c) ? 6.0 : 1.0) * (anchor == null ? along(c) : 1)) is not { } spot) break;
                        anchor ??= spot;
                        Put(Kind.Enemy, point[spot], room.EntryPoint); left--;
                    }
                }
            }
            // On the paths: narrow floor between rooms, well apart.
            var paths = order.Where(c => !roomOf.ContainsKey(c) && open[c] is >= 1 and <= 3 && walk[c] > 20 && Dist2(point[c], spawn) >= 600 * 600 && OffDoorways(point[c])).ToList();
            for (int tries = 0; left > 0 && tries < 4 * enemies; tries++)
            {
                if (Pick([.. paths.Where(c => Clear(point[c], guardGap))], c => 1.0) is not { } spot) break;
                Put(Kind.Enemy, point[spot], Facing(spot)); left--;
            }
            // Any still to place: wherever a room has space.
            for (int tries = 0; left > 0 && tries < 3 * enemies; tries++)
            {
                var room = rnd.Pick(beyond);
                if (Pick([.. room.Cells.Where(c => open[c] >= 2 && Dist2(point[c], spawn) >= startGap * startGap && OffDoorways(point[c]) && Clear(point[c], 150))], c => 1.0) is not { } spot) continue;
                Put(Kind.Enemy, point[spot], room.EntryPoint); left--;
            }
            if (left > 0) notes.Add($"Room for {enemies - left} of {enemies} enemies.");
            rows -= (enemies - left) * enemyRows;
            guardsPlaced = 0;
        }

        rows -= guardsPlaced * enemyRows;
        // Animals: little groups on open ground through the level, the first in the room Spyro starts in (the game's
        // own graze a little under half the level's reach from the start as a rule).
        int animals = Math.Min((int)Math.Round(request.Animals * fit), Math.Max(0, rows / 4)), placedAnimals = arrangedAnimals;
        for (int group = 0; placedAnimals < animals && group < 2 * animals && rooms.Count > 0; group++)
        {
            var room = rnd.Pick<Room>([.. rooms.Select(r => (r, Math.Max(0.12, 1 - 1.8 * Math.Abs(Away(r.MiddlePoint) - 0.45))))]);
            if (Pick([.. room.Cells.Where(c => open[c] >= 3 && Dist2(point[c], spawn) >= 420 * 420 && Clear(point[c], 200))], c => (double)open[c]) is not { } anchor) continue;
            int size = Math.Min(animals - placedAnimals, rnd.Next(2, 4));
            for (int n = 0; n < size; n++)
            {
                var near = room.Cells.Where(c => open[c] >= 1 && Dist2(point[c], point[anchor]) <= 160 * 160 && Clear(point[c], 90)).ToList();
                if (Pick(near, c => 1.0) is not { } spot) break;
                items.Add(new Item(Kind.Animal, point[spot], rnd.Next(256)));
                taken.Add(point[spot]); placedAnimals++;
            }
        }
        rows -= placedAnimals;

        // Chests. As many as the game's levels have for their treasure (about ten for every hundred gems), mostly
        // baskets and strong chests, in ones, twos and threes a chest's width apart, most of them by the walls.
        Vector3f Facing(LevelFill.FloorGrid.Place c) => roomOf.TryGetValue(c, out var inRoom) ? inRoom.EntryPoint : fringe.TryGetValue(c, out var beside) ? beside.MiddlePoint : spawn;
        // A tucked-away place: a nook's middle, the end of a walk, or failing those the floor by a far wall.
        // (With that much room round it if there is such a place; in a full level, with less.)
        LevelFill.FloorGrid.Place? Hidden(float clear)
        {
            for (float room = clear; room >= 100; room -= 80)
            {
                var from = nooks.Select(r => r.Middle).Concat(ends).Concat(perchSpots).Distinct().Where(c => Clear(point[c], room) && OffDoorways(point[c])).ToList();
                if (from.Count == 0) from = [.. edges.Where(c => walk[c] >= far * 0.4 && Clear(point[c], room))];
                if (Pick(from, c => (perch.Contains(c) ? 2.5 : 1.0) * (1.0 + walk[c] / 32.0)) is { } found) return found;
            }
            return null;
        }
        bool Has(Kind kind) => request.ChestKinds.Contains(kind);
        var foes = items.Where(i => i.Kind == Kind.Enemy).Select(i => i.Position).ToList();
        bool Guarded(Vector3f p) => foes.Any(f => Dist2(f, p) <= 450 * 450 && ClearWalk(f, p));
        // One extra life, two in a level of 400 gems or more (teal and rainbow gems count: it is the level's treasure).
        for (int n = 0; Has(Kind.LifeChest) && n < (request.Treasure >= 400 ? 2 : 1) && rows > 0; n++)
            if (Hidden(260) is { } life) { Put(Kind.LifeChest, point[life], Facing(life)); rows--; }
        if (Has(Kind.LockedChest) && rows > 4 && Hidden(260) is { } locked)
        {
            var chest = Put(Kind.LockedChest, point[locked], Facing(locked));
            // Its key: somewhere else altogether, as far off as the level allows.
            var away = places0.Where(h => Dist2(h, chest.Position) >= 900 * 900 && Clear(h, 160)).ToList();
            var spots = ends.Concat(edges).Where(c => Dist2(point[c], chest.Position) >= 900 * 900 && Clear(point[c], 200)).ToList();
            if (spots.Count == 0) spots = [.. order.Where(c => open[c] >= 1 && Dist2(point[c], chest.Position) >= 500 * 500 && Clear(point[c], 200))];
            // More than half the game's keys lie on a perch of their own: a ledge, a platform, the top of a climb.
            var perches = perchSpots.Where(c => Dist2(point[c], chest.Position) >= 700 * 700 && Clear(point[c], 160)).ToList();
            if (perches.Count > 0 && rnd.Chance(0.6)) { Put(Kind.Key, point[rnd.Pick(perches)], spawn); rows -= 3; }
            else if (away.Count > 0 && rnd.Chance(0.6)) { Put(Kind.Key, rnd.Pick(away), spawn); rows -= 3; }
            else if (Pick(spots, c => 1.0 + Math.Sqrt(Dist2(point[c], chest.Position)) / 400) is { } key) { Put(Kind.Key, point[key], spawn); rows -= 3; }
            else { items.Remove(chest); taken.Remove(chest.Position); notes.Add("No place for a locked chest's key, so no locked chest."); }
        }
        // The kinds in the game's own proportions (of every 100 chests: 47 baskets, 27 strong, 16 spring, 7 three-flame,
        // 4 firework), one of each kind first.
        var common = new[] { (Kind.Basket, 47.0), (Kind.StrongChest, 27.0), (Kind.SpringChest, 16.0), (Kind.FlameChest, 7.0), (Kind.Firework, 4.0) }.Where(k => Has(k.Item1)).ToList();
        rows -= arrangedChests;
        int chests = common.Count == 0 ? 0 : Math.Max(0, Math.Min(wantChests, Math.Max(0, rows - 1)) - arrangedChests);
        List<Kind> kindsToPlace = [];
        if (chests > 0)
        {
            // Each kind its share of the chests (one at least while there are chests for it), the rest by chance.
            double whole = common.Sum(k => k.Item2);
            foreach (var (kind, weight) in common)
                for (int n = 0; n < Math.Max(1, (int)(chests * weight / whole)) && kindsToPlace.Count < chests; n++) kindsToPlace.Add(kind);
            while (kindsToPlace.Count < chests) kindsToPlace.Add(rnd.Pick<Kind>(common));
        }
        // Like with like: the game's groups are mostly of one kind.
        kindsToPlace = [.. kindsToPlace.OrderBy(k => k)];
        int placedChests = 0;
        var inTheOpen = order.Where(c => open[c] >= 3 && walk[c] > 12).ToList();
        // The treasure camps first: two to four chests a chest's width apart along the wall.
        foreach (var k in camps)
        {
            if (placedChests >= kindsToPlace.Count || CellNear(k.At) is not { } anchor || !Clear(point[anchor], 150)) continue;
            int group = Math.Min(kindsToPlace.Count - placedChests, rnd.Pick<int>([(2, 45.0), (3, 40.0), (4, 15.0)]));
            var last = anchor;
            for (int n = 0; n < group; n++)
            {
                var near = n == 0 ? [anchor] : order.Where(c => open[c] >= 1 && Math.Abs(point[c].Z - point[anchor].Z) <= 12 && Dist2(point[c], point[last]) is >= 92 * 92 and <= 136 * 136 &&
                    upright.Within(point[c], 3) && Clear(point[c], 90)).ToList();
                if (Pick(near, c => 1.0) is not { } spot) break;
                Put(kindsToPlace[placedChests++], point[spot], k.Hub); last = spot;
            }
        }
        for (int tries = 0; placedChests < kindsToPlace.Count && tries < 8 * kindsToPlace.Count + 20; tries++)
        {
            // A quarter of the groups stand on raised places (a ledge, a terrace, the top of a flight of steps); of the
            // rest three in four by a wall or where a walk ends, the others out in the open.
            var from = raised.Count > 0 && rnd.Chance(0.27) ? raised : rnd.Chance(0.8) ? (rnd.Chance(0.15) && ends.Count > 0 ? ends : hardBy) : inTheOpen;
            float apart = tries < 4 * kindsToPlace.Count ? 190 : 130;
            // About a third of the game's chests have an enemy near; the rest stand unguarded.
            var free = from.Where(c => Clear(point[c], apart)).ToList();
            var along = Along(free, ChestsAlong);
            if (Pick(free, c => along(c) * (Guarded(point[c]) ? 0.3 : 1.0)) is not { } anchor) continue;
            int group = Math.Min(kindsToPlace.Count - placedChests, rnd.Pick<int>([(1, 50.0), (2, 30.0), (3, 14.0), (4, 6.0)]));
            var last = anchor;
            for (int n = 0; n < group; n++)
            {
                // The next one a chest's width along from the last (the game's chests stand about 120 apart).
                var near = n == 0 ? [anchor] : order.Where(c => open[c] >= 1 && Math.Abs(point[c].Z - point[anchor].Z) <= 12 && Dist2(point[c], point[last]) is >= 92 * 92 and <= 136 * 136 && Clear(point[c], 90)).ToList();
                if (Pick(near, c => 1.0) is not { } spot) break;
                Put(kindsToPlace[placedChests++], point[spot], Facing(spot)); last = spot;
            }
        }
        rows -= placedChests;
        if (placedChests < chests) notes.Add($"Room for {placedChests} of {chests} chests.");

        // Eggs and orbs go on dry floor with a route back, including when the level has no swimming.
        rows += rewardRows;
        if (request.Eggs > 0 && rows > 0)
        {
            // Retain the finish of a climb or a side route, without snapping across
            // a partition or using a treasure marker on another storey.
            var marks = (RewardLandmarks.FromScene(scene) ?? []).Select(s => s.At).Concat(places0)
                .Select(p => (At: p, Cell: CellNear(p, 20)))
                .Where(m => m.Cell is { } c && ClearWalk(point[c], m.At)).Select(m => m.Cell!.Value);
            var preferred = marks.Concat(nooks.Select(r => r.Middle)).Concat(ends).Concat(perchSpots).Distinct().ToList();
            var picked = new List<Vector3f>();
            var rewards = rnd.Aside("reward-trail");
            Vector3f? Approach(LevelFill.FloorGrid.Place c)
            {
                var at = point[c];
                // A clear last stride from the actual walk. The nearest room entrance
                // can be behind a wall or across a drop.
                foreach (var q in Around(c).OrderBy(q => walk[q]).ThenByDescending(q => open[q]))
                {
                    float a = MathF.Atan2(point[q].Y - at.Y, point[q].X - at.X);
                    if (OnFloor(at with { X = at.X + 80 * MathF.Cos(a), Y = at.Y + 80 * MathF.Sin(a) }) is { } step &&
                        MathF.Abs(at.Z - step.Z) <= 24 && Clear(step, 90) && OffTracks(step, 120) && ClearWalk(step, at))
                        return step;
                }
                return null;
            }
            for (int n = 0; n < request.Eggs && rows > 0; n++)
            {
                double target = request.Eggs == 1 ? 0.78 : 0.27 + 0.65 * n / (request.Eggs - 1);
                bool Award(IEnumerable<LevelFill.FloorGrid.Place> candidates, float space, float spread, float fromStart)
                {
                    double Score(LevelFill.FloorGrid.Place c) =>
                        rewards.NextDouble() * 0.14 + (high.Contains(c) || perch.Contains(c) ? 0.09 : 0) -
                        Math.Abs(walk[c] / (double)walkReach - target);
                    foreach (var c in candidates.Where(c => open[c] >= 1 && Dist2(point[c], spawn) >= fromStart * fromStart &&
                        OffDoorways(point[c]) && OffTracks(point[c], 170) && picked.All(p => Dist2(point[c], p) >= spread * spread))
                        .OrderByDescending(Score))
                    {
                        var at = point[c];
                        if (!Clear(at, space) || Approach(c) is not { } stance ||
                            !walk.ContainsKey(grid.Nearest(stance))) continue;
                        Put(Kind.Egg, at, stance);
                        picked.Add(at);
                        taken.Add(stance);
                        rows--;
                        return true;
                    }
                    return false;
                }
                // Something to go and find: not in view of the start where the level has room (an orb lay five seconds' walk ahead of it).
                if (Award(preferred, 270, 530, RewardFromStart) || Award(order, 240, 440, RewardFromStart) || Award(preferred, 270, 530, 700) || Award(order, 240, 440, 700) ||
                    Award(preferred, 270, 530, 350) || Award(order, 240, 440, 350) || Award(order, 190, 300, 350)) continue;
                notes.Add($"Room for {n} of {request.Eggs} collectible eggs or orbs with a clear approach.");
                break;
            }
        }

        // (Whatever came to stand on a supercharge track's way down after all, but the metal chest at its foot, is taken
        // out again: the way down is the track's.)
        if (tracks.Count > 0)
            items.RemoveAll(i => i.Kind is not (Kind.MetalChest or Kind.Exit or Kind.Dragon or Kind.Thief or Kind.Egg or Kind.Key or Kind.LockedChest) && !OffTracks(i.Position, 90));
        // What chests and enemies give: drawn as the game's own give (measured over its levels: a basket a green or a
        // blue, a strong chest the same, spring and three-flame chests blue or gold, a firework blue to pink; an
        // enemy a green or a blue, now and then a red or a gold).
        List<(Vector3f, int)> gems = [];
        List<double> hardness = [];
        List<int> groupOf = [];
        HashSet<int> underwaterGemGroups = [];
        var givers = items.Select((item, i) => (item, i)).Where(p => p.item.Kind is Kind.Enemy or Kind.Basket or Kind.StrongChest or Kind.FlameChest or Kind.Firework or Kind.SpringChest or Kind.LockedChest or Kind.MetalChest).ToList();
        var reward = givers.ToDictionary(p => p.i, p => rnd.Pick<int>(Gives(p.item.Kind)));
        int Given() => reward.Values.Sum();
        // The loose gems' share of the treasure: about a third in the game, less when the level is hard; never more than
        // the gems the level has rows for can carry at about a blue apiece.
        int gemRows = Math.Max(0, Math.Min(rows, 140));
        // A few high-value containers can swallow a whole trail's worth of loose gems.
        // Keep variation around the requested share when there is space for those gems.
        double low = Math.Min(looseShare * (trail == null ? 0.9 : 0.98) * total, Math.Max(looseShare * 0.7 * total, 4.0 * gemRows));
        double most = Math.Min(looseShare * (trail == null ? 1.15 : 1.02) * total, Math.Max(4.0 * gemRows, low));
        // Too much given for the treasure asked for: the biggest come down a colour at a time (never below a red).
        for (int guard = 0; guard < 2000 && total - Given() < low; guard++)
        {
            int key = reward.Where(p => p.Value > 1).OrderByDescending(p => p.Value).ThenBy(p => p.Key).Select(p => p.Key).DefaultIfEmpty(-1).First();
            if (key < 0) break;
            reward[key] = Colours[Array.IndexOf(Colours, reward[key]) - 1];
        }
        // Too little: the smallest go up a colour while that still leaves the loose gems their share.
        for (int guard = 0; guard < 2000 && total - Given() > most; guard++)
        {
            int key = reward.Where(p => p.Value < 25).OrderBy(p => p.Value).ThenBy(p => p.Key).Select(p => p.Key).DefaultIfEmpty(-1).First();
            if (key < 0) break;
            int next = Colours[Array.IndexOf(Colours, reward[key]) + 1];
            if (total - Given() - (next - reward[key]) < low) break;
            reward[key] = next;
        }
        foreach (var (i, value) in reward) items[i] = items[i] with { Reward = value };
        int loose = total - Given();
        HashSet<int> looseGems = []; // (Gems that mark no way, side way's end or climb, by their place in the plan: SetPieces lays them out.)
        if (loose > 0 && rows > 0)
        {
            // As many loose gems as the game has for that much: mostly reds and greens, a little over two apiece.
            int want = Math.Clamp((int)Math.Round(loose / (trail?.Mean ?? LooseGemValue)), Math.Min(Math.Min(loose, 5), gemRows), gemRows);
            // Few enough that one of every colour fits the total (a pink, a gold, a blue and a green cost 38 more than reds).
            if (trail == null && loose >= 48) want = Math.Min(want, Math.Max(5, loose - 38));
            if (loose > 25 * want) notes.Add($"Only {want} gems fit the level's save rows: the treasure comes to {Given() + 25 * want}, not {total}.");
            List<(Vector3f P, double Hard, int Group)> places = [];
            List<(string Stage, int Upto)> stageMarks = [];
            int groups = 0;
            bool Free(Vector3f p) => walk.ContainsKey(grid.Nearest(p)) && Clear(p, 84, small: true) &&
                places.All(q => Dist2(q.P, p) >= 72 * 72);
            // Groups keep apart, so each reads as its own.
            bool Apart(Vector3f p, int own, float d) => places.All(q => q.Group == own || Dist2(q.P, p) >= d * d);
            double Far(Vector3f p) => Math.Sqrt(Dist2(p, spawn));
            // A group of gems from a place: the game's gems lie in ones and twos (a little over half its groups), threes
            // and fours, now and then five to seven, about a hundred apart; most groups of three or more in a line along
            // the way or across it (measured over its levels on foot: 43% of its gems lie in lines of three or more, a
            // third of its bigger groups are knots).
            int Group(Vector3f at, double hard, int most = 6, (float X, float Y)? along = null)
            {
                if (!Free(at) || !Apart(at, -1, 215)) return 0;
                int size = Math.Min(Math.Min(most, want - places.Count), rnd.Pick<int>([(1, 24.0), (2, 28.0), (3, 22.0), (4, 13.0), (5, 7.0), (6, 4.0), (7, 2.0)]));
                if (size <= 0) return 0;
                int id = groups++;
                places.Add((at, hard, id));
                if (size == 1) return 1;
                double turn = rnd.NextDouble() * 6.2832;
                var (dx, dy) = along ?? ((float)SpyroPlanner.Cos(turn), (float)SpyroPlanner.Sin(turn));
                if (along != null && rnd.Chance(0.3)) (dx, dy) = (-dy, dx);
                float step = (float)Range(rnd, 76, 132);
                // Out one way from the first gem, then the other, while the floor stays level and free: along the way
                // or across it, whichever holds more of the group (by a wall that is along the wall).
                List<Vector3f> Line(float ux, float uy)
                {
                    List<Vector3f> line = [];
                    foreach (int sign in new[] { 1, -1 })
                        for (int k = 1; line.Count < size - 1; k++)
                        {
                            float x = at.X + sign * k * step * ux, y = at.Y + sign * k * step * uy;
                            if (grid.FloorNear(x, y, at.Z + 30) is not { } z || Math.Abs(z - at.Z) > 20 || !grid.Floors(x, y).Any(f => f.Plain && Math.Abs(f.Z - z) < 4)) break;
                            var p = new Vector3f(x, y, z);
                            if (!Free(p) || !Apart(p, id, 190) || line.Any(q => Dist2(q, p) < 72 * 72) ||
                                !ClearWalk(k == 1 ? at : line[^1], p)) break;
                            line.Add(p);
                        }
                    return line;
                }
                // Three or more: now and then a knot (a triangle, a square, a ring of five) rather than a line.
                // A compact pattern reads as a destination. Long gem lines
                // still lead through paths and into the return portal.
                if (size >= 3 && rnd.Chance(LevelFeel.On && design.Count > 0 ? 0.62 : 0.3))
                {
                    double radius = step / (2 * SpyroPlanner.Sin(3.14159265358979 / size));
                    float cx = at.X - (float)radius * dx, cy = at.Y - (float)radius * dy;
                    List<Vector3f> knot = [];
                    for (int k = 1; k < size; k++)
                    {
                        double a = 2 * 3.14159265358979 * k / size, c = SpyroPlanner.Cos(a), sn = SpyroPlanner.Sin(a);
                        float x = cx + (float)(radius * (dx * c - dy * sn)), y = cy + (float)(radius * (dx * sn + dy * c));
                        if (grid.FloorNear(x, y, at.Z + 30) is not { } z || Math.Abs(z - at.Z) > 20 || !grid.Floors(x, y).Any(f => f.Plain && Math.Abs(f.Z - z) < 4)) continue;
                        var p = new Vector3f(x, y, z);
                        if (!Free(p) || !Apart(p, id, 190) || knot.Any(q => Dist2(q, p) < 72 * 72) ||
                            !ClearWalk(at, p)) continue;
                        knot.Add(p);
                    }
                    if (knot.Count >= 2) { foreach (var p in knot) places.Add((p, hard, id)); return 1 + knot.Count; }
                }
                var first1 = Line(dx, dy);
                var best = first1;
                // Not room for them all that way: across it, or cornerwise, whichever holds the most.
                foreach (var (ux, uy) in new[] { (-dy, dx), (0.7071f * (dx - dy), 0.7071f * (dx + dy)), (0.7071f * (dx + dy), 0.7071f * (dy - dx)) })
                {
                    if (best.Count >= size - 1) break;
                    var other = Line(ux, uy);
                    if (other.Count > best.Count) best = other;
                }
                foreach (var p in best) places.Add((p, hard, id));
                return 1 + best.Count;
            }
            // The way the walk runs at a place (towards the start), for trails.
            (float X, float Y)? Way(LevelFill.FloorGrid.Place c)
            {
                var back = Around(c).Where(x => walk[x] < walk[c]).OrderBy(x => walk[x]).ThenBy(x => x.X).ThenBy(x => x.Y).Cast<LevelFill.FloorGrid.Place?>().FirstOrDefault();
                if (back is not { } b) return null;
                float dx = point[b].X - point[c].X, dy = point[b].Y - point[c].Y, l = MathF.Sqrt(dx * dx + dy * dy);
                return l <= 0 ? null : (dx / l, dy / l);
            }
            // Raised places first: the game keeps about a quarter of its gems up on ledges, terraces and the tops of
            // climbs (measured: a quarter of its gem groups stand 40 units or more over the floor round them), and a
            // ledge has room for a group only while nothing else stands there.
            var up0 = raised.Where(c => walk[c] > 6).OrderBy(c => perch.Contains(c) ? 0 : 1).ThenBy(c => c.X).ThenBy(c => c.Y).ToList();
            rnd.Shuffle(up0);
            up0 = [.. up0.OrderBy(c => perch.Contains(c) ? 0 : 1)];
            int upWant = (int)Math.Round(want * 0.24), upPlaced = 0;
            // Treasure under water first (a generated level's lakes and seas, over their deep floor, where only a dive
            // reaches): one of the better colours, now and then two together along the bed, floating a little over it
            // (Exporting.NativeSwimming.TreasureOverBed: a swimmer keeps clear of the bed).
            float lift = Exporting.NativeSwimming.TreasureOverBed;
            foreach (var deep in design.Where(s => s.Kind == "underwater").OrderBy(s => s.At.X).ThenBy(s => s.At.Y))
            {
                if (places.Count >= want) break;
                if (swimRoute == null || grid.DiveBed(deep.At.X, deep.At.Y, deep.At.Z, swimRoute) is not { } bed) continue;
                int id = groups++;
                underwaterGemGroups.Add(id);
                places.Add((deep.At with { Z = bed + lift }, 3.2, id));
                double turn = rnd.NextDouble() * 6.2832;
                float x = deep.At.X + 90 * (float)SpyroPlanner.Cos(turn), y = deep.At.Y + 90 * (float)SpyroPlanner.Sin(turn);
                if (places.Count < want && rnd.Chance(0.5) && grid.DiveBed(x, y, deep.At.Z, swimRoute) is { } z)
                    places.Add((new Vector3f(x, y, z + lift), 3.2, id));
            }
            stageMarks.Add(("under", places.Count));
            // (Since 2026-11-30 the side branches' ends before anything else takes the treasure: the levels have more of
            // them, and each has its reward.)
            bool every = LevelFeel.On;
            if (every) RewardEnds();
            stageMarks.Add(("ends", places.Count));
            // The trails (laid out before the game's arrangements, which kept clear of them), while the treasure has gems for them.
            foreach (var run in trailRuns)
            {
                if (places.Count + run.Count > want) continue;
                int id = groups++;
                foreach (var p in run) places.Add((p, 1.3, id));
            }
            stageMarks.Add(("trails", places.Count));

            // Before whole groups use the last few gems, pay a small number
            // of otherwise empty climbs. Keep the authored trails intact. A
            // prize below a bridge does not pay for getting up onto it.
            if (every && design.Count > 0)
            {
                int singles = Math.Min(want / 8, upWant - upPlaced);
                var tips = new List<LevelFill.FloorGrid.Place>();
                foreach (var mark in design.Where(s => s.Kind is "top" or "nook"))
                {
                    bool Near(Vector3f p) => Math.Abs(p.Z - mark.At.Z) <= 48 && Dist2(p, mark.At) <= 230 * 230;
                    if (items.Any(i => (Chests.Contains(i.Kind) || i.Kind is Kind.Dragon or Kind.Egg or Kind.Key) && Near(i.Position)) ||
                        highGems.Any(g => Near(g.Position)) || arrangedGems.Any(g => Near(g.P)) || places.Any(g => Near(g.P))) continue;
                    var tip = order.Where(c => Math.Abs(point[c].Z - mark.At.Z) <= 32 && Dist2(point[c], mark.At) < 144 * 144 &&
                            Tenth(c) >= 1 && open[c] >= 1 && Free(point[c]) && Apart(point[c], -1, 215))
                        .OrderBy(c => Dist2(point[c], mark.At)).Cast<LevelFill.FloorGrid.Place?>().FirstOrDefault();
                    if (tip is { } found) tips.Add(found);
                }
                foreach (var c in tips.OrderByDescending(c => walk[c]))
                {
                    if (singles <= 0 || places.Count >= want) break;
                    if (!Apart(point[c], -1, 230)) continue;
                    places.Add((point[c], 2.2 + 0.8 * Tenth(c) / 9.0, groups++));
                    upPlaced++;
                    singles--;
                }
            }
            stageMarks.Add(("tops", places.Count));

            // The gems of the game's own arrangements first, a whole group at a time while the treasure has gems for
            // them (their places are kept for them already).
            foreach (var g in arrangedGems.GroupBy(a => a.Group).OrderBy(g => g.Key))
            {
                var members = g.ToList();
                if (places.Count + members.Count > want) continue;
                int id = groups++;
                foreach (var m in members) places.Add((m.P, m.Hard, id));
            }
            stageMarks.Add(("arranged", places.Count));
            // The tops of the level's climbs (its design) first: a jump, a climb or a glide is rewarded there.
            foreach (var top in design.Where(s => s.Kind is "top" or "nook").OrderBy(s => s.At.X).ThenBy(s => s.At.Y))
            {
                if (upPlaced >= upWant || places.Count >= want) break;
                if (CellNear(top.At, 24) is not { } c || places.Any(q => Dist2(q.P, point[c]) < 220 * 220)) continue;
                upPlaced += Group(point[c], 3.0, 4, null);
            }
            stageMarks.Add(("tops", places.Count));
            // The side branches' dead ends (the level's design: a path out to a nook, an alcove, a perch): each has its
            // reward, as the game's dead ends have (measured, the game rewards its branch ends as often as it can).
            void RewardEnds()
            {
                foreach (var end in design.Where(s => s.Kind == "end").OrderBy(s => s.At.X).ThenBy(s => s.At.Y))
                {
                    if (places.Count >= want) break;
                    // (Not those by the start, where the game keeps little treasure; the farther along the walk, the better the
                    // gems, as everywhere in the level.)
                    // (Since 2026-11-30 every dead end past the first tenth of the walk has its reward, one gem where there
                    // is room for no more, a little in from the end where something stands on it.)
                    // An end marker may be in the wall where the mesher rounded the edge.
                    // Search a short distance back into the same room, on the same storey.
                    var tip = CellNear(end.At, 24);
                    if (every && (tip == null || !Free(point[tip.Value])))
                    {
                        var nearby = order.Where(n => Math.Abs(point[n].Z - end.At.Z) <= 36 &&
                            Dist2(point[n], end.At) <= 192 * 192 && open[n] >= 1 && Tenth(n) >= 1 &&
                            Free(point[n]) && Apart(point[n], -1, 215));
                        tip = nearby.OrderBy(n => Dist2(point[n], end.At)).Cast<LevelFill.FloorGrid.Place?>().FirstOrDefault() ?? tip;
                    }
                    if (tip is not { } c || Tenth(c) < (every ? 1 : 3) || places.Any(q => Dist2(q.P, point[c]) < 220 * 220)) continue;
                    int before = places.Count;
                    int got = Group(point[c], 1.2 + 2.0 * Tenth(c) / 9.0, 3, Way(c));
                    for (int k = 0; every && got == 0 && k < 8; k++)
                    {
                        double a = k * Math.PI / 4;
                        if (CellNear(new Vector3f(end.At.X + 90 * (float)Math.Cos(a), end.At.Y + 90 * (float)Math.Sin(a), end.At.Z), 24) is { } n && Math.Abs(point[n].Z - end.At.Z) <= 40)
                            got = Group(point[n], 1.2 + 2.0 * Tenth(n) / 9.0, 3, Way(n));
                    }
                    if (got < (every ? 1 : 2)) places.RemoveRange(before, places.Count - before);
                }
            }
            if (!every) RewardEnds();
            stageMarks.Add(("ends", places.Count));
            stageMarks.Add(("trails", places.Count));
            // How far each tenth of the walk is short of the share of the level's gems the game's levels have there.
            double[] Short()
            {
                var have = new double[10];
                foreach (var q in places) if (CellNear(q.P, 40) is { } c) have[Tenth(c)]++;
                return [.. Enumerable.Range(0, 10).Select(t => GemsAlong[t] * want - have[t])];
            }
            // Raised places (a ledge, a terrace, the top of a flight of steps) while they are short of their share.
            foreach (var c in up0)
            {
                if (upPlaced >= upWant || places.Count >= want) break;
                if (places.Any(q => Dist2(q.P, point[c]) < 260 * 260)) continue;
                upPlaced += Group(point[c], perch.Contains(c) ? 2.8 : 2.2, perch.Contains(c) ? 3 : 4, Way(c));
            }
            
            stageMarks.Add(("trails", places.Count));
            // The maker's places next (ledges, lookouts, stones, paths): the harder to reach, the better the gems.
            if (places0.Count > 0)
            {
                // Most of the high places (they are what a jump or a glide is for), a few of the plain ones.
                double keep = Range(rnd, 0.6, 0.85);
                foreach (var h in places0.OrderBy(g => g.X).ThenBy(g => g.Y).ThenBy(g => g.Z))
                {
                    // The maker's places take up to half the gems; the rest lie about the level as the game's do.
                    if (places.Count >= upPlaced + want / 3) break;
                    var under = grid.Nearest(h);
                    bool tight = !open.TryGetValue(under, out int o) || o <= 3;
                    if (!rnd.Chance(tight ? keep : 0.1)) continue;
                    Group(h, tight ? 3 : 1.5, tight ? 3 : 5, point.ContainsKey(under) ? Way(under) : null);
                }
            }
            stageMarks.Add(("hints", places.Count));
            // Then about the level as the game's lie: half of them within a hundred units of a wall, the rest along
            // the paths and out in the rooms.
            // Right at the walls' feet, where a good half of the game's gems lie.
            var gemsByWall = order.Where(c => walk[c] > 10 && upright.Within(point[c], 2)).ToList();
            if (gemsByWall.Count < 40) gemsByWall = hardBy;
            var raisedByWall = raised.Where(c => upright.Within(point[c], 3)).ToList();
            var onPaths = order.Where(c => !roomOf.ContainsKey(c) && open[c] >= 2 && walk[c] > 10).ToList();
            var inRooms = order.Where(c => roomOf.ContainsKey(c) && open[c] >= 3 && walk[c] > 6).ToList();
            // A quarter of the game's gems lie on raised places; the groups there are the harder ones, so they are the
            // better colours.
            // (A level set up from the game's arrangements has its gems in them, on its climbs and along its ways; any
            // still wanted go along the walk below, not sprinkled about the rooms.)
            for (int tries = 0; arrangedGems.Count == 0 && places.Count < want && tries < 12 * want + 40; tries++)
            {
                double roll = rnd.NextDouble();
                bool upShort = upPlaced < upWant;
                var from = upShort && roll < 0.1 && raisedByWall.Count > 0 ? raisedByWall : upShort && roll < 0.2 && raised.Count > 0 ? raised
                    : roll < 0.66 && gemsByWall.Count > 0 ? gemsByWall : roll < 0.8 && byWall.Count > 0 ? byWall : roll < 0.9 && onPaths.Count > 0 ? onPaths : inRooms.Count > 0 ? inRooms : byWall;
                if (from.Count == 0) break;
                var c = rnd.Pick(from);
                if (tries >= 8 * want && places.Any(q => Dist2(q.P, point[c]) < 160 * 160)) continue;
                // Most of the game's gems lie where no enemy stands near.
                if (tries < 6 * want && Guarded(point[c]) && rnd.Chance(0.6)) continue;
                bool up = from == raised || from == raisedByWall;
                int got = Group(point[c], up ? (perch.Contains(c) ? 2.8 : 2.2) : from == gemsByWall || from == byWall ? 1.6 : from == onPaths ? 1.2 : 1, up && perch.Contains(c) ? 3 : 5, Way(c));
                if (up) upPlaced += got;
            }
            stageMarks.Add(("random", places.Count));
            // Still short: more groups along the walk, each in the stretch of it (a tenth) the game's gems fill most and
            // these least so far, closer together each time round; lone gems only once groups no longer fit.
            var byTenth = Enumerable.Range(0, 10).Select(_ => new List<LevelFill.FloorGrid.Place>()).ToArray();
            foreach (var c in order) if (open[c] >= 1 && walk[c] > 6) byTenth[Tenth(c)].Add(c);
            foreach (var list in byTenth) rnd.Shuffle(list);
            for (float spacing = 215; places.Count < want && spacing >= 84; spacing *= 0.8f)
            {
                var spent = new bool[10];
                var at = new int[10];
                while (places.Count < want)
                {
                    var need = Short();
                    int t = Enumerable.Range(0, 10).Where(x => !spent[x]).OrderByDescending(x => need[x]).ThenBy(x => x).DefaultIfEmpty(-1).First();
                    if (t < 0) break;
                    bool got = false;
                    for (; at[t] < byTenth[t].Count && !got; at[t]++)
                    {
                        var c = byTenth[t][at[t]];
                        if (!places.All(q => Dist2(q.P, point[c]) >= spacing * spacing) || !Clear(point[c], 100)) continue;
                        // (A group that came out a single gem waits for the last rounds, where a lone gem may lie.)
                        int before = places.Count, made = Group(point[c], open[c] <= 2 ? 2 : 1, 6, Way(c));
                        if (made >= 2 || made == 1 && spacing < 150) got = true;
                        else if (made == 1) places.RemoveRange(before, places.Count - before);
                        else if (spacing < 150) { places.Add((point[c], open[c] <= 2 ? 2 : 1, groups++)); got = true; }
                    }
                    if (!got) spent[t] = true;
                }
            }
            stageMarks.Add(("filler", places.Count));
            if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "along")
                for (int k = 0, from = 0; k < stageMarks.Count; from = stageMarks[k].Upto, k++)
                {
                    var h = new int[10];
                    for (int i = from; i < stageMarks[k].Upto; i++) if (CellNear(places[i].P, 60) is { } c) h[Tenth(c)]++;
                    Console.Error.WriteLine($"  gems {stageMarks[k].Stage}: {string.Join(" ", h)}");
                }
            // Farther from the start counts as harder too; a harder arrangement leans further towards the hard places.
            double reach = Math.Max(1, places.Count == 0 ? 1 : places.Max(q => Far(q.P)));
            double Hard((Vector3f P, double Hard, int Group) q) { double h = q.Hard * (1 + Far(q.P) / reach); return h * Math.Max(0.3, 1 + (bias - 1) * (h - 1)); }
            var weights = places.Select(Hard).ToList();
            var groupIds = places.Select(q => q.Group).ToList();
            var values = Values(weights, groupIds, loose, rnd, trail);
            string StageOf(int place) => stageMarks.First(s => place < s.Upto).Stage;
            for (int i = 0; i < places.Count; i++)
                if (values[i] > 0)
                {
                    if (StageOf(i) is "arranged" or "random" or "filler" && !underwaterGemGroups.Contains(groupIds[i])) looseGems.Add(gems.Count);
                    gems.Add((places[i].P, values[i])); hardness.Add(weights[i]); groupOf.Add(groupIds[i]);
                }
            if (places.Count > 0 && values.Sum() != loose && loose <= 25 * places.Count) notes.Add($"The treasure comes to {Given() + values.Sum()}, not {total}.");
        }
        else if (total > 0 && rows <= 0) notes.Add("The level has no save rows left for gems.");
        rows -= gems.Count;
        taken.AddRange(gems.Select(g => g.Item1));
        // On a generated level the loose gems, the chests and the enemies are set out in pieces that belong to their rooms (SetPieces),
        // but for the trails, the treasure at the ends of side ways and climbs, and what has a place of its own. Where they do not all
        // find room, all stand as they stood.
        if (SetPieces.On && scene.Design is { Count: > 0 }) Pieces();
        void Pieces()
        {
            var ground = ScenePieces.Floor(scene);
            var survey = ground.Survey(spawn, requireReturn: true);
            if (survey.Order.Count == 0) return;
            var itemOf = new Dictionary<SetPieces.Thing, int>(); var gemOf = new Dictionary<SetPieces.Thing, int>();
            List<SetPieces.Thing> things = [];
            for (int i = 0; i < items.Count; i++)
                if (items[i] is { Route: null, Guide: false } item && (item.Kind == Kind.Enemy || Chests.Contains(item.Kind) && item.Kind is not (Kind.MetalChest or Kind.LockedChest or Kind.LifeChest)))
                {
                    var thing = new SetPieces.Thing(item.Position, (int)item.Kind, item.Kind == Kind.Enemy ? SetPieces.Role.Enemy : SetPieces.Role.Holder);
                    itemOf[thing] = i; things.Add(thing);
                }
            foreach (int i in looseGems.Order())
            {
                var thing = new SetPieces.Thing(gems[i].Item1, -1, SetPieces.Role.Gem);
                gemOf[thing] = i; things.Add(thing);
            }
            var (itemsWere, gemsWere, takenWas, groupsWere) = (items.ToList(), gems.ToList(), taken.ToList(), groupOf.ToList());
            int groupBase = groupOf.DefaultIfEmpty(-1).Max() + 1;
            var doors = (scene.Portals ?? []).Select(d => { var (fx, fy) = DoorwayShapes.Facing(d.Heading); return (d.Position, Math.Atan2(-fy, -fx)); }).ToList();
            bool all = new SetPieces(survey, request.Seed) { Doors = doors, Opening = (p => Dist2(p, spawn) < 450 * 450, 2, false) }.Compose(things,
                thing => taken.Remove(gemOf.TryGetValue(thing, out int g) ? gems[g].Item1 : items[itemOf[thing]].Position),
                (thing, at) => Accessible(at) && OffTracks(at, 150) && thing.Role switch
                {
                    SetPieces.Role.Gem => Clear(at, 84, small: true),
                    SetPieces.Role.Holder => (thing.Piece == "door" || OffDoorways(at)) && Clear(at, 92),
                    _ => OffDoorways(at) && Dist2(at, spawn) >= startGap * startGap && Clear(at, 118),
                },
                thing =>
                {
                    if (gemOf.TryGetValue(thing, out int g)) { gems[g] = (thing.At, gems[g].Item2); groupOf[g] = groupBase + thing.Group; }
                    else
                    {
                        var item = items[itemOf[thing]];
                        var facing = thing.Role == SetPieces.Role.Enemy ? survey.Arrival(thing.At) : thing.Toward ?? spawn;
                        items[itemOf[thing]] = item with { Position = thing.At, Yaw = LevelFill.Facing(thing.At, facing) };
                    }
                    taken.Add(thing.At);
                }, ClearWalk);
            if (!all)
            {
                items.Clear(); items.AddRange(itemsWere); gems.Clear(); gems.AddRange(gemsWere); taken.Clear(); taken.AddRange(takenWas);
                groupOf.Clear(); groupOf.AddRange(groupsWere);
            }
            else if (gems.Count > 0)
            {
                // The gems' colours afresh, one to a piece, to the same total.
                int sum = gems.Sum(g => g.Item2);
                var values = Values(hardness, groupOf, sum, new(request.Seed ^ 0x434F4C), trail);
                if (values.Sum() == sum && values.All(v => v > 0)) for (int i = 0; i < gems.Count; i++) gems[i] = (gems[i].Item1, values[i]);
            }
            foes.Clear(); foes.AddRange(items.Where(i => i.Kind == Kind.Enemy).Select(i => i.Position));
        }

        // Scenery last, where nothing else stands, each kind the way the game's levels have it (measured over them:
        // study/objects2.py and the props table): flowers and grass in little clusters on open ground and by the walls,
        // most of them in the first half of the level; trees alone or two or three together, out on the open ground of
        // the rooms or along the foot of the banks; torches and lamp posts along the edges of paths and floors, a
        // few hundred units apart; wall lamps on the walls over head height, the same way apart.
        int Wanted(Kind kind) => Math.Min(request.Scenery.GetValueOrDefault(kind), Math.Max(0, rows));
        void Stand(Kind kind, Vector3f p, Vector3f facing) { items.Add(new Item(kind, p, LevelFill.Facing(p, facing))); taken.Add(p); rows--; }
        bool Quiet(Vector3f p) => Dist2(p, spawn) >= 260 * 260 && OffDoorways(p);
        // Flowers and grass.
        for (int left = Wanted(Kind.Plant), tries = 0; left > 0 && tries < 60; tries++)
        {
            var from = rnd.Chance(0.7) ? inTheOpen : byWall;
            if (Pick([.. from.Where(c => open[c] >= 1 && Quiet(point[c]) && Clear(point[c], 130))], c => Math.Max(0.1, 1.25 - 1.7 * Away(point[c]))) is not { } anchor) continue;
            int size = Math.Min(left, rnd.Pick<int>([(1, 20.0), (2, 30.0), (3, 30.0), (4, 20.0)]));
            Stand(Kind.Plant, point[anchor], spawn); left--;
            for (int n = 1; n < size; n++)
            {
                var near = order.Where(c => open[c] >= 1 && Math.Abs(point[c].Z - point[anchor].Z) <= 12 && Dist2(point[c], point[anchor]) is >= 80 * 80 and <= 200 * 200 && Quiet(point[c]) && Clear(point[c], 84)).ToList();
                if (Pick(near, c => 1.0) is not { } spot) break;
                Stand(Kind.Plant, point[spot], spawn); left--;
            }
        }
        // Trees.
        var openGround = order.Where(c => open[c] >= 5 && roomOf.ContainsKey(c)).ToList();
        // A level of small floors (islands in the sky, narrow shelves): its trees on the widest floor it has.
        var someGround = order.Where(c => open[c] >= 3 && roomOf.ContainsKey(c)).ToList();
        var footOfWalls = order.Where(c => open[c] is >= 2 and <= 4 && fringe.ContainsKey(c) && upright.Within(point[c], 4)).ToList();
        // A level's trees are of one habit: out in the open (Stone Hill, Artisans) or along the walls (the alpine levels);
        // most stand along the foot of the banks, which leaves the rooms' middles open, a few together.
        bool inOpen = rnd.Chance(0.3);
        for (int left = Wanted(Kind.Tree), tries = 0; left > 0 && tries < 60; tries++)
        {
            var from = (inOpen ? rnd.Chance(0.8) : rnd.Chance(0.2)) && openGround.Count > 0 ? openGround : footOfWalls.Count > 0 ? footOfWalls : openGround;
            bool small = tries >= 30 && left == Wanted(Kind.Tree), crowded = tries >= 45 && left == Wanted(Kind.Tree);
            if (small) from = someGround;
            // A small level full of things: one tree on whatever floor is a little clear.
            if (crowded) from = [.. order.Where(c => open[c] >= 2)];
            if (Pick([.. from.Where(c => Quiet(point[c]) && Dist2(point[c], spawn) >= (small ? 300 * 300 : 420 * 420) && Clear(point[c], crowded ? 120 : small ? 170 : 230))], c => Math.Max(0.15, 1.2 - Away(point[c]))) is not { } anchor) continue;
            int size = Math.Min(left, rnd.Pick<int>([(1, 30.0), (2, 35.0), (3, 25.0), (4, 10.0)]));
            Stand(Kind.Tree, point[anchor], spawn); left--;
            for (int n = 1; n < size; n++)
            {
                var near = from.Where(c => Dist2(point[c], point[anchor]) is >= 170 * 170 and <= 330 * 330 && Quiet(point[c]) && Clear(point[c], 160)).ToList();
                if (Pick(near, c => 1.0) is not { } spot) break;
                Stand(Kind.Tree, point[spot], spawn); left--;
            }
        }
        // Torches and lamp posts that stand on the floor. Where the level's ways are known (a generated level's paths
        // and trodden paths), they line them as the game lights its paths: one every few hundred units at the way's
        // edge, now on one side and now on the other, facing across it. Then by the edge of a path or a floor.
        var edgesOfWays = order.Where(c => open[c] is 1 or 2 && walk[c] > 8 && !upright.Near(point[c])).ToList();
        List<Vector3f> lights = [];
        LevelFill.FloorGrid.Place? CellAt(Vector3f p)
        {
            if (!byColumn.TryGetValue(((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell)), out var list)) return null;
            var best = list.Where(c => Math.Abs(point[c].Z - p.Z) <= 24).OrderBy(c => Math.Abs(point[c].Z - p.Z)).FirstOrDefault();
            return best == default ? null : best;
        }
        int wayLights = Math.Max(0, Wanted(Kind.Light) - items.Count(i => i.Kind == Kind.Light));
        // The surface of the floor a point lies on (the face under it looking up, nearest its height; null: none).
        Dictionary<(int, int), List<AuthoredSurface>>? floors = null;
        AuthoredMaterial? WayFloor(Vector3f p)
        {
            if (floors == null)
            {
                floors = [];
                foreach (var s in scene.Surfaces)
                {
                    if (s.Kind != null || s.Material == null || s.Vertices.Length < 3) continue;
                    var v = s.Vertices;
                    float nz = 0;
                    for (int i = 0; i < v.Length; i++) nz += (v[i].X - v[(i + 1) % v.Length].X) * (v[i].Y + v[(i + 1) % v.Length].Y);
                    if (nz <= 0) continue;
                    for (int gx = (int)MathF.Floor(v.Min(c => c.X) / 128); gx <= (int)MathF.Floor(v.Max(c => c.X) / 128); gx++)
                        for (int gy = (int)MathF.Floor(v.Min(c => c.Y) / 128); gy <= (int)MathF.Floor(v.Max(c => c.Y) / 128); gy++)
                        {
                            if (!floors.TryGetValue((gx, gy), out var list)) floors[(gx, gy)] = list = [];
                            list.Add(s);
                        }
                }
            }
            if (!floors.TryGetValue(((int)MathF.Floor(p.X / 128), (int)MathF.Floor(p.Y / 128)), out var near)) return null;
            AuthoredSurface? under = null; float best = 80;
            foreach (var s in near)
            {
                var v = s.Vertices;
                bool inside = false;
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
                    if (v[i].Y > p.Y != v[j].Y > p.Y && p.X < (v[j].X - v[i].X) * (p.Y - v[i].Y) / (v[j].Y - v[i].Y) + v[i].X) inside = !inside;
                float dz = Math.Abs(v.Average(c => c.Z) - p.Z);
                if (inside && dz < best) { best = dz; under = s; }
            }
            return under?.Material;
        }
        // The surfaces of the level's ways where they are laid apart from the floor round them (a path's paving, a
        // trodden path): lamps stand beside them, not in them.
        var waySurfaces = new HashSet<AuthoredMaterial>();
        if (scene.Ways is { } ways && wayLights > 0)
        {
            var lines = ways.Where(w => w.Length >= 3).ToList();
            rnd.Shuffle(lines);
            foreach (var way in lines)
            {
                if (wayLights <= 0) break;
                double side = rnd.Chance(0.5) ? 1 : -1, since = Range(rnd, 120, 260), apart = Range(rnd, 300, 380);
                // The way's own surface: the one most of its line lies on (its paving or trodden earth).
                var own = way.Select(WayFloor).OfType<AuthoredMaterial>().GroupBy(m => m).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
                // (Only where the floor beside the way is another surface: a castle's paving runs on all round its paths.)
                bool Beside(int k, float off)
                {
                    float ex = way[k + 1].X - way[k - 1].X, ey = way[k + 1].Y - way[k - 1].Y, el = MathF.Sqrt(ex * ex + ey * ey);
                    return el > 0 && WayFloor(new(way[k].X - ey / el * off, way[k].Y + ex / el * off, way[k].Z)) != own;
                }
                if (own != null && !Enumerable.Range(1, Math.Max(0, way.Length - 2)).Any(k => WayFloor(way[k]) == own && (Beside(k, 260) || Beside(k, -260)))) own = null;
                if (own != null) waySurfaces.Add(own);
                for (int k = 1; k + 1 < way.Length && wayLights > 0; k++)
                {
                    since += MathF.Sqrt(Dist2(way[k], way[k - 1]));
                    if (since < apart) continue;
                    float dx = way[k + 1].X - way[k - 1].X, dy = way[k + 1].Y - way[k - 1].Y, l = MathF.Sqrt(dx * dx + dy * dy);
                    if (l <= 0) continue;
                    var at = new Vector3f(way[k].X - dy / l * (float)(side * 100), way[k].Y + dx / l * (float)(side * 100), way[k].Z);
                    // Beside the way, not on it: a way wider than that (a path between rooms, a broad trodden path) has its
                    // lamp out past its edge, where the floor's own surface begins; none where that is out of reach (where
                    // paths meet).
                    Vector3f Out(float off) => new(way[k].X - dy / l * (float)(side * off), way[k].Y + dx / l * (float)(side * off), way[k].Z);
                    if (own != null)
                    {
                        // (Clear of the edge by a little, as a lamp stands on the floor's own grid.)
                        float off = 100;
                        while (off <= 330 && (WayFloor(Out(off)) == own || WayFloor(Out(off - 40)) == own)) off += 30;
                        if (off > 330) continue;
                        at = Out(off);
                    }
                    if (CellAt(at) is not { } spot || !Quiet(point[spot]) || !Clear(point[spot], 110) || upright.Near(point[spot]) ||
                        lights.Any(q => Dist2(q, point[spot]) < 220 * 220)) continue;
                    Stand(Kind.Light, point[spot], way[k]); lights.Add(point[spot]); wayLights--;
                    since = 0; side = -side;
                }
            }
        }
        var offWays = waySurfaces.Count == 0 ? null : edgesOfWays.Where(c => WayFloor(point[c]) is not { } m || !waySurfaces.Contains(m)).ToHashSet();
        for (int left = wayLights, tries = 0; left > 0 && tries < 80; tries++)
        {
            // Along the paths first (where the way is narrow), then round the rooms.
            var from = rnd.Chance(0.6) ? [.. edgesOfWays.Where(c => !roomOf.ContainsKey(c) && !fringe.ContainsKey(c))] : edgesOfWays;
            if (from.Count == 0) from = edgesOfWays;
            // (Not on a way's own surface: a lamp there stands in the middle of a narrow path.)
            if (offWays != null && from.Where(offWays.Contains).ToList() is { Count: > 0 } off) from = off;
            if (Pick([.. from.Where(c => Quiet(point[c]) && Clear(point[c], 120) && lights.All(q => Dist2(q, point[c]) >= 250 * 250))], c => 1.0) is not { } spot) continue;
            // Towards the open side: the middle of the floor it stands at the edge of.
            Stand(Kind.Light, point[spot], Facing(spot)); lights.Add(point[spot]); left--;
        }
        // Lamps and torches on the walls: where a wall stands right beside the floor and rises well over Spyro's head.
        for (int left = Wanted(Kind.WallLight), tries = 0; left > 0 && tries < 120; tries++)
        {
            var c = rnd.Pick(order);
            if (walk[c] <= 8 || !Quiet(point[c]) || upright.WallBeside(point[c]) is not { } wall) continue;
            var at = new Vector3f(wall.X, wall.Y, point[c].Z + 118);
            if (lights.Any(q => Dist2(q, at) < 330 * 330) || taken.Any(t => Dist2(t, point[c]) < 60 * 60)) continue;
            // It hangs on the wall and faces the floor in front of it.
            items.Add(new Item(Kind.WallLight, at, LevelFill.Facing(at, point[c])));
            lights.Add(at); rows--; left--;
        }
        if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "along")
        {
            string H(IEnumerable<Vector3f> ps) { var h = new int[10]; foreach (var p in ps) if (CellNear(p, 60) is { } c) h[Tenth(c)]++; return string.Join(" ", h); }
            Console.Error.WriteLine($"along: reach {walkReach} far {far} cells {order.Count}; gems {H(gems.Select(g => g.Item1))}; chests {H(items.Where(i => Chests.Contains(i.Kind)).Select(i => i.Position))}; enemies {H(items.Where(i => i.Kind == Kind.Enemy).Select(i => i.Position))}; dragons {H(items.Where(i => i.Kind == Kind.Dragon).Select(i => i.Position))}; floor {string.Join(" ", Enumerable.Range(0, 10).Select(t => order.Count(c => Tenth(c) == t)))}");
        }
        if (LevelFeel.On && scene.Design is { Count: > 0 })
        {
            var food = items.Select((p, i) => (p, i)).Where(q => q.p.Kind == Kind.Animal).ToList();
            var original = food.Select(q => q.p.Position).ToArray();
            var stops = EncounterLayout.RestStops(request.Seed, spawn, order, original, foes,
                EncounterLayout.Measure(original).Partners, c => point[c], c => (double)walk[c] / Math.Max(1, walkReach),
                (_, c) => open[c] >= 3 && Clear(point[c], 124) && Accessible(point[c]) &&
                    gems.All(g => Dist2(g.Item1, point[c]) >= 100 * 100), ClearWalk);
            for (int i = 0; i < food.Count; i++)
                items[food[i].i] = food[i].p with { Position = stops[i] };
        }
        // Re-test the plan, including fitted formations and the last few gems used to
        // make up an exact total. Keep freehand scenes editable. A dive uses the layer
        // above its bed, never a dry floor elsewhere in the same column.
        if (scene.Design is { Count: > 0 })
        {
            void Require(Vector3f p, string what)
            {
                if (!Accessible(p))
                    throw new InvalidDataException($"{scene.Name} needs a return route to {what} at ({p.X:0}, {p.Y:0}, {p.Z:0}). Try another layout.");
            }
            foreach (var item in items.Where(i => i.Reward > 0 || Chests.Contains(i.Kind) ||
                i.Kind is Kind.Dragon or Kind.Exit or Kind.Thief or Kind.Egg or Kind.Key))
                Require(item.Position, item.Kind.ToString());
            foreach (var gem in highGems) Require(gem.Position, "treasure");
            for (int i = 0; i < gems.Count; i++)
            {
                var p = gems[i].Item1;
                if (swimRoute != null && underwaterGemGroups.Contains(groupOf[i]) &&
                    grid.DiveBed(p.X, p.Y, p.Z - Exporting.NativeSwimming.TreasureOverBed, swimRoute) != null) continue;
                Require(p, "a gem");
            }
        }
        return new(items, gems, rooms.Count, notes)
        {
            Grid = grid, GemHardness = hardness, GemGroups = groupOf, HighGems = highGems,
            UnderwaterGemGroups = underwaterGemGroups,
        };
    }

    /// <summary>Gem colours for places in groups that come to <paramref name="total"/> exactly (<see cref="Mix"/>), laid
    /// out as the game lays them: a group's gems are one colour wherever the colours divide that way, and the better
    /// colours go to the harder groups, the best of all to a gem that lies alone at the hardest place.</summary>
    /// <param name="group">The group of each place (any numbers; one per place of <paramref name="hard"/>).</param>
    public static int[] Values(IReadOnlyList<double> hard, IReadOnlyList<int> group, int total, LevelRandom rnd, GemTrail? trail = null)
    {
        int n = hard.Count;
        var mixed = trail?.Match(n, total) ?? Mix(hard, total, rnd);
        if (group.Count != n || n == 0) return mixed;
        // The colours Mix chose, best first, dealt to the groups hardest first: a colour goes to a group it can fill
        // (or finish) before it is split over one it cannot.
        var groups = Enumerable.Range(0, n).Where(i => mixed[i] > 0 || total >= n).GroupBy(i => group[i])
            .Select(g => (Places: g.OrderByDescending(i => hard[i]).ThenBy(i => i).ToList(), Hard: g.Max(i => hard[i]), Id: g.Key))
            .OrderByDescending(g => g.Hard).ThenBy(g => g.Id).ToList();
        var free = groups.Select(g => g.Places.Count).ToList();
        var value = new int[n];
        foreach (int colour in Colours.Reverse())
        {
            int count = mixed.Count(v => v == colour);
            while (count > 0)
            {
                int at = Enumerable.Range(0, groups.Count).Where(k => free[k] > 0 && free[k] <= count).Cast<int?>().FirstOrDefault()
                    ?? Enumerable.Range(0, groups.Count).Where(k => free[k] > 0).Cast<int?>().FirstOrDefault() ?? -1;
                if (at < 0) break;
                int take = Math.Min(free[at], count);
                for (int k = 0; k < take; k++) value[groups[at].Places[groups[at].Places.Count - free[at] + k]] = colour;
                free[at] -= take; count -= take;
            }
        }
        return value.Sum() == mixed.Sum() ? value : mixed;
    }

    /// <summary>Fits the treasure after the real enemies and linked actors have been placed. Loose gems may use an
    /// empty spot; each reward still uses a native gem colour. Prefer changes to loose gems over changing enemy drops.</summary>
    public static int[] FitPlacedTreasure(IReadOnlyList<int> preferred, int looseSlots, int wanted, bool preserveTrail = false)
    {
        int cap = Math.Min(wanted, preferred.Count * Colours[^1]);
        if (cap < 0) return preferred.ToArray();
        const int impossible = int.MaxValue;
        var cost = Enumerable.Repeat(impossible, cap + 1).ToArray();
        cost[0] = 0;
        byte[][] choices = new byte[preferred.Count][];
        int[] looseColours = [0, .. Colours];
        for (int i = 0; i < preferred.Count; i++)
        {
            bool loose = i < looseSlots;
            var candidates = loose ? looseColours : Colours;
            var next = Enumerable.Repeat(impossible, cap + 1).ToArray();
            byte[] chosen = choices[i] = new byte[cap + 1];
            foreach (int value in candidates)
            {
                int delta = Math.Abs(value - preferred[i]);
                int change = preserveTrail ? delta * delta + (value == 0 ? 1000 : 0)
                    : delta == 0 ? 0 : (loose ? 1 : 48) + delta;
                for (int sum = 0; sum <= cap - value; sum++)
                {
                    if (cost[sum] == impossible || cost[sum] + change >= next[sum + value]) continue;
                    next[sum + value] = cost[sum] + change;
                    chosen[sum + value] = (byte)value;
                }
            }
            cost = next;
        }
        int total = Array.FindLastIndex(cost, c => c != impossible);
        if (total < 0) return preferred.ToArray();
        int[] result = new int[preferred.Count];
        for (int i = preferred.Count - 1; i >= 0; i--)
        {
            result[i] = choices[i][total];
            total -= result[i];
        }
        return result;
    }

    /// <summary>Gem colours for places (red 1, green 2, blue 5, gold 10, pink 25) that come to <paramref name="total"/>
    /// exactly whenever that can be done, with every colour among them when the total allows: mostly reds and greens, the
    /// better colours at the harder places (<paramref name="hard"/>, one weight per place).</summary>
    public static int[] Mix(IReadOnlyList<double> hard, int total, LevelRandom rnd)
    {
        int n = hard.Count;
        var value = new int[n];
        if (n == 0 || total <= 0) return value;
        // Hardest first.
        var byHard = Enumerable.Range(0, n).OrderByDescending(i => hard[i]).ThenBy(i => i).ToArray();
        // Fewer gems than places: a red at the hardest ones.
        if (total < n) { for (int i = 0; i < total; i++) value[byHard[i]] = 1; return value; }
        Array.Fill(value, 1);
        int spare = total - n;
        // One of every colour while the total allows it, the best at the hardest places (the rest start as reds).
        int[] best = [25, 10, 5, 2];
        bool every = n >= Colours.Length && spare >= best.Sum(c => c - 1);
        if (every) for (int k = 0; k < best.Length; k++) { value[byHard[k]] = best[k]; spare -= best[k] - 1; }
        int Next(int v) => Colours[Array.IndexOf(Colours, v) + 1];
        // A gem may go up a colour when what is left pays for it and (keeping every colour) its own colour stays.
        bool May(int i, bool keep) => value[i] < 25 && Next(value[i]) - value[i] <= spare && (!keep || !every || value.Count(v => v == value[i]) > 1);
        // The rest of the total: a gem at a time goes up a colour, harder places more often; greens and blues are
        // common, golds fewer, pinks rare.
        for (int guard = 0; guard < 60 * n && spare > 0; guard++)
        {
            var can = Enumerable.Range(0, n).Where(i => May(i, true)).ToList();
            if (can.Count == 0) break;
            int pick = rnd.Pick<int>([.. can.Select(i => (i, Math.Max(0.01, hard[i]) * (value[i] switch { 1 => 6.0, 2 => 2.5, 5 => 1.0, _ => 0.35 })))]);
            int next = Next(value[pick]);
            spare -= next - value[pick]; value[pick] = next;
        }
        // A little left that no gem could take without losing a colour: exactness comes first.
        for (int guard = 0; guard < 8 * n && spare > 0; guard++)
        {
            int pick = byHard.Cast<int?>().FirstOrDefault(i => May(i!.Value, false)) ?? -1;
            if (pick < 0) break;
            int next = Next(value[pick]);
            spare -= next - value[pick]; value[pick] = next;
        }
        // Still a little left (every step up costs more than it): one gem goes up and one or two others come down a
        // colour to pay the difference.
        int Down(int v) => Colours[Array.IndexOf(Colours, v) - 1];
        for (int guard = 0; guard < 6 && spare > 0; guard++)
        {
            bool done = false;
            for (int i = 0; i < n && !done; i++)
            {
                if (value[i] >= 25) continue;
                int owed = Next(value[i]) - value[i] - spare;
                if (owed <= 0) continue;
                for (int j = 0; j < n && !done; j++)
                {
                    if (j == i || value[j] <= 1) continue;
                    int first = value[j] - Down(value[j]);
                    if (first == owed) { value[j] = Down(value[j]); value[i] = Next(value[i]); spare = 0; done = true; break; }
                    for (int k = j + 1; k < n && !done; k++)
                    {
                        if (k == i || value[k] <= 1 || first + value[k] - Down(value[k]) != owed) continue;
                        value[j] = Down(value[j]); value[k] = Down(value[k]); value[i] = Next(value[i]); spare = 0; done = true;
                    }
                }
            }
            if (!done) break;
        }
        return value;
    }
}
