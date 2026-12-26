using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Deadly liquids in Spyro 2 and Year of the Dragon levels given a new ground (2026-11-29, the owner's rule of
/// 2026-11-15: a level keeps its game's water rule, so Spyro the Dragon's water, ooze and lava, which always cost a life
/// there, still do; Spyro 2's and Year of the Dragon's own swimming water still swims).
/// <para>Both games handle ground kinds in their executables (Spyro 2 0x8002AB04, Year of the Dragon 0x8003FD84): sinking
/// ground (type 0) takes a Sparx level, or all of them when deadly (health 0x8006A248 = -1), and puts Spyro in state 30.
/// But Spyro's sinking, burning and swimming states (28-30, 40-44) are each level's own code: the executable's three
/// state switches (tables 0x80010C24, 0x80010CE4, 0x80010FA4) call the level's hooks (0x80067078, 0x80067074, 0x80067010)
/// for them, and the level carries the pieces of Spyro they show (piece 30 in Crystal Glacier, Scorch, Shady Oasis and
/// Mystic Marsh only, the same bytes in each). Glimmer given a sinking kind and Mystic Marsh's piece 30 showed Spyro
/// flailing on the water for ever (seen in the emulator): the state has no code there. So:</para>
/// <list type="bullet">
/// <item>a level made with sinking ground sinks Spyro in a deadly liquid: its deadly sinking kind, added to its kind list
/// when it has only the other (seen in Shady Oasis: Spyro sinks, a life goes, he starts again at the level's start);</item>
/// <item>any other level: the deadly liquid has no collision and nothing lies under it: Spyro falls into it (as he goes
/// into Spyro the Dragon's water), under its surface, and the executable's falling death takes the life. Spyro 2: his
/// falling-death state (6: set when he drops into the void or below the fall height, 0x8002A2F4), the life 60 frames later
/// (0x8002A2B8). Year of the Dragon: he falls (state 7) about a hundred frames and the life goes (seen in the emulator;
/// its fall-height death, 0x8003EB54, waits while he falls, and a floor under the fall height froze him for ever: the
/// death starts again every frame, as on Sunny Villa's too-low ground of 2026-11-22). Landing on anything first would
/// save him, so where other ground lies under the liquid it stays plain ground (the report says so). The level's fall
/// height lies just under the liquid (<see cref="HoleDepth"/>) and under all its other ground (<see cref="PlainMargin"/>).</item>
/// </list></summary>
internal static class HurtWater
{
    /// <summary>The fall height lies this far (editor units) under the lowest deadly liquid without collision: Spyro is
    /// under its surface when the life goes.</summary>
    public const float HoleDepth = 48;
    /// <summary>... and this far under the new ground's lowest other ground (Spyro stands about 22 units over his floor).</summary>
    public const float PlainMargin = 64;
    /// <summary>A new ground with deadly liquids lies at least this high (editor units; raised when lower): the fall
    /// height under it stays over 0 (Spyro the Dragon's Artisans, Dry Canyon, Cliff Town and Dream Weavers have ground
    /// near 0).</summary>
    public const float LowestGround = 128;

    /// <summary>Whether a scene has deadly liquids (a hazard kind whose first parameter is 1).</summary>
    public static bool Deadly(SceneDocument scene) =>
        scene.Surfaces.Any(s => s.Kind is { Type: 0, Param1: not 0 }) || (scene.CollisionFaces?.Any(c => c.Kind is { Type: 0, Param1: not 0 }) ?? false);

    /// <summary>The scene with no liquid Spyro would walk on (2026-12-24, the owner: "there was a point that spyro was actually
    /// walking on water"). A random level's liquids are deadly only on Hard and Kaizo; the others need ground of the level's own
    /// that takes them (its swimming water, sinking or burning ground), and a level made without any (Glimmer, Colossus...) had
    /// its sea as plain ground, with treasure standing on it. There such a liquid costs a life, as every liquid of Spyro the
    /// Dragon's does. The same scene when every liquid has its ground.</summary>
    /// <param name="kinds">The level's ground kinds.</param>
    /// <param name="swims">Whether its water is swum in (it has swimming water, and the scene is made by its game's rule).</param>
    public static SceneDocument NoneWalkedOn(SceneDocument scene, IReadOnlyList<Spyro2GroundKindRecord> kinds, bool swims)
    {
        if (kinds.Any(k => k.Type == 0 && (k.Parameters.Count == 0 || k.Parameters[0] == 0))) return scene;
        bool burns = kinds.Any(k => k.Type == 1);
        AuthoredSurfaceKind? Kind(AuthoredSurfaceKind? kind)
        {
            var k = kind == AuthoredSurfaceKind.SwimWater ? AuthoredSurfaceKind.Water : kind;
            return k is not { Type: 0, Param1: 0 } || k.Param2 == 0 && swims || k.Param2 == 1 && burns ? kind : k with { Param1 = 1 };
        }
        if (!scene.Surfaces.Any(s => Kind(s.Kind) != s.Kind) && scene.CollisionFaces?.Any(c => Kind(c.Kind) != c.Kind) != true) return scene;
        return scene with
        {
            Surfaces = [.. scene.Surfaces.Select(s => Kind(s.Kind) is var k && k != s.Kind ? s with { Kind = k } : s)],
            CollisionFaces = scene.CollisionFaces is { } faces ? [.. faces.Select(c => Kind(c.Kind) is var k && k != c.Kind ? c with { Kind = k } : c)] : null,
        };
    }

    /// <summary>How far (editor units, whole steps of 2) a scene with deadly liquids is raised so it lies at
    /// <see cref="LowestGround"/> or higher (0: none, or it lies high enough).</summary>
    public static float Lift(SceneDocument scene)
    {
        if (!Deadly(scene)) return 0;
        float lowest = scene.Surfaces.SelectMany(s => s.Vertices).Concat(scene.CollisionFaces?.SelectMany(c => c.Vertices) ?? []).DefaultIfEmpty(new(0, 0, LowestGround)).Min(v => v.Z);
        return MathF.Max(0, 2 * MathF.Ceiling((LowestGround - lowest) / 2));
    }

    /// <summary>The holes of a new ground: the deadly liquids its kinds leave without collision (<see cref="Spyro2TerrainCompiler.Hole"/>)
    /// that nothing under them catches, the ones that stay plain ground (<see cref="Solid"/>, <see cref="SolidExtra"/>),
    /// and the fall height (editor units) the level needs (null: none).</summary>
    internal sealed record Plan(IReadOnlySet<Spyro2TerrainCompiler.Face> Solid, IReadOnlySet<AuthoredCollisionFace> SolidExtra, float? FallHeight, int Holes, int Caught)
    {
        public static Plan None { get; } = new(new HashSet<Spyro2TerrainCompiler.Face>(), new HashSet<AuthoredCollisionFace>(), null, 0, 0);
        /// <summary>For study (the emulator): some holes' middles, each with the nearest flat ground beside it (editor units,
        /// where the compiled ground lies).</summary>
        public IReadOnlyList<(Vector3f Wet, Vector3f Shore)> Spots { get; init; } = [];
    }

    internal static Plan Holes(List<Spyro2TerrainCompiler.Face> faces, IReadOnlyList<AuthoredCollisionFace>? extra, Func<AuthoredSurfaceKind?, (int Kind, bool Water)> kinds, string name, List<string> notes)
    {
        var scratch = new List<string>();
        bool IsHole(AuthoredSurfaceKind? k) => k is { Type: 0 } && kinds(k).Kind == Spyro2TerrainCompiler.Hole;
        var holeFaces = faces.Where(f => !f.NoCollision && IsHole(f.Kind)).ToList();
        var holeExtra = (extra ?? []).Where(c => c.Vertices.Length is 3 or 4 && IsHole(c.Kind)).ToList();
        if (holeFaces.Count + holeExtra.Count == 0) return Plan.None;
        var plainFaces = faces.Where(f => !f.NoCollision && !IsHole(f.Kind)).ToList();
        var plainExtra = (extra ?? []).Where(c => c.Vertices.Length is 3 or 4 && !IsHole(c.Kind)).Select(c => c.Vertices.Select(Spyro2TerrainCompiler.Snap).ToArray()).ToList();
        var plainPoints = plainFaces.SelectMany(f => f.Points).Concat(plainExtra.SelectMany(v => v)).ToList();
        if (plainPoints.Count == 0) return Plan.None;
        float lowPlain = plainPoints.Min(p => p.Z);
        // The floors under the holes (what would catch Spyro falling through one).
        var under = new Spyro2TerrainCompiler.Floors();
        foreach (var p in plainFaces.Select(f => f.Points).Concat(plainExtra))
        {
            under.Add(p[0], p[1], p[2]);
            if (p.Length == 4) under.Add(p[0], p[2], p[3]);
        }
        static Vector3f Mid(Vector3f[] v) => new(v.Average(p => p.X), v.Average(p => p.Y), v.Average(p => p.Z));
        var holes = holeFaces.Select(f => (Face: f, Extra: (AuthoredCollisionFace?)null, Points: f.Points))
            .Concat(holeExtra.Select(c => (Face: (Spyro2TerrainCompiler.Face?)null, Extra: (AuthoredCollisionFace?)c, Points: c.Vertices.Select(Spyro2TerrainCompiler.Snap).ToArray()))).ToList();
        HashSet<Spyro2TerrainCompiler.Face> solid = [];
        HashSet<AuthoredCollisionFace> solidExtra = [];
        float fall = 0;
        // (Twice at most: holes that stay plain ground no longer set the fall height.)
        for (int pass = 0; pass < 2; pass++)
        {
            var open = holes.Where(h => h.Face is { } f ? !solid.Contains(f) : !solidExtra.Contains(h.Extra!)).ToList();
            if (open.Count == 0) break;
            fall = MathF.Min(lowPlain - PlainMargin, open.Min(h => h.Points.Min(p => p.Z)) - HoleDepth);
            bool more = false;
            foreach (var h in open)
            {
                var m = Mid(h.Points);
                // (Any floor under it would catch him.)
                if (fall >= 1 && !under.Heights(m.X, m.Y).Any(z => z < m.Z - 8)) continue;
                if (h.Face is { } f) solid.Add(f); else solidExtra.Add(h.Extra!);
                more = true;
            }
            if (!more) break;
        }
        int caught = solid.Count + solidExtra.Count, left = holes.Count - caught;
        if (left == 0)
        {
            notes.Add($"The new ground's deadly liquids lie over its other ground in {name} (or under the bottom of the game's space), so Spyro walks on them there.");
            return new(solid, solidExtra, null, 0, caught);
        }
        // Some holes with flat ground beside them (for the emulator).
        var dry = plainFaces.Where(f => f.Normal.Z > 0.9f).Select(f => f.Centre).ToList();
        List<(Vector3f, Vector3f)> spots = [];
        foreach (var h in holes.Where(h => h.Face is { } f ? !solid.Contains(f) : !solidExtra.Contains(h.Extra!)).Where((_, k) => k % Math.Max(1, left / 24) == 0))
        {
            var m = Mid(h.Points);
            var near = dry.Where(q => MathF.Abs(q.Z - m.Z) < 48 && MathF.Abs(q.X - m.X) < 240 && MathF.Abs(q.Y - m.Y) < 240)
                .OrderBy(q => (q.X - m.X) * (q.X - m.X) + (q.Y - m.Y) * (q.Y - m.Y)).Cast<Vector3f?>().FirstOrDefault();
            if (near is { } shore) spots.Add((m, shore));
        }
        notes.Add($"The new ground's deadly liquids cost Spyro a life in {name} as in Spyro the Dragon: he falls into them and loses a life (the level's fall height lies just under them){(caught > 0 ? $"; {caught} of their {holes.Count} faces lie over other ground and stay ground Spyro walks on" : "")}.");
        return new(solid, solidExtra, fall, left, caught) { Spots = spots };
    }

    /// <summary>A ground made before Spyro drowned in every level (2026-11-29: its deadly liquids are holes, no collision,
    /// with the level's fall height just under them, <see cref="Holes"/>) upgraded as Create BIN writes it (2026-11-30): every
    /// drawn floor of <paramref name="sectors"/> (the ground's sector block) with no collision under its middle (the holes:
    /// the old compile left only them without) gets collision of the level's deadly sinking kind (added after
    /// <paramref name="kinds"/> when missing), the old collision kept as stored. Null when it has no holes, or no kind number
    /// is left (63). The fall height is then the level's own again, and Create BIN gives the level Spyro's sinking.</summary>
    internal static (byte[] Collision, int Triangles, List<int[]> Kinds, int Holes)? FillHoles(byte[] sectors, byte[] collision, IReadOnlyList<Spyro2GroundKindRecord> kinds, string name)
    {
        Spyro2Collision col;
        List<YearOfTheDragon.YotdSector> drawn;
        try
        {
            col = Spyro2Collision.Read(collision, 0, name);
            drawn = YearOfTheDragon.YearOfTheDragonLevelData.ReadSectors(sectors, 0, 128, name, Spyro2LevelData.MaxSectorHeaderBytes, out _);
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { return null; }
        const int cell = 256;
        var tris = new (Vector3f A, Vector3f B, Vector3f C, bool Water)[col.Count];
        var cells = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < col.Count; i++)
        {
            var t = tris[i] = col.Triangle(i);
            for (int cx = (int)MathF.Floor(MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X)) / cell); cx <= (int)MathF.Floor(MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X)) / cell); cx++)
                for (int cy = (int)MathF.Floor(MathF.Min(t.A.Y, MathF.Min(t.B.Y, t.C.Y)) / cell); cy <= (int)MathF.Floor(MathF.Max(t.A.Y, MathF.Max(t.B.Y, t.C.Y)) / cell); cy++)
                {
                    if (!cells.TryGetValue((cx, cy), out var list)) cells[(cx, cy)] = list = [];
                    list.Add(i);
                }
        }
        bool Covered(Vector3f p)
        {
            if (!cells.TryGetValue(((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell)), out var list)) return false;
            foreach (int i in list)
            {
                var (a, b, c, _) = tris[i];
                float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                if (MathF.Abs(d) < 1e-6f) continue;
                float u = ((b.Y - c.Y) * (p.X - c.X) + (c.X - b.X) * (p.Y - c.Y)) / d, v = ((c.Y - a.Y) * (p.X - c.X) + (a.X - c.X) * (p.Y - c.Y)) / d, w = 1 - u - v;
                if (u < -0.01f || v < -0.01f || w < -0.01f) continue;
                if (MathF.Abs(u * a.Z + v * b.Z + w * c.Z - p.Z) <= 6) return true;
            }
            return false;
        }
        var list2 = kinds.ToList();
        int deadly = list2.FindIndex(k => k.Type == 0 && k.Parameters.Count > 0 && k.Parameters[0] != 0);
        List<(Vector3f A, Vector3f B, Vector3f C, int Kind, bool Water, int Sector, uint[]? Stored)> all = [];
        int holes = 0;
        for (int s = 0; s < drawn.Count; s++)
            foreach (var face in drawn[s].NearFaces)
            {
                int[] k = face.DrawnCorners();
                if (k.Length < 3) continue;
                var p = k.Select(i => face.Corners[i]).ToArray();
                var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(p[1], p[0]), Spyro2TerrainWriter.Sub(p[2], p[0]));
                float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
                if (l == 0 || n.Z / l * (face.FrontReversed ? -1 : 1) < 0.3f) continue;
                // (Each of its triangles' middles: a quad's own middle may lie off both its triangles' planes.)
                bool covered = false;
                for (int t = 1; t + 1 < p.Length && !covered; t++)
                    covered = Covered(new((p[0].X + p[t].X + p[t + 1].X) / 3, (p[0].Y + p[t].Y + p[t + 1].Y) / 3, (p[0].Z + p[t].Z + p[t + 1].Z) / 3));
                if (covered) continue;
                if (deadly < 0)
                {
                    if (list2.Count >= 63) return null;
                    list2.Add(new(0, [1, 0]));
                    deadly = list2.Count - 1;
                }
                holes++;
                for (int t = 1; t + 1 < p.Length; t++)
                {
                    var (a, b, c) = face.FrontReversed ? Spyro2TerrainCompiler.NativeWinding(p[0], p[t + 1], p[t]) : Spyro2TerrainCompiler.NativeWinding(p[0], p[t], p[t + 1]);
                    foreach (var piece in Spyro2TerrainWriter.Pieces(a, b, c, 0))
                        if (Spyro2TerrainCompiler.Altitude(piece.A, piece.B, piece.C) >= Spyro2TerrainCompiler.MinAltitude)
                            all.Add((piece.A, piece.B, piece.C, 0xC0 | deadly, false, s, null));
                }
            }
        if (holes == 0) return null;
        for (int i = 0; i < col.Count; i++)
            all.Add((tris[i].A, tris[i].B, tris[i].C, col.KindByte(i), tris[i].Water, i < col.SectorBytes.Length ? col.SectorBytes[i] : Spyro2Collision.NoSector,
                [col.Triangles[3 * i], col.Triangles[3 * i + 1], col.Triangles[3 * i + 2]]));
        var packed = Spyro2TerrainCompiler.Pack(all, name);
        return (packed.Build(), packed.Count, [.. list2.Select(r => (int[])[r.Type, .. r.Parameters])], holes);
    }
}
