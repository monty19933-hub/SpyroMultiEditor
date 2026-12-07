using System.Text.Json;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;

/// <summary><c>supercharge-objects</c> (proof, not in the gate): File › Random Level… with a supercharge track asked for
/// (the RANDOM_ variables as for <c>random-level</c>, SuperchargeTracks on), then Objects › Random objects once
/// (RANDOM_TREASURE, default 300; seed RANDOM_OBJECTS_SEED, default 101), saved; writes supercharge.json in the output
/// folder (each track's top, the chest's spot, the metal chests placed) for the emulator run.</summary>
internal static partial class NewLevelBuildCases
{
    private static void SuperchargeObjectsStep(MainWindow window, string outDir)
    {
        Environment.SetEnvironmentVariable("RANDOM_SUPERCHARGE", "1");
        RandomLevelStep(window, outDir);
        int treasure = int.Parse(Environment.GetEnvironmentVariable("RANDOM_TREASURE") ?? "300");
        long seed = long.Parse(Environment.GetEnvironmentVariable("RANDOM_OBJECTS_SEED") ?? "101");
        var made = window.LastRandomLevelForTesting!;
        var design = made.Scene.Design ?? [];
        var tops = design.Where(d => d.Kind == SuperchargeRules.TrackSpot).ToList();
        if (tops.Count == 0) throw new InvalidOperationException("The random level has no supercharge track: try another seed.");
        var choice = new MainWindow.RandomObjectsChoice(made.Report.ObjectsLevel, "", 0, MainWindow.RandomObjectsEnemies(LevelDifficulty.Medium, treasure), treasure, 0, Seed: seed);
        var task = (Task)Invoke(window, "RandomizeObjectsAsync", choice)!;
        Wait(() => task.IsCompleted, "Random objects", 1800);
        task.GetAwaiter().GetResult();
        Console.WriteLine("random objects: " + Status(window));
        if (window.LastRandomObjectsRefusal is { } refusal) throw new InvalidOperationException("Create BIN would refuse what Random objects placed: " + refusal);
        int metal = window.LastRandomObjects.GetValueOrDefault("metal chest");
        Console.WriteLine($"metal chests placed: {metal} for {tops.Count} tracks; placed: {string.Join(", ", window.LastRandomObjects.Select(p => $"{p.Value} {p.Key}"))}");
        if (metal != tops.Count) throw new InvalidOperationException("Random objects did not put a metal chest at every track's foot.");
        var save = (Task<bool>)Invoke(window, "SaveFreshSceneAsync")!;
        Wait(() => save.IsCompleted, "save", 120);
        if (!save.Result) throw new InvalidOperationException("The level was not saved: " + Status(window));
        var tracks = tops.Select(t => design.First(c => c.Kind == SuperchargeRules.ChestSpot && c.Room == t.Room)).Zip(tops, (c, t) => new
        {
            top = new[] { t.At.X, t.At.Y, t.At.Z }, chest = new[] { c.At.X, c.At.Y, c.At.Z }, room = t.Room,
        }).ToList();
        File.WriteAllText(Path.Combine(outDir, "supercharge.json"), JsonSerializer.Serialize(new { name = made.Scene.Name, spawn = new[] { made.Scene.Spawn.X, made.Scene.Spawn.Y, made.Scene.Spawn.Z }, tracks }));
        Console.WriteLine("NEW_LEVEL_SUPERCHARGE_OBJECTS_OK");
    }

