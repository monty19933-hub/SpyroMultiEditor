using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

internal static partial class NewLevelBuildCases
{
    /// <summary>spyro2-objects: with the Spyro 2 disc chosen (SPYRO2_DISC) after the editor started, Add object offers
    /// every Spyro 2 kind (sub-category "Spyro 2: Ripto's Rage!", named, no restriction); the five gems, the pot, the sheep
    /// and the torch are added to SPYRO2_LEVEL_KEY (default stonehill) beside its objects; the fit check passes (treasure
    /// up by the gems' 43 and the pot's own) and the level saves.</summary>
    private static void Spyro2Objects(MainWindow window)
    {
        string disc = Environment.GetEnvironmentVariable("SPYRO2_DISC") ?? throw new InvalidOperationException("Set SPYRO2_DISC (the Spyro 2 disc image).");
        string key = Environment.GetEnvironmentVariable("SPYRO2_LEVEL_KEY") ?? "stonehill";
        Spyro2DiscLocator.Configure(Workspace(window), disc);
        Load(window, key);
        var (browser, entries) = OpenBrowser(window);
        browser.Close(); Pump(10);
        var lib = Library(window);
        var offered = entries.Where(e => Spyro2IntoSpyro1.IsKey(e.Default.SourceLevelKey)).ToArray();
        Console.WriteLine($"Add object offers {offered.Length} Spyro 2 kinds: {string.Join(", ", offered.Select(e => e.Name))}");
        if (offered.Length != Spyro2IntoSpyro1.Kinds.Count(k => k.Offered) || offered.Any(e => e.RestrictionReason != null || e.SubCategory != "Spyro 2: Ripto's Rage!"))
            throw new InvalidOperationException("The object browser does not offer every Spyro 2 kind ready to use: " +
                string.Join("; ", offered.Where(e => e.RestrictionReason != null).Select(e => e.Name + ": " + e.RestrictionReason)));
        var natives = Mobys(window).Where(m => !m.IsAdded && !m.IsRemoved).ToArray();
        var japanese = (UniversalJapaneseSource?)Invoke(window, "ResolveUniversalJapaneseSource");
        int added = 0;
        foreach (var e in offered.Where(e => e.Category == "Collectibles" || e.Name.Contains("pot", StringComparison.OrdinalIgnoreCase) || e.Name.Contains("sheep", StringComparison.OrdinalIgnoreCase) || e.Name.Contains("torch", StringComparison.OrdinalIgnoreCase)))
        {
            SetField(window, "_selectedMoby", natives[added % natives.Length]);
            var before = Mobys(window).ToHashSet();
            var add = (Task)Invoke(window, "AddUniversalMobyAsync", lib, e, e.Default, false, japanese)!;
            Wait(() => add.IsCompleted, "add " + e.Name, 120);
            if (add.IsFaulted) throw add.Exception!;
            var made = Mobys(window).Single(m => !before.Contains(m));
            Console.WriteLine($"  {e.Name} ({e.Id}) at ({made.Position.X:0},{made.Position.Y:0},{made.Position.Z:0}) — {Status(window)}");
            added++;
        }
        LevelDefinition level = Get<LevelCatalog>(window, "_retailCatalog").FindByKey(key)!;
        var placements = (List<UniversalMobyPlacement>)Invoke(window, "CurrentUniversalPlacements")!;
        var removed = (List<int>)Invoke(window, "CurrentRemovedNativeRows")!;
        var special = UniversalMobyExport.SpecialProvider(japanese, lib, null);
        var task = Task.Run(() => UniversalMobyCatalogBuilder.DryRun(lib, level, placements, special, removed));
        Wait(() => task.IsCompleted, "dry run", 900);
        Console.WriteLine($"fit check: {placements.Count} added: {task.Result.Error ?? "fits"}{(task.Result.Result is { } r ? $", treasure {r.TreasureDelta:+0;-0;0}" : "")}");
        if (task.Result.Error != null) throw new InvalidOperationException(task.Result.Error);
        if (task.Result.Result is { } fit && fit.TreasureDelta < 43) throw new InvalidOperationException($"The Spyro 2 gems add {fit.TreasureDelta} to the treasure, not at least 43.");
        Save(window);
        Console.WriteLine($"added {added} Spyro 2 objects to {level.DisplayName}");
        Console.WriteLine("NEW_LEVEL_SPYRO2_OBJECTS_OK");
    }
}
