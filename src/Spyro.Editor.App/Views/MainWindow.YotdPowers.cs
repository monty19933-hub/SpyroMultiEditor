using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Power-ups and power shrines on the Year of the Dragon tab (<see cref="YotdPowers"/>): Add Object's "Power-ups" list
/// (a power-up of each power, a shrine of each power that can be given for good; Spyro 2's power-up gate's look), the settings
/// window (seconds and enemies; a shrine's needs), and Random Game's power-ups in about a third of the levels it makes with
/// shrines in Midnight Mountain (the last homeworld).</summary>
public partial class MainWindow
{
    internal const string YotdPowersListLabel = "Power-ups (power-ups and power shrines)";

    /// <summary>One entry of the list: a power, for a while or for good, and why not here.</summary>
    internal sealed record YotdPowerChoice(PowerKind Kind, bool Shrine, string Name, string? Refusal, bool Box = false);

    /// <summary>The power-ups list for the open area.</summary>
    internal IReadOnlyList<YotdPowerChoice> YotdPowerChoices(YotdAreaRow here)
    {
        IReadOnlyList<YotdForeignChoice> kinds = _yotdSource is { } s ? s.PowerChoices(here) : [];
        string? Base(bool shrine) => kinds.FirstOrDefault(k => k.Kind.Key == (shrine ? YotdPowers.Shrine : YotdPowers.Gate).Key)?.Refusal ?? (kinds.Count == 0 ? "Open your Year of the Dragon disc first." : null);
        List<YotdPowerChoice> list = [];
        foreach (var kind in new[] { PowerKind.Superflame, PowerKind.Invincibility, PowerKind.Superfly })
            list.Add(new(kind, false, $"{PowerSupport.Name(kind)} power-up", Base(false) ?? YotdPowers.PlaceRefusal(kind, here.Level)));
        foreach (var kind in new[] { PowerKind.Superflame, PowerKind.Invincibility, PowerKind.Superfly })
            list.Add(new(kind, true, $"Power shrine: {PowerSupport.Name(kind)} for good", Base(true) ?? PowerSupport.ShrineRefusal(PowerGame.Yotd, kind)));
        list.Add(new(PowerKind.Superflame, false, YotdPowers.Box.Name + " (Spyro the Dragon's)", kinds.FirstOrDefault(k => k.Kind.Key == YotdPowers.Box.Key)?.Refusal ?? (kinds.Count == 0 ? "Open your Year of the Dragon disc first." : null), Box: true));
        return list;
    }

    private void FillYotdPowersList(ListBox list, TextBlock note, YotdAreaRow here, Action<IReadOnlyList<YotdPowerChoice>> shown)
    {
        var choices = YotdPowerChoices(here);
        shown(choices);
        list.ItemsSource = choices.Select(c => c.Name + (c.Refusal != null ? "  — can't go in" : "")).ToList();
        note.Text = "Spyro 2's power-up gate with the editor's code: a power-up lights after the enemies you choose are defeated in the level and gives its power for a while; a shrine gives its power for good once the whole game's counts reach what you choose.";
    }

