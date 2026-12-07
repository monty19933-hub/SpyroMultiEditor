using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Power-ups and power shrines (Spyro.Editor.Core/Powers). On the Spyro 2 tab: Add Object's last source lists a
/// power-up gate of each power (the game's own gate, from Dragon Shores; lit after the enemies chosen are defeated in the
/// level; lasting the seconds chosen) and a shrine of each power that can be given for good (it opens once the whole
/// game's counts reach the set chosen: dragons, orbs, talismans, gems, dragon eggs), with plain refusals for the ones a
/// level or the game can't do. The Spyro the Dragon and Year of the Dragon tabs say what is measured and what comes later
/// (<see cref="PowerSupport"/>). A Random Game can add power-ups to its levels and shrines to the last homeworld
/// (<see cref="PowerShrineHomes"/>).</summary>
public partial class MainWindow
{
    /// <summary>The source "level" Add Object's test hook uses for power-ups (its class: the choice's number in
    /// <see cref="Spyro2PowerChoices"/>).</summary>
    internal const int Spyro2PowersSource = -4;

    /// <summary>One entry of the power-ups list: a power, for a while (a gate) or for good (a shrine), and why not here.</summary>
    internal sealed record Spyro2PowerChoice(PowerKind Kind, bool Shrine, string Name, string? Refusal, bool Box = false);

    /// <summary>Tests: the settings a power-up or shrine is added with (seconds, enemies; a shrine's needs); null asks.</summary>
    internal Func<(int Seconds, int Enemies, PowerNeeds? Needs)>? Spyro2PowerSettingsForTesting { get; set; }

    internal IReadOnlyList<Spyro2PowerChoice> Spyro2PowerChoices(Spyro2Level level)
    {
        List<Spyro2PowerChoice> list = [];
        foreach (var kind in PowerSupport.Kinds)
            list.Add(new(kind, false, $"{PowerSupport.Name(kind)} power-up (the game's own gate)", PowerSupport.PlaceRefusal(PowerGame.Spyro2, kind, level.Index)));
        foreach (var kind in PowerSupport.Kinds)
            list.Add(new(kind, true, $"Power shrine: {PowerSupport.Name(kind)} for good", PowerSupport.ShrineRefusal(PowerGame.Spyro2, kind)));
        list.Add(new(PowerKind.Superflame, false, Spyro2Powers.MetalBoxName + " (Sunny Beach's)",
            level.Index == Spyro2Powers.MetalBoxLevel ? "Sunny Beach has its own metal boxes: copy one with Add a Copy." : null, Box: true));
        return list;
    }

    internal static string Spyro2PowerNote(Spyro2PowerChoice c) => c.Refusal ?? (c.Box
        ? "Sunny Beach's metal box: flame and a charge bounce off it, only superflame breaks it, or a supercharged Spyro charging into it (Create BIN gives the level the code for that). Put a superflame or supercharge power-up (or a supercharge track) where Spyro reaches it first."
        : c.Shrine
        ? $"A shrine (the power-up gate's look) that stays dark until the whole game's counts reach what you choose next (dragons, orbs, talismans, gems, dragon eggs); then it lights, and walking into it gives {PowerSupport.Name(c.Kind)} for good: kept in every level and by the memory card."
        : $"The game's own power-up gate: it lights once Spyro has defeated the number of enemies you choose next in this level (0: lit from the start), and walking through it gives {PowerSupport.Name(c.Kind)} for the seconds you choose (the game's timer shows).");

