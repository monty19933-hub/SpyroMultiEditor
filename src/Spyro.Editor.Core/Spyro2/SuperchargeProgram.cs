using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro's supercharge, as Spyro 2 (USA) and Year of the Dragon (USA Rev 1) do it, for a level whose own code has
/// none (2026-11-30, the owner: supercharge running pads in all three games, to break an unbreakable metal chest).
/// <para>Measured (the two games are twins): charging on ground of kind type 2 (supercharge ground), or passing through a lit
/// supercharge power-up gate (Spyro 2), the executable puts Spyro in state 61 (the supercharged run; state 25 its jump). Both
/// states are the level's own code (<see cref="StateCopy"/>): only the levels made with supercharge have their cases (Spyro 2:
/// Idol Springs, Hurricos, Fracture Hills, Robotica Farms, the speedways, Ripto's Arena; Year of the Dragon: Molten Crater,
/// Icy Peak) and the animations they show (Spyro 2's pieces 61 and 25 of Spyro's level-local animations). Elsewhere the game
/// stopped (Glimmer, the power-ups helper).</para>
/// <para>The program: one block (magic, a wrapper per state hook, the copies, end mark). A wrapper runs in place of its hook:
/// on state 61 or 25 it goes to that state's copy of the donor level's hook (<see cref="StateCopy.Port"/>), on any other state
/// it does what the hook did (Spyro 2: the hook's first two instructions, moved into the wrapper, then the rest of the hook;
/// Year of the Dragon: the function the overlay's header named).</para></summary>
public static class SuperchargeProgram
{
    /// <summary>"SCH1": the program's first word; "SCH.": its last.</summary>
    public const uint Magic = 0x31484353, EndMark = 0x2E484353;
    public const int RunState = 61, JumpState = 25;
    public static readonly IReadOnlyList<int> States = [RunState, JumpState];

    /// <summary>One hook: the donor's function for it, whether it is the enter hook (the state is its first argument; the
    /// others read the state word) and what the wrapper does on other states: Spyro 2 the hook's first two words (moved) and
    /// the hook; Year of the Dragon the function to go on to (0: return).</summary>
    public sealed record Hook(uint Donor, bool Enter, uint Fallback, uint[]? Moved = null);

    private static uint I(int op, int rs, int rt, int imm) => ((uint)op << 26) | ((uint)rs << 21) | ((uint)rt << 16) | ((uint)imm & 0xFFFF);
    private static uint J(uint target) => 0x08000000u | ((target >> 2) & 0x03FFFFFF);
    private const int T0 = 8, T1 = 9, A0 = 4, Ra = 31;

    /// <summary>The program assembled to run at <paramref name="at"/>, and each wrapper's address (in the hooks' order).
    /// <paramref name="donor"/> reads the donor level's code (null outside it); <paramref name="stateWord"/> is Spyro's state
    /// word; <paramref name="donorStart"/>/<paramref name="donorEnd"/> the donor's code; <paramref name="shared"/> data every
    /// level's code holds alike. <paramref name="states"/>, <paramref name="magic"/> and <paramref name="endMark"/>: another
    /// power's states and marks (<see cref="Spyro2Superfly"/>; left out: the supercharge's).</summary>
    public static (uint[] Words, uint[] Wrappers) Assemble(Func<uint, uint?> donor, IReadOnlyList<Hook> hooks, uint stateWord, uint at,
        uint donorStart, uint donorEnd, Func<uint, bool>? shared = null, IReadOnlyList<int>? states = null, uint magic = Magic, uint endMark = EndMark)
    {
        states ??= States;
        int wrapperWords = 8 + 2 * states.Count;
        var words = new List<uint> { magic };
        uint wrappersAt = at + 4, copiesAt = wrappersAt + 4u * (uint)wrapperWords * (uint)hooks.Count;
        var copies = new List<uint>();
        var starts = new List<IReadOnlyDictionary<int, uint>>();
        foreach (var h in hooks)
        {
            var copy = StateCopy.Port(donor, h.Donor, states, copiesAt + 4 * (uint)copies.Count, donorStart, donorEnd, shared);
            starts.Add(copy.Starts);
            copies.AddRange(copy.Words);
        }
        var wrappers = new uint[hooks.Count];
        for (int k = 0; k < hooks.Count; k++)
        {
            var h = hooks[k];
            uint w = wrappersAt + 4u * (uint)wrapperWords * (uint)k;
            wrappers[k] = w;
            var c = new List<uint>();
            int reg = A0;
            if (!h.Enter)
            {
                c.Add(I(15, 0, T0, (int)((stateWord + 0x8000) >> 16)));
                c.Add(I(35, T0, T0, (short)(stateWord & 0xFFFF)));
                reg = T0;
            }
            else { c.Add(0); c.Add(0); }
            uint Branch(uint from, uint to) => (uint)((int)(to - (from + 4)) / 4) & 0xFFFF;
            foreach (int state in states)
            {
                c.Add(I(9, 0, T1, state));                                             // li t1,the state (the delay slot of the branch before)
                c.Add(I(4, reg, T1, 0) | Branch(w + 4 * (uint)c.Count, starts[k][state]));   // beq reg,t1,its copy
            }
            c.Add(0);
            if (h.Moved is { Length: 2 } moved) { c.Add(moved[0]); c.Add(moved[1]); c.Add(J(h.Fallback + 8)); c.Add(0); }
            else if (h.Fallback == 0) { c.Add((uint)(Ra << 21) | 8); c.Add(0); c.Add(0); c.Add(0); }
            else { c.Add(J(h.Fallback)); c.Add(0); c.Add(0); c.Add(0); }
            if (c.Count != wrapperWords - 1) throw new InvalidOperationException($"A supercharge wrapper is {c.Count} words.");
            c.Add(0);
            words.AddRange(c);
        }
        words.AddRange(copies);
        words.Add(endMark);
        return ([.. words], wrappers);
    }