    /// <summary>Adds a power-up or shrine to the open main area after its settings are chosen (Random Game passes them).</summary>
    internal async Task AddYotdPowerAsync(YotdPowerChoice c, YotdPowerSettings? given = null, Vector3f? at = null)
    {
        if (_yotdSource == null || _yotdArea is not { } here || _yotdShown == null) return;
        if (c.Refusal is { } no) { _yotdStatus.Text = no; return; }
        if (c.Box) { AddYotdForeign(YotdPowers.Box.Key, at); return; }
        var totals = YotdPowers.Totals(_yotdEdits);
        YotdPowerSettings? settings = given;
        if (settings == null)
        {
            var s = PowerSettingsForTesting?.Invoke() ?? await PowerSettingsWindowAsync(c.Name,
                c.Shrine ? "A shrine (Spyro 2's power-up gate's look) that stays still until the whole game's counts reach what you choose here; then it turns and sparkles, and walking in gives " + PowerSupport.Name(c.Kind) + " for good: in every level, and kept by the memory card."
                         : "Spyro 2's power-up gate. It lights (turns and sparkles) once Spyro has defeated the number of enemies and animals you choose in this level (0: lit from the start), and walking through it gives " + PowerSupport.Name(c.Kind) + " for the seconds you choose.",
                c.Shrine, YotdPowers.DefaultSeconds(c.Kind), YotdPowers.MaxSeconds, YotdPowers.MaxEnemies, PowerRequirementKinds.ForHost(PowerGame.Yotd), totals);
            if (s is not { } chosen) return;
            settings = new YotdPowerSettings(c.Kind, c.Shrine, chosen.Seconds, chosen.Enemies, c.Shrine ? chosen.Needs ?? new() : null);
        }
        if (settings.Shrine && PowerRequirementKinds.Refusal(PowerGame.Yotd, settings.Needs ?? new(), totals) is { } needWhy) { _yotdStatus.Text = needWhy; return; }
        var near = YotdRow(_yotdViewport.SelectedMoby) ?? _yotdRows.FirstOrDefault(r => r.Index == YotdStartMarker) ?? _yotdRows.FirstOrDefault();
        var place = at ?? YotdBeside(near?.Position ?? _yotdShown.Start);
        RememberYotdUndo();
        var added = YotdPowers.Add(EditCurrentYotdArea(), settings, place);
        GroundYotd(new YearOfTheDragonArea(YearOfTheDragonLevels.All[here.Level], here.Area), id => id == $"foreign:{added.Id}");
        RebuildYotdRows();
        if (!YotdChangeFits()) return;
        YotdChanged();
        RefreshYotdPanels();
        if (_yotdMarkers.FirstOrDefault(m => m.Index == YotdForeignMarkerBase + added.Id) is { } marker) { _yotdViewport.FocusMobys([marker]); ShowYotdSelection(marker); }
        _yotdStatus.Text = $"Added: {settings.Words()}. Drag it where you want it.";
    }

    // ---- Random Game ----

