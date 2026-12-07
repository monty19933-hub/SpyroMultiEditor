using System.Reflection;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Universal;

/// <summary>Metal chests in Add Object (no disc): a metal chest (class 0x191) is refused in plain words in a level with no
/// supercharge ground and taken in one with some; other objects are never refused for it; the browser calls it a metal
/// chest, with the chest's picture.</summary>
internal static class SuperchargeUiCases
{
    private static int _checks;
    private static readonly string[] IsolatedRoots = ["SPYRO_EDITOR_DATA_ROOT", "SPYRO_EDITOR_PROJECTS_ROOT", "SPYRO_EDITOR_DIAGNOSTICS_DIR"];

    internal static void Run()
    {
        _checks = 0;
        string parent = Directory.CreateTempSubdirectory("spyro-supercharge-ui-").FullName;
        string root = Directory.CreateDirectory(Path.Combine(parent, "project")).FullName;
        string repo = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(repo, "spyro-level-catalog.json"))) repo = Path.GetDirectoryName(repo) ?? throw new InvalidOperationException("No level catalog.");
        File.Copy(Path.Combine(repo, "spyro-level-catalog.json"), Path.Combine(root, "spyro-level-catalog.json"));
        string previousDirectory = Environment.CurrentDirectory;
        string? previousWorkspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE");
        string? previousRelease = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        string?[] previousRoots = [.. IsolatedRoots.Select(Environment.GetEnvironmentVariable)];
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            foreach (string name in IsolatedRoots) Environment.SetEnvironmentVariable(name, Directory.CreateDirectory(Path.Combine(parent, name)).FullName);
            var catalog = LevelCatalog.Load(root);
            var window = new MainWindow { Width = 1440, Height = 900 };
            window.Show(); Pump(30);
            var stone = GroundTypes.Stone.Material(catalog);
            var binding = new SceneTargetBinding("artisans", 10, 10, 9, UniversalSourceLibrary.OriginalUsaSha256, 174);
            AuthoredSurface Tile(float x, AuthoredSurfaceKind? kind = null) => new(Guid.NewGuid().ToString("N"), [new(x, 2744, 1000), new(x + 256, 2744, 1000), new(x + 256, 3000, 1000), new(x, 3000, 1000)], new(128, 128, 128), stone) { Kind = kind };
            var metal = new UniversalMobyVariant(SuperchargeRules.Spyro1MetalChestClass, "hauntedtowers", 83, 16, 2000, 1000, true, false, true);
            var basket = new UniversalMobyVariant(0x0C2, "stonehill", 20, 16, 2000, 1000, true, false, true);

            // A rebuilt Artisans with no supercharge ground: the metal chest is refused, in plain words.
            Invoke(window, "ApplyFreshScene", SceneDocument.New("PLAIN") with { TargetBinding = binding, Surfaces = [Tile(2744), Tile(3000)], Spawn = new(2900, 2900, 1032) }); Pump(20);
            var refusal = (string?)Invoke(window, "MetalChestAddRefusal", metal);
            Check(refusal != null && refusal.Contains("supercharge") && refusal.Contains("Tile Type") && !refusal.Contains("0x"), "a metal chest is refused where there is no supercharge ground: " + refusal);
            Check(Invoke(window, "MetalChestAddRefusal", basket) == null, "a basket is never refused for it");
            // With a strip of supercharge ground: taken.
            Invoke(window, "ApplyFreshScene", SceneDocument.New("TRACK") with { TargetBinding = binding, Surfaces = [Tile(2744), Tile(3000, AuthoredSurfaceKind.Supercharge)], Spawn = new(2900, 2900, 1032) }); Pump(20);
            Check(Invoke(window, "MetalChestAddRefusal", metal) == null, "a metal chest is taken where there is supercharge ground");
            // Its name and picture in the Add Object browser.
            Check((string)Invoke(window, "MetalChestName", "Super flame chest (Blue reward)")! == "Metal chest (Blue reward)", "the browser calls it a metal chest");
            Check(ObjectGalleryIconCatalog.TryResolve("Metal chest (Blue reward)", out var icon) && ObjectGalleryIconCatalog.TryResolve("Super flame chest", out var old) && icon.Key == old.Key,
                "the metal chest keeps the chest's picture");
            window.Close(); Pump(5);
            Console.WriteLine($"SUPERCHARGE_UI_OK checks={_checks}");
        }
        finally
        {
            Environment.CurrentDirectory = previousDirectory;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", previousWorkspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", previousRelease);
            for (int i = 0; i < IsolatedRoots.Length; i++) Environment.SetEnvironmentVariable(IsolatedRoots[i], previousRoots[i]);
            try { Directory.Delete(parent, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static object? Invoke(MainWindow w, string name, params object?[] args)
    {
        var m = typeof(MainWindow).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic)
            .First(x => x.Name == name && x.GetParameters().Length == args.Length);
        return m.Invoke(m.IsStatic ? null : w, args);
    }
    private static void Pump(int times = 1) { for (int i = 0; i < times; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); } }
    private static void Check(bool condition, string label) { _checks++; if (!condition) throw new InvalidOperationException("Supercharge UI: " + label); }
}
