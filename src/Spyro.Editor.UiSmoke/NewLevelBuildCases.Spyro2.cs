using System.Text.Json;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;

/// <summary>New Level from Spyro 2 as the editor's Year of the Dragon command does it (<see cref="Spyro2LevelImport"/>), for
/// the emulator proof: SPYRO2_LEVEL names the Spyro 2 level ("Glimmer", "colossus" or its index), SPYRO2_PART the part
/// (whole, start or other; default whole), IMPORT_TARGET the retail level it replaces ("stonehill"), SPYRO2_DISC the Spyro
/// 2 disc. The target is Start-Blanked, keeps its own song, the imported terrain is applied and saved, then Fill In What the
/// Level Needs runs (SPYRO2_FILL=0 skips it) and the level is saved again. Writes spyro2-import.json (start, heading, the
/// added objects) into the output folder for the emulator scripts.</summary>
internal static partial class NewLevelBuildCases
{
    /// <summary>The editor's own command (Create › New Level from Spyro 2: Ripto's Rage!…) with SPYRO2_LEVEL, SPYRO2_PART,
    /// IMPORT_TARGET and SPYRO2_DISC as for spyro2-import: the disc is chosen as the window would, the command builds,
    /// saves and fills in; its summary names Spyro 2 and the swimming places. SPYRO2_DRAIN=1 ticks "Drain its water".</summary>
    private static void Spyro2Menu(MainWindow window)
    {
        string name = Environment.GetEnvironmentVariable("SPYRO2_LEVEL") ?? throw new InvalidOperationException("Set SPYRO2_LEVEL (a Spyro 2 level name).");
        string key = Environment.GetEnvironmentVariable("IMPORT_TARGET") ?? throw new InvalidOperationException("Set IMPORT_TARGET (the Spyro the Dragon level to replace).");
        string disc = Environment.GetEnvironmentVariable("SPYRO2_DISC") ?? throw new InvalidOperationException("Set SPYRO2_DISC (the Spyro 2 disc image).");
        var part = (Environment.GetEnvironmentVariable("SPYRO2_PART") ?? "whole").ToLowerInvariant() switch
        {
            "start" => Spyro2LevelPart.StartHalf, "other" => Spyro2LevelPart.OtherHalf, _ => Spyro2LevelPart.Whole,
        };
        var level = Spyro2Levels.Find(name);
        Spyro2DiscLocator.Configure(Workspace(window), disc);
        if (NewWorldDocument.IsWorldKey(key, out int worldLevel))
        {
            // A level of the new world (IMPORT_TARGET world71..world74): opened from the level picker, as the user does.
            var picker = Get<Avalonia.Controls.ComboBox>(window, "_levelJumpBox");
            picker.SelectedItem = picker.ItemsSource!.Cast<LevelDefinition>().First(l => l.Key == key); Pump(20);
            Wait(() => window.FreshSceneForTesting?.WorldLevelId == worldLevel, key + " opened from the picker", 120);
        }
        else Load(window, key);
        window.Spyro2LevelChoiceForTesting = () => new(level, part, false, Environment.GetEnvironmentVariable("SPYRO2_FILL") != "0",
            Drain: Environment.GetEnvironmentVariable("SPYRO2_DRAIN") == "1");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var task = (Task)Invoke(window, "NewLevelFromSpyro2Async")!;
        string last = "";
        Wait(() =>
        {
            string now = Status(window);
            if (now != last) { Console.WriteLine($"  [{clock.Elapsed.TotalSeconds,4:0}s] {now}"); last = now; }
            return task.IsCompleted;
        }, "New Level from Spyro 2", 1800);
        if (task.IsFaulted) throw task.Exception!.InnerException!;
        var scene = window.FreshSceneForTesting ?? throw new InvalidOperationException("No built level after the command: " + Status(window));
        var saved = SceneDocument.Read(SceneDocument.PathForTarget(Workspace(window).RootPath, key));
        if (saved.Surfaces.Count != scene.Surfaces.Count || saved.Surfaces.Count < 500 || saved.SourceGame != "Spyro 2")
            throw new InvalidOperationException($"The command did not save the imported level ({saved.Name}, {saved.Surfaces.Count} faces, from {saved.SourceGame}).");
        int swim = saved.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.SwimWater) + (saved.CollisionFaces?.Count(f => f.Kind == AuthoredSurfaceKind.SwimWater) ?? 0);
        Console.WriteLine($"saved {key} as {saved.Name}: {saved.Surfaces.Count} faces, {saved.Objects.Count} objects, from {saved.SourceGame}, {swim} swim-water faces, swims: {Spyro.Editor.Core.Exporting.NativeSwimming.Applies(saved)}");
        if (Environment.GetEnvironmentVariable("SPYRO2_DRAIN") == "1" && swim != 0) throw new InvalidOperationException("Drain its water left swim water in the level.");
        Console.WriteLine("status: " + Status(window));
        Console.WriteLine("NEW_LEVEL_SPYRO2_MENU_OK");
    }

    private static void Spyro2Import(MainWindow window, string outDir)
    {
        string name = Environment.GetEnvironmentVariable("SPYRO2_LEVEL") ?? throw new InvalidOperationException("Set SPYRO2_LEVEL (a Spyro 2 level name).");
        string key = Environment.GetEnvironmentVariable("IMPORT_TARGET") ?? throw new InvalidOperationException("Set IMPORT_TARGET (the Spyro the Dragon level to replace).");
        string disc = Environment.GetEnvironmentVariable("SPYRO2_DISC") ?? throw new InvalidOperationException("Set SPYRO2_DISC (the Spyro 2 disc image).");
        var part = (Environment.GetEnvironmentVariable("SPYRO2_PART") ?? "whole").ToLowerInvariant() switch
        {
            "start" => Spyro2LevelPart.StartHalf, "other" => Spyro2LevelPart.OtherHalf, _ => Spyro2LevelPart.Whole,
        };
        var level = Spyro2Levels.Find(name);

        StartBlank(window, key);
        var blank = window.FreshSceneForTesting ?? throw new InvalidOperationException($"{key} is not blank");
        var catalog = Get<LevelCatalog>(window, "_retailCatalog");
        var target = catalog.FindByKey(key)!;
        if (target.LevelId is >= 10 and <= 64) blank = blank with { MusicTrack = MusicTrackCatalog.GetNativeTrackId(target) };
        string usa = (string)Invoke(window, "ResolveTerrainTextureSourceImage", target)!;
        string pictures = Path.Combine(Workspace(window).RootPath, "custom-terrain-textures", Spyro2LevelImport.Slug(level));
        Console.WriteLine($"importing Spyro 2's {level.Name} ({part}) into {target.DisplayName}; pictures in {pictures}");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var import = Task.Run(() => Spyro2LevelImport.ImportAsync(disc, level, usa, catalog, blank.TargetBinding,
            new() { PictureFolder = pictures, Part = part }, new Progress<string>(m => { if (!m.StartsWith("Fitting", StringComparison.Ordinal)) Console.WriteLine($"  [{clock.Elapsed.TotalSeconds,4:0}s] {m}"); })));
        Wait(() => import.IsCompleted, "import " + level.Name, 1200);
        if (import.IsFaulted) throw import.Exception!.InnerException!;
        var result = import.Result;
        foreach (string line in result.Report.Lines()) Console.WriteLine("  " + line);
        ApplyScene(window, result.ApplyTo(blank));
        var saved = SceneDocument.Read(SceneDocument.PathForTarget(Workspace(window).RootPath, key));
        if (saved.Surfaces.Count != result.Scene.Surfaces.Count || saved.Surfaces.Count(s => s.NoCollision) != result.Scene.Surfaces.Count(s => s.NoCollision) ||
            (saved.CollisionFaces?.Count ?? 0) != (result.Scene.CollisionFaces?.Count ?? 0) || saved.Surfaces.Count(s => s.Kind != null) != result.Scene.Surfaces.Count(s => s.Kind != null))
            throw new InvalidOperationException("The saved scene lost faces, collision or ground kinds of the import.");
        Console.WriteLine($"saved {target.DisplayName} as {saved.Name}: {saved.Surfaces.Count} faces ({saved.Surfaces.Count(s => s.NoCollision)} drawn only), " +
            $"{saved.CollisionFaces?.Count ?? 0} undrawn collision faces, start ({saved.Spawn.X:0},{saved.Spawn.Y:0},{saved.Spawn.Z:0}) heading {saved.Heading}, music {saved.MusicTrack}");

        if (Environment.GetEnvironmentVariable("SPYRO2_FILL") != "0")
        {
            var fill = (Task)Invoke(window, "FillInLevelAsync", new MainWindow.LevelFillChoice(true, true, true, -1))!;
            Wait(() => fill.IsCompleted, "Fill In", 1800);
            if (fill.IsFaulted) throw fill.Exception!.InnerException!;
            Console.WriteLine("fill in: " + Status(window));
            Save(window);
        }
        var objects = Mobys(window).Where(m => m.IsAdded && !m.IsRemoved).ToList();
        foreach (var m in objects.Where(m => !m.IsGemLike))
            Console.WriteLine($"  {m.DisplayLabel,-30} ({m.Position.X:0},{m.Position.Y:0},{m.Position.Z:0}) yaw {m.YawByte}{(m.UniversalPathNodes is { } r ? $" route {r.Count} points" : "")}");
        Console.WriteLine($"  gems: {objects.Count(m => m.IsGemLike)}; treasure {objects.Sum(m => m.TreasureValue)}");
        var scene = window.FreshSceneForTesting!;
        File.WriteAllText(Path.Combine(outDir, "spyro2-import.json"), JsonSerializer.Serialize(new
        {
            level = level.Name, part = part.ToString(), target = key, levelId = target.LevelId, name = scene.Name,
            start = new[] { scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z }, heading = scene.Heading,
            objects = objects.Select(m => new { label = m.DisplayLabel, type = m.Type, x = m.Position.X, y = m.Position.Y, z = m.Position.Z, yaw = m.YawByte, gem = m.TreasureValue }),
            report = result.Report.Lines(),
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("NEW_LEVEL_SPYRO2_IMPORT_OK");
    }
}
