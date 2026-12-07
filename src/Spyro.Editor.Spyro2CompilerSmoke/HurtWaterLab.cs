using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Spyro2CompilerSmoke;

/// <summary>Research for Spyro the Dragon's liquids in Spyro 2 and Year of the Dragon levels (hurt water): the hosts'
/// ground kinds, the pieces of Spyro they carry and their fall heights; Spyro the Dragon's liquid collision by kind.</summary>
internal static class HurtWaterLab
{
    /// <summary>--hurt-hosts SPYRO2.bin YOTD.bin: every level's kinds, Spyro pieces, fall height, swimming water.</summary>
    public static int Hosts(string spyro2, string yotd)
    {
        var disc = new Spyro2Disc(spyro2);
        byte[] exe = disc.Executable();
        foreach (var level in Spyro2Levels.All)
        {
            byte[] entry = Spyro2Levels.ReadEntry(disc, level);
            var subs = Spyro2LevelData.Subfile(entry, level.Name);
            var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
            var pieces = Pieces(entry, subs[2].Offset);
            Console.WriteLine($"S2 {level.Index,2} {level.Name,-22} fall {Spyro2FallHeights.Read(exe, level.Index) / 16f,7:0.#} swims {Spyro2TerrainWriter.Grounds(file).Contains(Spyro2Ground.Water),-5} " +
                $"kinds [{string.Join(" ", file.Kinds.Select(k => $"{k.Type}({string.Join(",", k.Parameters)})"))}] pieces [{string.Join(",", pieces.Select(p => $"{p.Id}:{p.Length}:{p.Hash}"))}]");
        }
        var y = new YearOfTheDragonDisc(yotd);
        byte[] yexe = y.Executable();
        foreach (var level in YearOfTheDragonLevels.All)
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(y, level);
            string refusal = YearOfTheDragonTerrainCompiler.Refusal(level, entry) is { } r ? "refused" : "takes";
            YearOfTheDragonTerrainFile file;
            try { file = YearOfTheDragonTerrainCompiler.Terrain(level, entry); }
            catch (Exception e) { Console.WriteLine($"Y3 {level.Index,2} {level.Name,-22} {refusal} unread: {e.Message}"); continue; }
            var pieces = YearOfTheDragonTerrainCompiler.SpyroPieces(entry);
            Console.WriteLine($"Y3 {level.Index,2} {level.Name,-22} {refusal,-7} fall {string.Join("/", Enumerable.Range(0, 4).Select(a => $"{YearOfTheDragonTerrainCompiler.FallHeight(yexe, level, a):0.#}"))} swims {YearOfTheDragonTerrainCompiler.Swims(entry, file)} " +
                $"kinds [{string.Join(" ", file.Kinds.Select(k => $"{k.Type}({string.Join(",", k.Parameters)})"))}] pieces [{string.Join(",", pieces)}]");
        }
        return 0;
    }

