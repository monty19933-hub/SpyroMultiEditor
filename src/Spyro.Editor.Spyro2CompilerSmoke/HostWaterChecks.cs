using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Spyro2CompilerSmoke;

/// <summary>Host water (2026-11-30): Spyro the Dragon's liquids in Spyro 2 and Year of the Dragon levels. Every liquid is
/// drawn as the host's own of its kind (its see-through water, left out before, comes in over its liquid ground; open liquid
/// ground nothing is drawn over gets a coarse surface); a host without a liquid of the kind gets one brought from another of
/// its game's levels, see-through as there; a level that drowns Spyro gets the splash's spray sprite among its pictures; a
/// ground made before the drowning fix (holes and a fall height) is upgraded at Create BIN; a Spyro the Dragon level has room
/// for sub-area doorways on floor Spyro jumps or glides to. Each check fails on the code before 2026-11-30.</summary>
internal static class HostWaterChecks
{
    private static readonly Spyro2Level Level = Spyro2Levels.All[1];

    public static void Run(Action<bool, string> check)
    {
        // ---- A Spyro the Dragon level: floor at 500 (x 1000-1600, y 1000-1400) with a pond drawn see-through (its liquid
        // ground at 500 under it), and open sea nothing is drawn over (x 1600-2200).
        var geometry = new GeometryCandidate();
        int index = 0;
        for (int y = 1000; y < 1400; y += 100)
            for (int x = 1000; x < 1600; x += 100)
            {
                bool clear = x == 1200 && y == 1100;
                geometry.Polygons.Add(new TerrainPolygon([new(x, y), new(x + 100, y), new(x + 100, y + 100), new(x, y + 100)], [500, 500, 500, 500], clear ? 7 : 1, 0, index++, "hp", new ColorRgba(100, 120, 90),
                    nativeFaceWord2: clear ? 0x87u : 1u, nativeMaterialByte: clear ? 0x87 : 1, nativeUntexturedSentinel: false, nativePrimitiveSemiTransparent: clear, nativeTextureId: clear ? 7 : 1));
            }
        static Spyro1Liquids.Triangle[] Quad(float x, float y, float w, float z) =>
            [new(new(x, y, z), new(x + w, y, z), new(x + w, y + w, z), 1, 0), new(new(x, y, z), new(x + w, y + w, z), new(x, y + w, z), 1, 0)];
        var liquids = new Spyro1Liquids([.. Quad(1200, 1100, 100, 500), .. Quad(1600, 1000, 600, 480)]);
        var scene = Spyro2CrossoverScenes.FromSpyro1(geometry, "Test level", 99, liquids: liquids, levelKey: "twilightharbor");
        var before = Spyro2CrossoverScenes.FromSpyro1(geometry, "Test level", 99, liquids: liquids, levelKey: "twilightharbor", hostLiquids: false);
        var pond = scene.Surfaces.FirstOrDefault(f => f.Vertices[0].X == 1200 && f.Vertices[0].Y == 1100);
        check(pond is { Kind: { Type: 0, Param1: 1 } } && Spyro1Liquids.IsHostLiquid(pond.Material) && !before.Surfaces.Any(f => f.Vertices[0].X == 1200 && f.Vertices[0].Y == 1100),
            "host water: Spyro the Dragon's see-through water (left out before: unseen) comes in over its liquid ground, deadly, drawn as the host's own water");
        var open = scene.Surfaces.Where(f => f.Id.Contains(":liquid:")).ToList();
        check(open.Count > 0 && open.All(f => f.NoCollision && f.Kind is { Type: 0, Param1: 1 } && Spyro1Liquids.IsHostLiquid(f.Material) && f.Vertices.All(v => v.Z == 480))
            && !before.Surfaces.Any(f => f.Id.Contains(":liquid:")) && scene.CollisionFaces is { Count: 2 } && before.CollisionFaces is { Count: 4 },
            $"host water: open liquid ground nothing is drawn over (the sea out to the horizon) gets a coarse surface ({open.Count} quads, drawn only: its own triangles stay its collision)");
        check(open.Sum(f => (f.Vertices[2].X - f.Vertices[0].X) * (f.Vertices[2].Y - f.Vertices[0].Y)) >= 600 * 600 * 0.9f,
            "host water: the coarse surface covers the open sea");
        check(scene.Surfaces.Where(f => f.Kind is { Type: 0 }).All(f => Spyro1Liquids.IsHostLiquid(f.Material)) && before.Surfaces.Where(f => f.Kind is { Type: 0 }).All(f => !Spyro1Liquids.IsHostLiquid(f.Material)),
            "host water: every liquid face takes the host's liquid of its kind (never Spyro the Dragon's own picture)");

        // ---- Into a level without water of its own (the synthetic Glimmer: two textures, no liquid): a liquid of the kind is
        // brought from another of the game's levels (as Summer Forest's), see-through as there; before, its ground texture.
        byte[] entry = Synthetic.Entry();
        var sea = new Spyro2TexturePicture(new ushort[8 * 32], [.. Enumerable.Range(0, 16).Select(i => (ushort)(0x8000 | 0x7C00 | i))],
            [new ushort[16 * 32], new ushort[16 * 32], new ushort[16 * 32], new ushort[16 * 32]], [.. Enumerable.Range(0, 4).Select(_ => Enumerable.Range(0, 256).Select(i => (ushort)(0x8000 | 0x7C00 | i % 32)).ToArray())], "a test sea")
        { Flags = [0x80, 0x80, 0x80, 0x80, 0x80, 0x80], Blend = 1 };
        Array.Fill(sea.Far, (ushort)0x1111);
        foreach (var q in sea.Quarters) Array.Fill(q, (ushort)0x0101);
        Spyro2TerrainCompileResult Compile(SceneDocument s, Spyro2TerrainCompileOptions o) => Spyro2TerrainCompiler.Compile(Level, entry, s, o, 400_000, new HashSet<int> { 77 });
        var with = Compile(scene, new() { LiquidStandIn = k => k == SurfaceRole.Water ? sea : null });
        var without = Compile(scene, new());
        int own = YearOfTheDragonLevelDataFacade.TextureCount(Synthetic.Terrain(entry));
        check(with.Report.Liquids.Count > 0 && with.Report.Liquids.All(l => l.Shown == SurfaceRole.Water && l.Brought) && with.Report.Notes.Any(n => n.Contains("a test sea came into it", StringComparison.Ordinal)),
            "host water: a level without water of its own gets one brought for the new ground's water (every liquid face shows it)");
        check(without.Report.Liquids.All(l => l.Shown != SurfaceRole.Water), "host water: without one brought (as before) the water looks like the level's ground");
        var block = with.Ground.TextureBlock;
        check(block is not null && BitConverter.ToInt32(block, 4) == own + 1 && Enumerable.Range(0, 6).All(k => (block[8 + own * 48 + 8 * k + 7] & 0x80) != 0 && (block[8 + own * 48 + 8 * k + 6] >> 5 & 3) == 1),
            "host water: the brought water is a texture of its own after the level's, see-through and added (its six pictures' flags and blend), as in its own level");

        // ---- A pond that costs a life with nothing drawn under it, in a level whose own water only adds a little light (2026-12-25:
        // the lower sky, green as the grass, showed through it): found, unless a bed is drawn under it or the level has a solid water.
        var pondSkin = new AuthoredMaterial(120, 5); var turfSkin = new AuthoredMaterial(120, 6); var grey = new ColorRgba(128, 128, 128);
        Spyro2TerrainCompiler.Face Flat(int id, float x, float z, AuthoredMaterial skin, AuthoredSurfaceKind? kind)
        {
            ColorRgba[] four = [grey, grey, grey, grey];
            return new(id, [new(x, 0, z), new(x + 200, 0, z), new(x + 200, 200, z), new(x, 200, z)], four, four, skin, grey, kind, false, false, false, null);
        }
        var deadly = new AuthoredSurfaceKind(0, 1, 0); string pondKey = Spyro2TerrainCompiler.TextureMatch.Key(pondSkin);
        List<Spyro2TerrainCompiler.Face> lawn = [Flat(0, 0, 500, turfSkin, null), Flat(1, 200, 490, pondSkin, deadly)];
        var bareNow = Spyro2TerrainCompiler.BareLiquids(lawn, _ => false);
        var bedded = Spyro2TerrainCompiler.BareLiquids([.. lawn, Flat(2, 200, 380, turfSkin, null)], _ => false);
        var harmless = Spyro2TerrainCompiler.BareLiquids([lawn[0], Flat(1, 200, 490, pondSkin, AuthoredSurfaceKind.SwimWater)], _ => false);
        check(bareNow.SetEquals([pondKey]) && bedded.Count == 0 && harmless.Count == 0 && Spyro2TerrainCompiler.BareLiquids(lawn, k => k == SurfaceRole.Water).Count == 0,
            "host water: a deadly pond with no bed is found where the level would draw it see-through (it takes its own solid picture); one with a bed, one Spyro swims in and one in a level with solid water are not");

        // ---- The splash's spray sprite: placed among the pictures for a level that drowns Spyro and has none of its own.
        var spray = (Pixels: Enumerable.Range(0, 256).Select(i => (ushort)0x1111).ToArray(), Clut: Enumerable.Range(0, 16).Select(i => (ushort)(0x8000 | i)).ToArray());
        var sprayed = Compile(scene, new() { LiquidStandIn = k => k == SurfaceRole.Water ? sea : null, Spray = spray });
        check(sprayed.Ground.Spray is [var uv, var page] && (page >> 16 & 0x60) == 0x20 && (uv & 0xFF) % 4 == 0 && sprayed.Ground.Pictures!.Any(p => p.Width == 8 && p.Height == 32) && sprayed.Ground.Pictures!.Any(p => p.Width == 16 && p.Height == 1),
            "drowning splash: the spray sprite (32 x 32, 16 colours, drawn added) goes among the new ground's pictures; the ground keeps its entry words for Create BIN");
        check(without.Ground.Spray is null && Compile(scene, new() { Spray = spray, SinkEverywhere = false }).Ground.Spray is null,
            "drowning splash: no sprite without one given, nor where Spyro does not drown");
        var (words, labels) = SinkProgram.Assemble(Spyro2SinkDeath.Game, 0x80090000, Spyro2SinkDeath.Wraps(1, Release()), false, ((uint)sprayed.Ground.Spray![0], (uint)sprayed.Ground.Spray[1]));
        int desc = (int)(labels["Desc"] - 0x80090000) / 4;
        check(words[desc] == 0x00080000 && words[desc + 1] == (uint)sprayed.Ground.Spray[0] && words[desc + 2] == (uint)sprayed.Ground.Spray[1] && labels.ContainsKey("Vel"),
            "drowning splash: the sinking program carries the sprite's entry and the splash's speeds");

        // ---- A ground made before the drowning fix (2026-11-29 morning: holes, a fall height) upgraded at Create BIN.
        var old = Compile(scene, new() { SinkEverywhere = false, LiquidStandIn = k => k == SurfaceRole.Water ? sea : null });
        var file = Spyro2TerrainFile.Parse(Synthetic.Terrain(entry), "x");
        var filled = HurtWater.FillHoles(old.Ground.Sectors, old.Ground.Collision, file.Kinds, "Test");
        var oldCol = Spyro2Collision.Read(old.Ground.Collision, 0, "old");
        check(old.Ground.FallHeight is not null && At(oldCol, 1250, 1150, 500) is null, "upgrade: the old ground has a hole in its deadly water and a fall height under it");
        check(filled is { Holes: > 0 } f && f.Kinds.Count == file.Kinds.Count + 1 && f.Kinds[^1] is [0, 1, 0] && Spyro2Collision.Read(f.Collision, 0, "new") is var nc
            && At(nc, 1250, 1150, 500) is int hit && nc.KindByte(hit) == (0xC0 | file.Kinds.Count) && f.Triangles == nc.Count && nc.Count > oldCol.Count,
            "upgrade: Create BIN fills the holes with the level's deadly sinking ground (added after its own kinds); the old collision is kept");
        check(Enumerable.Range(0, oldCol.Count).All(k => { var t = oldCol.Triangle(k); return At(Spyro2Collision.Read(filled!.Value.Collision, 0, "n"), (t.A.X + t.B.X + t.C.X) / 3, (t.A.Y + t.B.Y + t.C.Y) / 3, (t.A.Z + t.B.Z + t.C.Z) / 3) is not null; }),
            "upgrade: every old collision triangle is still there");
        check(HurtWater.FillHoles(sprayed.Ground.Sectors, sprayed.Ground.Collision, [.. sprayed.Ground.Kinds!.Select(k => new Spyro2GroundKindRecord(k[0], [.. k.Skip(1)]))], "Test") is null,
            "upgrade: a ground made now (no holes) is left as it is");

        // ---- Doorway places on floor Spyro jumps to: a start floor (800 x 800) and, across 100 units of deadly water, an island.
        List<AuthoredSurface> faces = [];
        void Floor(float x0, float y0, float x1, float y1, float z, AuthoredSurfaceKind? kind = null)
        {
            for (float y = y0; y < y1; y += 100)
                for (float x = x0; x < x1; x += 100)
                    faces.Add(new AuthoredSurface($"f{faces.Count}", [new(x, y, z), new(x + 100, y, z), new(x + 100, y + 100, z), new(x, y + 100, z)], new ColorRgba(128, 128, 128), new AuthoredMaterial(10, 1)) { Kind = kind });
        }
        Floor(1000, 1000, 1800, 1800, 500);
        Floor(1800, 1000, 1900, 1800, 480, AuthoredSurfaceKind.DeadlyWater);
        Floor(1900, 1000, 3300, 1800, 500);
        var islands = SceneDocument.New("islands") with { Surfaces = faces, Spawn = new(1400, 1400, 522) };
        var places = BlankGround.WithPlaces(islands, 2);
        check(places.Doorways.Count == 2 && places.Doorways.All(d => d.Position.X > 1900), $"doorway places: on floor Spyro jumps to across deadly water ({places.Doorways.Count} of 2); before, only floor he walks to counted (none here)");
    }

