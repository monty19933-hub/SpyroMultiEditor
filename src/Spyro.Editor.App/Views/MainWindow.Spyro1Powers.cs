using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>Power-ups and power shrines on the Spyro the Dragon tab (<see cref="Spyro1Powers"/>): Add Object › Power-ups lists
/// the superflame power-up and the superflame shrine (their look: Spyro 2's power-up gate, from the Spyro 2 disc); adding one
/// asks its settings (seconds and enemies; a shrine's needs, the whole game's dragons, eggs, gems and orbs beside each), kept
/// in the object's text. A Random Game can add power-ups to about a third of its levels (with a metal chest beside each, which
/// only superflame or a supercharge breaks) and the shrine to the sixth homeworld (the project's new world).</summary>
public sealed partial class MainWindow
{
    /// <summary>Tests: the settings a power-up or shrine is added with on the Spyro the Dragon and Year of the Dragon tabs
    /// (seconds, enemies; a shrine's needs); null asks.</summary>
    internal Func<(int Seconds, int Enemies, PowerNeeds? Needs)>? PowerSettingsForTesting { get; set; }
    /// <summary>The settings the next power-up or shrine added on the Spyro the Dragon tab takes (Random Game sets it).</summary>
    private Spyro1PowerSettings? _pendingSpyro1Power;

    /// <summary>Add Object's Power-ups (both need the Spyro 2 disc: their look is Spyro 2's power-up gate).</summary>
    private IReadOnlyList<UniversalMobyCatalogEntry> PowerEntries(UniversalSourceLibrary? lib) =>
        Spyro1Powers.CatalogEntries(lib != null && Spyro2IntoSpyro1.DiscOf(lib) != null);

    /// <summary>A Spyro the Dragon object that is an enemy or an animal (what a power-up counts when it is defeated).</summary>
    private static bool IsSpyro1Creature(Moby m)
    {
        var (category, sub) = UniversalMobyCatalogBuilder.Categorize(m.DisplayLabel, m.CandidateKind);
        return category == "Enemies" || category == "NPCs" && sub == "Fodder & Animals";
    }

    /// <summary>The classes of the level's enemies and animals (as the level's objects name them).</summary>
    private static IReadOnlyList<int> Spyro1CreatureClasses(IEnumerable<Moby> mobys) =>
        [.. mobys.Where(m => !m.IsRemoved && !Spyro1Powers.IsClass(m.ClassId) && IsSpyro1Creature(m)).Select(m => m.ClassId).Where(c => c > 0).Distinct().Order()];

    /// <summary>A power-up's or shrine's own words for Create BIN: its saved settings with the level's creature classes as they
    /// are now (null: not one).</summary>
    private static byte[]? Spyro1PowerProps(Moby m, IReadOnlyList<Moby> level)
    {
        if (UniversalSpecialIdOf(m) is not { } id || !Spyro1Powers.IsId(id)) return null;
        var settings = Spyro1PowerSettings.Decode(m.SignText) ?? new(id == Spyro1Powers.ShrineId, Spyro1Powers.DefaultSeconds, 0, new());
        return Spyro1Powers.Props(settings, settings.Shrine ? [] : Spyro1CreatureClasses(level));
    }