    private static List<(int Id, int Length, string Hash)> Pieces(byte[] entry, int at)
    {
        List<(int, int, string)> ids = [];
        for (int k = 0; k < 128 && at > 0 && at + 8 <= entry.Length; k++)
        {
            int id = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at)), length = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at + 4));
            if (id == -1 || length <= 0 || length > 0x40000) break;
            ids.Add((id, length, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(entry.AsSpan(at + 8, length)))[..6]));
            at += 8 + length;
        }
        return ids;
    }

    /// <summary>--hurt-spyro1 USA.bin repo: every Spyro the Dragon level's liquid collision by kind (triangles, area, heights)
    /// and whether other (solid) collision lies under it.</summary>
    public static int Spyro1(string usa, string repo)
    {
        var image = UniversalDiscImage.Read(usa);
        var catalog = LevelCatalog.Load(repo);
        foreach (var def in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64))
        {
            NativeTerrainSurfaceSourceData surfaces;
            try
            {
                var data = new UniversalLevelData(image.EntryBytes(def.SourceWadEntry));
                var (offset, length) = data.Subfiles()[1];
                surfaces = PortalSourceDataLocator.ParseTerrainSurfaces(data.Bytes.AsSpan(offset, length).ToArray(), offset, def.Key, def.DisplayName);
            }
            catch (Exception e) { Console.WriteLine($"S1 {def.Key,-14} unread: {e.Message}"); continue; }
            var tris = surfaces.CollisionSurfaceTriangles;
            var liquid = tris.Where(t => t.HasSpecialSurface && t.SurfaceType == 0).ToList();
            var solid = tris.Where(t => !(t.HasSpecialSurface && t.SurfaceType is 0 or 5 or 6)).ToList();
            static float Z(NativeCollisionSurfaceTriangle t) => (t.P1.Z + t.P2.Z + t.P3.Z) / 3f;
            static float Area(NativeCollisionSurfaceTriangle t)
            {
                float ax = t.P2.X - t.P1.X, ay = t.P2.Y - t.P1.Y, bx = t.P3.X - t.P1.X, by = t.P3.Y - t.P1.Y;
                return MathF.Abs(ax * by - ay * bx) / 2;
            }
            float solidLow = solid.Count == 0 ? 0 : solid.Min(t => MathF.Min(t.P1.Z, MathF.Min(t.P2.Z, t.P3.Z)));
            var groups = liquid.GroupBy(t => (t.Param1, t.Param2)).OrderBy(g => g.Key);
            // Liquid with solid floor under it (some solid triangle's middle lies under a liquid triangle's footprint, lower).
            int under = 0;
            foreach (var t in liquid)
            {
                float minx = MathF.Min(t.P1.X, MathF.Min(t.P2.X, t.P3.X)), maxx = MathF.Max(t.P1.X, MathF.Max(t.P2.X, t.P3.X));
                float miny = MathF.Min(t.P1.Y, MathF.Min(t.P2.Y, t.P3.Y)), maxy = MathF.Max(t.P1.Y, MathF.Max(t.P2.Y, t.P3.Y));
                float z = Z(t);
                if (solid.Any(s => { float cx = (s.P1.X + s.P2.X + s.P3.X) / 3, cy = (s.P1.Y + s.P2.Y + s.P3.Y) / 3; return cx >= minx && cx <= maxx && cy >= miny && cy <= maxy && Z(s) < z - 8; })) under++;
            }
            Console.WriteLine($"S1 {def.LevelId,2} {def.Key,-14} {tris.Count,5} tris, solid low {solidLow,6:0}; liquid {liquid.Count,4} ({under} over lower solid): " +
                string.Join("; ", groups.Select(g => $"p1={g.Key.Param1} p2={g.Key.Param2} n={g.Count()} area={g.Sum(Area):0} z={g.Min(Z):0}..{g.Max(Z):0}")) +
                " | other kinds: " + string.Join(",", tris.Where(t => t.HasSpecialSurface && t.SurfaceType != 0).GroupBy(t => t.SurfaceType).Select(g => $"{g.Key}x{g.Count()}")));
        }
        return 0;
    }

    /// <summary>--drown-spyro1 USA.bin repo KEY: a Spyro the Dragon level's own liquid ground (game units / 16, as the game
    /// keeps it) with flat solid ground beside it, by kind (first, second parameter): where to walk Spyro into its water in
    /// the game itself (the emulator study of its drowning).</summary>
    public static int Shores(string usa, string repo, string key)
    {
        var image = UniversalDiscImage.Read(usa);
        var def = LevelCatalog.Load(repo).FindByKey(key) ?? throw new InvalidDataException("No level " + key);
        var data = new UniversalLevelData(image.EntryBytes(def.SourceWadEntry));
        var (offset, length) = data.Subfiles()[1];
        var tris = PortalSourceDataLocator.ParseTerrainSurfaces(data.Bytes.AsSpan(offset, length).ToArray(), offset, def.Key, def.DisplayName).CollisionSurfaceTriangles;
        static (float X, float Y, float Z) Mid(NativeCollisionSurfaceTriangle t) => ((t.P1.X + t.P2.X + t.P3.X) / 3, (t.P1.Y + t.P2.Y + t.P3.Y) / 3, (t.P1.Z + t.P2.Z + t.P3.Z) / 3);
        static bool Flat(NativeCollisionSurfaceTriangle t) => MathF.Max(t.P1.Z, MathF.Max(t.P2.Z, t.P3.Z)) - MathF.Min(t.P1.Z, MathF.Min(t.P2.Z, t.P3.Z)) < 4;
        var dry = tris.Where(t => !t.HasSpecialSurface && Flat(t)).Select(Mid).ToList();
        foreach (var g in tris.Where(t => t.HasSpecialSurface && t.SurfaceType == 0).GroupBy(t => (t.Param1, t.Param2)))
        {
            int shown = 0;
            foreach (var t in g.Where((_, k) => k % Math.Max(1, g.Count() / 60) == 0))
            {
                var m = Mid(t);
                var near = dry.Where(q => MathF.Abs(q.Z - m.Z) < 64 && MathF.Abs(q.X - m.X) < 200 && MathF.Abs(q.Y - m.Y) < 200).OrderBy(q => (q.X - m.X) * (q.X - m.X) + (q.Y - m.Y) * (q.Y - m.Y)).Cast<(float X, float Y, float Z)?>().FirstOrDefault();
                if (near is { } s && shown++ < 10) Console.WriteLine($"LIQUID p1={g.Key.Param1} p2={g.Key.Param2} shore {s.X:0},{s.Y:0},{s.Z:0} wet {m.X:0},{m.Y:0},{m.Z:0}");
            }
        }
        return 0;
    }

    /// <summary>--hurt-spots edits.json LEVEL: the new ground's kinds, pieces and where its kinded collision lies (editor
    /// units: centre of each triangle, its kind), nearest Spyro's start first.</summary>
    public static int Spots(string discPath, string editsPath, string levelName)
    {
        var disc = new Spyro2Disc(discPath);
        var level = Spyro2Levels.Find(levelName);
        var le = Spyro2Edits.Read(editsPath).Find(level.Index) ?? throw new InvalidDataException("no edits for " + level.Name);
        var g = le.NewGround ?? throw new InvalidDataException("no new ground");
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var col = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name), g), level.Name).Collision;
        Console.WriteLine($"kinds {(g.Kinds is null ? "own" : string.Join(" ", g.Kinds.Select(k => $"{k[0]}({string.Join(",", k.Skip(1))})")))}; fall height {(g.FallHeight is int f ? f / 16f : "own")}; start {le.Start?.Position}");
        var start = le.Start?.Position ?? new(0, 0, 0);
        var list = new List<(float D, string Line)>();
        for (int i = 0; i < col.Count; i++)
        {
            int k = col.KindByte(i);
            if (k == Spyro2Collision.NoKind) continue;
            var (a, b, c, w) = col.Triangle(i);
            var m = new Spyro.Editor.Core.Primitives.Vector3f((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
            float d = MathF.Sqrt((m.X - start.X) * (m.X - start.X) + (m.Y - start.Y) * (m.Y - start.Y));
            list.Add((d, $"{m.X:0} {m.Y:0} {m.Z:0} kind {k & 0x3F} dist {d:0}"));
        }
        Console.WriteLine($"{list.Count} kinded triangles");
        // Shore points: for kinded triangles, the nearest flat plain floor within 240 units across and 48 up or down.
        var plain = new List<Spyro.Editor.Core.Primitives.Vector3f>();
        for (int i = 0; i < col.Count; i++)
        {
            if (col.KindByte(i) != Spyro2Collision.NoKind) continue;
            var (a, b, c, _) = col.Triangle(i);
            var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
            float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
            if (l == 0 || MathF.Abs(n.Z) / l < 0.95f) continue;
            plain.Add(new((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3));
        }
        // Swimming water (the water bit) with flat ground beside it.
        var swim = new List<Spyro.Editor.Core.Primitives.Vector3f>();
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, w) = col.Triangle(i);
            if (w) swim.Add(new((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3));
        }
        Console.WriteLine($"{swim.Count} swimming water triangles");
        foreach (var p in swim.Where((_, k) => k % Math.Max(1, swim.Count / 12) == 0))
        {
            var shore = plain.Where(q => MathF.Abs(q.Z - p.Z) < 64 && MathF.Abs(q.X - p.X) < 300 && MathF.Abs(q.Y - p.Y) < 300)
                .OrderBy(q => (q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y)).Cast<Spyro.Editor.Core.Primitives.Vector3f?>().FirstOrDefault();
            Console.WriteLine($"SWIM {(shore is { } sh ? $"{sh.X:0} {sh.Y:0} {sh.Z:0}" : "-")} -> WET {p.X:0} {p.Y:0} {p.Z:0}");
        }
        foreach (var (_, line) in list.OrderBy(x => x.D).Take(200).Where((_, k) => k % 10 == 0))
        {
            var p = line.Split(' ').Take(3).Select(float.Parse).ToArray();
            var shore = plain.Where(q => MathF.Abs(q.Z - p[2]) < 48 && MathF.Abs(q.X - p[0]) < 240 && MathF.Abs(q.Y - p[1]) < 240)
                .OrderBy(q => (q.X - p[0]) * (q.X - p[0]) + (q.Y - p[1]) * (q.Y - p[1])).Cast<Spyro.Editor.Core.Primitives.Vector3f?>().FirstOrDefault();
            if (shore is { } sh) Console.WriteLine($"SHORE {sh.X:0} {sh.Y:0} {sh.Z:0} -> WET {p[0]:0} {p[1]:0} {p[2]:0}");
        }
        foreach (var (_, line) in list.OrderBy(x => x.D).Take(int.TryParse(Environment.GetEnvironmentVariable("SPOTS"), out int n) ? n : 20)) Console.WriteLine(line);
        return 0;
    }
}