    /// <summary><c>retail-metal-chest</c> (proof, not in the gate): one of the game's own levels (RETAIL_SUPERCHARGE_LEVEL)
    /// edited by hand: Add Object refuses a metal chest while the level has no supercharge ground; Tile Type… gives the
    /// longest downhill run of tiles supercharge ground (as <c>retail-supercharge</c>); then a metal chest from Haunted
    /// Towers is added just past the run's foot, saved. A level with supercharge ramps of its own (RETAIL_CHEST_AT "x,y,z"
    /// and RETAIL_TRACK_TOP "x,y,z" given: its own ramp's foot and top) takes the chest at once. Writes
    /// retail-metal-chest.json (the run's top, the chest) for the emulator.</summary>
    private static void RetailMetalChest(MainWindow window, string outDir)
    {
        string levelKey = Environment.GetEnvironmentVariable("RETAIL_SUPERCHARGE_LEVEL") ?? "townsquare";
        Load(window, levelKey);
        var catalogTask = (Task<(string, Spyro.Editor.Core.Universal.UniversalSourceLibrary, IReadOnlyList<Spyro.Editor.Core.Universal.UniversalMobyCatalogEntry>)>)Invoke(window, "EnsureUniversalCatalogAsync")!;
        Wait(() => catalogTask.IsCompleted, "universal catalog", 900);
        var (_, lib, entries) = catalogTask.Result;
        var entry = entries.First(e => e.ClassId == SuperchargeRules.Spyro1MetalChestClass);
        var variant = entry.Variants.First(v => v.SourceLevelKey == "hauntedtowers" && v.RestrictionReason == null);
        Console.WriteLine($"metal chest in Add Object: {entry.Name} ({entry.Variants.Count} versions), taken from {variant.SourceLevelKey} row {variant.SourceRow}");
        string? before = (string?)Invoke(window, "MetalChestAddRefusal", variant);
        Console.WriteLine("before Tile Type: " + (before ?? "taken"));
        static float[] Point(string s) => [.. s.Split(',').Select(float.Parse)];
        if (Environment.GetEnvironmentVariable("RETAIL_CHEST_AT") is { Length: > 0 } atText && Environment.GetEnvironmentVariable("RETAIL_TRACK_TOP") is { Length: > 0 } topText)
        {
            // The level's own supercharge ramp: the chest is taken at once, at its foot.
            if (before != null) throw new InvalidOperationException("A level with supercharge ramps of its own refused a metal chest: " + before);
            float[] p = Point(atText);
            var own = (Task<IReadOnlyList<Spyro.Editor.Core.Scene.Moby>>)Invoke(window, "AddUniversalMobyAtAsync", lib, entry, variant, new Spyro.Editor.Core.Primitives.Vector3f(p[0], p[1], p[2]), 0, null)!;
            Wait(() => own.IsCompleted, "add the metal chest", 300);
            Console.WriteLine($"added: {string.Join(", ", own.Result.Select(m => $"{m.DisplayLabel} at {m.Position}"))}; status: {Status(window)}");
            if (own.Result.Count == 0) throw new InvalidOperationException("The metal chest was not added: " + Status(window));
            Save(window);
            File.WriteAllText(Path.Combine(outDir, "retail-metal-chest.json"), JsonSerializer.Serialize(new
            {
                level = levelKey, top = Point(topText), chest = new[] { own.Result[0].Position.X, own.Result[0].Position.Y, own.Result[0].Position.Z },
            }));
            Console.WriteLine("RETAIL_METAL_CHEST_OK");
            return;
        }
        if (before == null) throw new InvalidOperationException("A metal chest was not refused in a level with no supercharge ground.");
        Environment.SetEnvironmentVariable("RETAIL_SUPERCHARGE_TIGHT", "none");
        RetailSupercharge(window, outDir);
        Load(window, levelKey);
        if (Invoke(window, "MetalChestAddRefusal", variant) is string after) throw new InvalidOperationException("A metal chest is still refused after Tile Type: " + after);
        using var spec = JsonDocument.Parse(File.ReadAllText(Path.Combine(outDir, "retail-supercharge.json")));
        var r = spec.RootElement;
        double heading = r.GetProperty("heading").GetDouble() * Math.PI / 180;
        var bottom = r.GetProperty("bottom");
        float bx = (float)bottom.GetProperty("x").GetDouble(), by = (float)bottom.GetProperty("y").GetDouble(), bz = (float)bottom.GetProperty("z").GetDouble();
        float off = float.Parse(Environment.GetEnvironmentVariable("RETAIL_CHEST_PAST") ?? "160");
        var at = new Spyro.Editor.Core.Primitives.Vector3f(bx + off * (float)Math.Cos(heading), by + off * (float)Math.Sin(heading), bz);
        var add = (Task<IReadOnlyList<Spyro.Editor.Core.Scene.Moby>>)Invoke(window, "AddUniversalMobyAtAsync", lib, entry, variant, at, 0, null)!;
        Wait(() => add.IsCompleted, "add the metal chest", 300);
        var added = add.Result;
        Console.WriteLine($"added: {string.Join(", ", added.Select(m => $"{m.DisplayLabel} at {m.Position}"))}; status: {Status(window)}");
        if (added.Count == 0) throw new InvalidOperationException("The metal chest was not added: " + Status(window));
        Save(window);
        var chest = added[0].Position;
        File.WriteAllText(Path.Combine(outDir, "retail-metal-chest.json"), JsonSerializer.Serialize(new
        {
            level = levelKey, heading = r.GetProperty("heading").GetDouble(),
            top = new[] { r.GetProperty("top").GetProperty("x").GetDouble(), r.GetProperty("top").GetProperty("y").GetDouble(), r.GetProperty("top").GetProperty("z").GetDouble() },
            chest = new[] { chest.X, chest.Y, chest.Z },
        }));
        Console.WriteLine("RETAIL_METAL_CHEST_OK");
    }
}
