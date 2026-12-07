using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Rendering;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

/// <summary>Power-ups and power shrines on the Spyro 2 tab (no disc: a made-up Spyro 2 game): Add Object's power-ups list
/// (each power for a while and for good, the ones a level or the game can't do refused in words), the settings it adds
/// with, the refusal without a disc, and a saved project's gates and shrines kept and read back.</summary>
internal static class PowersUiCases
{
    private sealed class MadeUpGame : ISpyro2Source
    {
        public IReadOnlyList<Spyro2LevelRow> Levels { get; } =
        [
            new(0, "Summer Forest", "Summer Forest", "Homeworld"),
            new(1, "Glimmer", "Summer Forest", "Level"),
            new(2, "Idol Springs", "Summer Forest", "Level"),
        ];

        public async Task<Spyro2LevelShown> LoadAsync(Spyro2LevelRow level, string pictureFolder, CancellationToken token)
        {
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 8, 8, [.. Enumerable.Repeat(new Rgba32(40, 140, 50, 255), 64)]);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            var surfaces = new List<AuthoredSurface>
            {
                new(Guid.NewGuid().ToString("N"), [new(0, 0, 512), new(1024, 0, 512), new(1024, 1024, 512), new(0, 1024, 512)], new ColorRgba(128, 128, 128), material),
            };
            var scene = SceneDocument.New(level.Name) with { Surfaces = surfaces };
            IReadOnlyList<Spyro2ObjectRow> objects = [new(0, 0x0A0, "Red gem", "gem", new Vector3f(200, 200, 520), 0, 1)];
            return new Spyro2LevelShown(scene, objects, new ColorRgba(90, 140, 230), $"{level.Name}: made up for the test.", new Vector3f(300, 600, 520), 32);
        }

