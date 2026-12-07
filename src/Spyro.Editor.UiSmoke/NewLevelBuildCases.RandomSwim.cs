using System.Text.Json;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

/// <summary><c>random-swim</c>: File › Random Level… with swimming (RANDOM_SWIM is set to 1; the other RANDOM_ variables as
/// for <c>random-level</c>), then Objects › Random objects once (RANDOM_TREASURE, default 300), saved. Writes
/// swim-places.json for the emulator run: Spyro's start, each lake's water (its height and middle, a beach point by it),
/// the gems under water and the dragons.</summary>
internal static partial class NewLevelBuildCases
{
    private static void RandomSwimStep(MainWindow window, string outDir)
    {
        Environment.SetEnvironmentVariable("RANDOM_SWIM", "1");
        RandomLevelStep(window, outDir);
        int treasure = int.Parse(Environment.GetEnvironmentVariable("RANDOM_TREASURE") ?? "300");
        var made = window.LastRandomLevelForTesting!;
        var choice = new MainWindow.RandomObjectsChoice(made.Report.ObjectsLevel, "", 0, MainWindow.RandomObjectsEnemies(LevelDifficulty.Medium, treasure), treasure, 0, Seed: 101);
        var task = (Task)Invoke(window, "RandomizeObjectsAsync", choice)!;
        Wait(() => task.IsCompleted, "Random objects", 1800);
        task.GetAwaiter().GetResult();
        Console.WriteLine("random objects: " + Status(window));
        if (window.LastRandomObjectsRefusal is { } refusal) throw new InvalidOperationException("Create BIN would refuse what Random objects placed: " + refusal);
        var save = (Task<bool>)Invoke(window, "SaveFreshSceneAsync")!;
        Wait(() => save.IsCompleted, "save", 120);
        if (!save.Result) throw new InvalidOperationException("The level was not saved: " + Status(window));
        // As saved (the open document keeps its objects in the editor until it is saved).
        var open = Get<SceneDocument>(window, "_freshSceneDocument");
        var scene = SceneDocument.Read(SceneDocumentStore.PathForTarget(Workspace(window).RootPath, open.TargetKey));
        var water = scene.Surfaces.Where(s => s.Kind == AuthoredSurfaceKind.SwimWater && !s.NoCollision).ToList();
        if (water.Count == 0) throw new InvalidOperationException("The level has no water to swim in.");
        float? Over(Vector3f p) => water.Where(w => Inside(w.Vertices, p.X, p.Y)).Select(w => (float?)w.Vertices[0].Z).FirstOrDefault();
        var live = scene.Objects.Select(o => o.Value).Where(m => !m.IsRemoved).ToList();
        var under = live.Where(m => m.IsVisibleGem && Over(new(m.Position.X, m.Position.Y, m.Position.Z)) is float w && m.Position.Z < w - 20)
            .Select(m => new { x = m.Position.X, y = m.Position.Y, z = m.Position.Z, value = m.TreasureValue, water = Over(new(m.Position.X, m.Position.Y, 0)) }).ToList();
        var wet = live.Where(m => !m.IsVisibleGem && Over(new(m.Position.X, m.Position.Y, m.Position.Z)) is float w && m.Position.Z < w - 4).Select(m => m.DisplayLabel).ToList();
        Console.WriteLine($"gems under water: {under.Count} ({string.Join(", ", under.Select(g => $"{g.value} at {g.x:0},{g.y:0},{g.z:0}"))}); other objects under water: {wet.Count}");
        if (under.Count == 0) throw new InvalidOperationException("Random objects put no gem under the water.");
        if (wet.Count > 0) throw new InvalidOperationException("Random objects put things other than gems under the water: " + string.Join(", ", wet));
        // Lakes: water faces joined corner to corner.
        var groups = new List<List<AuthoredSurface>>();
        foreach (var f in water)
        {
            var into = groups.Where(g => g.Any(o => o.Vertices.Any(v => f.Vertices.Contains(v)))).ToList();
            if (into.Count == 0) groups.Add([f]);
            else { into[0].Add(f); foreach (var other in into.Skip(1)) { into[0].AddRange(other); groups.Remove(other); } }
        }
        var lakes = groups.Select(g =>
        {
            float x = g.Average(f => f.Vertices.Average(v => v.X)), y = g.Average(f => f.Vertices.Average(v => v.Y)), z = g[0].Vertices[0].Z;
            // The deepest face's middle (to dive at) and a corner of the shore that is land at the water's height (a beach).
            var deep = g.Where(f => Bed(scene, f.Vertices.Average(v => v.X), f.Vertices.Average(v => v.Y), z) > float.MinValue)
                .OrderBy(f => Bed(scene, f.Vertices.Average(v => v.X), f.Vertices.Average(v => v.Y), z)).First();
            var rim = g.SelectMany(f => f.Vertices).GroupBy(v => (v.X, v.Y)).Where(c => c.Count() < 4).Select(c => c.First()).ToList();
            var beach = rim.Where(v => scene.Surfaces.Any(s => s.Kind == null && !s.NoCollision && s.Vertices.Contains(v) && s.Vertices.Average(p => p.Z) > z)).OrderBy(v => (v.X - x) * (v.X - x) + (v.Y - y) * (v.Y - y)).FirstOrDefault();
            return new { faces = g.Count, water = z, middle = new[] { x, y }, deep = new[] { deep.Vertices.Average(v => v.X), deep.Vertices.Average(v => v.Y), Bed(scene, deep.Vertices.Average(v => v.X), deep.Vertices.Average(v => v.Y), z) }, beach = new[] { beach.X, beach.Y, beach.Z } };
        }).ToList();
        foreach (var l in lakes) Console.WriteLine($"lake: {l.faces} faces, water {l.water}, deepest bed {l.deep[2]:0} at {l.deep[0]:0},{l.deep[1]:0}, beach {l.beach[0]},{l.beach[1]},{l.beach[2]}");
        var dragons = live.Where(m => m.DisplayLabel.Contains("dragon", StringComparison.OrdinalIgnoreCase) && !m.DisplayLabel.Contains("fly", StringComparison.OrdinalIgnoreCase)).Select(m => new[] { m.Position.X, m.Position.Y, m.Position.Z }).ToList();
        File.WriteAllText(Path.Combine(outDir, "swim-places.json"), JsonSerializer.Serialize(new
        {
            name = scene.Name, spawn = new[] { scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z }, lakes, gems = under, dragons,
            target = scene.TargetBinding?.LevelKey, world = scene.WorldLevelId,
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("NEW_LEVEL_RANDOM_SWIM_OK");
    }

    private static bool Inside(Vector3f[] v, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            if ((v[i].Y > y) != (v[j].Y > y) && x < (v[j].X - v[i].X) * (y - v[i].Y) / (v[j].Y - v[i].Y) + v[i].X) inside = !inside;
        return inside;
    }

    /// <summary>The highest solid floor under (x, y) below <paramref name="below"/>.</summary>
    private static float Bed(SceneDocument scene, float x, float y, float below)
    {
        float best = float.MinValue;
        foreach (var s in scene.Surfaces)
        {
            if (s.Kind != null || s.NoCollision || !Inside(s.Vertices, x, y)) continue;
            var v = s.Vertices;
            // The plane's height at (x, y).
            var (a, b, c) = (v[0], v[1], v[2]);
            float nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y), ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z), nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(nz) < 1e-3) continue;
            float z = a.Z - (nx * (x - a.X) + ny * (y - a.Y)) / nz;
            if (z < below - 1 && z > best) best = z;
        }
        return best;
    }
}

