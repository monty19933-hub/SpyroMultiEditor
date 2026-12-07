using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Labs for Spyro the Dragon's liquids in Spyro 2 and Year of the Dragon levels (host water, 2026-11-30).
/// --host-liquids SPYRO2.bin YOTD.bin: every level's liquid textures (measured kind, see-through and blend) and texture count.</summary>
internal static class HostWaterLab
{
    public static int Liquids(string spyro2, string yotd)
    {
        static string Row(IReadOnlyList<YotdTerrainTexture> textures, IReadOnlyList<SurfaceRole?> kinds) =>
            string.Join(" ", Enumerable.Range(0, textures.Count).Where(t => kinds[t] != null || textures[t].SeeThrough)
                .Select(t => $"{t}:{(kinds[t]?.ToString() ?? "-")}{(textures[t].SeeThrough ? $":st{textures[t].Blend}" : "")}"));
        var disc = new Spyro2Disc(spyro2);
        foreach (var level in Spyro2Levels.All)
        {
            var data = Spyro2LevelData.Parse(level, Spyro2Levels.ReadEntry(disc, level));
            var kinds = Spyro2Looks.LiquidKinds(data.Textures.Count, data.Sectors, data.Collision, data.GroundKinds);
            Console.WriteLine($"S2 {level.Index,2} {level.Name,-22} textures {data.Textures.Count,3} liquids [{Row(data.Textures, kinds)}]");
        }
        var y = new YearOfTheDragonDisc(yotd);
        foreach (var level in YearOfTheDragonLevels.All)
        {
            YearOfTheDragonAreaData data;
            try { data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(y, level)); }
            catch (Exception e) { Console.WriteLine($"Y3 {level.Index,2} {level.Name,-22} unread: {e.Message}"); continue; }
            var kinds = Spyro2Looks.LiquidKinds(data.Textures.Count, data.Sectors, data.Collision, data.GroundKinds);
            Console.WriteLine($"Y3 {level.Index,2} {level.Name,-22} textures {data.Textures.Count,3} liquids [{Row(data.Textures, kinds)}]");
        }
        return 0;
    }

    /// <summary>--host-texture SPYRO2.bin YOTD.bin s2|y3 LEVEL TEXTURE...: the six pictures of level textures as stored.</summary>
    public static int Texture(string spyro2, string yotd, string game, string levelName, IEnumerable<int> ids)
    {
        IReadOnlyList<YotdTerrainTexture> textures;
        if (game == "s2") textures = Spyro2LevelData.Parse(Spyro2Levels.Find(levelName), Spyro2Levels.ReadEntry(new Spyro2Disc(spyro2), Spyro2Levels.Find(levelName))).Textures;
        else { var level = YearOfTheDragonLevels.Find(levelName); textures = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(new YearOfTheDragonDisc(yotd), level)).Textures; }
        foreach (int t in ids)
            Console.WriteLine($"{levelName} {t}: " + string.Join(" | ", textures[t].Quads.Select(q => $"d{q.Depth} u{q.Left}-{q.Right} v{q.Top}-{q.Bottom} page{q.Page:X2} clut{q.Clut:X4} f{q.Flags:X2}")));
        return 0;
    }

    /// <summary>--host-water-survey USA.bin REPO PROJECT: every Spyro the Dragon level's liquids as a scene for another game,
    /// before (hostLiquids off) and now: liquid faces, see-through ones, uncovered liquid drawn, unseen collision.</summary>
    public static int Survey(string usa, string repo, string project)
    {
        var catalog = LevelCatalog.Load(repo);
        foreach (var def in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64))
        {
            string path = Path.Combine(project, "editor-cache", def.Key + "-runtime-scene-editor-overlay.json");
            if (!File.Exists(path)) continue;
            var geometry = GeometryOverlayLoader.LoadFirstCandidate(path);
            var liquids = Spyro1Liquids.FromDisc(usa, def.SourceWadEntry, def.DisplayName);
            var before = Spyro2CrossoverScenes.FromSpyro1(geometry, def.DisplayName, def.SourceWadEntry, liquids: liquids, levelKey: def.Key, hostLiquids: false);
            var now = Spyro2CrossoverScenes.FromSpyro1(geometry, def.DisplayName, def.SourceWadEntry, liquids: liquids, levelKey: def.Key);
            int wetBefore = before.Surfaces.Count(f => f.Kind is { Type: 0 }), wetNow = now.Surfaces.Count(f => f.Kind is { Type: 0 });
            int clear = now.Surfaces.Count(f => f.Kind is { Type: 0 } && f.Id.Split(':').Length == 4 && !before.Surfaces.Any(b => b.Id == f.Id));
            int drawnLiquid = now.Surfaces.Count(f => f.Id.Contains(":liquid:"));
            var b0 = BlankGround.WithPlaces(before, 3); var b1 = BlankGround.WithPlaces(now, 3);
            int semi = geometry.Polygons.Count(p => p.NativePrimitiveSemiTransparent && !p.IsTerrainRemoved), semiWet = now.Surfaces.Count(f => f.Kind is { Type: 0 } && !f.Id.Contains(":liquid:") && !before.Surfaces.Any(b => b.Id == f.Id));
            var unc = now.Surfaces.Where(f => f.Id.Contains(":liquid:")).ToList();
            double area = unc.Sum(f => MathF.Abs((f.Vertices[1].X - f.Vertices[0].X) * (f.Vertices[2].Y - f.Vertices[0].Y) - (f.Vertices[2].X - f.Vertices[0].X) * (f.Vertices[1].Y - f.Vertices[0].Y)) / 2);
            Console.WriteLine($"   semi-transparent polygons {semi}, on liquid {semiWet}; uncovered liquid area {area:N0} (cells of 128: {area / 16384:N0}), z {(unc.Count > 0 ? $"{unc.Min(f => f.Vertices.Min(v => v.Z)):0}-{unc.Max(f => f.Vertices.Max(v => v.Z)):0}" : "-")}");
            Console.WriteLine($"{def.Key,-14} faces {before.Surfaces.Count,5} -> {now.Surfaces.Count,5}; liquid faces {wetBefore,5} -> {wetNow,5} (see-through {clear}, uncovered drawn {drawnLiquid}); unseen collision {before.CollisionFaces?.Count ?? 0} -> {now.CollisionFaces?.Count ?? 0}; places {b0.Doorways.Count} -> {b1.Doorways.Count}");
        }
        return 0;
    }

    /// <summary>--host-water SPYRO2.bin YOTD.bin USA.bin REPO PROJECT KEY s2|y3 LEVEL [out.bin]: a Spyro the Dragon level put in
    /// a level's place as the app does it; its liquid faces and the textures they took (kind, brought, see-through), the
    /// report's notes; with out.bin, the game built with it (Create BIN's export).</summary>
    public static int Host(string spyro2, string yotd, string usa, string repo, string project, string key, string game, string levelName, string? bin)
    {
        var catalog = LevelCatalog.Load(repo);
        var def = catalog.FindByKey(key) ?? throw new InvalidDataException("No Spyro the Dragon level " + key);
        string path = Path.Combine(project, "editor-cache", def.Key + "-runtime-scene-editor-overlay.json");
        var scene = Spyro2CrossoverScenes.FromSpyro1(GeometryOverlayLoader.LoadFirstCandidate(path), def.DisplayName, def.SourceWadEntry,
            liquids: Spyro1Liquids.FromDisc(usa, def.SourceWadEntry, def.DisplayName), levelKey: def.Key);
        if (game == "s2")
        {
            var disc = new Spyro2Disc(spyro2);
            var level = Spyro2Levels.Find(levelName);
            var r = Spyro2TerrainCompiler.Compile(disc, level, scene, new Spyro2TerrainCompileOptions
            {
                MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = Spyro2WaterRule.Sink, Name = $"Spyro the Dragon's {def.DisplayName}",
                MaterialPicture = Spyro2TerrainCompiler.Pictures(usa),
            });
            Report(r.Report.Liquids, r.Report.Notes, r.Report.Faces);
            Console.WriteLine($"start {r.Start.X:0},{r.Start.Y:0},{r.Start.Z:0}; brought textures {r.Ground.Pictures?.Count ?? 0} patches; kinds {(r.Ground.Kinds is { } k ? string.Join(" ", k.Select(x => string.Join(",", x))) : "own")}");
            Sinks(Spyro2Collision.Read(r.Ground.Collision, 0, level.Name), r.Ground.Kinds, r.Start);
            if (bin is not null)
            {
                var edits = new Spyro2Edits();
                r.ApplyTo(edits.For(level));
                var built = Spyro2Export.Build(spyro2, edits, bin, new Spyro2ExportOptions { AllowGemTotalChange = true });
                Console.WriteLine($"built {built.BinPath}");
            }
        }
        else
        {
            var disc = new YearOfTheDragonDisc(yotd);
            var level = YearOfTheDragonLevels.Find(levelName);
            int doors = YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Homeworld ? YearOfTheDragonHomeworlds.Places(level) : YearOfTheDragonAreas.SubAreaCount(level);
            var made = BlankGround.WithPlaces(scene, doors);
            Console.WriteLine($"doorway places {made.Doorways.Count} of {doors}");
            var r = YearOfTheDragonTerrainCompiler.Compile(disc, level, made.Scene, new YotdTerrainCompileOptions
            {
                MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = 1, Name = $"Spyro the Dragon's {def.DisplayName}", Water = Spyro2WaterRule.Sink,
                Doorways = YearOfTheDragonSubDoorways.Places(level, made),
            });
            Report(r.Report.Liquids, r.Report.Notes, r.Report.Faces);
            Console.WriteLine($"start {r.Start.X:0},{r.Start.Y:0},{r.Start.Z:0}; brought textures {r.Ground.Pictures?.Count ?? 0} patches; sub doors {r.Ground.SubDoors?.Count ?? 0}; kinds {(r.Ground.Kinds is { } k ? string.Join(" ", k.Select(x => string.Join(",", x))) : "own")}");
            foreach (var row in r.Ground.SubDoors ?? []) Console.WriteLine($"SUBDOOR area {row[0]} back {row[1] / 16f:0},{row[2] / 16f:0},{row[3] / 16f:0} box {row[5] / 16f:0},{row[6] / 16f:0},{row[7] / 16f:0}");
            // Each sub-area's way back (its portal to the main area: the trigger box's middle, the way in), as the game has it.
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
            var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
            foreach (var p in YearOfTheDragonSubDoorways.Portals(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), level.Name).Where(p => p.Words[YearOfTheDragonSubDoorways.WOwn] > 0 && p.Words[YearOfTheDragonSubDoorways.WTo] == 0))
                Console.WriteLine($"SUBEXIT area {p.Words[YearOfTheDragonSubDoorways.WOwn]} box {p.Words[0] / 16f:0},{p.Words[1] / 16f:0},{p.Words[2] / 16f:0} half {p.Words[3] / 16f:0}x{p.Words[4] / 16f:0} turn {p.Words[5]} back {p.Words[6] / 16f:0},{p.Words[7] / 16f:0},{p.Words[8] / 16f:0}");
            Sinks(Spyro2Collision.Read(r.Ground.Collision, 0, level.Name), r.Ground.Kinds, r.Start);
            if (bin is not null)
            {
                var edits = new YotdEdits();
                r.ApplyTo(edits.For(new YearOfTheDragonArea(level, 0)));
                var built = YearOfTheDragonExport.Build(yotd, edits, bin);
                Console.WriteLine($"built {built.BinPath}");
            }
        }
        return 0;
    }

    private static void Report(IReadOnlyList<(int Face, SurfaceRole Wanted, SurfaceRole? Shown, bool Brought)> liquids, IReadOnlyList<string> notes, int faces)
    {
        Console.WriteLine($"faces {faces}; liquid faces {liquids.Count}: " + string.Join("; ", liquids.GroupBy(l => (l.Wanted, l.Shown, l.Brought)).Select(g => $"{g.Key.Wanted}->{g.Key.Shown?.ToString() ?? "ground"}{(g.Key.Brought ? " (brought)" : "")} {g.Count()}")));
        foreach (var n in notes) Console.WriteLine("  note: " + n);
    }

    /// <summary>Deadly sinking triangles with flat plain floor beside them (where to walk in, for the emulator).</summary>
    private static void Sinks(Spyro2Collision col, List<int[]>? kinds, Spyro.Editor.Core.Primitives.Vector3f start)
    {
        var dry = new List<Spyro.Editor.Core.Primitives.Vector3f>(); var wet = new List<Spyro.Editor.Core.Primitives.Vector3f>();
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, w) = col.Triangle(i);
            var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
            float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
            if (l == 0 || MathF.Abs(n.Z) / l < 0.95f) continue;
            var m = new Spyro.Editor.Core.Primitives.Vector3f((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
            int kb = col.KindByte(i), k = kb & 0x3F;
            if (kb != Spyro2Collision.NoKind && kinds is not null && k < kinds.Count && kinds[k] is [0, not 0, ..]) wet.Add(m); else if (kb == Spyro2Collision.NoKind && !w) dry.Add(m);
        }
        int shown = 0;
        foreach (var m in wet.Where((_, k) => k % Math.Max(1, wet.Count / 40) == 0))
        {
            var near = dry.Where(q => MathF.Abs(q.Z - m.Z) < 48 && MathF.Abs(q.X - m.X) < 200 && MathF.Abs(q.Y - m.Y) < 200).OrderBy(q => (q.X - m.X) * (q.X - m.X) + (q.Y - m.Y) * (q.Y - m.Y)).Cast<Spyro.Editor.Core.Primitives.Vector3f?>().FirstOrDefault();
            if (near is { } s && shown++ < 12) Console.WriteLine($"SINK shore {s.X:0},{s.Y:0},{s.Z:0} wet {m.X:0},{m.Y:0},{m.Z:0} dist {MathF.Sqrt((s.X - start.X) * (s.X - start.X) + (s.Y - start.Y) * (s.Y - start.Y)):0}");
        }
        Console.WriteLine($"deadly sinking ground: {wet.Count} flat triangles");
    }

    /// <summary>--host-upgrade s2|y3 DISC EDITS.json [out.bin]: an edits file made before Spyro drowned in every level (holes
    /// and a fall height): each old ground before and after Create BIN's upgrade (kinds, fall height, triangles); with
    /// out.bin, the game built from it (Create BIN's export, which upgrades it).</summary>
    public static int Upgrade(string game, string discPath, string editsPath, string? bin)
    {
        static string Kinds(List<int[]>? k) => k is null ? "own" : string.Join(" ", k.Select(r => string.Join(",", r)));
        if (game == "s2")
        {
            var disc = new Spyro2Disc(discPath);
            var edits = Spyro2Edits.Read(editsPath);
            var up = Spyro2Export.UpgradeOldGrounds(disc, edits);
            foreach (var l in edits.Levels.Where(l => l.NewGround is { IsEmpty: false }))
            {
                var a = l.NewGround!; var b = up.Levels.First(x => x.Level == l.Level && x.NewGround is not null).NewGround!;
                Console.WriteLine($"{Spyro2Levels.All[l.Level].Name}: {a.Name}: before fall {a.FallHeight?.ToString() ?? "own"} kinds {Kinds(a.Kinds)} triangles {a.Triangles}; after fall {b.FallHeight?.ToString() ?? "own"} kinds {Kinds(b.Kinds)} triangles {b.Triangles}; upgraded {!ReferenceEquals(edits, up) && a.Triangles != b.Triangles}");
                if (b.Kinds is not null) Sinks(Spyro2Collision.Read(b.Collision, 0, "ground"), b.Kinds, l.Start?.Position ?? new(0, 0, 0));
                if (b.Kinds is not null && Environment.GetEnvironmentVariable("HW_DEBUG") == "1")
                {
                    var oc = Spyro2Collision.Read(a.Collision, 0, "old"); var nc = Spyro2Collision.Read(b.Collision, 0, "new");
                    var olds = Enumerable.Range(0, oc.Count).Select(i => oc.Triangle(i)).Select(t => ((t.A.X + t.B.X + t.C.X) / 3, (t.A.Y + t.B.Y + t.C.Y) / 3, (t.A.Z + t.B.Z + t.C.Z) / 3)).ToHashSet();
                    int dup = 0, deadly = 0;
                    for (int i = 0; i < nc.Count; i++)
                    {
                        int k = nc.KindByte(i) & 0x3F; if (nc.KindByte(i) == Spyro2Collision.NoKind || k >= b.Kinds.Count || b.Kinds[k] is not [0, not 0, ..]) continue;
                        deadly++; var t = nc.Triangle(i); if (olds.Contains(((t.A.X + t.B.X + t.C.X) / 3, (t.A.Y + t.B.Y + t.C.Y) / 3, (t.A.Z + t.B.Z + t.C.Z) / 3))) dup++;
                    }
                    Console.WriteLine($"DEBUG deadly {deadly} of {nc.Count}, same as an old one {dup}; old {oc.Count}");
                }
            }
            if (bin is not null) Console.WriteLine($"built {Spyro2Export.Build(discPath, edits, bin, new Spyro2ExportOptions { AllowGemTotalChange = true }).BinPath}");
        }
        else
        {
            var disc = new YearOfTheDragonDisc(discPath);
            var edits = YotdEdits.Read(editsPath);
            var up = YearOfTheDragonExport.UpgradeOldGrounds(disc, edits);
            foreach (var l in edits.Areas.Where(l => l.Area == 0 && l.NewGround is { IsEmpty: false }))
            {
                var a = l.NewGround!; var b = up.Areas.First(x => x.Level == l.Level && x.Area == 0 && x.NewGround is not null).NewGround!;
                Console.WriteLine($"{YearOfTheDragonLevels.All[l.Level].Name}: {a.Name}: before fall {a.FallHeight?.ToString() ?? "own"} kinds {Kinds(a.Kinds)} triangles {a.Triangles}; after fall {b.FallHeight?.ToString() ?? "own"} kinds {Kinds(b.Kinds)} triangles {b.Triangles}");
                if (b.Kinds is not null) Sinks(Spyro2Collision.Read(b.Collision, 0, "ground"), b.Kinds, new(0, 0, 0));
            }
            if (bin is not null) Console.WriteLine($"built {YearOfTheDragonExport.Build(discPath, edits, bin).BinPath}");
        }
        return 0;
    }

    /// <summary>--host-places YOTD.bin USA.bin REPO PROJECT LEVEL: every Spyro the Dragon level put in a Year of the Dragon
    /// level's place as the app does it: its sub-area doorway places (platforms among them) and whether the compile takes
    /// it (Spyro reaches every doorway from his start) or why not.</summary>
    public static int Places(string yotd, string usa, string repo, string project, string levelName)
    {
        var catalog = LevelCatalog.Load(repo);
        var disc = new YearOfTheDragonDisc(yotd);
        var level = YearOfTheDragonLevels.Find(levelName);
        int doors = YearOfTheDragonAreas.SubAreaCount(level), took = 0, room = 0;
        foreach (var def in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64))
        {
            string path = Path.Combine(project, "editor-cache", def.Key + "-runtime-scene-editor-overlay.json");
            if (!File.Exists(path)) continue;
            var scene = Spyro2CrossoverScenes.FromSpyro1(GeometryOverlayLoader.LoadFirstCandidate(path), def.DisplayName, def.SourceWadEntry,
                liquids: Spyro1Liquids.FromDisc(usa, def.SourceWadEntry, def.DisplayName), levelKey: def.Key);
            var made = BlankGround.WithPlaces(scene, doors);
            int platforms = made.Scene.Surfaces.Count(f => f.Id.EndsWith(":top", StringComparison.Ordinal) && f.Id.StartsWith("platform:", StringComparison.Ordinal));
            string verdict;
            if (made.Doorways.Count < doors) verdict = "no room";
            else
            {
                room++;
                try
                {
                    var r = YearOfTheDragonTerrainCompiler.Compile(disc, level, made.Scene, new YotdTerrainCompileOptions
                    {
                        MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = 1, Name = $"Spyro the Dragon's {def.DisplayName}", Water = Spyro2WaterRule.Sink,
                        Doorways = YearOfTheDragonSubDoorways.Places(level, made),
                    });
                    verdict = $"TAKES ({r.Ground.SubDoors?.Count ?? 0} doorways)"; took++;
                }
                catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException) { verdict = "refused: " + e.Message; }
            }
            Console.WriteLine($"{def.Key,-14} places {made.Doorways.Count} of {doors} (platforms {platforms}): {verdict}");
        }
        Console.WriteLine($"PLACES {room} levels with room, {took} taken, in {level.Name}");
        return 0;
    }
}
