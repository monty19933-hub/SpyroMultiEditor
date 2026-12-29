using System.Text.Json;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Checks against the user's Year of the Dragon disc (and the original Spyro the Dragon disc for carriers).</summary>
static class DiscBacked
{
    public static async Task<int> Run(string yotdPath, string usa, string workspace, string? reference)
    {
        int checks = 0;
        void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); checks++; }
        var disc = new YearOfTheDragonDisc(yotdPath);
        var levels = YearOfTheDragonLevels.Read(disc);
        Check(levels.Count == 37 && YearOfTheDragonLevels.ReadNames(disc.Executable()).SequenceEqual(levels.Select(l => l.Name)), "the level table reads back");

        // Every level's main area decodes, with collision and faces.
        foreach (var level in levels)
        {
            var d = YearOfTheDragonLevelData.Read(disc, level);
            Check(d.Sectors.Any(s => s.NearFaces.Count > 0) && d.Collision.Count > 0 && d.Textures.Count > 0 && d.SkyBackground != null, $"{level.Name} decodes");
            Console.WriteLine(Survey.Line(disc, level));
        }

        // Every homeworld doorway has the one marker that names its level.
        foreach (var level in levels.Where(l => YearOfTheDragonTerrainCompiler.DoorwayCount(l) > 0))
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level); var logic = YearOfTheDragonAreaData.Subfiles(entry, level.Name)[3];
            var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry); var file = YearOfTheDragonTerrainCompiler.Terrain(level, entry);
            var doors = YearOfTheDragonTerrainCompiler.Doorways(data, file);
            var marked = YearOfTheDragonTerrainCompiler.MarkerDoorways(data.Objects, doors, file, YearOfTheDragonEverythingNew.OwnWords(entry.AsSpan(logic.Offset, logic.Size).ToArray(), level.Name, 1));
            Check(marked.Count == doors.Count && marked.Values.Distinct().Count() == doors.Count, $"{level.Name}: each of its {doors.Count} doorways has its own marker");
        }

        // The game looks up a model for every object below class 768 in a table it never clears: none may be there without one of its own
        // area's (YearOfTheDragonForeign.InertClass). Its own discs leave out six objects of one class in two places.
        foreach (var level in levels)
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
            var release = YearOfTheDragonLevelWriter.Unlisted(level, entry).ToList();
            Check(release.All(o => o.Class == 0x0DC && (level.Index, o.Area) is (30, 2) or (33, 0)), $"{level.Name}: every object the game looks up a model for has one");
            if (level.Index is not (1 or 13)) continue;
            // Written with a fly-in, an animal of a keeper's taken out: the basket, its gems and the animal have a class it looks up none for.
            var edits = new YotdAreaEdits { Level = level.Index, Area = 0, AreaName = level.Name, FlyIn = true };
            var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
            foreach (var animal in data.Objects.Where(o => YearOfTheDragonClasses.Find(o.Class).Kind == "fodder")) edits.Objects.Add(new() { Index = animal.Index, Removed = true });
            var written = YearOfTheDragonExport.WriteLevel(disc, level, [edits], null);
            var after = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), written.Entry).Objects;
            string unlisted = string.Join(", ", YearOfTheDragonLevelWriter.Unlisted(level, written.Entry).Select(o => $"object {o.Index} of area {o.Area} (0x{o.Class:X3})"));
            int inert = after.Count(o => o.Class == YearOfTheDragonForeign.InertClass);
            // (Sunny Villa's animals have a keeper that brings them back to life, Bamboo Terrace's have none.)
            Check(unlisted == "" && inert - (YearOfTheDragonFlyIn.Slots + 1) is var animals && (level.Index == 1 ? animals > 0 : animals == 0),
                $"{level.Name} with a fly-in and its animals taken out: {(unlisted == "" ? "nothing" : unlisted)} the game would look up another level's model for ({inert} at rest)");
        }

        // What a new ground changes in how its people wait (YearOfTheDragonWaits, YearOfTheDragonDryStart): the release's code is known, and
        // none of it changes, only what the class table and the header name.
        byte[] Code(int level) => disc.WadEntry(levels[level].WadEntry + 1);
        byte[] shore = Code(YearOfTheDragonDryStart.Level), dry = YearOfTheDragonDryStart.Apply(shore, shore);
        Check(dry.Length == shore.Length + 0x800 && ReferenceEquals(YearOfTheDragonDryStart.Apply(dry, shore), dry), "Seashell Shore gets its dry start behind its code, once");
        YearOfTheDragonExport.CheckCode(shore, dry, "Seashell Shore");
        var asks = levels.Where(l => YearOfTheDragonWaits.AsksForPieces(Code(l.Index))).Select(l => l.Index).ToList();
        // Lines about what the old ground had: each is on the disc, and its recording is in the level's table.
        foreach (var said in YearOfTheDragonTalk.Table.GroupBy(r => r.Level))
        {
            var level = levels[said.Key];
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level), code = disc.WadEntry(level.WadEntry + 1);
            var (offset, size) = YearOfTheDragonAreaData.Subfiles(entry, level.Name)[new YearOfTheDragonArea(level, 0).LogicSubfile];
            byte[] logic = entry.AsSpan(offset, size).ToArray();
            var hashes = YearOfTheDragonTalk.Lines(logic, level.Name).Select(l => (l.Room, Spyro.Editor.Core.Spyro2.Spyro2Talk.Hash(logic.AsSpan(l.At + l.Head, l.Room)))).ToHashSet();
            var (_, quiet, changed) = YearOfTheDragonTalk.Apply(level.Index, level.Name, logic, code, Enumerable.Range(0, 8).ToHashSet());
            int muted = YearOfTheDragonTalk.Recordings(quiet).Count(r => r.Speaker == YearOfTheDragonTalk.Muted);
            YearOfTheDragonExport.CheckCode(code, quiet, level.Name);
            Check(said.All(r => hashes.Contains((r.Length, r.Hash))) && changed >= said.Count() && muted > 0, $"{level.Name}: its {said.Count()} lines are on the disc ({changed} places, {muted} recordings)");
        }
        // Who can ask for something new in the friends' levels, and who gives the eggs there (never a pine tree that names a goat's data).
        foreach (var (index, cls, many) in new[] { (6, 0x07E, 3), (15, 0x0A7, 6), (24, 0x087, 1) })
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, levels[index]);
            var (offset, size) = YearOfTheDragonAreaData.Subfiles(entry, levels[index].Name)[new YearOfTheDragonArea(levels[index], 0).LogicSubfile];
            byte[] logic = entry.AsSpan(offset, size).ToArray();
            var looks = Enumerable.Range(0, YearOfTheDragonLogicFile.Parse(logic, levels[index].Name).ObjectCount).Select(i => (Index: i, Look: YearOfTheDragonTasks.LookOf(logic, levels[index].Name, i))).Where(x => x.Look?.Class == cls).ToList();
            var givers = YearOfTheDragonTasks.Givers(logic, levels[index].Name);
            Check(looks.Count == many && givers.Keys.All(looks.Select(l => l.Index).Contains) && givers.Values.SelectMany(e => e).ToHashSet().IsSubsetOf([0, 1, 2]) && givers.Count > 0, $"{levels[index].Name}: {looks.Count} people ask, {givers.Count} give the level's eggs");
        }
        Check(new[] { 12, 13, 21, 22 }.All(asks.Contains), $"the levels whose people wait for a moving piece: {string.Join(", ", asks)}");
        foreach (var level in levels)
        {
            byte[] release = Code(level.Index), with = YearOfTheDragonWaits.AddRoutines(release, level.Name);
            var own = YearOfTheDragonForeignWriter.ClassTable(release, level.Name, out _); var named = YearOfTheDragonForeignWriter.ClassTable(with, level.Name, out _);
            int[] changed = [.. Enumerable.Range(0, own.Length).Where(c => own[c] != named[c])];
            Check(changed.SequenceEqual(level.Index switch { 19 => [0x43], 22 => [0x183], _ => Array.Empty<int>() }), $"{level.Name}: a routine of the editor's for {changed.Length} kind(s) of object");
            YearOfTheDragonExport.CheckCode(release, with, level.Name);
        }

        // Lost Fleet: the general decoder's distant meshes are the pinned reader's.
        var lostFleet = YearOfTheDragonLevels.Find("Lost Fleet");
        var lf = YearOfTheDragonLevelData.Read(disc, lostFleet);
        var pinned = YearOfTheDragonTerrain.LostFleetFarMeshes(disc);
        var general = YearOfTheDragonTerrain.FarMeshes(disc, lostFleet);
        Check(pinned.Count == general.Count && pinned.Zip(general).All(p => p.First.Sector == p.Second.Sector && p.First.Vertices.SequenceEqual(p.Second.Vertices) &&
            p.First.Colors.SequenceEqual(p.Second.Colors) && p.First.Faces.Count == p.Second.Faces.Count &&
            p.First.Faces.Zip(p.Second.Faces).All(f => f.First.Corners.SequenceEqual(f.Second.Corners) && f.First.Colors.SequenceEqual(f.Second.Colors))),
            "Lost Fleet's distant meshes match the pinned reader");
        Check(lf.GroundKinds.Count == 3 && lf.GroundKinds[0].Type == 1 && lf.Collision.Count(t => t.Kind == 0) == 477, "Lost Fleet's acid is its 477 hot collision triangles");
        Check(lf.SkyBackground == new ColorRgba(0x32, 0x24, 0xAB) && lf.Objects.Count == 227, "Lost Fleet's sky colour (the sky converter's) and its 227 objects");

        // Kill heights of the replaced levels (Artisans keeps Lost Fleet at its own heights).
        var exe = Spyro.Editor.Core.Universal.UniversalDiscImage.Read(usa).Exe;
        Check(YearOfTheDragonLevelImport.KillHeight(exe, 10) == 32 && YearOfTheDragonLevelImport.KillHeight(exe, 23) == 1000 &&
              YearOfTheDragonLevelImport.KillHeight(exe, 21) == 687.5f && YearOfTheDragonLevelImport.KillHeight(exe, 22) == 781.25f, "kill heights");

        // Lost Fleet into Artisans.
        var catalog = LevelCatalog.Load(workspace);
        string scratch = Path.Combine(Path.GetTempPath(), "yotd-import-smoke-" + Guid.NewGuid().ToString("N"));
        try
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = await YearOfTheDragonLevelImport.ImportAsync(yotdPath, lostFleet, usa, catalog, Survey.Binding(usa, catalog, "artisans"),
                new() { PictureFolder = scratch });
            foreach (string line in result.Report.Lines()) Console.WriteLine("  " + line);
            Console.WriteLine($"  imported in {watch.Elapsed.TotalSeconds:0}s");
            var scene = result.Scene;
            scene.Validate();
            Check(scene.Surfaces.Count == result.Report.Faces && scene.Surfaces.All(s => s.Material?.Image is { } p && File.Exists(p)), "every face has a written picture");
            Check(result.Report.NativeSectors <= 127 && result.Report.KeptTextures <= 127 && result.Report.Lift == 0, "within the sector and material limits, not raised");
            Check(scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.DeadlyOoze) >= 265, "the acid is deadly ooze");
            if (reference != null) checks += Compare(scene, JsonSerializer.Deserialize<SceneDocument>(File.ReadAllText(reference))!);
        }
        finally { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); }
        Console.WriteLine($"YOTD_IMPORT_DISC_OK checks={checks}");
        return 0;
    }

    static string Key(IEnumerable<Spyro.Editor.Core.Primitives.Vector3f> v) => string.Join(";", v.Select(p => $"{p.X},{p.Y},{p.Z}").Order(StringComparer.Ordinal));

    /// <summary>The hand-built Lost Fleet (lab faces + the holes step) against the import: same faces (corners in the
    /// same order), colours, sectors, sides and ground kinds; textures may differ by merge.</summary>
    static int Compare(SceneDocument imported, SceneDocument reference)
    {
        var refFaces = reference.Surfaces.Where(s => s.Sector != null).ToList();
        var byKey = imported.Surfaces.GroupBy(s => Key(s.Vertices)).ToDictionary(g => g.Key, g => g.ToList());
        int matched = 0, order = 0, colours = 0, sectors = 0, sides = 0, kinds = 0, waterOnly = 0;
        List<string> missing = [];
        foreach (var r in refFaces)
        {
            if (!byKey.TryGetValue(Key(r.Vertices), out var list) || list.Count == 0) { missing.Add(Key(r.Vertices)); continue; }
            var s = list.FirstOrDefault(x => x.Vertices.SequenceEqual(r.Vertices)) ?? list[0];
            list.Remove(s);
            matched++;
            if (s.Vertices.SequenceEqual(r.Vertices)) order++;
            if (s.NearColors!.SequenceEqual(r.NearColors!) && s.FarColors!.SequenceEqual(r.FarColors!)) colours++;
            if (s.Sector == r.Sector) sectors++;
            if (s.TwoSided == r.TwoSided && s.FrontReversed == r.FrontReversed) sides++;
            if (s.Kind == r.Kind) kinds++;
            else if (s.Kind == AuthoredSurfaceKind.Water && r.Kind == null) waterOnly++;
        }
        int extra = byKey.Values.Sum(l => l.Count);
        Console.WriteLine($"  reference: {refFaces.Count} Lost Fleet faces ({reference.Surfaces.Count - refFaces.Count} doorway frames not compared); import {imported.Surfaces.Count}");
        Console.WriteLine($"  matched {matched}, same corner order {order}, same colours {colours}, same sector {sectors}, same sides {sides}, same ground {kinds} ({waterOnly} water surfaces the hand build left solid); reference-only {missing.Count}, import-only {extra}");
        Console.WriteLine($"  reference far meshes {reference.FarMeshes?.Count ?? 0}, import {imported.FarMeshes?.Count ?? 0}; spawn ref ({reference.Spawn.X},{reference.Spawn.Y},{reference.Spawn.Z}) import ({imported.Spawn.X},{imported.Spawn.Y},{imported.Spawn.Z})");
        foreach (string m in missing.Take(5)) Console.WriteLine("    reference-only " + m);
        // The hand build left the five acid-edge faces whose collision carries Year of the Dragon's water bit (and no hot
        // flag) solid; the importer makes every water surface water.
        if (matched != refFaces.Count || extra != 0 || order != matched || colours != matched || sides != matched || matched - kinds != waterOnly || waterOnly != 5)
            throw new InvalidOperationException("The import differs from the hand-built Lost Fleet.");
        // Distant meshes: the reference took Year of the Dragon's own per sector; the import groups nothing in Lost Fleet.
        var refFar = reference.FarMeshes!.ToDictionary(m => m.Sector);
        int sameFar = imported.FarMeshes!.Count(m => refFar.TryGetValue(m.Sector, out var r) && r.Vertices.SequenceEqual(m.Vertices) && r.Colors.SequenceEqual(m.Colors) &&
            r.Faces.Count == m.Faces.Count && r.Faces.Zip(m.Faces).All(f => f.First.Corners.SequenceEqual(f.Second.Corners) && f.First.Colors.SequenceEqual(f.Second.Colors)));
        Console.WriteLine($"  distant meshes identical: {sameFar} of {refFar.Count}");
        if (sameFar != refFar.Count || imported.FarMeshes!.Count != refFar.Count) throw new InvalidOperationException("The distant meshes differ from the hand-built Lost Fleet.");
        return 7;
    }
}