        public bool IsGemHolder(int cls) => false;
        public Spyro2Disc? Disc => null;
        public IReadOnlyList<string> Check(Spyro2Edits edits) => [];
        public Task<string> BuildAsync(Spyro2Edits edits, string outputBin, CancellationToken token) => Task.FromResult(outputBin);
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("powers-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        // The project holds, in Glimmer, a superflame power-up and a superfly shrine.
        var saved = new Spyro2Edits();
        var glimmer = new Spyro2LevelEdits { Level = 1, LevelName = "Glimmer", Imported = new() };
        Spyro2Powers.Add(glimmer.Imported, PowerKind.Superflame, new Vector3f(300, 300, 520), 0, 30, 4);
        Spyro2Powers.Add(glimmer.Imported, PowerKind.Superfly, new Vector3f(400, 300, 520), 0, 0, 0, new PowerShrine { Needs = new() { Counts = new() { ["orb"] = 40, ["gem"] = 8000 } } });
        saved.Levels.Add(glimmer);
        string editsFile = Path.Combine(root, "_local", "spyro2", "spyro2-edits.json");
        Directory.CreateDirectory(Path.GetDirectoryName(editsFile)!);
        saved.Write(editsFile);
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            window = new MainWindow();
            Invoke(window, "ApplyFreshScene", SceneDocument.New("Spyro One Level"));
            window.Show(); Pump();
            Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var game = new MadeUpGame();
            MainWindow.Spyro2SourceForTesting = () => game;
            MainWindow.Spyro2DiscPickerForTesting = () => Task.CompletedTask;
            var open = ((MenuFlyout)Find<Button>(window, "Spyro2Menu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…");
            open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1 && window.Spyro2RowsForTesting.Count >= 2);

            // Add Object's power-ups list in Glimmer: every power for a while, then for good.
            var choices = window.Spyro2PowerChoices(Spyro2Levels.All[1]);
            Check(choices.Count == 2 * PowerSupport.Kinds.Count + 1, "Each power is offered for a while and for good, and the metal box.");
            Check(choices[^1] is { Box: true, Kind: PowerKind.Superflame, Refusal: null } && MainWindow.Spyro2PowerNote(choices[^1]).Contains("only superflame breaks it", StringComparison.Ordinal), "Sunny Beach's metal box: only superflame breaks it.");
            // (2026-11-30: a supercharge power-up goes anywhere: Create BIN brings Hurricos' supercharge where a level has none.)
            Check(choices.Where(c => !c.Shrine && !c.Box && c.Refusal == null).Select(c => c.Kind).SequenceEqual([PowerKind.Superflame, PowerKind.Superfly, PowerKind.Invincibility, PowerKind.Supercharge]), "Glimmer takes superflame, superfly, invincibility and supercharge power-ups.");
            Check(MainWindow.Spyro2PowerNote(choices[^1]).Contains("supercharged Spyro", StringComparison.Ordinal), "The metal box's note says a supercharged Spyro breaks it too.");
            Check(choices.Single(c => !c.Shrine && c.Kind == PowerKind.Superfreeze).Refusal!.Contains("Cloud Temples", StringComparison.Ordinal), "Ice breath says where it works.");
            Check(window.Spyro2PowerChoices(Spyro2Levels.All[2]).Single(c => !c.Shrine && c.Kind == PowerKind.Supercharge).Refusal == null, "Idol Springs takes a supercharge power-up.");
            Check(choices.Where(c => c.Shrine && c.Refusal == null).Select(c => c.Kind).SequenceEqual([PowerKind.Superflame, PowerKind.Superfly, PowerKind.Invincibility]), "Shrines give superflame, superfly and invincibility for good.");
            Check(MainWindow.Spyro2PowerNote(choices[0]).Contains("enemies", StringComparison.Ordinal) && MainWindow.Spyro2PowerNote(choices.First(c => c.Shrine)).Contains("memory card", StringComparison.Ordinal), "Their notes say how they light and how long they keep.");

            // Adding without the disc: refused in words, nothing added.
            window.Spyro2PowerSettingsForTesting = () => (30, 3, null);
            MainWindow.Spyro2AddObjectChoiceForTesting = () => (MainWindow.Spyro2PowersSource, 0);
            var add = (Task)Invoke(window, "ShowSpyro2AddObjectAsync")!;
            Wait(() => add.IsCompleted, 60);
            string status = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
            Check(status == "Open a level of your Spyro 2 disc first.", "Without the disc a power-up waits for it: " + status);
            var refused = window.AddSpyro2PowerAsync(4); Wait(() => refused.IsCompleted, 60);
            status = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
            Check(status.Contains("Open a level", StringComparison.Ordinal) || status.Contains("Cloud Temples", StringComparison.Ordinal), "Ice breath in Glimmer is refused: " + status);

            // The saved project's gate and shrine are kept and read back as written.
            var reread = Spyro2Edits.Read(editsFile);
            var objects = reread.Find(1)!.Imported!.Objects;
            Check(objects.Count == 2 && Spyro2Powers.GateOf(objects[0]) is { Kind: PowerKind.Superflame, Seconds: 30, Enemies: 4 }, "The superflame power-up is kept.");
            Check(objects[1].Shrine is { Kind: PowerKind.Superfly } s && s.Needs.Of("orb") == 40 && s.Needs.Of("gem") == 8000, "The superfly shrine and its set are kept.");
            Check(MainWindow.Spyro2PowerRowName(objects[1])!.Contains("Superfly for good, for 40 orbs and 8,000 gems", StringComparison.Ordinal), "Its row says what it gives and asks.");
            Check(Spyro2Powers.Refusal(reread, Spyro2Powers.Totals(reread)) == null, "The project builds.");

            // Spyro the Dragon's tab (2026-11-30): Add Object › Power-ups, refused in words without the Spyro 2 disc (their look).
            var s1 = (IReadOnlyList<Spyro.Editor.Core.Universal.UniversalMobyCatalogEntry>)Invoke(window, "PowerEntries", new object?[] { null })!;
            Check(s1.Count == 2 && s1.All(e => e.Category == "Power-ups" && e.RestrictionReason == Spyro1Powers.NoSpyro2), "Spyro the Dragon's power-up and shrine wait for the Spyro 2 disc.");
            Check(s1[0].ClassId == Spyro1Powers.GateClass && s1[1].ClassId == Spyro1Powers.ShrineClass, "The superflame power-up, then the shrine that gives it for good.");
            // A placed power-up's words carry its settings and the level's creature kinds as they are now.
            var gateMoby = new Moby { CrossLevelTemplateId = Spyro.Editor.Core.Universal.UniversalSpecialCatalog.TemplatePrefix + Spyro1Powers.GateId, SignText = new Spyro1PowerSettings(false, 20, 2).Encode() };
            var props = (byte[])InvokeStatic("Spyro1PowerProps", gateMoby, new List<Moby> { gateMoby })!;
            Check(props.Length == Spyro1Powers.PropsBytes && BitConverter.ToInt32(props, 4) == 1200 && BitConverter.ToInt32(props, 8) == 2, "Create BIN gives the power-up its seconds and enemies.");
            Check(InvokeStatic("Spyro1PowerProps", new Moby(), new List<Moby>()) is null, "Other objects keep their own words.");
            // Year of the Dragon's tab: the power-ups list (no disc: refused in words).
            var y = window.YotdPowerChoices(new YotdAreaRow(1, 0, "Sunny Villa", "Sunrise Spring", "Level"));
            Check(y.Count == 7 && y.All(c => c.Refusal != null) && y[^1].Box, "Year of the Dragon's power-ups, shrines and metal chest wait for the disc.");
            Console.WriteLine($"POWERS_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.Spyro2SourceForTesting = null;
            MainWindow.Spyro2DiscPickerForTesting = null;
            MainWindow.Spyro2AddObjectChoiceForTesting = null;
            window?.Close();
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static object? InvokeStatic(string name, params object[] args) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args);
    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