internal static partial class NewLevelBuildCases
{
    /// <summary><c>swim-dialog</c>: the real Random Level window with a level open: Swimming ticked where the place can swim
    /// (the open level's place), greyed with why in the new level slot; pictures of both, then Cancel.</summary>
    private static void SwimDialogStep(MainWindow window, string outDir)
    {
        var task = (Task)Invoke(window, "RandomLevelAsync")!;
        Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomLevelDialog"), "Random Level dialog", 60);
        var dialog = window.OwnedWindows.First(w => w.Name == "RandomLevelDialog");
        bool Ready() => Find<Avalonia.Controls.TextBlock>(dialog, "RandomLevelSummary").Text is { } t && !t.StartsWith("Making", StringComparison.Ordinal) && !t.StartsWith("Measuring", StringComparison.Ordinal) && !t.StartsWith("Reading", StringComparison.Ordinal);
        Wait(Ready, "first preview", 180); Pump(10);
        var swim = Find<Avalonia.Controls.CheckBox>(dialog, "RandomLevelSwim");
        var place = Find<Avalonia.Controls.ComboBox>(dialog, "RandomLevelPlace");
        Console.WriteLine($"place: {place.SelectedItem}; Swimming enabled {swim.IsEnabled}, ticked {swim.IsChecked}");
        Console.WriteLine("preview: " + Find<Avalonia.Controls.TextBlock>(dialog, "RandomLevelSummary").Text);
        if (!swim.IsEnabled || swim.IsChecked != true) throw new InvalidOperationException("Swimming is not ticked in a level's place.");
        Snapshot(dialog, Path.Combine(outDir, "window-swimming-ticked.png"));
        int fresh = place.ItemsSource!.Cast<object>().Select(o => o?.ToString() ?? "").ToList().FindIndex(s => s.StartsWith("As the project's new level", StringComparison.Ordinal));
        place.SelectedIndex = fresh; Pump(20);
        Wait(Ready, "preview without swimming", 180); Pump(10);
        string? why = Avalonia.Controls.ToolTip.GetTip(swim) as string;
        Console.WriteLine($"place: {place.SelectedItem}; Swimming enabled {swim.IsEnabled}, ticked {swim.IsChecked}; why: {why}");
        if (swim.IsEnabled || swim.IsChecked != false || why == null || !why.Contains("project's New Level", StringComparison.Ordinal)) throw new InvalidOperationException("Swimming is not greyed with why in the new level slot.");
        Snapshot(dialog, Path.Combine(outDir, "window-swimming-greyed-new-level-slot.png"));
        Click(Find<Avalonia.Controls.Button>(dialog, "RandomLevelCancel"));
        Wait(() => task.IsCompleted, "the window closes", 60);
        Console.WriteLine("NEW_LEVEL_SWIM_DIALOG_OK");
    }
}