    /// <summary>Puts a power-up gate or a shrine into the open level beside the selected object or Spyro's start, after its
    /// settings are chosen.</summary>
    internal async Task AddSpyro2PowerAsync(int choiceIndex)
    {
        if (CurrentSpyro2Level() is not { } level || _spyro2Source?.Disc is not { } disc) { _spyro2Status.Text = "Open a level of your Spyro 2 disc first."; return; }
        var choices = Spyro2PowerChoices(level);
        if (choiceIndex < 0 || choiceIndex >= choices.Count) return;
        var c = choices[choiceIndex];
        if (c.Refusal is { } no) { _spyro2Status.Text = no; return; }
        if (c.Box)
        {
            string? boxWhy = await Task.Run(() => Spyro2ObjectImport.Refusal(disc, level, Spyro2Levels.All[Spyro2Powers.MetalBoxLevel], Spyro2Powers.MetalBoxIndex));
            if (boxWhy is not null) { _spyro2Status.Text = boxWhy; return; }
            var boxEdits = EditCurrentSpyro2Level();
            var box = Spyro2Powers.AddMetalBox(boxEdits.Imported ??= new Spyro2ImportEdits(), Spyro2PlaceForNewObject(), 0);
            RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels();
            if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2ImportMarkerBase + box.Id) is { } boxMarker) { _spyro2Viewport.FocusMobys([boxMarker]); ShowSpyro2Selection(boxMarker); }
            bool flame = boxEdits.Imported.Objects.Any(o => Spyro2Powers.GateOf(o)?.Kind is PowerKind.Superflame or PowerKind.Supercharge) || Spyro2Powers.Shrines(_spyro2Edits).Any(s => s.Shrine.Shrine!.Kind == PowerKind.Superflame)
                || Spyro2Supercharge.Tracks(boxEdits.NewGround, null, level.Name).Count > 0;
            _spyro2Status.Text = $"Added: {Spyro2Powers.MetalBoxName}. Drag it where you want it." + (flame ? "" : " This level has no superflame or supercharge power-up yet: add one, or Spyro can't break it.");
            return;
        }
        if (level.Index == Spyro2Powers.DonorLevel)
        {
            _spyro2Status.Text = "Dragon Shores has the game's own power-up gate: copy it with Add a Copy (the editor's gates come from there).";
            return;
        }
        var settings = Spyro2PowerSettingsForTesting?.Invoke() ?? await Spyro2PowerSettingsWindowAsync(c);
        if (settings is not { } s) return;
        if (c.Shrine && PowerRequirementKinds.Refusal(PowerGame.Spyro2, s.Needs ?? new(), Spyro2Powers.Totals(_spyro2Edits)) is { } needWhy) { _spyro2Status.Text = needWhy; return; }
        string? why = await Task.Run(() => Spyro2ObjectImport.Refusal(disc, level, Spyro2Levels.All[Spyro2Powers.DonorLevel], Spyro2Powers.DonorIndex));
        if (why is not null) { _spyro2Status.Text = why; return; }
        var edits = EditCurrentSpyro2Level();
        var added = Spyro2Powers.Add(edits.Imported ??= new Spyro2ImportEdits(), c.Kind, Spyro2PlaceForNewObject(), 0, s.Seconds, s.Enemies,
            c.Shrine ? new PowerShrine { Needs = s.Needs ?? new() } : null);
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2ImportMarkerBase + added.Id) is { } marker) { _spyro2Viewport.FocusMobys([marker]); ShowSpyro2Selection(marker); }
        _spyro2Status.Text = $"Added: {Spyro2Powers.Words(added)}. Drag it where you want it.";
    }

    /// <summary>The settings window: seconds and enemies for a power-up; for a shrine, how many of each kind the whole game
    /// holds it asks for (the game's totals beside each).</summary>
    private async Task<(int Seconds, int Enemies, PowerNeeds? Needs)?> Spyro2PowerSettingsWindowAsync(Spyro2PowerChoice c)
    {
        var content = new StackPanel { Margin = new Thickness(20), Spacing = 8, Width = 460 };
        content.Children.Add(new TextBlock { Text = c.Name, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = Spyro2PowerNote(c), TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) });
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
        if (!c.Shrine)
        {
            if (c.Kind != PowerKind.Supercharge)
                content.Children.Add(Row("Lasts (seconds)", seconds = Number("PowerSeconds", 1, Spyro2Powers.MaxSeconds, Spyro2Powers.DefaultSeconds(c.Kind))));
            content.Children.Add(Row("Lit after defeating", enemies = Number("PowerEnemies", 0, Spyro2Powers.MaxEnemies, 5), "enemies in the level"));
        }
        else
        {
            var totals = Spyro2Powers.Totals(_spyro2Edits);
            content.Children.Add(new TextBlock { Text = "It opens once the whole game's counts reach every number here (0: not asked):", TextWrapping = TextWrapping.Wrap });
            foreach (var kind in PowerRequirementKinds.ForHost(PowerGame.Spyro2))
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
        var dialog = new Window { Name = "PowerSettingsDialog", Title = c.Name, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        (int, int, PowerNeeds?)? result = null;
        ok.Click += (_, _) =>
        {
            var n = new PowerNeeds();
            foreach (var (id, box) in needs) if ((int)(box.Value ?? 0) > 0) n.Counts[id] = (int)(box.Value ?? 0);
            result = ((int)(seconds?.Value ?? 0), (int)(enemies?.Value ?? 0), c.Shrine ? n : null);
            dialog.Close();
        };
        cancel.Click += (_, _) => dialog.Close();
        await dialog.ShowDialog(this);
        return result;
    }

    /// <summary>The list items for Add Object's power-ups source (name, a picture key from the gate's model in Dragon Shores).</summary>
    private IReadOnlyList<Spyro2PictureListItem> Spyro2PowerItems(Spyro2Level level)
    {
        var items = Spyro2PowerChoices(level).Select(c => new Spyro2PictureListItem(c.Name + (c.Refusal != null ? "  — can't go in" : ""),
            Spyro2KindIconKey(Spyro2Powers.DonorLevel, Spyro2Powers.GateClass, 1, 0, gem: false))).ToList();
        QueueSpyro2Icons(items.Select(i => i.Key!).Distinct());
        return items;
    }

    /// <summary>A row's name for a brought power-up or shrine (null: not one).</summary>
    internal static string? Spyro2PowerRowName(Spyro2ImportedObject o) => Spyro2Powers.Words(o) is { Length: > 0 } w ? w : null;

    // ---- Random Game.

    /// <summary>A Random Game's power-ups and shrines (the window's choice; tests set it): power-ups in about one level in
    /// three made (each a power the level can take, lit after a few of its enemies; the progression checker sees each as
    /// the power in its own level), and the shrines of <see cref="PowerShrineHomes.Plan"/> in Winter Tundra, each asking
    /// for its share of the whole game's collectibles. Returns what was done in words.</summary>
    internal async Task<string> Spyro2RandomGamePowersAsync(Spyro2Disc disc, RandomGameRecord record, long seed, LogicMap map)
    {
        var rng = new Random((int)(seed ^ (seed >> 32)) ^ 0x50EE);
        List<string> notes = [];
        List<PowerPlacement> placements = [];
        int gates = 0;
        // (The power-ups go in the game's own levels; the extra homeworld's places keep theirs out.)
        var made = record.Made.Where(m => m.Made && !Spyro2NewWorld.IsPlace(m.LevelId)).Select(m => m.LevelId).Order().ToList();
        foreach (int index in made.Where(_ => rng.Next(3) == 0))
        {
            if (index == Spyro2Powers.DonorLevel || !await OpenSpyro2LevelByIndexAsync(index) || CurrentSpyro2Level() is not { } level || level.Index != index) continue;
            var kinds = PowerSupport.Kinds.Where(k => PowerSupport.PlaceRefusal(PowerGame.Spyro2, k, index) is null).ToList();
            var kind = kinds[rng.Next(kinds.Count)];
            var edits = EditCurrentSpyro2Level();
            edits.Imported ??= new Spyro2ImportEdits();
            edits.Imported.Objects.RemoveAll(o => Spyro2Powers.GateOf(o) is not null || Spyro2Powers.IsMetalBox(o));
            var place = Spyro2RandomPowerPlace(rng);
            int enemies = rng.Next(0, 6);
            Spyro2Powers.Add(edits.Imported, kind, place, 0, Spyro2Powers.DefaultSeconds(kind), enemies);
            // The level measured as Create BIN measures it with the gate in (its objects' numbers, memory, textures; the code
            // the game puts in every level), not only whether the gate's kind can be brought.
            if (await Task.Run(() => Spyro2ObjectImport.Refusal(disc, level, Spyro2Levels.All[Spyro2Powers.DonorLevel], Spyro2Powers.DonorIndex)
                ?? Spyro2RefusalCarrying(disc, level, Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!, new(ShrineSets: 1))) is { } why)
            {
                edits.Imported.Objects.RemoveAll(o => Spyro2Powers.GateOf(o) is not null);
                notes.Add($"{level.Name}: no power-up ({why})");
                RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels(); SaveSpyro2Edits();
                continue;
            }
            placements.Add(new($"powerup.{Spyro2Logic(level)}", Spyro2Logic(level), kind, false, Enemies: enemies));
            gates++;
            // Beside a superflame power-up, a metal box only superflame breaks (when the level takes it).
            if (kind == PowerKind.Superflame)
            {
                double a = rng.NextDouble() * Math.PI * 2;
                var boxAt = new Vector3f(place.X + (float)(Math.Cos(a) * 200), place.Y + (float)(Math.Sin(a) * 200), place.Z);
                if (_spyro2Viewport.Geometry is { } g2 && TerrainSnapper.TryFindZAt(g2.Polygons, boxAt.X, boxAt.Y, place.Z + 200, out float bz)) boxAt = boxAt with { Z = bz };
                else boxAt = place;
                var box = Spyro2Powers.AddMetalBox(edits.Imported, boxAt, 0);
                if (await Task.Run(() => Spyro2ObjectImport.Refusal(disc, level, Spyro2Levels.All[Spyro2Powers.MetalBoxLevel], Spyro2Powers.MetalBoxIndex)
                    ?? Spyro2RefusalCarrying(disc, level, Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!, new(ShrineSets: 1))) is null)
                    placements.Add(new($"box.{Spyro2Logic(level)}", Spyro2Logic(level), PowerKind.Superflame, false) { Lock = true });
                else edits.Imported.Remove(box.Id);
            }
            RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels(); SaveSpyro2Edits();
        }
        // Shrines in the last homeworld (Winter Tundra), asking for shares of the whole game.
        var home = PowerShrineHomes.For(PowerGame.Spyro2);
        int shrines = 0;
        if (await OpenSpyro2LevelByIndexAsync(home.Level) && CurrentSpyro2Level() is { } tundra && tundra.Index == home.Level)
        {
            var edits = EditCurrentSpyro2Level();
            edits.Imported ??= new Spyro2ImportEdits();
            edits.Imported.Objects.RemoveAll(o => o.Shrine is not null);
            var totals = Spyro2Powers.Totals(_spyro2Edits);
            var start = _spyro2Rows.FirstOrDefault(r => r.Kind == "start")?.Position ?? default;
            int k = 0;
            foreach (var (kind, share) in PowerShrineHomes.Plan(PowerGame.Spyro2))
            {
                var needs = PowerRequirementKinds.Derive(PowerGame.Spyro2, totals, share);
                var at = new Vector3f(start.X - 300 + 300 * k++, start.Y + 350, start.Z);
                if (_spyro2Viewport.Geometry is { } geometry && TerrainSnapper.TryFindZAt(geometry.Polygons, at.X, at.Y, start.Z + 200, out float z)) at = at with { Z = z };
                Spyro2Powers.Add(edits.Imported, kind, at, 192, 0, 0, new PowerShrine { Needs = needs });
                placements.Add(new($"shrine.{Spyro2Logic(tundra)}.{PowerSupport.Id(kind)}", Spyro2Logic(tundra), kind, true, needs));
                shrines++;
            }
            if (await Task.Run(() => Spyro2ObjectImport.Refusal(disc, tundra, Spyro2Levels.All[Spyro2Powers.DonorLevel], Spyro2Powers.DonorIndex)
                ?? Spyro2RefusalCarrying(disc, tundra, Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(tundra.Index)!, new(ShrineSets: 1))) is { } why)
            {
                edits.Imported.Objects.RemoveAll(o => o.Shrine is not null);
                placements.RemoveAll(p => p.Permanent);
                notes.Add($"{tundra.Name}: no shrines ({why})");
                shrines = 0;
            }
            RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels(); SaveSpyro2Edits();
        }
        // The progression checker needs the generated routes and the actual guest collectibles placed for this game.
        var problems = PowerLogic.Problems(Spyro2GameLogic.WithGuestCollectibles(map, _spyro2Edits), placements);
        string words = $"Power-ups: {gates} (in {string.Join(", ", placements.Where(p => !p.Permanent).Select(p => $"{p.LevelKey}: {PowerSupport.Name(p.Kind)}"))})." +
            (shrines > 0 ? $" Power shrines in {home.Name}: " + string.Join("; ", placements.Where(p => p.Permanent).Select(p => $"{PowerSupport.Name(p.Kind)} for {p.Needs!.Words()}")) + "." : "") +
            (notes.Count > 0 ? " " + string.Join(" ", notes) + "." : "") + (problems.Count > 0 ? " Checker: " + string.Join(" ", problems) : "");
        EditorDiagnostics.RecordAction("Spyro 2 Random Game powers: " + words);
        return words;
    }

    private static string Spyro2Logic(Spyro2Level level) => new([.. level.Name.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);

    /// <summary>A place for a Random Game's power-up: a few steps from Spyro's start in a random direction, on the ground.</summary>
    private Vector3f Spyro2RandomPowerPlace(Random rng)
    {
        var start = _spyro2Rows.FirstOrDefault(r => r.Kind == "start")?.Position ?? default;
        double a = rng.NextDouble() * Math.PI * 2;
        var at = new Vector3f(start.X + (float)(Math.Cos(a) * 260), start.Y + (float)(Math.Sin(a) * 260), start.Z);
        if (_spyro2Viewport.Geometry is { } geometry && TerrainSnapper.TryFindZAt(geometry.Polygons, at.X, at.Y, start.Z + 200, out float z)) at = at with { Z = z };
        else at = start;
        return at;
    }
}