    /// <summary>Where the program starts in a level's code (the offset of its magic word; -1: none).</summary>
    public static int Find(ReadOnlySpan<byte> overlay, uint magic = Magic)
    {
        for (int at = 0; at + 4 <= overlay.Length; at += 4)
            if (BinaryPrimitives.ReadUInt32LittleEndian(overlay[at..]) == magic) return at;
        return -1;
    }

    /// <summary>A level's data with pieces of Spyro's level-local animations (each [id][length][data], from
    /// <paramref name="source"/>'s list at <paramref name="sourceAt"/>) put into its list at <paramref name="listAt"/> before
    /// the end word, the pieces it already carries left out; the bytes inserted and where (-1: the list is not laid out so,
    /// or nothing was missing).</summary>
    public static (byte[] Pieces, int At) Missing(ReadOnlySpan<byte> data, int listAt, int limit, ReadOnlySpan<byte> source, int sourceAt, int sourceLimit, IEnumerable<int> ids)
    {
        var (have, end) = SinkProgram.Pieces(data, listAt, limit);
        if (end < 0) return ([], -1);
        var bytes = new List<byte>();
        foreach (int id in ids)
        {
            if (have.Any(p => p.Id == id)) continue;
            var piece = SinkProgram.Piece(source, sourceAt, sourceLimit, id);
            if (piece is null) return ([], -1);
            bytes.AddRange(piece);
        }
        return bytes.Count == 0 ? ([], -1) : ([.. bytes], end);
    }
}

/// <summary>Supercharge ground in Spyro 2 and Year of the Dragon: the ground kind both executables know as supercharge
/// (type 2, no parameters; Molten Crater's and Icy Peak's), and its triangles in a level's collision.</summary>
public static class SuperchargeGround
{
    public const int KindType = 2;
    public static readonly Spyro2GroundKindRecord Kind = new(KindType, []);

    /// <summary>A supercharge triangle seen from above (editor units) and the heights it spans.</summary>
    public readonly record struct Triangle(short X0, short Y0, short X1, short Y1, short X2, short Y2, short Low, short High);