    /// <summary>Glimmer's code's hook starts as released (for the program's wrappers).</summary>
    private static byte[] Release()
    {
        byte[] release = new byte[83968];
        uint[] h = [.. Spyro2SinkDeath.Hooks[1]];
        uint[][] starts = [[0x27BDFFE8, 0xAFB00010], [0x27BDFF68, 0x00042100], [0x3C028007, 0x8C42A040], [0x3C028007, 0x8C42A040]];
        for (int k = 0; k < 4; k++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(release.AsSpan((int)(h[k] - Spyro2Overlay.Base)), starts[k][0]);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(release.AsSpan((int)(h[k] - Spyro2Overlay.Base) + 4), starts[k][1]);
        }
        return release;
    }

    private static int? At(Spyro2Collision col, float x, float y, float z)
    {
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, _) = col.Triangle(i);
            float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (d == 0) continue;
            float u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, v = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d, w = 1 - u - v;
            if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue;
            if (MathF.Abs(u * a.Z + v * b.Z + w * c.Z - z) <= 2) return i;
        }
        return null;
    }
}

/// <summary>The texture count of a Spyro 2 terrain file (its texture block's second word).</summary>
internal static class YearOfTheDragonLevelDataFacade
{
    public static int TextureCount(byte[] terrain) => BitConverter.ToInt32(terrain, 4);
}
