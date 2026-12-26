using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>One face before materials: corners (whole units; a floor's turn anticlockwise seen from above, a wall's
/// run top edge first so its texture stands upright), surface, light per corner (0-1), ground kind and what it is.</summary>
internal sealed record TerrainPiece(Vector3f[] Corners, SurfaceRole Role, double[] Light, AuthoredSurfaceKind? Kind, int Layer, bool Wall)
{
    public bool Collides { get; init; } = true;
    /// <summary>The piece of scenery the face belongs to ("tree 3", "rock 7"; <see cref="AuthoredSurface.Group"/>).</summary>
    public string? Group { get; init; }
    public bool TwoSided { get; init; }
    public bool FrontReversed { get; init; }
    /// <summary>A real place's face: how much farther the game takes it for when it paints, as its own level has it
    /// (<see cref="AuthoredSurface.Order"/>; null: <see cref="FaceOrder"/> says).</summary>
    public int? Order { get; init; }
    public bool Tower { get; init; }
    /// <summary>A face lifted from the look's level keeps that level's texture and its own colours, not a role's.</summary>
    public int? Texture { get; init; }
    public ColorRgba[]? Paint { get; init; }
    /// <summary>A face of a real place painted with the level's own texture for its role: <see cref="Paint"/> is how it is to look
    /// at each corner, whatever the texture's colour.</summary>
    public bool Drawn { get; init; }
    /// <summary>A face of a real place painted as the level's own ground or rock is, by this much lighter or darker at each corner
    /// (its own level's light and shadow).</summary>
    public double[]? Shadow { get; init; }
    /// <summary>A face of one of the games' pieces (<see cref="SceneryLibrary"/>): its picture in the library.</summary>
    public int? Scenery { get; init; }
    /// <summary>A face of a natural landform (a bank, a cliff, a hill's or a mound's side or top, a hollow's rim, a cave's
    /// rock, the land under floating islands): it takes the look's natural textures, never its stonework
    /// (<see cref="TextureNature"/>).</summary>
    public bool Natural { get; init; }
    /// <summary>A square of ground laid afterwards where something was open (<see cref="PlacePits"/>, <see cref="PlaceGaps"/>):
    /// it takes the colour of the ground it lies in.</summary>
    public bool Patch { get; init; }
    /// <summary>A boulder of the look's stone (<see cref="SceneryPalette"/>): it takes the colour of the rock round it.</summary>
    public bool Boulder { get; init; }
}

/// <summary>Turns a <see cref="TerrainPlan"/> into faces the way the game's own levels are built: one welded sheet of
/// four-cornered faces about 128 units across, whose lines follow the land's edges (the sheet's corners are moved onto
/// them, and a cell an edge crosses cornerwise is cut in two), with upright wall faces wherever floors of different
/// heights meet.</summary>
internal sealed partial class TerrainMesher
{
    private readonly TerrainPlan _plan;
    private readonly double _s;
    private int _nx, _ny;
    private double[] _x = [], _y = [];
    private bool[] _snapped = [];
    private readonly List<(int Layer, int[] V)> _faces = [];
    /// <summary>Per sheet corner: each layer's height there, after heights a step apart or less are made one.</summary>
    private Dictionary<int, double>[] _z = [];

    public const double BandHeight = 150, Weld = 14;
    /// <summary>How high above a lake's water a floor may be for Spyro to jump out onto it (measured: 24 is a sure jump
    /// out, a held jump reaches about 60 above the water).</summary>
    public const double SwimJumpOut = 24;
    public List<TerrainPiece> Pieces { get; } = [];
    /// <summary>The walls between two floors, one per edge of the sheet, with their faces (<see cref="WallDress"/>).</summary>
    internal List<WallColumn> Columns { get; } = [];
    internal TerrainPlan Plan => _plan;
    /// <summary>Floor faces by layer, for the reach check and the map: sheet corner numbers and the piece made of them.</summary>
    public List<(int Layer, int[] V, TerrainPiece Piece)> Floors { get; } = [];
    /// <summary>Zones holding a part of one of the game's levels (<see cref="TerrainZone.Cut"/>) whose ground was sewn to
    /// the cut's floor edge all round: the sheet has no floor or wall of its own there. A cut whose seam could not be
    /// made keeps the sheet's floor (and is left out of the level).</summary>
    public HashSet<int> Sewn { get; } = [];

    public TerrainMesher(TerrainPlan plan, double spacing) { _plan = plan; _s = spacing; }

    /// <summary>The sheet as the generator laid it before trodden paths were laid in the ground: its lines follow the
    /// paths as first planned (<see cref="TerrainPlan.KeepClear"/>, painted onto whole faces) and the open water lies in
    /// whole squares. The level's choices (how big it is built, which plan is taken, the start's landing floor) are made
    /// on this sheet, so a seed makes the same level as before; the level is then laid with its paths.</summary>
    public bool AsPlanned { get; init; }

    /// <summary>A square round Spyro's start (<see cref="KeepReach"/> each way) meshed as first planned even where the
    /// paths are laid: the game checks the floor round the start lies a little under him, and the heights the sheet
    /// samples there must stay those of the level as it was.</summary>
    public (double X, double Y)? Keep { get; init; }
    public const double KeepReach = 560;
    private bool[] _kept = [];

    private int At(int i, int j) => j * (_nx + 1) + i;

    public void Build(LevelRandom rnd)
    {
        var (x0, y0, x1, y1) = _plan.Bounds();
        // The sheet's lines where the level without its side branches has them (whole steps further out for the branches).
        var (bx0, by0, _, _) = _plan.Bounds(baseOnly: true);
        x0 = bx0 - Math.Ceiling(Math.Max(0, bx0 - x0) / _s) * _s; y0 = by0 - Math.Ceiling(Math.Max(0, by0 - y0) / _s) * _s;
        _nx = Math.Max(2, (int)Math.Ceiling((x1 - x0) / _s)); _ny = Math.Max(2, (int)Math.Ceiling((y1 - y0) / _s));
        int n = (_nx + 1) * (_ny + 1);
        _x = new double[n]; _y = new double[n]; _snapped = new bool[n];
        var warp = new TerrainNoise(rnd.Fork("warp"));
        for (int j = 0; j <= _ny; j++)
            for (int i = 0; i <= _nx; i++)
            {
                double x = x0 + i * _s, y = y0 + j * _s;
                // The sheet is not a ruled grid: its lines wander a little, as hand-made levels' do.
                _x[At(i, j)] = x + 0.2 * _s * warp.At(x / (5.5 * _s), y / (5.5 * _s));
                _y[At(i, j)] = y + 0.2 * _s * warp.At(x / (5.5 * _s) + 40, y / (5.5 * _s) + 40);
            }
        _kept = new bool[n];
        for (int k = 0; k < n; k++)
            _kept[k] = AsPlanned || Keep is { } c && Math.Abs(_x[k] - c.X) <= KeepReach && Math.Abs(_y[k] - c.Y) <= KeepReach;
        Snap();
        Cells();
        PlacePockets();
        Heights();
        Emit();
        Apron(x0, y0, x1, y1);
        MendScraps();
    }

    /// <summary>A path's faces in pieces of three or more: a face or two of a path's or a trodden path's surface joined to
    /// the rest of it by no whole edge (where a path's strip meets a small room's edge and the cliff beside it, where a
    /// trodden path ends at a step) take the ground round them. (Not for the tests that compare with levels made before:
    /// <see cref="TerrainPlan.TrailsOnOtherFloors"/>.)</summary>
    private void MendScraps()
    {
        if (TerrainPlan.TrailsOnOtherFloors) return;
        static (int, int, int) K(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        bool Floor(TerrainPiece p) => !p.Wall && p.Layer >= 0 && _plan.Zones[p.Layer].Kind is "room" or "path";
        var edges = new Dictionary<((int, int, int), (int, int, int)), List<int>>();
        for (int k = 0; k < Pieces.Count; k++)
        {
            if (!Floor(Pieces[k])) continue;
            var c = Pieces[k].Corners;
            for (int i = 0; i < c.Length; i++)
            {
                var (a, b) = (K(c[i]), K(c[(i + 1) % c.Length]));
                var e = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                if (!edges.TryGetValue(e, out var list)) edges[e] = list = [];
                list.Add(k);
            }
        }
        var piece = Enumerable.Range(0, Pieces.Count).ToArray();
        int Find(int x) { while (piece[x] != x) x = piece[x] = piece[piece[x]]; return x; }
        bool IsPath(int k) => Pieces[k].Role == _plan.RouteFloor && Floor(Pieces[k]);
        foreach (var list in edges.Values)
            for (int i = 1; i < list.Count; i++)
                if (IsPath(list[0]) && IsPath(list[i])) piece[Find(list[i])] = Find(list[0]);
        var size = new Dictionary<int, int>();
        for (int k = 0; k < Pieces.Count; k++) if (IsPath(k)) size[Find(k)] = size.GetValueOrDefault(Find(k)) + 1;
        var scraps = Enumerable.Range(0, Pieces.Count).Where(k => IsPath(k) && size[Find(k)] < 3).ToList();
        foreach (int k in scraps)
        {
            var c = Pieces[k].Corners;
            var round = new Dictionary<SurfaceRole, int>();
            for (int i = 0; i < c.Length; i++)
            {
                var (a, b) = (K(c[i]), K(c[(i + 1) % c.Length]));
                if (edges.TryGetValue(a.CompareTo(b) < 0 ? (a, b) : (b, a), out var list))
                    foreach (int g in list)
                        if (g != k && !IsPath(g)) round[Pieces[g].Role] = round.GetValueOrDefault(Pieces[g].Role) + 1;
            }
            var role = round.Count > 0 ? round.OrderByDescending(r => r.Value).ThenBy(r => r.Key).First().Key : _plan.Zones[Pieces[k].Layer].Kind == "path" ? SurfaceRole.Ground : _plan.Zones[Pieces[k].Layer].Floor;
            if (role != _plan.RouteFloor) Pieces[k] = Pieces[k] with { Role = role };
        }
    }

    /// <summary>Open water out to the horizon: big faces a little under the level's own water (which they pass under at
    /// its outer edge), from where that water ends. Spyro never reaches them. None lies under the land: there the
    /// hairline gaps the game leaves between finely cut and whole tiles near the camera (along a path's edge, say) would
    /// show water through the ground instead of the ground's colour (SceneDocument.SkyBelow); a square that would reach
    /// under it is cut into smaller ones and those the level's own water covers are left out.</summary>
    private void Apron(double x0, double y0, double x1, double y1)
    {
        if (_plan.Kind != EnclosureKind.Sea && !_plan.Coast) return;
        const double cell = ApronCell, far = ApronReach, least = 200;
        _sheet = (x0, y0, x1, y1);
        int nx = (int)Math.Ceiling((x1 - x0 + 2 * far) / cell), ny = (int)Math.Ceiling((y1 - y0 + 2 * far) / cell);
        float z = (float)Math.Round(_plan.SeaLevel) - 6;
        void Square(double ax, double ay, double size)
        {
            double bx = ax + size, by = ay + size;
            // A coast's open water lies on its sea side only.
            if (_plan.Coast && _plan.Seaward((ax + bx) / 2, (ay + by) / 2) < -size) return;
            // Wholly under the level's own water or land: not needed.
            bool covered = true;
            foreach (var (px, py) in new[] { (ax, ay), (bx, ay), (bx, by), (ax, by), ((ax + bx) / 2, (ay + by) / 2) })
                if (_plan.Land(px, py) > _plan.SeaWidth - (FarSea.On && SwumSea && size <= least ? 60 : 140)) covered = false;
            if (covered) return;
            if (size > least && size > OpenSize(ax, ay, bx, by))
            {
                double h = size / 2; Square(ax, ay, h); Square(ax + h, ay, h); Square(ax, ay + h, h); Square(ax + h, ay + h, h); return;
            }
            // Near enough the land (or a coast's banks) to reach under it: four smaller squares; the smallest only where
            // none of it is under the land. (As first planned: whole squares.)
            double Open(double px, double py) => _plan.Coast ? Math.Min(_plan.Land(px, py), _plan.Seaward(px, py)) : _plan.Land(px, py);
            if (!AsPlanned && Open((ax + bx) / 2, (ay + by) / 2) < 0.8 * size + 60)
            {
                double h = size / 2;
                if (size > least) { Square(ax, ay, h); Square(ax + h, ay, h); Square(ax, ay + h, h); Square(ax + h, ay + h, h); return; }
                if (Open(ax, ay) < 0 || Open(bx, ay) < 0 || Open(bx, by) < 0 || Open(ax, by) < 0) return;
            }
            Vector3f[] c = [new((float)Math.Round(ax), (float)Math.Round(ay), z), new((float)Math.Round(bx), (float)Math.Round(ay), z), new((float)Math.Round(bx), (float)Math.Round(by), z), new((float)Math.Round(ax), (float)Math.Round(by), z)];
            if (c.Any(p => p.X < 0 || p.Y < 0 || p.X > 16383 || p.Y > 16383)) return;
            _apron.Add((ax, ay, bx, by));
            Pieces.Add(new TerrainPiece(c, _plan.SeaDepth > 0 ? SurfaceRole.Water : _plan.LiquidRole, [0.2, 0.2, 0.2, 0.2], null, TerrainPlan.Sea, false) { Collides = false });
        }
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
                Square(x0 - far + i * cell, y0 - far + j * cell, cell);
    }

    private readonly List<(int A, int B)> _backs = [];

    /// <summary>The far side of a coast's hills where the sea goes round them (<see cref="ApronBehind"/>): from the land's outer edge down into
    /// the water. They had none: from the water beside them the level's inside was seen through the hill, over nothing.</summary>
    private void HillBacks()
    {
        if (!FarSea.On) return;
        const double near = 1000;
        var normals = new Dictionary<int, (double X, double Y)>();
        var kept = _backs.Where(e => _plan.Seaward((_x[e.A] + _x[e.B]) / 2, (_y[e.A] + _y[e.B]) / 2) > -near
            && Math.Max(Point(e.A, TerrainPlan.Enclosure).Z, Point(e.B, TerrainPlan.Enclosure).Z) > _plan.SeaLevel + 8).ToList();
        foreach (var (a, b) in kept)
        {
            double dx = _x[b] - _x[a], dy = _y[b] - _y[a], length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            foreach (int k in new[] { a, b }) { var n = normals.GetValueOrDefault(k); normals[k] = (n.X + dy / length, n.Y - dx / length); }
        }
        Vector3f Foot(int k)
        {
            var top = Point(k, TerrainPlan.Enclosure); var n = normals[k]; double drop = Math.Max(0, top.Z - _plan.SeaLevel);
            double shift = Math.Min(0.5 * drop, 160) / Math.Max(1, Math.Sqrt(n.X * n.X + n.Y * n.Y));
            return new((float)Math.Clamp(Math.Round(top.X + n.X * shift), 0, 16383), (float)Math.Clamp(Math.Round(top.Y + n.Y * shift), 0, 16383), (float)Math.Round(_plan.SeaLevel - 12));
        }
        foreach (var (a, b) in kept)
            if (Clean([Point(b, TerrainPlan.Enclosure), Point(a, TerrainPlan.Enclosure), Foot(a), Foot(b)], SurfaceRole.Cliff, [0.45, 0.45, 0.25, 0.25], null, TerrainPlan.Enclosure, true) is { } back)
                Pieces.Add(back with { Natural = true, Collides = false });
        _backs.Clear();
    }

    private const double ApronCell = 800, ApronReach = 2400;

    /// <summary>Whether Spyro may swim at the sea's end: in deep water, and in Spyro 2 and Year of the Dragon on any that does not hurt.</summary>
    private bool SwumSea => _plan.SeaDepth > 0 || _plan.LiquidRole == SurfaceRole.Water && _plan.LiquidKind == AuthoredSurfaceKind.Water;

    /// <summary>How big a face of the open water may be there: 200 where the camera of a swimmer at the end of the level's own water hangs over
    /// it, 400 a little further out, else whole. (The games leave out a face with a corner beside or behind the camera: the
    /// water in front of a swimmer was gone, and the sky's lower end seen in its place.)</summary>
    private double OpenSize(double x0, double y0, double x1, double y1)
    {
        if (!FarSea.On || AsPlanned || !SwumSea) return ApronCell;
        double nearest = double.MaxValue;
        for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 4; j++)
            {
                double x = x0 + i * (x1 - x0) / 4, y = y0 + j * (y1 - y0) / 4, off = _plan.Land(x, y) - _plan.SeaWidth;
                nearest = Math.Min(nearest, _plan.Coast ? Math.Max(off, -_plan.Seaward(x, y)) : off); // (a coast's own water is on its sea side only)
            }
        return nearest < 150 ? 200 : nearest < 500 ? 400 : ApronCell;
    }
    private (double X0, double Y0, double X1, double Y1) _sheet;
    private readonly List<(double X0, double Y0, double X1, double Y1)> _apron = [];

    /// <summary>The open water where <see cref="Apron"/> leaves it out though Spyro sees there (<see cref="FarSea"/>; made once, for the
    /// level that is kept): behind a coast's line, round the ends of its land, where it stopped in steps, and up to the edge of the
    /// space a level may take. As there: none under the land, squares cut smaller beside it; a coast's own hills hide what is
    /// further behind.</summary>
    private void ApronBehind()
    {
        if (!FarSea.On || _plan.Kind != EnclosureKind.Sea && !_plan.Coast || _apron.Count == 0) return;
        const double small = 200, least = 100, behind = 1800, limit = 16383, step = 25;
        const int side = 656; // (the whole space, 25 to a cell)
        byte[] at = new byte[side * side]; // 1: land or a thing touches it, 2: its middle lies under a face, 4: open water laid before, 8: the land's outer hills touch it
        void Mark(double x, double y, byte what)
        {
            int i = (int)(x / step), j = (int)(y / step);
            if (i >= 0 && j >= 0 && i < side && j < side) at[j * side + i] |= what;
        }
        foreach (var p in Pieces)
        {
            if (p.Layer == TerrainPlan.Sea && !p.Collides || p.Layer is TerrainPlan.Bed or TerrainPlan.SeaRim) continue;
            byte what = p.Layer == TerrainPlan.Sea ? (byte)0 : p.Layer == TerrainPlan.Enclosure ? (byte)8 : (byte)1; var c = p.Corners;
            for (int k = 1; k + 1 < c.Length; k++)
            {
                var (u, v, w) = (c[0], c[k], c[k + 1]);
                static double Side(Vector3f a, Vector3f b, double x, double y) => (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
                for (int j = Math.Max(0, (int)(Math.Min(u.Y, Math.Min(v.Y, w.Y)) / step)); j < side && j * step <= Math.Max(u.Y, Math.Max(v.Y, w.Y)); j++)
                    for (int i = Math.Max(0, (int)(Math.Min(u.X, Math.Min(v.X, w.X)) / step)); i < side && i * step <= Math.Max(u.X, Math.Max(v.X, w.X)); i++)
                    {
                        double x = (i + 0.5) * step, y = (j + 0.5) * step, a = Side(u, v, x, y), b = Side(v, w, x, y), d = Side(w, u, x, y);
                        if (a >= 0 && b >= 0 && d >= 0 || a <= 0 && b <= 0 && d <= 0) at[j * side + i] |= 2;
                    }
                if (what == 0) continue;
                static double Reach(Vector3f a, Vector3f b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
                int n = 1 + (int)(Math.Max(Reach(u, v), Math.Max(Reach(v, w), Reach(u, w))) / (step / 2));
                for (int i = 0; i <= n; i++)
                    for (int j = 0; i + j <= n; j++)
                    {
                        double s = (double)i / n, t = (double)j / n;
                        Mark(u.X + s * (v.X - u.X) + t * (w.X - u.X), u.Y + s * (v.Y - u.Y) + t * (w.Y - u.Y), what);
                    }
            }
        }
        // (A cell is a square's when its middle is.)
        static (int From, int To) Span(double from, double to) => ((int)Math.Ceiling(from / step - 0.5), (int)Math.Ceiling(to / step - 0.5));
        foreach (var (x0, y0, x1, y1) in _apron)
        {
            var (i0, i1) = Span(x0, x1); var (j0, j1) = Span(y0, y1);
            for (int j = j0; j < j1; j++) for (int i = i0; i < i1; i++) at[j * side + i] |= 4;
        }
        float z = (float)Math.Round(_plan.SeaLevel) - 6; var role = _plan.SeaDepth > 0 ? SurfaceRole.Water : _plan.LiquidRole;
        var laid = new List<(double X0, double Y0, double X1, double Y1)>();
        void Square(double ax, double ay, double size)
        {
            double x0 = Math.Clamp(ax, 0, limit), y0 = Math.Clamp(ay, 0, limit), x1 = Math.Clamp(ax + size, 0, limit), y1 = Math.Clamp(ay + size, 0, limit);
            if (x1 - x0 < 40 || y1 - y0 < 40 || _plan.Coast && _plan.Seaward((x0 + x1) / 2, (y0 + y1) / 2) < -behind) return;
            int all = 0, covered = 0, blocked = 0, hills = 0;
            var (i0, i1) = Span(x0, x1); var (j0, j1) = Span(y0, y1);
            for (int j = j0; j < j1; j++)
                for (int i = i0; i < i1; i++)
                {
                    byte a = at[j * side + i]; all++;
                    if ((a & 6) != 0) covered++; if ((a & 5) != 0) blocked++; if ((a & 8) != 0) hills++;
                }
            if (covered == all) return;
            if (size > small && size > OpenSize(x0, y0, x1, y1))
            {
                double h = size / 2; Square(ax, ay, h); Square(ax + h, ay, h); Square(ax, ay + h, h); Square(ax + h, ay + h, h); return;
            }
            // (Small ones reach a little under the hills at the land's edge, which no one walks on.)
            if (blocked > 0 || hills > 0 && size > small)
            {
                double h = size / 2;
                if (size > least) { Square(ax, ay, h); Square(ax + h, ay, h); Square(ax, ay + h, h); Square(ax + h, ay + h, h); }
                return;
            }
            laid.Add((Math.Round(x0), Math.Round(y0), Math.Round(x1), Math.Round(y1)));
        }
        int nx = (int)Math.Ceiling((_sheet.X1 - _sheet.X0 + 2 * ApronReach) / ApronCell), ny = (int)Math.Ceiling((_sheet.Y1 - _sheet.Y0 + 2 * ApronReach) / ApronCell);
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
                Square(_sheet.X0 - ApronReach + i * ApronCell, _sheet.Y0 - ApronReach + j * ApronCell, ApronCell);
        // Small squares side by side are one face (up to four times as long as wide): fewer to draw.
        for (bool across = true, any = true; any || !across; across = !across)
        {
            if (across) any = false;
            for (int k = 0; k < laid.Count; k++)
                for (int m = 0; m < laid.Count; m++)
                {
                    var (a, b) = (laid[k], laid[m]);
                    if (k == m || (across ? a.X1 != b.X0 || a.Y0 != b.Y0 || a.Y1 != b.Y1 : a.Y1 != b.Y0 || a.X0 != b.X0 || a.X1 != b.X1)) continue;
                    double w = b.X1 - a.X0, h = b.Y1 - a.Y0;
                    if (Math.Max(w, h) > OpenSize(a.X0, a.Y0, b.X1, b.Y1) || Math.Max(w, h) > 4 * Math.Min(w, h)) continue;
                    laid[k] = (a.X0, a.Y0, b.X1, b.Y1); laid.RemoveAt(m); any = true; if (m < k) k--; m = -1;
                }
        }
        foreach (var (x0, y0, x1, y1) in laid)
            Pieces.Add(new TerrainPiece([new((float)x0, (float)y0, z), new((float)x1, (float)y0, z), new((float)x1, (float)y1, z), new((float)x0, (float)y1, z)], role, [0.2, 0.2, 0.2, 0.2], null, TerrainPlan.Sea, false) { Collides = false });
    }

    /// <summary>Moves sheet corners onto the plan's lines: of the two ends of every sheet line a plan line crosses, the
    /// nearer one.</summary>
    private void Snap()
    {
        int n = _x.Length;
        var cost = new double[n]; var curve = new int[n];
        Array.Fill(cost, double.MaxValue); Array.Fill(curve, -1);
        var curves = _plan.Curves().ToList();
        var values = new double[n];
        for (int c = 0; c < curves.Count; c++)
        {
            var (field, weight, set) = curves[c];
            // The paths as laid where the sheet is laid with them, as first planned where it is kept as planned.
            if (set == TerrainPlan.CurveSet.AsLaid && AsPlanned) continue;
            for (int k = 0; k < n; k++) values[k] = field(_x[k], _y[k]);
            void Edge(int a, int b)
            {
                if (set == TerrainPlan.CurveSet.AsLaid && (_kept[a] || _kept[b]) || set == TerrainPlan.CurveSet.AsPlanned && !(_kept[a] && _kept[b])) return;
                double fa = values[a], fb = values[b];
                if (fa == 0 || fb == 0 || fa < 0 == fb < 0) return;
                double t = fa / (fa - fb);
                int near = t < 0.5 ? a : b;
                double w = Math.Min(t, 1 - t) * weight;
                if (w < cost[near]) { cost[near] = w; curve[near] = c; }
            }
            for (int j = 0; j <= _ny; j++)
                for (int i = 0; i <= _nx; i++)
                {
                    if (i < _nx) Edge(At(i, j), At(i + 1, j));
                    if (j < _ny) Edge(At(i, j), At(i, j + 1));
                }
        }
        var ox = (double[])_x.Clone(); var oy = (double[])_y.Clone();
        for (int k = 0; k < n; k++)
        {
            if (curve[k] < 0) continue;
            var field = curves[curve[k]].Field;
            double x = _x[k], y = _y[k];
            bool ok = true;
            for (int step = 0; step < 4; step++)
            {
                double f = field(x, y);
                if (Math.Abs(f) < 0.5) break;
                double gx = (field(x + 3, y) - field(x - 3, y)) / 6, gy = (field(x, y + 3) - field(x, y - 3)) / 6, g2 = gx * gx + gy * gy;
                if (g2 < 1e-6) { ok = false; break; }
                x -= f * gx / g2; y -= f * gy / g2;
            }
            double moved = Math.Sqrt((x - ox[k]) * (x - ox[k]) + (y - oy[k]) * (y - oy[k]));
            if (!ok || moved > 0.62 * _s) continue;
            _x[k] = x; _y[k] = y; _snapped[k] = true;
        }
        // Two moved corners that ended up almost on top of each other: the one that moved further goes back.
        for (int pass = 0; pass < 2; pass++)
            for (int j = 0; j <= _ny; j++)
                for (int i = 0; i <= _nx; i++)
                {
                    void Apart(int a, int b)
                    {
                        double dx = _x[a] - _x[b], dy = _y[a] - _y[b];
                        if (dx * dx + dy * dy >= 0.3 * _s * 0.3 * _s) return;
                        int back = !_snapped[a] ? b : !_snapped[b] ? a : cost[a] > cost[b] ? a : b;
                        if (!_snapped[back]) return;
                        _x[back] = ox[back]; _y[back] = oy[back]; _snapped[back] = false;
                    }
                    if (i < _nx) Apart(At(i, j), At(i + 1, j));
                    if (j < _ny) Apart(At(i, j), At(i, j + 1));
                    if (i < _nx && j < _ny) { Apart(At(i, j), At(i + 1, j + 1)); Apart(At(i + 1, j), At(i, j + 1)); }
                }
    }

    /// <summary>Cells of nothing that the level's own water surrounds (the middle of a ring of islands): water too.</summary>
    private bool[]? _lake;

    private void Lakes()
    {
        if (_plan.Kind != EnclosureKind.Sea) return;
        var open = new bool[_nx * _ny]; var nothing = new bool[_nx * _ny];
        for (int j = 0; j < _ny; j++)
            for (int i = 0; i < _nx; i++)
            {
                int a = At(i, j), c = At(i + 1, j + 1);
                nothing[j * _nx + i] = _plan.Classify((_x[a] + _x[c]) / 2, (_y[a] + _y[c]) / 2) == TerrainPlan.None;
            }
        var queue = new Queue<int>();
        void Visit(int i, int j) { if (i < 0 || j < 0 || i >= _nx || j >= _ny) return; int k = j * _nx + i; if (!nothing[k] || open[k]) return; open[k] = true; queue.Enqueue(k); }
        for (int i = 0; i < _nx; i++) { Visit(i, 0); Visit(i, _ny - 1); }
        for (int j = 0; j < _ny; j++) { Visit(0, j); Visit(_nx - 1, j); }
        while (queue.Count > 0) { int k = queue.Dequeue(), i = k % _nx, j = k / _nx; Visit(i + 1, j); Visit(i - 1, j); Visit(i, j + 1); Visit(i, j - 1); }
        _lake = new bool[_nx * _ny];
        for (int k = 0; k < _lake.Length; k++) _lake[k] = nothing[k] && !open[k];
    }

    private int _cell;
    private bool _laidCell;

    private int ClassifyTriangle(int a, int b, int c)
    {
        double x = (_x[a] + _x[b] + _x[c]) / 3, y = (_y[a] + _y[b] + _y[c]) / 3;
        int layer = _plan.Classify(x, y);
        layer = layer == TerrainPlan.None && _lake != null && _lake[_cell] ? TerrainPlan.Sea : layer;
        // A trodden path's edge is a line of the sheet too: a cell it crosses cornerwise is cut along it (the halves are
        // told apart here by an odd number; the layer is the number halved), but not where the sheet is kept as planned.
        return 2 * layer + (_laidCell && _plan.Worn(layer, x, y) != null ? 1 : 0);
    }

    private double Cross(int a, int b, int c) => (_x[b] - _x[a]) * (_y[c] - _y[a]) - (_y[b] - _y[a]) * (_x[c] - _x[a]);

    /// <summary>Every cell of the sheet becomes a four-cornered face of the layer it lies in, or two triangles where a
    /// line of the plan crosses it cornerwise.</summary>
    private void Cells()
    {
        _voids = _plan.Zones.Any(z => z.Place != null) ? [] : null;
        Lakes();
        for (int j = 0; j < _ny; j++)
            for (int i = 0; i < _nx; i++)
            {
                _cell = j * _nx + i;
                int a = At(i, j), b = At(i + 1, j), c = At(i + 1, j + 1), d = At(i, j + 1);
                _laidCell = !_kept[a] && !_kept[b] && !_kept[c] && !_kept[d];
                int abc = ClassifyTriangle(a, b, c), acd = ClassifyTriangle(a, c, d), abd = ClassifyTriangle(a, b, d), bcd = ClassifyTriangle(b, c, d);
                bool convex = Cross(a, b, c) > 1 && Cross(b, c, d) > 1 && Cross(c, d, a) > 1 && Cross(d, a, b) > 1;
                if (abc == acd && abd == bcd && abc == abd && convex)
                {
                    if (abc >> 1 != TerrainPlan.None) _faces.Add((abc >> 1, [a, b, c, d]));
                    else _voids?.Add([a, b, c, d]);
                    continue;
                }
                bool splitAc = abc != acd, splitBd = abd != bcd;
                bool useAc;
                if (!convex) useAc = Cross(a, b, c) > 1 && Cross(a, c, d) > 1;
                else if (splitAc != splitBd) useAc = splitAc;
                else useAc = _snapped[a] && _snapped[c] || !(_snapped[b] && _snapped[d]);
                if (useAc) { Triangle(abc, a, b, c); Triangle(acd, a, c, d); }
                else { Triangle(abd, a, b, d); Triangle(bcd, b, c, d); }
            }
        Courts();
    }

    /// <summary>Round a doorway's platform (<see cref="DoorCourt"/>) the sheet stops close by its edge, nearer than a cell is wide:
    /// every floor face that reaches in over the edge goes with the platform's own (the seam fills what is left), as do those round
    /// a corner where the sheet would touch it twice.</summary>
    private void Courts()
    {
        foreach (var zone in _plan.Zones)
        {
            if (zone.Cut is not { Court: not null } cut) continue;
            // (A pool's or a bridge's end that comes that near gives way too.)
            bool Room(int layer) => layer >= 0 && _plan.Zones[layer] is { Kind: "room" or "pond" or "bridge", Cut: null, Place: null };
            double reach = zone.Radius + 2 * _s;
            var near = Enumerable.Range(0, _faces.Count).Where(f => _faces[f].V.Any(v => Math.Abs(_x[v] - cut.X) < reach && Math.Abs(_y[v] - cut.Y) < reach)).ToList();
            foreach (int f in near)
            {
                var (layer, v) = _faces[f];
                if (!Room(layer)) continue;
                bool over = false;
                for (int k = 0; k < v.Length && !over; k++)
                {
                    int n = v[(k + 1) % v.Length];
                    for (int q = 0; q < 8 && !over; q++)
                        over = cut.Sdf(_x[v[k]] + (_x[n] - _x[v[k]]) * q / 8, _y[v[k]] + (_y[n] - _y[v[k]]) * q / 8) < CourtGap;
                }
                if (over) _faces[f] = (zone.Id, v);
            }
            for (int pass = 0; pass < 4; pass++)
            {
                // (An outline that comes twice to a corner is no one loop.)
                Dictionary<(int, int), int> sides = [];
                foreach (int f in near)
                    if (_faces[f].Layer == zone.Id)
                        for (int k = 0; k < _faces[f].V.Length; k++)
                        {
                            var (a, b) = (_faces[f].V[k], _faces[f].V[(k + 1) % _faces[f].V.Length]);
                            sides[(Math.Min(a, b), Math.Max(a, b))] = sides.GetValueOrDefault((Math.Min(a, b), Math.Max(a, b))) + 1;
                        }
                var twice = sides.Where(e => e.Value == 1).SelectMany(e => new[] { e.Key.Item1, e.Key.Item2 }).GroupBy(v => v).Where(g => g.Count() > 2).Select(g => g.Key).ToHashSet();
                if (twice.Count == 0) break;
                foreach (int f in near) if (Room(_faces[f].Layer) && _faces[f].V.Any(twice.Contains)) _faces[f] = (zone.Id, _faces[f].V);
            }
        }
    }

    /// <summary>The room a doorway's platform stands in (the ground sewn round it is that room's floor, as high as it, with the
    /// room's walls at its edge and its roof over it); any other layer itself.</summary>
    private int Ground(int layer)
    {
        if (layer < 0 || _plan.Zones[layer].Cut?.Court == null) return layer;
        if (!_groundOf.TryGetValue(layer, out int room)) _groundOf[layer] = room = _plan.Zones.FirstOrDefault(z => z.Kind == "room" && z.Cut == null && z.Area == _plan.Zones[layer].Area)?.Id ?? layer;
        return room;
    }
    private readonly Dictionary<int, int> _groundOf = [];
    private bool Court(int layer) => layer >= 0 && _plan.Zones[layer].Cut?.Court != null;

    /// <summary>How far from a doorway's platform the ground's sheet stops at least.</summary>
    private const double CourtGap = 14;

    private void Triangle(int key, int a, int b, int c)
    {
        int layer = key >> 1;
        if (Cross(a, b, c) <= 1) return;
        if (layer != TerrainPlan.None) _faces.Add((layer, [a, b, c])); else _voids?.Add([a, b, c]);
    }

    /// <summary>Each layer's height at each corner it uses; where two layers at a corner are within a small step of each
    /// other they take one height, so floors that are meant to meet do (Spyro cannot walk up the smallest step).</summary>
    private void Heights()
    {
        _z = new Dictionary<int, double>[_x.Length];
        foreach (var (layer, v) in _faces)
            foreach (int k in v)
            {
                var at = _z[k] ??= [];
                if (!at.ContainsKey(layer)) at[layer] = _plan.Height(Ground(layer), _x[k], _y[k]);
            }
        foreach (var at in _z)
        {
            if (at == null || at.Count < 2) continue;
            var order = at.OrderBy(p => p.Value).ThenBy(p => p.Key).ToList();
            int from = 0;
            for (int k = 1; k <= order.Count; k++)
            {
                if (k < order.Count && order[k].Value - order[k - 1].Value <= Weld) continue;
                if (k - from > 1)
                {
                    // Water keeps its level; otherwise the middle.
                    var group = order.GetRange(from, k - from);
                    var liquid = group.Where(p => _plan.KindOf(p.Key) is { } kind && kind != AuthoredSurfaceKind.Supercharge).ToList();
                    double z = liquid.Count > 0 ? liquid[0].Value : group.Average(p => p.Value);
                    foreach (var p in group) at[p.Key] = z;
                }
                from = k;
            }
        }
    }

    private Vector3f Point(int k, double z) => new((float)Math.Round(_x[k]), (float)Math.Round(_y[k]), (float)Math.Round(z));
    private Vector3f Point(int k, int layer) => Point(k, _z[k][layer]);

    private void Emit()
    {
        // Floors.
        var edges = new Dictionary<(int, int), List<(int Face, int A, int B)>>();
        for (int f = 0; f < _faces.Count; f++)
        {
            var v = _faces[f].V;
            for (int k = 0; k < v.Length; k++)
            {
                int a = v[k], b = v[(k + 1) % v.Length];
                var key = a < b ? (a, b) : (b, a);
                if (!edges.TryGetValue(key, out var list)) edges[key] = list = [];
                list.Add((f, a, b));
            }
        }
        Seams(edges);
        var roles = Roles(edges);
        // (Each sheet face's floor piece, by its place in Pieces: where two floors cross along an edge, a corner is put in
        // their faces there too, since 2026-11-30.)
        var pieceOf = new Dictionary<int, int>();
        var crossings = new Dictionary<(int, int), Vector3f>();
        for (int f = 0; f < _faces.Count; f++)
        {
            var (layer, v) = _faces[f];
            var corners = v.Select(k => Point(k, layer)).ToArray();
            var role = roles[f];
            var light = v.Select(k => _plan.Light(layer, _x[k], _y[k])).ToArray();
            var piece = Clean(corners, role, light, _plan.KindOf(layer), layer, false);
            if (piece == null) continue;
            if (_plan.NaturalFloor(layer) && (TextureNature.IsNaturalJob(role) || layer >= 0 && _plan.Zones[layer].Natural)) piece = piece with { Natural = true };
            // A lake to swim in: its water is seen from under it too, and under it lies its bed.
            if (layer >= 0 && _plan.Zones[layer].IsLake)
            {
                piece = piece with { TwoSided = true };
                if (LakeBed(layer, v) is { } bed) Pieces.Add(bed);
            }
            // Keep the old near-shore face budget while comparing plans. Save the
            // exact outer bed corners for the selected mesh, including their depth noise.
            if (layer == TerrainPlan.Sea && _plan.SeaDepth > 0)
            {
                piece = piece with { TwoSided = true };
                var bedCorners = v.Select(k => Point(k, _plan.SeaBedAt(_x[k], _y[k]))).ToArray();
                if (v.Any(k => _plan.Land(_x[k], _y[k]) < _plan.SeaShelfReach))
                {
                    if (Bed(bedCorners, _plan.SeaLevel, _plan.SeaDepth, SurfaceRole.Sand) is { } bed) Pieces.Add(bed);
                }
                else _deepWater.Add(bedCorners);
            }
            // Under a sewn cut: the game's own floor is there; kept only for the way-through check.
            if (Sewn.Contains(layer) && !Court(layer)) { Floors.Add((layer, v, piece)); continue; }
            bool sewn = Sewn.Contains(layer);
            if (!sewn) pieceOf[f] = Pieces.Count;
            if (!sewn) Pieces.Add(piece);
            Floors.Add((layer, v, piece));
            // A rock roof over it: the same face turned over, higher up.
            if (Roofed(f))
            {
                var up = v.Reverse().Select(k => Point(k, _z[k][layer] + _plan.RoofAt(Ground(layer), _x[k], _y[k]))).ToArray();
                var dark = v.Reverse().Select(k => Math.Clamp(0.12 + 0.3 * _plan.Light(Ground(layer), _x[k], _y[k]), 0, 1)).ToArray();
                if (Clean(up, SurfaceRole.Ceiling, dark, null, layer, false) is { } roof) Pieces.Add(roof with { Natural = true });
            }
            // A bridge in the sky is seen from below too.
            if (_plan.Kind == EnclosureKind.Sky && layer >= 0 && _plan.Zones[layer].Kind == "bridge")
            {
                var under = v.Reverse().Select(k => Point(k, _z[k][layer] - 44)).ToArray();
                if (Clean(under, SurfaceRole.Wood, [.. v.Select(_ => 0.25)], null, layer, false) is { } below) Pieces.Add(below with { Collides = false });
            }
        }
        // Walls, where two layers meet at different heights; in the order of the sheet, so the level is the same every time.
        foreach (var (key, list) in edges.OrderBy(e => e.Key.Item1).ThenBy(e => e.Key.Item2))
        {
            if (list.Count == 1 && _plan.Kind == EnclosureKind.Sky) { Underside(list[0].Face, list[0].A, list[0].B); continue; }
            if (list.Count == 1 && _plan.SeaDepth > 0 && _faces[list[0].Face].Layer == TerrainPlan.Sea) { Barrier(list[0].A, list[0].B); continue; }
            if (list.Count == 1 && _plan.Coast && _faces[list[0].Face].Layer == TerrainPlan.Enclosure) _backs.Add((list[0].A, list[0].B));
            if (list.Count != 2) continue;
            var (f1, a1, b1) = list[0]; var (f2, _, _) = list[1];
            int l1 = _faces[f1].Layer, l2 = _faces[f2].Layer;
            if (Sewn.Contains(l1) && !Court(l1) || Sewn.Contains(l2) && !Court(l2)) continue;
            if (Roofed(f1) != Roofed(f2) && l1 != TerrainPlan.Enclosure && l2 != TerrainPlan.Enclosure) Fascia(Roofed(f1) ? f1 : f2, Roofed(f1) ? f2 : f1, a1, b1, Roofed(f1));
            if (l1 == l2) continue;
            // Along face 1's own direction a -> b.
            double za1 = _z[a1][l1], zb1 = _z[b1][l1], za2 = _z[a1][l2], zb2 = _z[b1][l2];
            (l1, l2) = (Ground(l1), Ground(l2));
            if (za1 == za2 && zb1 == zb2) continue;
            if ((za1 - za2) * (zb1 - zb2) < 0)
            {
                // The two floors cross along this line: a wall each side of the crossing.
                double t = (za1 - za2) / ((za1 - za2) - (zb1 - zb2));
                double mx = _x[a1] + (_x[b1] - _x[a1]) * t, my = _y[a1] + (_y[b1] - _y[a1]) * t, mz = za1 + (zb1 - za1) * t;
                var mid = new Vector3f((float)Math.Round(mx), (float)Math.Round(my), (float)Math.Round(mz));
                crossings[key] = mid;
                if (za1 < za2) { WallPart(l1, l2, Point(a1, za1), mid, Point(a1, za2), mid); WallPart(l2, l1, mid, Point(b1, zb2), mid, Point(b1, zb1), reverse: true); }
                else { WallPart(l2, l1, Point(a1, za2), mid, Point(a1, za1), mid, reverse: true); WallPart(l1, l2, mid, Point(b1, zb1), mid, Point(b1, zb2)); }
                continue;
            }
            bool firstLower = za1 + zb1 < za2 + zb2;
            if (firstLower) WallPart(l1, l2, Point(a1, za1), Point(b1, zb1), Point(a1, za2), Point(b1, zb2));
            else WallPart(l2, l1, Point(a1, za2), Point(b1, zb2), Point(a1, za1), Point(b1, zb1), reverse: true);
        }
        if (LevelFeel.On) CornerAtCrossings(edges, pieceOf, crossings);
    }

    /// <summary>Where two floors cross along a sheet edge, the walls between them meet at the crossing: that corner is put
    /// in both floors' faces along the edge too (each face cut into triangles round it), so no wall corner lies inside a
    /// floor face's edge, where the game's drawing leaves a hairline crack (since 2026-11-30, <see cref="LevelFeel"/>:
    /// lower land between parts crosses the paths' ramps more often).</summary>
    private void CornerAtCrossings(Dictionary<(int, int), List<(int Face, int A, int B)>> edges, Dictionary<int, int> pieceOf, Dictionary<(int, int), Vector3f> crossings)
    {
        var extra = new Dictionary<int, List<Vector3f>>();
        foreach (var (key, mid) in crossings.OrderBy(c => c.Key.Item1).ThenBy(c => c.Key.Item2))
            foreach (var (f, _, _) in edges[key])
                if (pieceOf.TryGetValue(f, out int at)) { if (!extra.TryGetValue(at, out var l)) extra[at] = l = []; l.Add(mid); }
        var added = new List<TerrainPiece>();
        foreach (var (at, mids) in extra.OrderBy(e => e.Key))
        {
            var p = Pieces[at];
            var poly = new List<(Vector3f V, double L)>();
            int n = p.Corners.Length;
            for (int k = 0; k < n; k++)
            {
                var (a, b) = (p.Corners[k], p.Corners[(k + 1) % n]);
                poly.Add((a, p.Light[k]));
                double lx = b.X - a.X, ly = b.Y - a.Y, lz = b.Z - a.Z, l2 = lx * lx + ly * ly + lz * lz;
                if (l2 < 4) continue;
                foreach (var m in mids)
                {
                    double t = ((m.X - a.X) * lx + (m.Y - a.Y) * ly + (m.Z - a.Z) * lz) / l2;
                    if (t <= 0.02 || t >= 0.98) continue;
                    double qx = a.X + lx * t - m.X, qy = a.Y + ly * t - m.Y, qz = a.Z + lz * t - m.Z;
                    if (qx * qx + qy * qy + qz * qz < 2.25) { poly.Add((m, p.Light[k] + (p.Light[(k + 1) % n] - p.Light[k]) * t)); break; }
                }
            }
            if (poly.Count == n) continue;
            // A fan from the first corner put in (none of the triangles is flat: no two put-in corners share an edge).
            int s = poly.FindIndex(q => !p.Corners.Contains(q.V));
            var tris = new List<TerrainPiece>();
            for (int k = 1; k + 1 < poly.Count; k++)
            {
                var (b, c) = (poly[(s + k) % poly.Count], poly[(s + k + 1) % poly.Count]);
                tris.Add(p with { Corners = [poly[s].V, b.V, c.V], Light = [poly[s].L, b.L, c.L] });
            }
            Pieces[at] = tris[0];
            added.AddRange(tris.Skip(1));
        }
        Pieces.AddRange(added);
    }

    /// <summary>Each sheet face's surface. A face a trodden path wears on its own, with no face of the path beside it (a
    /// corner of the path's end caught by one face), keeps the floor's surface: a path is laid in one piece.</summary>
    private SurfaceRole[] Roles(Dictionary<(int, int), List<(int Face, int A, int B)>> edges)
    {
        var roles = new SurfaceRole[_faces.Count];
        var worn = new bool[_faces.Count];
        for (int f = 0; f < _faces.Count; f++)
        {
            var (layer, v) = _faces[f];
            double cx = v.Average(k => _x[k]), cy = v.Average(k => _y[k]);
            roles[f] = _plan.Role(layer, cx, cy, Up([.. v.Select(k => Point(k, layer))]));
            worn[f] = layer >= 0 && roles[f] != _plan.Zones[layer].Floor && _plan.Worn(layer, cx, cy) == roles[f];
        }
        for (int f = 0; f < _faces.Count; f++)
        {
            if (!worn[f]) continue;
            var v = _faces[f].V;
            bool joined = false;
            for (int k = 0; k < v.Length && !joined; k++)
            {
                int a = v[k], b = v[(k + 1) % v.Length];
                foreach (var (g, _, _) in edges[a < b ? (a, b) : (b, a)])
                    if (g != f && roles[g] == roles[f]) { joined = true; break; }
            }
            if (!joined) roles[f] = _plan.Zones[_faces[f].Layer].Floor;
        }
        return roles;
    }

    /// <summary>The ground under a face of a lake's water (<see cref="TerrainPlan.BedAt"/>).</summary>
    private TerrainPiece? LakeBed(int layer, int[] v)
    {
        var lake = _plan.Zones[layer];
        var ground = _plan.Coast || _plan.Kind == EnclosureKind.Sea ? SurfaceRole.Sand : SurfaceRole.Dirt;
        return Bed([.. v.Select(k => Point(k, _plan.BedAt(layer, _x[k], _y[k])))], lake.Z, lake.Depth, ground);
    }

    private static TerrainPiece? Bed(Vector3f[] corners, double water, double depth, SurfaceRole role)
    {
        // Keep the substrate continuous across the shelf and the drop. Corner lighting follows the depth on both sides.
        var light = corners.Select(c => Math.Clamp(0.62 - 0.45 * (water - c.Z) / depth, 0.12, 0.62)).ToArray();
        var bed = Clean(corners, role, light, null, TerrainPlan.Bed, false);
        if (bed != null && FarSea.On) bed = bed with { Order = UnderWater };
        return bed != null && !TextureNature.LiquidOff ? bed with { Natural = true } : bed;
    }

    // What lies under the water's surface says it is as far away as it can (the games have no depth buffer, FaceOrder): else its
    // edges, nearer by their middles than a big square of water beside them, are painted over the water as strips afloat on it.
    private const int UnderWater = 7;

    private readonly List<Vector3f[]> _deepWater = [];
    private readonly List<(int A, int B)> _rim = [];

    /// <summary>Complete the view below the surface after layout selection. The visible
    /// floor replaces its former collision-only copy, retaining the same corners.
    /// The rock face bows out beyond the barrier so swimming space stays clear.</summary>
    internal void FinishSea()
    {
        foreach (var corners in _deepWater)
            if (Bed(corners, _plan.SeaLevel, _plan.SeaDepth, SurfaceRole.Sand) is { } bed) Pieces.Add(bed);
        _deepWater.Clear();
        HillBacks();
        ApronBehind();
        if (_rim.Count == 0) return;

        // Water polygons wind counterclockwise. Both edges meeting at a
        // vertex share one outward direction and one intermediate rock lip.
        var normals = new Dictionary<int, (double X, double Y)>();
        foreach (var (a, b) in _rim)
        {
            double dx = _x[b] - _x[a], dy = _y[b] - _y[a];
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            Add(a); Add(b);
            void Add(int k)
            {
                var n = normals.GetValueOrDefault(k);
                normals[k] = (n.X + dy / length, n.Y - dx / length);
            }
        }
        var columns = new Dictionary<int, (Vector3f Top, Vector3f Lip, Vector3f Foot)>();
        foreach (var (k, n) in normals)
        {
            var foot = Point(k, _plan.SeaBedAt(_x[k], _y[k]));
            var top = Point(k, TerrainPlan.Sea);
            double depth = top.Z - foot.Z;
            if (depth <= 0) { columns[k] = (top, top, top); continue; }
            double shape = _plan.Noise.At(_x[k] / 260 + 13, _y[k] / 260 + 25);
            double shift = Math.Min(depth * 0.24, 32 + 12 * shape) / Math.Max(1, Math.Sqrt(n.X * n.X + n.Y * n.Y));
            var lip = new Vector3f((float)Math.Round(foot.X + n.X * shift), (float)Math.Round(foot.Y + n.Y * shift),
                (float)Math.Round(foot.Z + depth * (0.48 + 0.17 * shape)));
            columns[k] = (top, lip, foot);
        }
        foreach (var (a, b) in _rim)
        {
            var p = columns[a]; var q = columns[b];
            Band(p.Top, q.Top, q.Lip, p.Lip);
            Band(p.Lip, q.Lip, q.Foot, p.Foot);
        }
        _rim.Clear();

        void Band(Vector3f a, Vector3f b, Vector3f c, Vector3f d)
        {
            Vector3f[] vertices = [a, b, c, d];
            var light = vertices.Select(v => Math.Clamp(0.50 - 0.35 * (_plan.SeaLevel - v.Z) / _plan.SeaDepth,
                0.12, 0.50)).ToArray();
            if (Clean(vertices, SurfaceRole.Rock, light, null, TerrainPlan.SeaRim, true) is { } rock)
                Pieces.Add(rock with { Natural = true, Collides = false, Order = FarSea.On ? UnderWater : null });
        }
    }

    /// <summary>Collision-only barriers around the outer edge of the swimmable sea.</summary>
    public List<Vector3f[]> Hidden { get; } = [];

    /// <summary>The wall at a swum sea's outer edge (a -> b in the sea face's own direction): from its deep floor to well
    /// over the water, in two bands (a collision piece spans at most 255 units).</summary>
    private void Barrier(int a, int b)
    {
        _rim.Add((a, b));
        double low = _plan.SeaLevel - _plan.SeaDepth - 30, mid = _plan.SeaLevel, high = _plan.SeaLevel + 200;
        foreach (var (z0, z1) in new[] { (low, mid), (mid, high) })
            Hidden.Add([Point(a, z1), Point(b, z1), Point(b, z0), Point(a, z0)]);
    }

    /// <summary>The ground between the sheet and each part cut from one of the game's levels: the sheet stops where the
    /// cut's zone begins (its edges there, walked round, with the heights of the floors they belong to) and the cut's
    /// floor edge lies inside; the space between is filled with faces joining the two edges corner to corner, so the
    /// floors meet without a crack. Lit and surfaced as the room round it.</summary>
    private void Seams(Dictionary<(int, int), List<(int Face, int A, int B)>> edges)
    {
        foreach (var zone in _plan.Zones)
        {
            if (zone.Place is { } place) { PlaceSeam(zone, place, edges); continue; }
            if (zone.Cut is not { } cut) continue;
            // The sheet's edges against the cut's zone, each in its own face's direction (the zone on its right).
            var next = new Dictionary<int, (int B, double Z)>();
            bool ok = true;
            foreach (var list in edges.Values)
            {
                // (Round a doorway's platform the zone's own floor may end where the land does.)
                if (list.Count == 1 && cut.Court != null && _faces[list[0].Face].Layer == zone.Id)
                {
                    if (!next.TryAdd(list[0].B, (list[0].A, _z[list[0].B][zone.Id]))) { ok = false; break; }
                    continue;
                }
                if (list.Count != 2) continue;
                int l0 = _faces[list[0].Face].Layer, l1 = _faces[list[1].Face].Layer;
                if ((l0 == zone.Id) == (l1 == zone.Id)) continue;
                var (face, a, b) = l0 == zone.Id ? list[1] : list[0];
                int layer = _faces[face].Layer;
                if (next.ContainsKey(a)) { ok = false; break; }
                next[a] = (b, _z[a][cut.Court != null ? zone.Id : layer]);
            }
            if (!ok || next.Count < 3) { if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "courts") Console.Error.WriteLine($"seam {zone.Id}: ok {ok}, {next.Count} edges"); continue; }
            // Walked round: the longest way round the zone.
            var seen = new HashSet<int>();
            List<int>? best = null; double bestArea = 0;
            foreach (int s in next.Keys.OrderBy(k => k))
            {
                if (seen.Contains(s)) continue;
                var loop = new List<int>();
                int at = s; bool closed = false;
                while (next.TryGetValue(at, out var e) && !seen.Contains(at))
                {
                    seen.Add(at); loop.Add(at); at = e.B;
                    if (at == s) { closed = true; break; }
                }
                if (!closed) continue;
                double area = 0;
                for (int k = 0; k < loop.Count; k++) area += _x[loop[k]] * _y[loop[(k + 1) % loop.Count]] - _x[loop[(k + 1) % loop.Count]] * _y[loop[k]];
                // Round a hole the sheet's edges run clockwise.
                if (-area > bestArea) { bestArea = -area; best = loop; }
            }
            if (best == null) continue;
            best.Reverse();
            var rim = cut.Rim;
            var outer = best.Select(k => (_x[k], _y[k])).ToList();
            var inner = rim.Select(v => ((double)v.X, (double)v.Y)).ToList();
            if (LevelCuts.Sew(outer, inner) is not { } tris) { if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "courts") Console.Error.WriteLine($"seam {zone.Id}: not sewn, by {string.Join(",", edges.Values.Where(l => l.Count == 2 && l.Any(e => _faces[e.Face].Layer == zone.Id) && l.Any(e => _faces[e.Face].Layer != zone.Id) && l.Any(e => cut.Sdf(_x[e.A], _y[e.A]) < 1)).Select(l => l.First(e => _faces[e.Face].Layer != zone.Id)).Select(e => _faces[e.Face].Layer).Distinct().Select(l => l < 0 ? $"layer {l}" : $"{_plan.Zones[l].Kind} {l} area {_plan.Zones[l].Area} z {_plan.Zones[l].Z:0}/{zone.Z:0} priority {_plan.Zones[l].Priority}/{zone.Priority} place {_plan.Zones[l].Place != null} cut {_plan.Zones[l].Cut != null}"))}; {outer.Count} and {inner.Count}; nearest {outer.Min(p => TerrainHull.Distance([.. inner], p.Item1, p.Item2)):0}"); continue; }
            var points = best.Select(k => Point(k, next[k].Z)).Concat(rim).ToList();
            if (LevelPaint.On)
            {
                var flat = outer.Concat(inner).ToList();
                (tris, var halfway) = LevelCuts.Even(flat, tris, 1.3 * _s);
                foreach (var (a, b) in halfway) points.Add(new((float)Math.Round((points[a].X + points[b].X) / 2), (float)Math.Round((points[a].Y + points[b].Y) / 2), (float)Math.Round((points[a].Z + points[b].Z) / 2)));
            }
            int room = _plan.Zones.FirstOrDefault(z => z.Kind == "room" && z.Area == zone.Area)?.Id ?? TerrainPlan.Fill;
            var seam = new List<TerrainPiece>();
            foreach (var (a, b, c) in tris)
            {
                Vector3f[] corners = [points[a], points[b], points[c]];
                double cx = corners.Average(p => p.X), cy = corners.Average(p => p.Y);
                var role = _plan.Role(room, cx, cy, Up(corners));
                var light = corners.Select(p => _plan.Light(room, p.X, p.Y)).ToArray();
                if (Clean(corners, role, light, null, room, false) is { } piece) seam.Add(piece);
            }
            if (seam.Count == 0) continue;
            Pieces.AddRange(seam);
            Sewn.Add(zone.Id);
        }
    }

    /// <summary>A wall between a lower floor's edge p -> q (in the direction the lower face runs it, or against it when
    /// <paramref name="reverse"/>) and the higher floor's edge above it, facing the lower floor, in bands.</summary>
    private void WallPart(int low, int high, Vector3f lowP, Vector3f lowQ, Vector3f highP, Vector3f highQ, bool reverse = false)
    {
        if (reverse) { (lowP, lowQ) = (lowQ, lowP); (highP, highQ) = (highQ, highP); }
        double hp = highP.Z - lowP.Z, hq = highQ.Z - lowQ.Z, tall = Math.Max(hp, hq);
        if (tall < 1) return;
        var column = WallBands(low, high, lowP, lowQ, highP, highQ);
        Pieces.AddRange(column);
        var body = _plan.WallRole(low, high, false, tall);
        if (column.Count > 0 && body != SurfaceRole.Wood) Columns.Add(new(low, high, body, _plan.WallRole(low, high, true, tall), _plan.NaturalWall(low, high), lowP, lowQ, highP, highQ, column));
    }

    /// <summary>The bands of such a wall, foot to top.</summary>
    private List<TerrainPiece> WallBands(int low, int high, Vector3f lowP, Vector3f lowQ, Vector3f highP, Vector3f highQ)
    {
        double hp = highP.Z - lowP.Z, hq = highQ.Z - lowQ.Z, tall = Math.Max(hp, hq);
        int bands = Math.Max(1, (int)Math.Ceiling(tall / BandHeight));
        var column = new List<TerrainPiece>();
        for (int k = 0; k < bands; k++)
        {
            double t0 = k / (double)bands, t1 = (k + 1) / (double)bands;
            Vector3f P(Vector3f lo, double h, double t) => new(lo.X, lo.Y, (float)Math.Round(lo.Z + h * t));
            // Top edge first: seen from the lower floor, top right (p), top left (q), bottom left, bottom right.
            Vector3f[] c = [P(lowP, hp, t1), P(lowQ, hq, t1), P(lowQ, hq, t0), P(lowP, hp, t0)];
            double[] light = [WallLight(t1, c[0]), WallLight(t1, c[1]), WallLight(t0, c[2]), WallLight(t0, c[3])];
            var role = _plan.WallRole(low, high, k == bands - 1, tall);
            var piece = Clean(c, role, light, null, high, true);
            if (piece == null) continue;
            if (_plan.NaturalWall(low, high)) piece = piece with { Natural = true };
            column.Add(piece);
        }
        return column;
    }

    private bool Roofed(int face)
    {
        var (layer, v) = _faces[face];
        int room = Ground(layer);
        return room >= 0 && _plan.Zones[room].Roof > 0 && v.All(k => _plan.RoofAt(room, _x[k], _y[k]) > 0);
    }

    /// <summary>Where a roofed floor meets open floor: the rock face over the cave's mouth, from the roof's edge up to
    /// the top of the rock, facing the open side. a -> b is the first face's direction (the roofed one when
    /// <paramref name="roofedFirst"/>).</summary>
    private void Fascia(int roofed, int open, int a, int b, bool roofedFirst)
    {
        int layer = _faces[roofed].Layer;
        // Seen from the open side: its face runs the edge b -> a when the roofed face runs it a -> b.
        var (p, q) = roofedFirst ? (b, a) : (a, b);
        double rp = _z[p][layer] + _plan.RoofAt(Ground(layer), _x[p], _y[p]), rq = _z[q][layer] + _plan.RoofAt(Ground(layer), _x[q], _y[q]);
        double tp = Math.Max(rp + 40, _plan.Height(TerrainPlan.Enclosure, _x[p], _y[p])), tq = Math.Max(rq + 40, _plan.Height(TerrainPlan.Enclosure, _x[q], _y[q]));
        WallPart(_faces[open].Layer, Ground(layer), Point(p, rp), Point(q, rq), Point(p, tp), Point(q, tq));
    }

    /// <summary>The edge of floating land: a band of rock straight down, then the underside running in to a point below.</summary>
    private void Underside(int face, int a, int b)
    {
        int layer = _faces[face].Layer;
        if (layer < 0 && layer != TerrainPlan.Fill) return;
        int land = Ground(layer);
        bool thin = layer >= 0 && _plan.Zones[layer].Kind is "bridge" or "stone";
        double drop = thin ? 44 : 96;
        // The outside is on the right of a -> b: the wall is seen from there with b on its left.
        Vector3f tb = Point(b, layer), ta = Point(a, layer), bb = new(tb.X, tb.Y, tb.Z - (float)drop), ba = new(ta.X, ta.Y, ta.Z - (float)drop);
        if (Clean([tb, ta, ba, bb], thin ? SurfaceRole.Wood : SurfaceRole.CliffTop, [0.7, 0.7, 0.35, 0.35], null, layer, true) is { } band) Pieces.Add(band with { Natural = !thin });
        var (ax, ay, az) = _plan.Apex(land, (_x[a] + _x[b]) / 2, (_y[a] + _y[b]) / 2);
        if (layer >= 0 && _plan.Zones[layer].Kind == "bridge")
        {
            // A bridge has a flat underside: its floor faces turned over (made with the floors), nothing more here.
            return;
        }
        var apex = new Vector3f((float)Math.Round(ax), (float)Math.Round(ay), (float)Math.Round(Math.Min(az, Math.Min(bb.Z, ba.Z) - 60)));
        if (Clean([bb, ba, apex], SurfaceRole.Underside, [0.4, 0.4, 0.05], null, layer, true) is { } cone) Pieces.Add(cone with { Collides = false, Natural = true });
    }

    /// <summary>What Spyro can reach: floors he can stand on are joined where they meet level, where one is a jump above
    /// the other (both ways) or higher (down only), and by the plan's glides. Counts the floors he must reach, those he
    /// cannot reach from the start and those he cannot get back from.</summary>
    public (int Required, int Unreached, int NoWayBack, List<(double X, double Y)> Bad, int SwimRegions, int StrandedSwimRegions) Reach(double startX, double startY,
        IEnumerable<(int From, int To)> glides)
    {
        int n = Floors.Count;
        var stand = new bool[n]; var swim = new bool[n];
        var index = new Dictionary<int, List<int>>();
        var edge = new Dictionary<(int, int), List<int>>();
        double limit = Math.Cos(SpyroMoves.MaxWalkSlopeDegrees * Math.PI / 180);
        for (int f = 0; f < n; f++)
        {
            var (layer, v, piece) = Floors[f];
            // A charge ramp counts: Spyro climbs it charging.
            bool charge = layer >= 0 && _plan.Zones[layer].Kind == "charge";
            // A lake's water too: Spyro swims across it (and out of it where its shore is low enough).
            swim[f] = layer >= 0 && _plan.Zones[layer].IsLake || layer == TerrainPlan.Sea && _plan.SeaDepth > 0;
            // (Supercharge ground is ground: Spyro walks and charges on it.)
            stand[f] = layer != TerrainPlan.Enclosure && (layer != TerrainPlan.Sea || swim[f]) && (piece.Kind == null || piece.Kind == AuthoredSurfaceKind.Supercharge || swim[f]) &&
                (layer >= 0 && _plan.Zones[layer].Place != null || Up(piece.Corners) >= (charge ? Math.Cos(SpyroMoves.MaxChargeSlopeDegrees * Math.PI / 180) : limit));
            if (layer >= 0) { if (!index.TryGetValue(layer, out var l)) index[layer] = l = []; l.Add(f); }
            for (int k = 0; k < v.Length; k++)
            {
                int a = v[k], b = v[(k + 1) % v.Length];
                var key = a < b ? (a, b) : (b, a);
                if (!edge.TryGetValue(key, out var list)) edge[key] = list = [];
                list.Add(f);
            }
        }
        var forward = new List<int>[n]; var back = new List<int>[n];
        var waterEdges = new List<int>?[n];
        for (int f = 0; f < n; f++) { forward[f] = []; back[f] = []; }
        void Link(int from, int to) { forward[from].Add(to); back[to].Add(from); }
        foreach (var ((a, b), list) in edge)
        {
            if (list.Count != 2 || !stand[list[0]] || !stand[list[1]]) continue;
            int f = list[0], g = list[1], lf = Floors[f].Layer, lg = Floors[g].Layer;
            // (Inside a place of the games' own the sheet is not its floor: its own floor joins its openings, as was checked when it was cut.)
            if (lf == lg && lf >= 0 && _plan.Zones[lf].Place != null) { Link(f, g); Link(g, f); continue; }
            double df = Math.Max(_z[a][lf] - _z[a][lg], _z[b][lf] - _z[b][lg]), dg = Math.Max(_z[a][lg] - _z[a][lf], _z[b][lg] - _z[b][lf]);
            // f above g by df at most, g above f by dg at most (out of the water Spyro jumps less high).
            if (swim[f] && swim[g] && df <= SwimJumpOut && dg <= SwimJumpOut)
            {
                (waterEdges[f] ??= []).Add(g);
                (waterEdges[g] ??= []).Add(f);
            }
            if (df <= (swim[g] ? SwimJumpOut : SpyroMoves.MaxLedge - 4)) Link(g, f);
            if (dg <= (swim[f] ? SwimJumpOut : SpyroMoves.MaxLedge - 4)) Link(f, g);
        }
        foreach (var (from, to) in glides)
            if (index.TryGetValue(from, out var tops) && index.TryGetValue(to, out var landings))
                foreach (int t in tops.Where(t => stand[t])) foreach (int l in landings.Where(l => stand[l]).Take(3)) Link(t, l);
        // Jumps across a gap (stepping stones, a ledge across a channel): floors whose middles are within a running
        // jump, the far one no more than a ledge higher. Where land stands free (islands), glides too: from a floor to
        // any lower one a jump and glide carries to.
        var mid = new (double X, double Y, double Z)[n];
        for (int f = 0; f < n; f++) { var c = Floors[f].Piece.Corners; mid[f] = (c.Average(p => p.X), c.Average(p => p.Y), c.Average(p => p.Z)); }
        bool free = _plan.Kind is EnclosureKind.Sea or EnclosureKind.Sky;
        double cell = 256;
        var grid = new Dictionary<(int, int), List<int>>();
        for (int f = 0; f < n; f++)
        {
            if (!stand[f]) continue;
            var key = ((int)Math.Floor(mid[f].X / cell), (int)Math.Floor(mid[f].Y / cell));
            if (!grid.TryGetValue(key, out var list)) grid[key] = list = [];
            list.Add(f);
        }
        for (int f = 0; f < n; f++)
        {
            if (!stand[f]) continue;
            int gx = (int)Math.Floor(mid[f].X / cell), gy = (int)Math.Floor(mid[f].Y / cell);
            for (int i = gx - 1; i <= gx + 1; i++)
                for (int j = gy - 1; j <= gy + 1; j++)
                {
                    if (!grid.TryGetValue((i, j), out var near)) continue;
                    foreach (int g in near)
                    {
                        if (g == f) continue;
                        if (mid[g].Z - mid[f].Z > (swim[f] ? SwimJumpOut : SpyroMoves.DesignLedge)) continue;
                        // The nearest corners of the two floors within an easy jump (Spyro jumps 185 on the flat).
                        double d = double.MaxValue;
                        foreach (var p in Floors[f].Piece.Corners) foreach (var q in Floors[g].Piece.Corners)
                            d = Math.Min(d, Math.Sqrt((p.X - q.X) * (double)(p.X - q.X) + (p.Y - q.Y) * (double)(p.Y - q.Y)));
                        if (d <= SpyroMoves.DesignJumpGap + 24) Link(f, g);
                    }
                }
        }
        if (free)
            for (int f = 0; f < n; f++)
            {
                if (!stand[f] || swim[f]) continue;
                for (int g = 0; g < n; g++)
                {
                    if (g == f || !stand[g] || mid[g].Z >= mid[f].Z) continue;
                    double d = Math.Sqrt((mid[f].X - mid[g].X) * (mid[f].X - mid[g].X) + (mid[f].Y - mid[g].Y) * (mid[f].Y - mid[g].Y));
                    if (d - 128 <= SpyroMoves.GlideReach((float)(mid[f].Z - mid[g].Z), 0.2f)) Link(f, g);
                }
            }
        int start = -1; double best = double.MaxValue;
        for (int f = 0; f < n; f++)
        {
            if (!stand[f] || swim[f]) continue;
            var c = Floors[f].Piece.Corners;
            double d = Math.Pow(c.Average(p => p.X) - startX, 2) + Math.Pow(c.Average(p => p.Y) - startY, 2);
            if (d < best) { best = d; start = f; }
        }
        bool[] Flood(List<int>[] graph)
        {
            var seen = new bool[n];
            if (start < 0) return seen;
            var queue = new Queue<int>(); queue.Enqueue(start); seen[start] = true;
            while (queue.Count > 0) foreach (int g in graph[queue.Dequeue()]) if (!seen[g]) { seen[g] = true; queue.Enqueue(g); }
            return seen;
        }
        var reached = Flood(forward); var returns = Flood(back);
        int required = 0, unreached = 0, noWayBack = 0; var bad = new List<(double, double)>();
        for (int f = 0; f < n; f++)
        {
            // Floors Spyro need not reach: fill between floors, a house's top and the top of a castle wall.
            if (!stand[f] || swim[f] || Floors[f].Layer == TerrainPlan.Fill || Floors[f].Layer >= 0 && SpyroPlanner.IsBuilt(_plan.Zones[Floors[f].Layer].Kind)) continue;
            required++;
            if (!reached[f]) unreached++; else if (!returns[f]) noWayBack++;
            if (!reached[f] || !returns[f]) { var c = Floors[f].Piece.Corners; bad.Add((c.Average(p => p.X), c.Average(p => p.Y))); }
        }
        int swimRegions = 0, strandedSwim = 0;
        var checkedWater = new bool[n];
        var water = new Queue<int>();
        // The sea can occupy several separate pockets on the same mesh layer.
        for (int f = 0; f < n; f++)
        {
            if (!stand[f] || !swim[f] || checkedWater[f]) continue;
            swimRegions++;
            bool roundTrip = false;
            water.Enqueue(f);
            checkedWater[f] = true;
            while (water.TryDequeue(out int face))
            {
                roundTrip |= reached[face] && returns[face];
                if (waterEdges[face] is not { } neighbors) continue;
                foreach (int next in neighbors)
                {
                    if (checkedWater[next]) continue;
                    checkedWater[next] = true;
                    water.Enqueue(next);
                }
            }
            if (!roundTrip) strandedSwim++;
        }
        return (required, unreached, noWayBack, bad, swimRegions, strandedSwim);
    }

    internal double WallLight(double t, Vector3f p) =>
        Math.Clamp(0.2 + 0.78 * t * Math.Sqrt(t) + 0.08 * _plan.Noise.At(p.X / 300.0 + 61, p.Y / 300.0 + 3), 0, 1);

    /// <summary>Horizontal area on dry walkable ground. The perimeter, deep water,
    /// hazards and supercharge ramps cannot serve as standing room for a fight.</summary>
    internal double EncounterArea()
    {
        double area = 0;
        double limit = Math.Cos(SpyroMoves.MaxWalkSlopeDegrees * Math.PI / 180);
        foreach (var (layer, _, piece) in Floors)
        {
            if (layer < 0 || _plan.Zones[layer].IsLake || _plan.Zones[layer].Kind == "charge" ||
                !piece.Collides || piece.Kind != null || piece.Wall || Up(piece.Corners) < limit) continue;
            var corners = piece.Corners;
            double twice = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                var a = corners[i]; var b = corners[(i + 1) % corners.Length];
                twice += a.X * (double)b.Y - b.X * (double)a.Y;
            }
            area += Math.Abs(twice) / 2;
        }
        return area;
    }

    private static double Up(Vector3f[] p)
    {
        double nx = 0, ny = 0, nz = 0;
        for (int k = 0; k < p.Length; k++)
        {
            var a = p[k]; var b = p[(k + 1) % p.Length];
            nx += (a.Y - b.Y) * (double)(a.Z + b.Z); ny += (a.Z - b.Z) * (double)(a.X + b.X); nz += (a.X - b.X) * (double)(a.Y + b.Y);
        }
        double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        return len <= 0 ? 0 : nz / len;
    }

    private static bool Flat(Vector3f a, Vector3f b, Vector3f c)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
        return x * x + y * y + z * z < 4;
    }

    /// <summary>A face the game can take: no corner twice, and neither half of a four-cornered face without area (the
    /// level's collision is made of the halves 0-1-2 and 0-2-3).</summary>
    internal static TerrainPiece? Clean(Vector3f[] c, SurfaceRole role, double[] light, AuthoredSurfaceKind? kind, int layer, bool wall)
    {
        var corners = new List<Vector3f>(); var lights = new List<double>();
        for (int k = 0; k < c.Length; k++)
        {
            if (corners.Count > 0 && corners[^1] == c[k]) continue;
            corners.Add(c[k]); lights.Add(light[k]);
        }
        if (corners.Count > 1 && corners[0] == corners[^1]) { corners.RemoveAt(corners.Count - 1); lights.RemoveAt(lights.Count - 1); }
        if (corners.Count < 3) return null;
        if (corners.Count == 4)
        {
            bool first = Flat(corners[0], corners[1], corners[2]), second = Flat(corners[0], corners[2], corners[3]);
            if (first || second)
            {
                // Turn the face one corner on: the other cut may have area on both sides.
                bool third = Flat(corners[1], corners[2], corners[3]), fourth = Flat(corners[1], corners[3], corners[0]);
                if (!third && !fourth && !wall)
                {
                    corners = [corners[1], corners[2], corners[3], corners[0]]; lights = [lights[1], lights[2], lights[3], lights[0]];
                }
                else if (first && second) return null;
                else if (first) { corners.RemoveAt(1); lights.RemoveAt(1); }
                else { corners.RemoveAt(3); lights.RemoveAt(3); }
            }
        }
        if (corners.Count == 3 && Flat(corners[0], corners[1], corners[2])) return null;
        return new TerrainPiece([.. corners], role, [.. lights], kind, layer, wall);
    }
}
