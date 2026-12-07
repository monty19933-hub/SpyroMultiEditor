using Avalonia.Controls;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

internal static partial class NewLevelBuildCases
{
    /// <summary>objectives: Spyro 2's orb and Year of the Dragon's egg from Add Object (Collectibles › Objectives) in
    /// OBJECTIVES_LEVEL (unset: stonehill), each beside one of the level's own objects, and the Game tab's Gnasty's Loot
    /// doorway set to OBJECTIVES_TOTAL (a whole-game total; unset: the game's own rule). Needs SPYRO2_DISC and YOTD_DISC.
    /// Then the export step builds the game and its line names the orb and the egg.</summary>
    private static void ObjectivesStep(MainWindow window)
    {
        string key = Environment.GetEnvironmentVariable("OBJECTIVES_LEVEL") ?? "stonehill";
        Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(Workspace(window), Environment.GetEnvironmentVariable("SPYRO2_DISC") ?? throw new ArgumentException("Set SPYRO2_DISC."));
        Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Configure(Workspace(window), Environment.GetEnvironmentVariable("YOTD_DISC") ?? throw new ArgumentException("Set YOTD_DISC."));
        Load(window, key);
        var (browser, entries) = OpenBrowser(window);
        browser.Close(); Pump(10);
        var objectives = entries.Where(e => e.Default.SourceLevelKey == ObjectiveCollectibles.SourceKey).ToArray();
        foreach (var e in objectives) Console.WriteLine($"  {e.Name} ({e.Category} › {e.SubCategory}): {e.RestrictionReason ?? "can be added"}");
        if (objectives.Length != 2 || objectives.Any(e => e.RestrictionReason != null))
            throw new InvalidOperationException("Add Object does not offer the orb and the egg.");
        var lib = Library(window);
        var japanese = (UniversalJapaneseSource?)Invoke(window, "ResolveUniversalJapaneseSource");
        var natives = Mobys(window).Where(m => !m.IsAdded && !m.IsRemoved && m.IsGemLike).ToArray();
        if (natives.Length < 2) natives = Mobys(window).Where(m => !m.IsAdded && !m.IsRemoved).ToArray();
        int n = 0;
        foreach (var entry in objectives.OrderBy(e => e.ClassId == ObjectiveCollectibles.OrbClass ? 0 : 1))
        {
            var reference = natives[n++ * Math.Max(1, natives.Length / 3) % natives.Length];
            var before = Mobys(window).ToHashSet();
            SetField(window, "_selectedMoby", reference);
            var add = (Task)Invoke(window, "AddUniversalMobyAsync", lib, entry, entry.Default, false, japanese)!;
            Wait(() => add.IsCompleted, "add " + entry.Name, 300);
            if (add.IsFaulted) throw add.Exception!;
            var added = Mobys(window).Single(m => !before.Contains(m));
            Console.WriteLine($"  added {entry.Name} at ({added.Position.X:0},{added.Position.Y:0},{added.Position.Z:0}) by {reference.DisplayLabel}: {Status(window)}");
        }
        Save(window);
        if (int.TryParse(Environment.GetEnvironmentVariable("OBJECTIVES_TOTAL"), out int total))
        {
            Find<NumericUpDown>(window, "EndGoalTotalValue").Value = total;
            Find<Avalonia.Controls.RadioButton>(window, "EndGoalTotal").IsChecked = true; Pump(5);
            if (ObjectiveEndGoal.Load(Workspace(window).RootPath) != ObjectiveEndGoal.Total(total)) throw new InvalidOperationException("The end goal was not saved: " + Status(window));
            Console.WriteLine("end goal: " + Status(window));
        }
        Console.WriteLine("NEW_LEVEL_OBJECTIVES_OK");
    }
}