    /// <summary>A Random Game's power-ups and shrines on the Year of the Dragon tab: a power-up in about one level in three it
    /// made (invincibility; superflame where the level's code has it, superfly in Sunrise Spring), lit after one to three of
    /// the level's enemies and animals, with a metal chest beside it; and in Midnight Mountain the shrines of <see cref="PowerShrineHomes.Plan"/> (invincibility for half of the
    /// whole game's collectibles, superflame for all). The game is then measured as Create BIN measures it: a level whose
    /// power-up does not fit loses it (and the shrines go when Midnight Mountain can't take them). The progression checker
    /// sees each power-up. Returns what was done in words.</summary>
    internal async Task<string> YotdRandomGamePowersAsync(IReadOnlyList<YearOfTheDragonLevel> made, long seed)
    {
        if (_yotdSource is not { Disc: { } disc } source) return "";
        if (source.Foreign?.Spyro2 is null) return "Power-ups: none (their look comes from Spyro 2: open your Spyro 2 disc on its tab).";
        var rng = new Random((int)(seed ^ (seed >> 32)) ^ 0x50EE3);
        List<string> notes = [];
        List<PowerPlacement> placements = [];
        Dictionary<int, int> gemsTaken = [];
        foreach (var level in made.Where(l => l.Kind is YearOfTheDragonLevelKind.Level or YearOfTheDragonLevelKind.Homeworld).ToList())
        {
            if (rng.Next(3) != 0 || level.Index == PowerShrineHomes.For(PowerGame.Yotd).Level) continue;
            var main = _yotdEdits.For(new YearOfTheDragonArea(level, 0));
            main.Foreign.RemoveAll(f => YotdPowers.IsPower(f.Kind));
            var kinds = new[] { PowerKind.Superflame, PowerKind.Invincibility, PowerKind.Superfly }.Where(k => YotdPowers.PlaceRefusal(k, level.Index) is null).ToList();
            var kind = kinds[rng.Next(kinds.Count)];
            var row = source.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) ?? YotdDiscSource.Row(new YearOfTheDragonArea(level, 0));
            if (source.PowerChoices(row).FirstOrDefault(c => c.Kind.Key == YotdPowers.Gate.Key)?.Refusal is { } why) { notes.Add($"{level.Name}: no power-up ({why})"); continue; }
            var start = main.Start?.Position ?? YearOfTheDragonAreaData.Read(disc, new YearOfTheDragonArea(level, 0)).Start;
            double a = rng.NextDouble() * Math.PI * 2;
            var at = new Vector3f(start.X + (float)(Math.Cos(a) * 160), start.Y + (float)(Math.Sin(a) * 160), start.Z);
            int creatures = YotdCreaturesIn(disc, level);
            int enemies = Math.Min(creatures, rng.Next(1, 4));
            YotdPowers.Add(main, new YotdPowerSettings(kind, false, YotdPowers.DefaultSeconds(kind), enemies), at);
            placements.Add(new($"powerup.{YotdLogicKey(level)}", YotdLogicKey(level), kind, false, Enemies: enemies));
            // Beside a superflame or invincibility power-up, the metal chest only a power breaks, holding the gems of one of
            // the area's own gems (taken out, so the level's gems still add up to its total).
            if (kind is PowerKind.Superflame or PowerKind.Invincibility && YotdBoxGem(disc, level, main) is { } gem)
            {
                main.Remove(gem.Index);
                gemsTaken[level.Index] = gem.Index;
                var box = main.AddForeign(YotdPowers.Box.Key, new Vector3f(at.X + (float)(Math.Cos(a + 0.9) * 130), at.Y + (float)(Math.Sin(a + 0.9) * 130), at.Z), 0);
                box.GemValue = gem.Value;
                placements.Add(new($"box.{YotdLogicKey(level)}", YotdLogicKey(level), kind, false) { Lock = true, Gives = new Dictionary<string, int> { ["gem"] = gem.Value } });
            }
        }
        // Shrines in the last homeworld (Midnight Mountain); one with no room for them (Midnight Mountain's own ground leaves
        // about 5 KB, less than the program and the shrine's model) passes them back to the homeworld before it, in words.
        var home = PowerShrineHomes.For(PowerGame.Yotd);
        var homes = new Queue<YearOfTheDragonLevel>(new[] { home.Level, 18, 0, 9 }.Distinct().Select(i => YearOfTheDragonLevels.All[i]));
        YearOfTheDragonLevel? shrineHome = null;
        void PlaceShrines()
        {
            while (homes.Count > 0)
            {
                var at = homes.Dequeue();
                var homeMain = _yotdEdits.For(new YearOfTheDragonArea(at, 0));
                homeMain.Foreign.RemoveAll(f => YotdPowers.IsPower(f.Kind) && YotdPowers.SettingsOf(f)?.Shrine == true);
                var homeRow = source.Areas.FirstOrDefault(a => a.Level == at.Index && a.Main) ?? YotdDiscSource.Row(new YearOfTheDragonArea(at, 0));
                if (source.PowerChoices(homeRow).FirstOrDefault(c => c.Kind.Key == YotdPowers.Shrine.Key)?.Refusal is { } noShrine) { notes.Add($"{at.Name}: no shrines ({noShrine})"); continue; }
                var totals = YotdPowers.Totals(_yotdEdits);
                var start = homeMain.Start?.Position ?? YearOfTheDragonAreaData.Read(disc, new YearOfTheDragonArea(at, 0)).Start;
                int k = 0;
                foreach (var (kind, share) in PowerShrineHomes.Plan(PowerGame.Yotd))
                {
                    var needs = PowerRequirementKinds.Derive(PowerGame.Yotd, totals, share);
                    YotdPowers.Add(homeMain, new YotdPowerSettings(kind, true, 0, 0, needs), new Vector3f(start.X - 150 + 300 * k++, start.Y + 220, start.Z));
                    placements.Add(new($"shrine.{PowerSupport.Id(kind)}", YotdLogicKey(at), kind, true, needs));
                }
                shrineHome = at;
                return;
            }
        }
        PlaceShrines();
        // Measured as Create BIN measures it: what does not fit comes out again (the level the refusal names; a level that
        // can't carry the program every level then carries: the shrines first, then every power-up).
        for (int tries = 0; tries < 16; tries++)
        {
            var problems = await Task.Run(() => YearOfTheDragonExport.Check(disc, _yotdEdits, source.Foreign));
            if (problems.Count == 0) break;
            var levelOf = YearOfTheDragonLevels.All.FirstOrDefault(l => problems[0].Contains(l.Name.Replace(" Home", ""), StringComparison.Ordinal)
                && _yotdEdits.OfLevel(l.Index).Any(e => e.Foreign.Any(f => YotdPowers.IsPowerKind(f.Kind))));
            IEnumerable<YearOfTheDragonLevel> drop;
            if (levelOf != null) drop = [levelOf];
            else if (shrineHome != null) drop = [shrineHome];
            else drop = YearOfTheDragonLevels.All.Where(l => _yotdEdits.OfLevel(l.Index).Any(e => e.Foreign.Any(f => YotdPowers.IsPowerKind(f.Kind))));
            var dropped = drop.ToList();
            if (dropped.Count == 0) { notes.Add("Create BIN would refuse the game: " + problems[0]); break; }
            foreach (var l in dropped)
            {
                foreach (var e in _yotdEdits.OfLevel(l.Index)) e.Foreign.RemoveAll(f => YotdPowers.IsPowerKind(f.Kind));
                // The gem the metal chest held goes back where it was.
                if (gemsTaken.Remove(l.Index, out int gemBack)) _yotdEdits.For(new YearOfTheDragonArea(l, 0)).Change(gemBack).Removed = false;
                placements.RemoveAll(p => p.LevelKey == YotdLogicKey(l));
                notes.Add($"{l.Name}: no power-up or shrine ({problems[0]})");
            }
            if (shrineHome != null && dropped.Contains(shrineHome)) { var left = shrineHome; shrineHome = null; PlaceShrines(); if (shrineHome is { } next) notes.Add($"the shrines went to {next.Name} instead of {left.Name}"); }
        }
        SaveYotdEdits();
        // The progression checker: every power-up can be had (its level reached, its enemies there).
        var checker = PowerLogic.Problems(LogicMap.Load("yotd"), [.. placements.Where(p => !p.Permanent)]);
        string words = $"Power-ups: {placements.Count(p => !p.Permanent && !p.Lock)}" +
            (placements.Any(p => !p.Permanent && !p.Lock) ? " (" + string.Join(", ", placements.Where(p => !p.Permanent && !p.Lock).Select(p => $"{YearOfTheDragonLevels.All.First(l => YotdLogicKey(l) == p.LevelKey).Name}: {PowerSupport.Name(p.Kind)}")) + ")" : "") + "." +
            (placements.Any(p => p.Permanent) && shrineHome != null ? $" Power shrines in {shrineHome.Name}: " + string.Join("; ", placements.Where(p => p.Permanent).Select(p => $"{PowerSupport.Name(p.Kind)} for {p.Needs!.Words()}")) + "." : "") +
            (notes.Count > 0 ? " " + string.Join(". ", notes) + "." : "") + (checker.Count > 0 ? " Checker: " + string.Join(" ", checker) : "");
        EditorDiagnostics.RecordAction("Year of the Dragon Random Game powers: " + words);
        return words;
    }

    /// <summary>One of the main area's own loose gems (class 1, not taken out, its value the game's): its gems go into
    /// a metal box (null: none).</summary>
    private static (int Index, int Value)? YotdBoxGem(Spyro.Editor.Core.Music.YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdAreaEdits main)
    {
        try
        {
            var data = YearOfTheDragonAreaData.Read(disc, new YearOfTheDragonArea(level, 0));
            foreach (var o in data.Objects.Where(o => o.Class == 1 && YearOfTheDragonClasses.Gems(o) > 0))
                if (main.Find(o.Index) is not { } change || !change.Removed && change.GemValue is null) return (o.Index, YearOfTheDragonClasses.Gems(o));
        }
        catch (Exception e) when (e is IOException or InvalidDataException) { }
        return null;
    }

    /// <summary>The level's key as the logic map names levels ("sunnyvilla").</summary>
    private static string YotdLogicKey(YearOfTheDragonLevel level) =>
        new([.. level.Name.Replace(" Home", "", StringComparison.Ordinal).ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);

    /// <summary>The enemies and animals the level's main area places (Year of the Dragon's own kinds).</summary>
    private static int YotdCreaturesIn(Spyro.Editor.Core.Music.YearOfTheDragonDisc disc, YearOfTheDragonLevel level)
    {
        try { return YearOfTheDragonLevelData.Read(disc, level).Objects.Count(o => YearOfTheDragonClasses.Find(o.Class).Kind is "enemy" or "fodder"); }
        catch (Exception e) when (e is IOException or InvalidDataException) { return 0; }
    }
}