    /// <summary>A run of supercharge ground (triangles that touch): its top and its foot (editor units; the middles of its
    /// highest and lowest parts), and where a metal chest stands at its foot: a little into the room below, in line with it
    /// (a random level's track ends 40 units inside its vault, whose middle is 250 to 300 further), facing up the track.</summary>
    public sealed record Run(Primitives.Vector3f Top, Primitives.Vector3f Foot, Primitives.Vector3f Chest, int ChestHeading, int Triangles)
    {
        /// <summary>Sample the actual collision half a cell apart. An unobstructed, continuous descent
        /// must connect a reachable run-in to a chest with a way back. Track endpoints are averages
        /// of triangles, so follow floor height rather than interpolating through the flat parts.</summary>
        public bool CanChargeTo(Spyro2ScatterSurvey route, Primitives.Vector3f chest)
        {
            if (!Generation.SuperchargeRules.HostedMetalChestBreakable([this], chest)) return false;
            var start = RunIn();
            float dx = chest.X - start.X, dy = chest.Y - start.Y, z = start.Z;
            int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(dx * dx + dy * dy) / (Spyro2ScatterFloor.Cell / 2)));
            var floor = route.Floor;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                var pos = new Primitives.Vector3f(start.X + dx * t, start.Y + dy * t, z);
                if (floor.Under(pos, 16, 24) is not { } at || !route.Reached(at) ||
                    !floor.IsPlain(at) || !floor.IsLevel(at)) return false;
                z = floor.Point(at).Z;
                if (floor.WallNear(pos with { Z = z }, 24, 6, 80)) return false;
            }
            return Math.Abs(z - chest.Z) <= 12;
        }

        /// <summary>Where Spyro starts his charge: before the top, on the floor he comes from.</summary>
        public Primitives.Vector3f RunIn(float before = 160)
        {
            float dx = Foot.X - Top.X, dy = Foot.Y - Top.Y, l = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
            return new(Top.X - dx / l * before, Top.Y - dy / l * before, Top.Z);
        }
    }

    /// <summary>How far past a run's foot its metal chest stands.</summary>
    public const float ChestPastFoot = 180;

    /// <summary>The runs of supercharge ground among <paramref name="triangles"/> (each with at least two triangles and a
    /// drop of 40 units).</summary>
    public static List<Run> Runs(IReadOnlyList<Triangle> triangles)
    {
        int n = triangles.Count;
        var group = Enumerable.Range(0, n).ToArray();
        int Root(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; }
        (short X, short Y)[] Corners(Triangle t) => [(t.X0, t.Y0), (t.X1, t.Y1), (t.X2, t.Y2)];
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                if (Corners(triangles[i]).Any(a => Corners(triangles[j]).Any(b => Math.Abs(a.X - b.X) <= 3 && Math.Abs(a.Y - b.Y) <= 3))) group[Root(i)] = Root(j);
        List<Run> runs = [];
        foreach (var g in Enumerable.Range(0, n).GroupBy(Root))
        {
            // Corners with heights: a triangle's lowest corner at Low, its others as high as High (the stored triangles keep
            // only the span; their middle heights come from the faces' own slope).
            var pts = g.SelectMany(i => Corners(triangles[i]).Select(c => (c.X, c.Y, Z: 0f))).ToList();
            float high = g.Max(i => (float)triangles[i].High), low = g.Min(i => (float)triangles[i].Low);
            if (g.Count() < 2 || high - low < 40) continue;
            var tops = g.Where(i => triangles[i].High >= high - 4).SelectMany(i => Corners(triangles[i])).ToList();
            var feet = g.Where(i => triangles[i].Low <= low + 4).SelectMany(i => Corners(triangles[i])).ToList();
            var top = new Primitives.Vector3f((float)tops.Average(c => c.X), (float)tops.Average(c => c.Y), high);
            var foot = new Primitives.Vector3f((float)feet.Average(c => c.X), (float)feet.Average(c => c.Y), low);
            float dx = foot.X - top.X, dy = foot.Y - top.Y, l = MathF.Sqrt(dx * dx + dy * dy);
            if (l < 100) continue;
            // The run's far end along it (its lowest corner furthest down), then the chest a little past it.
            float along = pts.Max(c => ((c.X - top.X) * dx + (c.Y - top.Y) * dy) / l);
            var chest = new Primitives.Vector3f(top.X + dx / l * (along + ChestPastFoot), top.Y + dy / l * (along + ChestPastFoot), low);
            int heading = (int)MathF.Round(MathF.Atan2(-dy, -dx) / (2 * MathF.PI) * 256) & 0xFF;
            runs.Add(new(top, foot, chest, heading, g.Count()));
        }
        return runs;
    }

    /// <summary>The collision's triangles whose kind (0xC0 | index into <paramref name="kinds"/>) is supercharge ground.</summary>
    public static List<Triangle> Triangles(Spyro2Collision collision, IReadOnlyList<int> kindTypes)
    {
        List<Triangle> list = [];
        for (int i = 0; i < collision.Count; i++)
        {
            int b = collision.KindByte(i);
            if (b == Spyro2Collision.NoKind || (b & 0xC0) != 0xC0 || (b & 0x3F) >= kindTypes.Count || kindTypes[b & 0x3F] != KindType) continue;
            var (a, p, c, _) = collision.Triangle(i);
            static short S(float v) => (short)Math.Clamp(MathF.Round(v), short.MinValue, short.MaxValue);
            list.Add(new(S(a.X), S(a.Y), S(p.X), S(p.Y), S(c.X), S(c.Y), S(MathF.Min(a.Z, MathF.Min(p.Z, c.Z))), S(MathF.Max(a.Z, MathF.Max(p.Z, c.Z)))));
        }
        return list;
    }
}