    /// <summary>The whole game's dragons, eggs, gems and orbs as its logic map counts them (the project's levels as built).</summary>
    private Dictionary<string, int> Spyro1PowerTotals()
    {
        LogicMap map;
        try { map = ProjectLogicGame()?.Map ?? LogicMap.Load("spyro1"); }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException) { map = LogicMap.Load("spyro1"); }
        int Sum(params string[] items) => map.Locations.Sum(l => items.Sum(i => l.Gives.TryGetValue(i, out int n) ? n : 0));
        return Spyro1Powers.Totals(Sum("dragon"), Sum("egg", "yotd-egg"), Sum("gem"), Sum("orb"));
    }

    /// <summary>The saved settings text of a power-up or shrine being added: Random Game's, the test hook's, or the settings
    /// window's (null: cancelled).</summary>
    private async Task<string?> Spyro1PowerTextAsync(string specialId)
    {
        bool shrine = specialId == Spyro1Powers.ShrineId;
        var creatures = Spyro1CreatureClasses(_currentMobys);
        if (Interlocked.Exchange(ref _pendingSpyro1Power, null) is { } pending)
            return (pending.Shrine ? pending : pending with { Creatures = creatures }).Encode();
        var totals = Spyro1PowerTotals();
        var s = PowerSettingsForTesting?.Invoke() ?? await PowerSettingsWindowAsync(shrine ? Spyro1Powers.ShrineName : Spyro1Powers.GateName,
            shrine ? "A shrine (Spyro 2's power-up gate's look) that stays dark until the whole game's counts reach what you choose here; then it sparkles, and walking into it gives superflame for good: in every level, after a death, and kept by the memory card."
                   : "Spyro 2's power-up gate. It lights (sparkles) once Spyro has defeated the number of enemies and animals you choose in this level (0: lit from the start; this level has " +
                     $"{_currentMobys.Count(m => !m.IsRemoved && IsSpyro1Creature(m))}), and walking into it gives superflame for the seconds you choose. Superflame breaks metal chests and armoured knights.",
            shrine, Spyro1Powers.DefaultSeconds, Spyro1Powers.MaxSeconds, Spyro1Powers.MaxEnemies, PowerRequirementKinds.ForHost(PowerGame.Spyro1), totals);
        if (s is not { } chosen) return null;
        if (shrine && PowerRequirementKinds.Refusal(PowerGame.Spyro1, chosen.Needs ?? new(), totals) is { } why) { _statusText.Text = why; return null; }
        return (shrine ? new Spyro1PowerSettings(true, 0, 0, chosen.Needs ?? new()) : new Spyro1PowerSettings(false, chosen.Seconds, chosen.Enemies) { Creatures = creatures }).Encode();
    }

    /// <summary>The power settings window (Spyro the Dragon and Year of the Dragon tabs): seconds and enemies for a power-up;
    /// for a shrine, how many of each kind the whole game holds it asks for (the game's totals beside each).</summary>
    private async Task<(int Seconds, int Enemies, PowerNeeds? Needs)?> PowerSettingsWindowAsync(string title, string note, bool shrine, int defaultSeconds,
        int maxSeconds, int maxEnemies, IReadOnlyList<PowerNeedKind> kinds, IReadOnlyDictionary<string, int> totals)
    {
        var content = new StackPanel { Margin = new Thickness(20), Spacing = 8, Width = 460 };
        content.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = note, TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) });
        NumericUpDown Number(string name, int min, int max, int value) => new()
        {
            Name = name, Minimum = min, Maximum = Math.Max(min, max), Increment = 1, Value = Math.Clamp(value, min, Math.Max(min, max)), FormatString = "0", Width = 140, ClipValueToMinMax = true,
        };
        StackPanel Row(string label, Control box, string? after = null) => new()
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            Children = { new TextBlock { Text = label, Width = 170, VerticalAlignment = VerticalAlignment.Center }, box, new TextBlock { Text = after ?? "", VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(ModernMutedInk) } },
        };
        NumericUpDown? seconds = null, enemies = null;
        Dictionary<string, NumericUpDown> needs = [];
        if (!shrine)
        {
            content.Children.Add(Row("Lasts (seconds)", seconds = Number("PowerSeconds", 1, maxSeconds, defaultSeconds)));
            content.Children.Add(Row("Lit after defeating", enemies = Number("PowerEnemies", 0, maxEnemies, 3), "enemies in the level"));
        }
        else
        {
            content.Children.Add(new TextBlock { Text = "It opens once the whole game's counts reach every number here (0: not asked):", TextWrapping = TextWrapping.Wrap });
            foreach (var kind in kinds)
            {
                int have = totals.TryGetValue(kind.Id, out int t) ? t : 0;
                var box = Number("PowerNeed-" + kind.Id, 0, have, kind.Id == "gem" ? have / 2 / 100 * 100 : have / 2);
                if (kind.Id == "gem") box.Increment = 100;
                box.IsEnabled = have > 0;
                needs[kind.Id] = box;
                content.Children.Add(Row(char.ToUpperInvariant(kind.Many[0]) + kind.Many[1..], box, have > 0 ? $"of {have:N0} in the game" : "none in this game yet"));
            }
        }
        var ok = NewButton("Add"); ok.Name = "PowerSettingsAdd"; StyleModernPrimaryButton(ok, ModernBlue, 100);
        var cancel = NewButton("Cancel");
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } });
        var dialog = new Window { Name = "PowerSettingsDialog", Title = title, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        (int, int, PowerNeeds?)? result = null;
        ok.Click += (_, _) =>
        {
            var n = new PowerNeeds();
            foreach (var (id, box) in needs) if ((int)(box.Value ?? 0) > 0) n.Counts[id] = (int)(box.Value ?? 0);
            result = ((int)(seconds?.Value ?? 0), (int)(enemies?.Value ?? 0), shrine ? n : null);
            dialog.Close();
        };
        cancel.Click += (_, _) => dialog.Close();
        await dialog.ShowDialog(this);
        return result;
    }

    // ---- Random Game ----

    /// <summary>A Random Game's power-ups and shrine on the Spyro the Dragon tab: a superflame power-up in about one level in
    /// three it made (lit after one to three of the level's enemies and animals, never more than it holds), with a metal chest
    /// beside it where the level has room (only superflame or a supercharge breaks it); and the shrine of
    /// <see cref="PowerShrineHomes.Plan"/> (superflame for good, for the whole game's dragons, eggs, gems and orbs) in the
    /// sixth homeworld, the project's new world (none: no shrine, said in words). Each level is measured as Create BIN
    /// measures it (2 MB, model slots): what does not fit is taken out again. The progression checker sees each power-up and
    /// chest. Returns what was done in words.</summary>
    internal async Task<string> Spyro1RandomGamePowersAsync(Spyro.Editor.Core.Generation.RandomGameRecord record, long seed)
    {
        var rng = new Random((int)(seed ^ (seed >> 32)) ^ 0x50EE1);
        List<string> notes = [];
        List<PowerPlacement> placements = [];
        var (_, lib, entries) = await EnsureUniversalCatalogAsync();
        await Task.Run(() => AttachOtherGameDiscs(lib));
        if (Spyro2IntoSpyro1.DiscOf(lib) == null) return "Power-ups: none (their look comes from Spyro 2: choose your Spyro 2 disc on the Spyro 2 tab).";
        var gateEntry = PowerEntries(lib).First(e => e.ClassId == Spyro1Powers.GateClass);
        var shrineEntry = PowerEntries(lib).First(e => e.ClassId == Spyro1Powers.ShrineClass);
        var chestEntry = entries.FirstOrDefault(e => e.ClassId == Spyro.Editor.Core.Generation.SuperchargeRules.Spyro1MetalChestClass);
        int gates = 0;
        // One level in three, taken in a chance order: a level with no room for one hands its turn on to the next.
        var levels = record.Made.Where(m => m.Made && !KeptOwnLevel(m)).OrderBy(m => m.LevelId).ToList();
        int wanted = PowerPlaces.Wanted(levels.Count);
        List<string> full = [];
        foreach (var made in levels.Select(m => (Made: m, Order: rng.Next())).OrderBy(x => x.Order).Select(x => x.Made).ToList())
        {
            if (gates >= wanted) break;
            if (_retailCatalog.FindByKey(Spyro.Editor.Core.Generation.RandomGameSlots.Find(made.LevelId)?.Key ?? "") is not { } def || !await OpenLevelForRandomGameAsync(def)) continue;
            // Measured as the level was made and as Create BIN holds it: to a PlayStation's 2 MB, whatever the memory setting.
            using var playStation = GameRam.Use(GameMemoryMode.PlayStation2MB);
            var foes = _currentMobys.Where(m => !m.IsRemoved && IsSpyro1Creature(m)).Select(m => m.Position).ToList();
            int enemies = Math.Min(foes.Count, rng.Next(1, 4));
            var taken = _currentMobys.Where(m => !m.IsRemoved).Select(m => m.Position).ToList();
            // A place on the way for the power-up, and for the metal chest it is for.
            var scene = _freshSceneDocument;
            if (chestEntry == null || scene == null || await Task.Run(() => PowerPlaces.Find(PowerPlaces.Cells(scene), foes, [scene.Spawn, .. taken], enemies, rng)) is not var (at, chestAt))
            {
                full.Add(def.DisplayName); EditorDiagnostics.RecordAction($"{def.DisplayName}: no power-up", "no place on its way for one and the chest it is for");
                continue;
            }
            _pendingSpyro1Power = new Spyro1PowerSettings(false, Spyro1Powers.DefaultSeconds, enemies);
            var added = (await AddUniversalMobyAtAsync(lib, gateEntry, gateEntry.Default, at, 0)).ToList();
            _pendingSpyro1Power = null;
            if (added.Count == 0) { full.Add(def.DisplayName); EditorDiagnostics.RecordAction($"{def.DisplayName}: no power-up", _statusText.Text ?? ""); continue; }
            var chest = await AddUniversalMobyAtAsync(lib, chestEntry, chestEntry.Default, chestAt, 0);
            added.AddRange(chest);
            // The chest holds one of the level's own gems: the game's treasure stays what it was (Gnasty's Loot's last
            // vortex opens at exactly 14,000, so not one gem may be added).
            Moby? given = null;
            if (chest.FirstOrDefault(m => m.TreasureValue > 0) is { } holder)
            {
                var loose = _currentMobys.Where(m => m is { IsRemoved: false, IsGemLike: true, IsChestContent: false, IsHighValueGem: false } && m.TreasureValue > 0).ToList();
                if (PowerPlaces.BoxGem([.. loose.Select(m => (m.Position, m.TreasureValue))], chestAt) is int k && GemValue.Known.FirstOrDefault(g => g.Value == loose[k].TreasureValue) is { Value: > 0 } gem &&
                    (holder.TreasureValue == gem.Value || ApplyReward(holder, gem)))
                {
                    given = loose[k];
                    given.IsRemoved = true;
                }
            }
            // Measured as Create BIN measures it: a level too full for both has neither (a power-up with nothing to use it on
            // is of no use).
            var (used, error, room) = await RandomGameModelSlotsAsync();
            if (chest.Count == 0 || given == null || error != null || !(used <= RandomGameModelSlots && room >= RandomGamePlayStationMargin))
            {
                if (given != null) given.IsRemoved = false;
                foreach (var m in added) RemoveAddedSpyro1Object(m);
                full.Add(def.DisplayName); EditorDiagnostics.RecordAction($"{def.DisplayName}: no power-up", error ?? (given == null ? "no loose gem for its chest to hold" : "no room left for it and the chest it is for"));
                await SaveFreshSceneAsync();
                continue;
            }
            await SaveFreshSceneAsync();
            gates++;
            placements.Add(new($"powerup.{def.Key}", def.Key, PowerKind.Superflame, false, Enemies: enemies));
            placements.Add(new($"box.{def.Key}", def.Key, PowerKind.Superflame, false) { Lock = true });
        }
        if (gates < wanted && full.Count > 0) notes.Add($"No room for one in {string.Join(", ", full)}");
        // The shrine in the sixth homeworld: the project's new world.
        var home = PowerShrineHomes.For(PowerGame.Spyro1);
        int shrines = 0;
        if (Spyro.Editor.Core.Editing.NewWorldDocument.Read(_workspace.RootPath) is { } world &&
            File.Exists(Spyro.Editor.Core.Editing.SceneDocumentStore.PathForTarget(_workspace.RootPath, Spyro.Editor.Core.Editing.NewWorldDocument.KeyFor(home.Level))))
        {
            await OpenWorldLevelAsync(home.Level);
            var totals = Spyro1PowerTotals();
            var start = _freshSceneDocument?.Spawn ?? default;
            int k = 0;
            foreach (var (kind, share) in PowerShrineHomes.Plan(PowerGame.Spyro1))
            {
                var needs = PowerRequirementKinds.Derive(PowerGame.Spyro1, totals, share);
                _pendingSpyro1Power = new Spyro1PowerSettings(true, 0, 0, needs);
                var at = new Vector3f(start.X - 200 + 200 * k++, start.Y + 260, start.Z);
                var added = await AddUniversalMobyAtAsync(lib, shrineEntry, shrineEntry.Default, at, 0);
                _pendingSpyro1Power = null;
                if (added.Count == 0) { notes.Add($"{world.Name}: no shrine ({_statusText.Text})"); continue; }
                if (await RandomGameModelSlotsAsync() is var (used, error, room) && (error != null || used > RandomGameModelSlots || room < RandomGamePlayStationMargin))
                { foreach (var m in added) RemoveAddedSpyro1Object(m); notes.Add($"{world.Name}: no shrine (no room left for it)"); continue; }
                placements.Add(new($"shrine.{PowerSupport.Id(kind)}", "", kind, true, needs));
                shrines++;
            }
            await SaveFreshSceneAsync();
        }
        else notes.Add($"No power shrine: they go in {home.Name}, and this project has no new world yet (File › New World…)");
        // The progression checker: every power-up and chest can be had in its level (the shrine's needs are the game's own
        // counts, at most what it holds).
        var problems = PowerLogic.Problems(LogicMap.Load("spyro1"), [.. placements.Where(p => !p.Permanent)]);
        string words = $"Power-ups: {gates}{(gates > 0 ? " (superflame in " + string.Join(", ", placements.Where(p => !p.Permanent && !p.Lock).Select(p => _retailCatalog.FindByKey(p.LevelKey)?.DisplayName ?? p.LevelKey)) + ")" : "")}." +
            (shrines > 0 ? " Power shrine in your new world: " + string.Join("; ", placements.Where(p => p.Permanent).Select(p => $"{PowerSupport.Name(p.Kind)} for good, for {p.Needs!.Words()}")) + "." : "") +
            (notes.Count > 0 ? " " + string.Join(". ", notes) + "." : "") + (problems.Count > 0 ? " Checker: " + string.Join(" ", problems) : "");
        EditorDiagnostics.RecordAction("Spyro the Dragon Random Game powers: " + words);
        return words;
    }

    /// <summary>Takes an object Random Game just added out of the open level again.</summary>
    private void RemoveAddedSpyro1Object(Moby m)
    {
        m.IsRemoved = true;
        InvalidateBuildSafetySummary();
        _selectedMoby = null;
        _viewport.Mobys = _currentMobys;
        RefreshMobyList(null);
    }
}
