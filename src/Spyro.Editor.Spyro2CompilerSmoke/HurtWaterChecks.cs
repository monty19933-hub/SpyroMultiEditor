using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Spyro2CompilerSmoke;

/// <summary>Hurt water (2026-11-29): a Spyro the Dragon level put into a Spyro 2 level keeps Spyro the Dragon's rule. Its
/// liquid ground (on its collision, not its drawn tiles) comes with it, every liquid deadly as there (it costs a life
/// whatever its first parameter); safe drawn water stays plain ground; none of it is ever swimming water. In every kind
/// of Spyro 2 level no deadly liquid is plain ground: the level's deadly sinking ground (its own, or added: since the
/// owner's drowning wish of 2026-11-29 in every level, Create BIN bringing Mystic Marsh's sinking where the level has none,
/// Spyro2SinkDeath); with SinkEverywhere off, as that morning, no collision there in a level without sinking ground and a
/// fall height just under it (Spyro falls in and loses a life); a random level's lakes still swim. Before 2026-11-29 the
/// liquid ground was never read: every liquid was plain ground.</summary>
internal static class HurtWaterChecks
{
    private static readonly Spyro2Level Level = Spyro2Levels.All[1];

    public static void Run(Action<bool, string> check)
    {
        // ---- A Spyro the Dragon level: floor at 500 (x 1000-1600, y 1000-1400, 100-unit quads) with a pond (first parameter 1),
        // a stream (first parameter 0: a life all the same), a swamp of ooze (second parameter 2), Gnasty Gnorc's lava
        // (texture 14), drawn water over plain ground (safe), and liquid ground no face covers (under see-through water).
        var geometry = new GeometryCandidate();
        int index = 0;
        var tiles = new Dictionary<(int X, int Y), int>
        {
            [(1100, 1100)] = 3, [(1300, 1100)] = 3, [(1100, 1300)] = 3, [(1300, 1300)] = 14, [(1500, 1100)] = 3,
        };
        for (int y = 1000; y < 1400; y += 100)
            for (int x = 1000; x < 1600; x += 100)
            {
                if ((x, y) == (1500, 1300)) continue;   // the see-through water's place: no drawn face
                int texture = tiles.TryGetValue((x, y), out int t) ? t : 1;
                // (The face's texture as the game stores it: the material byte of its word +0x08.)
                geometry.Polygons.Add(new TerrainPolygon([new(x, y), new(x + 100, y), new(x + 100, y + 100), new(x, y + 100)], [500, 500, 500, 500], texture, 0, index++, "hp", new ColorRgba(100, 120, 90),
                    nativeFaceWord2: (uint)texture, nativeMaterialByte: texture, nativeUntexturedSentinel: false, nativePrimitiveSemiTransparent: false, nativeTextureId: texture));
            }
        static Spyro1Liquids.Triangle[] Quad(float x, float y, float z, int p1, int p2) =>
            [new(new(x, y, z), new(x + 100, y, z), new(x + 100, y + 100, z), p1, p2), new(new(x, y, z), new(x + 100, y + 100, z), new(x, y + 100, z), p1, p2)];
        var liquids = new Spyro1Liquids([.. Quad(1100, 1100, 500, 1, 0), .. Quad(1300, 1100, 470, 0, 0), .. Quad(1100, 1300, 500, 0, 2), .. Quad(1300, 1300, 500, 1, 1), .. Quad(1500, 1300, 480, 1, 0)]);
        var scene = Spyro2CrossoverScenes.FromSpyro1(geometry, "Test level", 99, liquids: liquids, levelKey: "gnastygnorc");
        AuthoredSurfaceKind? KindAt(float x, float y) => scene.Surfaces.First(f => f.Vertices[0].X == x && f.Vertices[0].Y == y).Kind;
        check(KindAt(1100, 1100) == AuthoredSurfaceKind.DeadlyWater && KindAt(1300, 1100) == AuthoredSurfaceKind.DeadlyWater,
            "hurt water: Spyro the Dragon's water comes with its level, deadly whatever its first parameter (a stream 30 units under its drawn tile too)");
        check(KindAt(1100, 1300) == AuthoredSurfaceKind.DeadlyOoze && KindAt(1300, 1300) == AuthoredSurfaceKind.DeadlyLava,
            $"hurt water: its ooze (second parameter 2) is deadly ooze; Gnasty Gnorc's lava texture deadly lava");
        check(KindAt(1500, 1100) is null && KindAt(1000, 1000) is null, "hurt water: drawn water over plain ground (safe in Spyro the Dragon) and the floor stay plain");
        check(scene.CollisionFaces is { Count: 2 } wet && wet.All(c => c.Kind == AuthoredSurfaceKind.DeadlyWater && c.Vertices.All(v => v.X >= 1500 && v.Y >= 1300)),
            "hurt water: liquid ground no face covers (under see-through water) comes as collision of its kind");
        check(scene.Spawn.X is < 1100 or > 1200 || scene.Spawn.Y is < 1100 or > 1200, "hurt water: Spyro starts on dry floor");
        // (2026-12-21) The colours a Spyro the Dragon level is lit with up close are the host's near ones, a triangle's corners in
        // their places; its colours for the near distance the host's far ones. And a level of the other two games shown in the
        // editor says its near colours are the ones up close.
        ColorRgba[] close = [new(208, 186, 153), new(200, 180, 150), new(190, 170, 140), new(180, 160, 130)], distant = [new(82, 183, 85), new(80, 180, 83), new(76, 170, 80), new(72, 160, 76)];
        var lit = new GeometryCandidate();
        lit.Polygons.Add(new([new(0, 0), new(400, 0), new(400, 400), new(0, 400)], [500, 500, 500, 500], 1, 0, 0, "hp", new(100, 120, 90), nearColors: distant, farColors: close, nativeUntexturedSentinel: false, nativePrimitiveSemiTransparent: false, nativeTextureId: 1));
        lit.Polygons.Add(new([new(400, 0), new(800, 0), new(800, 400)], [500, 500, 500], 1, 0, 1, "hp", new(100, 120, 90), nearColors: distant, farColors: close, cornerPointIndexes: [0, 0, 1, 2], nativeUntexturedSentinel: false, nativePrimitiveSemiTransparent: false, nativeTextureId: 1));
        var hosted = Spyro2CrossoverScenes.FromSpyro1(lit, "Test level", 99).Surfaces;
        check(hosted.Count == 2 && hosted[0].NearColors!.SequenceEqual(close) && hosted[0].FarColors!.SequenceEqual(distant) && hosted[1].NearColors!.SequenceEqual([close[0], close[2], close[3]]),
            "whole Spyro the Dragon levels: lit up close by the colours the game lights them with up close, not by those for the near distance");
        var own = SceneDocument.New("Own"); var viewed = own with { ViewOnlyGame = "Spyro 2" };
        check(viewed.ProjectGeometry().Polygons.All(p => p.NearColorsLightCloseUp) && !own.ProjectGeometry().Polygons.Any(p => p.NearColorsLightCloseUp),
            "a Spyro 2 or Year of the Dragon level shown in the editor is lit up close by its near colours, a Spyro the Dragon one by its far ones (as each game stores them)");
        var before = Spyro2CrossoverScenes.FromSpyro1(geometry, "Test level", 99);
        check(before.Surfaces.All(f => f.Kind is null) && before.CollisionFaces is null, "hurt water: without the level's liquid ground (as before 2026-11-29) no face had a kind");

        // ---- Into a Spyro 2 level of each kind: no deadly liquid is ever plain ground.
        (float X, float Y, float Z)[] deadly = [(1150, 1150, 500), (1350, 1150, 500), (1150, 1350, 500), (1350, 1350, 500), (1550, 1350, 480)];
        Spyro2Collision Built(byte[] entry, Spyro2NewGround g) => Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(entry), "x"), g), "x").Collision;
        Spyro2TerrainCompileResult Compile(byte[] entry, SceneDocument s, Spyro2TerrainCompileOptions? o = null) =>
            Spyro2TerrainCompiler.Compile(Level, entry, s, o ?? new(), 400_000, new HashSet<int> { 77 });
        bool Plain(Spyro2Collision col, float x, float y, float z) => At(col, x, y, z) is int i && col.KindByte(i) == Spyro2Collision.NoKind && !col.Triangle(i).Water;

        // 1. A level made without sinking ground (Glimmer...): since the drowning wish it is given deadly sinking ground and
        // Create BIN gives it Spyro's sinking (Spyro2SinkDeath): every deadly liquid is that ground, no fall height.
        byte[] glimmer = Synthetic.Entry();
        var sunk = Compile(glimmer, scene);
        var sunkCol = Built(glimmer, sunk.Ground);
        check(sunk.Ground.Kinds is [[8], [0, 1, 0]] && sunk.Ground.FallHeight is null && deadly.All(p => At(sunkCol, p.X, p.Y, p.Z) is int i && sunkCol.KindByte(i) == (0xC0 | 1)),
            "drowning: a level without sinking ground is given deadly sinking ground after its own kind; every deadly liquid is that ground (Spyro sinks), no fall height");
        // (2026-12-21) Each near face names the faces across its edges, so the game closes the hair-thin gap where one of two
        // neighbours is cut into smaller pieces up close: Spyro 2's and Year of the Dragon's way of writing them.
        List<byte[]> Written(Spyro2TerrainCompileResult of) =>
            [.. Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(glimmer), "x"), of.Ground), "x").Sectors.Select(s => { byte[] b = new byte[s.StoredBytes]; s.Write(b); return b; })];
        (int Shared, int Named) Neighbours(Spyro2TerrainCompileResult of) => Spyro.Editor.Core.Exporting.NativeFaceNeighbours.Count(Written(of), later: true);
        var named = Neighbours(sunk); (int Shared, int Named) unnamed; Spyro2TerrainCompileResult older;
        Spyro.Editor.Core.Exporting.NativeFaceNeighbours.Off = true; try { older = Compile(glimmer, scene); unnamed = Neighbours(older); } finally { Spyro.Editor.Core.Exporting.NativeFaceNeighbours.Off = false; }
        check(named.Shared >= 8 && named.Named == named.Shared && unnamed.Shared == named.Shared && unnamed.Named == 0 && Spyro.Editor.Core.Exporting.NativeFaceNeighbours.Strays(Written(sunk), later: true) == 0,
            $"new ground: every near face names the face across each edge they share ({named.Named} of {named.Shared}; the old way {unnamed.Named}), so no dashed lines show between them");
        var kept = Neighbours(older); byte[] mine = [.. sunk.Ground.Sectors];
        check(kept == named && ReferenceEquals(Spyro.Editor.Core.Exporting.NativeFaceNeighbours.Numbered(mine), mine),
            $"new ground: ground kept in a project from before that gets them when its level is written ({kept.Named} of {kept.Shared}); ground that has them stays as it is");
        // (2026-12-22) Which face is painted over which: the value the scene gives a face, in the bits where these two games' own faces have it.
        IEnumerable<uint> Last(Spyro2TerrainCompileResult of) => Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(glimmer), "x"), of.Ground), "x").Sectors
            .Select(s => { byte[] b = new byte[s.StoredBytes]; s.Write(b); return b; }).SelectMany(b => Enumerable.Range(0, b[22]).Select(i => BitConverter.ToUInt32(b, 28 + 4 * (b[16] + b[17] + b[20]) + 8 * (b[18] + b[21]) + 16 * i + 12)));
        var plainOrder = Last(sunk).ToList(); var ordered = Last(Compile(glimmer, scene with { Surfaces = [.. scene.Surfaces.Select(f => f with { Order = 5 })] })).ToList();
        check(plainOrder.Count > 0 && plainOrder.All(w => (w >> 7 & 7) == 0) && ordered.Count == plainOrder.Count && ordered.All(w => (w >> 7 & 7) == 5) && ordered.Select(w => w & ~0x380u).Order().SequenceEqual(plainOrder.Order()),
            $"new ground: a face keeps how much farther than it is the game takes it for when it paints ({ordered.Count} faces), and nothing else about it changes");
        check(Spyro2SinkDeath.Wanted(Level, sunk.Ground) && sunk.Report.Notes.Any(n => n.Contains("sinks under the surface", StringComparison.Ordinal)),
            "drowning: Create BIN gives the level Spyro's sinking, and the report says he sinks and loses a life");
        check(Plain(sunkCol, 1550, 1150, 500) && Plain(sunkCol, 1050, 1050, 500) && (MathF.Abs(sunk.Start.X - 1150) > 50 || MathF.Abs(sunk.Start.Y - 1150) > 50),
            "drowning: the safe drawn water and the floor stay ground Spyro walks on; he starts on dry floor");
        // As in the morning of 2026-11-29 (SinkEverywhere off): no collision there, the fall height just under it.
        var r = Compile(glimmer, scene, new() { SinkEverywhere = false });
        var col = Built(glimmer, r.Ground);
        check(deadly.All(p => At(col, p.X, p.Y, p.Z) is null), "hurt water: in a level without sinking ground no deadly liquid is plain ground: none has collision (Spyro falls into it)");
        check(Plain(col, 1550, 1150, 500) && Plain(col, 1050, 1050, 500), "hurt water: the safe drawn water and the floor are ground Spyro walks on");
        check(r.Ground.FallHeight is int fall && fall > 0 && fall <= (480 - 48) * 16 && fall <= (500 - 64) * 16 && r.Ground.Kinds is null,
            $"hurt water: the level's fall height lies just under the deadly liquids and under its other ground ({r.Ground.FallHeight / 16f:0.#})");
        check(r.Report.Notes.Any(n => n.Contains("cost Spyro a life", StringComparison.Ordinal)), "hurt water: the report says Spyro loses a life in them");
        check(MathF.Abs(r.Start.X - 1150) > 50 || MathF.Abs(r.Start.Y - 1150) > 50, "hurt water: Spyro's start is not in the water");
        byte[] exe = new byte[Spyro2FallHeights.Offset(Spyro2Levels.Count - 1) + 4];
        var edits = new Spyro2Edits();
        r.ApplyTo(edits.For(Level));
        byte[] written = Spyro2FallHeights.Write(exe, edits);
        check(Spyro2FallHeights.Read(written, 1) == r.Ground.FallHeight && Spyro2FallHeights.Read(exe, 1) == 0,
            "hurt water: Create BIN gives the level that fall height, above its own (Glimmer's 0)");
        var back = Spyro2Edits.FromJson(edits.ToJson()).Find(1)?.NewGround;
        check(back?.FallHeight == r.Ground.FallHeight, "hurt water: the fall height is kept in the edits file");
        // As before 2026-11-29 (KeepDeadly off): the deadly liquids were ground Spyro walked on.
        var old = Compile(glimmer, scene, new() { KeepDeadly = false });
        check(deadly.Take(4).All(p => Plain(Built(glimmer, old.Ground), p.X, p.Y, p.Z)) && old.Ground.FallHeight is null, "hurt water: the old way they were plain ground (what this fixes)");
        // Low ground (Artisans, Dry Canyon, Cliff Town lie near 0) is raised so the fall height stays over 0.
        var low = scene with { Surfaces = [.. scene.Surfaces.Select(f => f with { Vertices = [.. f.Vertices.Select(v => v with { Z = v.Z - 480 })] })],
            CollisionFaces = [.. scene.CollisionFaces!.Select(c => c with { Vertices = [.. c.Vertices.Select(v => v with { Z = v.Z - 480 })] })], Spawn = scene.Spawn with { Z = scene.Spawn.Z - 480 } };
        var lr = Compile(glimmer, low, new() { SinkEverywhere = false });
        check(lr.Ground.FallHeight is > 0 && lr.Report.Notes.Any(n => n.Contains("raised", StringComparison.Ordinal)), "hurt water: a ground near 0 is raised, the fall height under its deadly liquids over 0");
        // A deadly liquid over other ground (it would catch him) stays ground, and the report says so.
        var shelf = scene with { Surfaces = [.. scene.Surfaces, new AuthoredSurface("shelf", [new(1100, 1100, 400), new(1200, 1100, 400), new(1200, 1200, 400), new(1100, 1200, 400)], new ColorRgba(90, 90, 90), null)] };
        var sr = Compile(glimmer, shelf, new() { SinkEverywhere = false });
        check(At(Built(glimmer, sr.Ground), 1150, 1150, 500) is not null && At(Built(glimmer, sr.Ground), 1350, 1150, 500) is null && sr.Report.Notes.Any(n => n.Contains("lie over other ground", StringComparison.Ordinal)),
            "hurt water: a deadly liquid over other ground stays ground (said so); the others still cost a life");

        // 2. A level made with sinking ground only (Crystal Glacier, Scorch, Shady Oasis): its deadly kind is added.
        byte[] shady = Synthetic.Entry(sinkOnly: true);
        var sh = Compile(shady, scene);
        var shc = Built(shady, sh.Ground);
        check(sh.Ground.Kinds is { Count: 3 } k && k[2].SequenceEqual([0, 1, 0]) && sh.Ground.FallHeight is null,
            "hurt water: a level made with sinking ground gets Mystic Marsh's deadly sinking ground after its own kinds");
        check(deadly.All(p => At(shc, p.X, p.Y, p.Z) is int i && (shc.KindByte(i) & 0x3F) == 2), "hurt water: there every deadly liquid is that deadly sinking ground (Spyro sinks and loses a life)");
        check(Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(shady), "x"), sh.Ground), "x").Kinds.Count == 3,
            "hurt water: the level's kind list is written with it");

        // 3. A level with deadly sinking ground of its own (Mystic Marsh): its kinds as they are; lava burns where it can.
        byte[] marsh = Synthetic.Entry(grounds: true);
        var mm = Compile(marsh, scene);
        var mmc = Built(marsh, mm.Ground);
        check(mm.Ground.Kinds is null && deadly.Where(p => p != (1350, 1350, 500)).All(p => At(mmc, p.X, p.Y, p.Z) is int i && (mmc.KindByte(i) & 0x3F) == 2)
            && At(mmc, 1350, 1350, 500) is int lava && (mmc.KindByte(lava) & 0x3F) == 3, "hurt water: a level with its own deadly sinking ground uses it; the lava burns (its burning ground)");

        // 4. A level with burning ground only: lava burns; deadly water is the deadly sinking ground added (Spyro sinks).
        byte[] hot = Synthetic.Entry(hotOnly: true);
        var hr = Compile(hot, scene);
        var hc = Built(hot, hr.Ground);
        check(At(hc, 1350, 1350, 500) is int burn && (hc.KindByte(burn) & 0x3F) == 1 && At(hc, 1150, 1150, 500) is int sink && (hc.KindByte(sink) & 0x3F) == 2
            && hr.Ground.Kinds is [[8], [1, 0], [0, 1, 0]] && hr.Ground.FallHeight is null,
            "drowning: in a level with burning ground only, the lava burns and the deadly water is deadly sinking ground (Spyro sinks)");
        var hold = Compile(hot, scene, new() { SinkEverywhere = false });
        check(At(Built(hot, hold.Ground), 1150, 1150, 500) is null && hold.Ground.FallHeight is > 0, "hurt water: with SinkEverywhere off the deadly water costs a life by the fall height");

        // 4b. (2026-12-24, the owner: "there was a point that spyro was actually walking on water") A random level's liquids are
        // not deadly on Easy and Medium. In a level without ground that takes them (Glimmer) they cost a life as well, none is
        // plain ground; where the level sinks or swims Spyro they stay its own.
        var mild = scene with { CollisionFaces = null, Surfaces = [.. scene.Surfaces.Where(f => f.Kind is not null || f.Vertices[0].Y < 1300).Select(f => f.Kind is null ? f : f with { Kind = f.Kind == AuthoredSurfaceKind.DeadlyOoze ? AuthoredSurfaceKind.Ooze : f.Vertices[0].X < 1200 ? AuthoredSurfaceKind.SwimWater : AuthoredSurfaceKind.Water })] };
        (float X, float Y, float Z)[] wets = [(1150, 1150, 500), (1350, 1150, 500), (1150, 1350, 500)];
        foreach (var water in new[] { Spyro2WaterRule.Swim, Spyro2WaterRule.Sink })
        {
            var gm = Compile(glimmer, mild, new() { Water = water }); var gc = Built(glimmer, gm.Ground);
            check(wets.All(p => At(gc, p.X, p.Y, p.Z) is int i && gc.KindByte(i) == (0xC0 | 1)) && Plain(gc, 1050, 1050, 500) && Spyro2SinkDeath.Wanted(Level, gm.Ground)
                && !gm.Report.Notes.Any(n => n.Contains("walks on it", StringComparison.Ordinal)), $"water ({water}): in a level without water of its own Spyro sinks in a random level's sea, whatever the difficulty; none of it is ground");
        }
        var sm = Built(shady, Compile(shady, mild, new() { Water = Spyro2WaterRule.Swim }).Ground);
        check(wets.All(p => At(sm, p.X, p.Y, p.Z) is int i && (sm.KindByte(i) & 0x3F) == 1), "water: a level that sinks Spyro keeps its own sinking ground for liquids that are not deadly");
        var im = Built(Synthetic.Entry(water: true), Compile(Synthetic.Entry(water: true), mild, new() { Water = Spyro2WaterRule.Swim }).Ground);
        check(At(im, 1150, 1150, 500) is int pool && im.Triangle(pool).Water && At(im, 1350, 1150, 500) is int sea && im.Triangle(sea).Water && At(im, 1150, 1350, 500) is int mud && !im.Triangle(mud).Water && im.KindByte(mud) != Spyro2Collision.NoKind,
            "water: a level Spyro swims in keeps its water to swim in; its ooze, which it has no ground for, sinks him");

        // 5. A level Spyro swims in, Spyro 2's rule (a random level made there): its lakes swim; deadly water never does.
        byte[] idol = Synthetic.Entry(water: true);
        var mixed = scene with { Surfaces = [.. scene.Surfaces.Select(f => f.Vertices[0].X == 1500 && f.Vertices[0].Y == 1100 ? f with { Kind = AuthoredSurfaceKind.SwimWater } : f)] };
        var ir = Compile(idol, mixed, new() { Water = Spyro2WaterRule.Swim });
        var ic = Built(idol, ir.Ground);
        check(At(ic, 1550, 1150, 500) is int swim && ic.Triangle(swim).Water && deadly.All(p => At(ic, p.X, p.Y, p.Z) is int i && !ic.Triangle(i).Water && (ic.KindByte(i) & 0x3F) == ir.Ground.Kinds!.Count - 1),
            "drowning: where a lake and Spyro the Dragon's deadly water meet in a level Spyro swims in, the lake swims and the deadly water is deadly sinking ground");
        var sr2 = Compile(idol, scene);
        var sc2 = Built(idol, sr2.Ground);
        check(Enumerable.Range(0, sc2.Count).All(i => !sc2.Triangle(i).Water), "hurt water: Spyro the Dragon's level never swims, even in a level made with swimming water");
    }

    /// <summary>The collision triangle under (x, y) at height z (within 2 units), or null.</summary>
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
