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
        // One level in three, taken in a chance order: a level with no place for one hands its turn on to the next.
        var levels = made.Where(l => l.Kind is YearOfTheDragonLevelKind.Level or YearOfTheDragonLevelKind.Homeworld && l.Index != PowerShrineHomes.For(PowerGame.Yotd).Level).ToList();
        int wanted = PowerPlaces.Wanted(levels.Count), gates = 0;
        List<string> full = [];
        foreach (var level in levels.Select(l => (Level: l, Order: rng.Next())).OrderBy(x => x.Order).Select(x => x.Level).ToList())
        {
            if (gates >= wanted) break;
            var main = _yotdEdits.For(new YearOfTheDragonArea(level, 0));
            main.Foreign.RemoveAll(f => YotdPowers.IsPower(f.Kind));
            var kinds = PowerSupport.Kinds.Where(k => PowerPlaces.HasUse(PowerGame.Yotd, k) && YotdPowers.PlaceRefusal(k, level.Index) is null).ToList();
            if (kinds.Count == 0) continue;
            var kind = kinds[rng.Next(kinds.Count)];
            var row = source.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) ?? YotdDiscSource.Row(new YearOfTheDragonArea(level, 0));
            if (source.PowerChoices(row).FirstOrDefault(c => c.Kind.Key == YotdPowers.Gate.Key)?.Refusal is { } why) { full.Add(level.Name); EditorDiagnostics.RecordAction($"{level.Name}: no power-up", why); continue; }
            // The chest it is for holds the gems of one of the level's own (taken out, so they still add up to its total).
            var gem = YotdBoxGem(disc, level, main);
            int asked = rng.Next(1, 4);
            var places = gem is null ? null : await Task.Run(() => YotdPowerPlace(disc, level, main, asked, rng));
            if (places is not var (at, chestAt, enemies)) { full.Add(level.Name); EditorDiagnostics.RecordAction($"{level.Name}: no power-up", "no place on its way for one and the chest it is for"); continue; }
            gates++;
            YotdPowers.Add(main, new YotdPowerSettings(kind, false, YotdPowers.DefaultSeconds(kind), enemies), at);
            placements.Add(new($"powerup.{YotdLogicKey(level)}", YotdLogicKey(level), kind, false, Enemies: enemies));
            // Straight ahead of it, the metal chest only a power breaks.
            var (gemIndex, gemValue) = gem!.Value;
            main.Remove(gemIndex);
            gemsTaken[level.Index] = gemIndex;
            main.AddForeign(YotdPowers.Box.Key, chestAt, 0).GemValue = gemValue;
            placements.Add(new($"box.{YotdLogicKey(level)}", YotdLogicKey(level), kind, false) { Lock = true, Gives = new Dictionary<string, int> { ["gem"] = gemValue } });
        }
        if (gates < wanted && full.Count > 0) notes.Add($"No room for one in {string.Join(", ", full)}");
        // Shrines in the last homeworld (Midnight Mountain); one with no room for them (Midnight Mountain's own ground leaves
        // about 5 KB, less than the program and the shrine's model) passes them back to the homeworld before it, in words.
        var home = PowerShrineHomes.For(PowerGame.Yotd);
        var homes = new Queue<YearOfTheDragonLevel>(new[] { home.Level, 18, 0, 9 }.Distinct().Select(i => YearOfTheDragonLevels.All[i]));
        YearOfTheDragonLevel? shrineHome = null;
        bool noFlameForGood = false;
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
                    if (noFlameForGood && kind == PowerKind.Superflame) continue;
                    var needs = PowerRequirementKinds.Derive(PowerGame.Yotd, totals, share);
                    YotdPowers.Add(homeMain, new YotdPowerSettings(kind, true, 0, 0, needs), new Vector3f(start.X - 150 + 300 * k++, start.Y + 220, start.Z));
                    placements.Add(new($"shrine.{PowerSupport.Id(kind)}", YotdLogicKey(at), kind, true, needs));
                }
                shrineHome = at;
                return;
            }
        }
        PlaceShrines();
        // Measured as Create BIN measures it: what does not fit comes out again (the level the refusal names). One full level
        // doesn't cost the others their power-ups: it goes without the program, and only the superflame for good, which needs the
        // program in every level, is then left out (YotdPowersBuild.MayGoWithout).
        List<string> without = [];
        for (int tries = 0; tries < 16; tries++)
        {
            without.Clear();
            var problems = await Task.Run(() => YearOfTheDragonExport.Check(disc, _yotdEdits, source.Foreign, without));
            if (problems.Count == 0) break;
            if (!noFlameForGood && problems[0].Contains(YotdPowersBuild.ForGoodEverywhere, StringComparison.Ordinal))
            {
                noFlameForGood = true;
                foreach (var e in _yotdEdits.Areas) e.Foreign.RemoveAll(f => YotdPowers.SettingsOf(f) is { Shrine: true, Kind: PowerKind.Superflame });
                placements.RemoveAll(p => p.Permanent && p.Kind == PowerKind.Superflame);
                notes.Add($"No shrine for superflame ({problems[0].TrimEnd('.')})");
                continue;
            }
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
        notes.AddRange(without);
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
        try { return YotdLooseGems(disc, level, main).Where(g => main.Find(g.Index) is not { } change || !change.Removed && change.GemValue is null).Select(g => ((int, int)?)g).FirstOrDefault(); }
        catch (Exception e) when (e is IOException or InvalidDataException) { return null; }
    }

    /// <summary>The main area's own loose gems (not one whose place a brought thing has: taking it out changes nothing).</summary>
    private static List<(int Index, int Value)> YotdLooseGems(Spyro.Editor.Core.Music.YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdAreaEdits main)
    {
        var given = main.Foreign.Select(f => f.Replaces).OfType<int>().ToHashSet();
        return [.. YearOfTheDragonAreaData.Read(disc, new YearOfTheDragonArea(level, 0)).Objects.Where(o => o.Class == 1 && YearOfTheDragonClasses.Gems(o) > 0 && !given.Contains(o.Index))
            .Select(o => (o.Index, YearOfTheDragonClasses.Gems(o)))];
    }

    /// <summary>A level's edits as they were before its power-ups, shrines and metal chests came: the gems of each chest lie where they
    /// lay (the gem <see cref="YotdBoxGem"/> took for it: the last one gone before the first that still lies there).</summary>
    private static void YotdWithoutPowers(Spyro.Editor.Core.Music.YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdAreaEdits main)
    {
        var chests = main.Foreign.Where(f => f.Kind == YotdPowers.Box.Key).ToList();
        main.Foreign.RemoveAll(f => YotdPowers.IsPowerKind(f.Kind));
        if (chests.Count == 0) return;
        var gems = YotdLooseGems(disc, level, main);
        foreach (var chest in chests.AsEnumerable().Reverse())
        {
            int first = YotdBoxGem(disc, level, main)?.Index ?? int.MaxValue;
            if (gems.Where(g => g.Index < first && g.Value == chest.GemValue && main.Find(g.Index)?.Removed == true).Select(g => (int?)g.Index).LastOrDefault() is { } taken) main.Change(taken).Removed = false;
        }
    }

    /// <summary>A metal chest beside its power-up holds the gems of one of the level's own gems, taken out for it. Where that gem lies
    /// in the level again (an older version put the level's own things back and left the chest), one is taken out for it anew, or its
    /// gems would count twice.</summary>
    private void PayYotdPowerChests(Spyro.Editor.Core.Music.YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdEdits all, YotdAreaEdits main)
    {
        foreach (var chest in main.Foreign.Where(f => f.Kind == YotdPowers.Box.Key))
        {
            if (_yotdSource?.LevelGems(level.Index, all.OfLevel(level.Index)) is not { } gems || gems.Now <= gems.Release) return;
            if (YotdBoxGem(disc, level, main) is not { } gem) return;
            main.Remove(gem.Index);
            chest.GemValue = gem.Value;
        }
    }

    /// <summary>What leaves a level's main area with its ground (<see cref="YearOfTheDragonRandomObjects.GroundGoes"/>), with
    /// the start it had: <see cref="YotdPowersFollow"/> brings the power-ups to the next ground.</summary>
    private (List<YotdForeignObject> Chests, Vector3f Start) YotdGroundGoes(YearOfTheDragonLevel level, YotdAreaEdits main)
    {
        var start = YotdStart(level, main);
        return (YearOfTheDragonRandomObjects.GroundGoes(main), start);
    }

    private Vector3f YotdStart(YearOfTheDragonLevel level, YotdAreaEdits main) => main.Start?.Position
        ?? (_yotdSource?.Disc is { } disc ? YearOfTheDragonAreaData.Read(disc, new YearOfTheDragonArea(level, 0)).Start : default);

    /// <summary>Power-ups, chests and shrines this near the start keep their places about it.</summary>
    private const float YotdPowersNearStart = 520;

    /// <summary>The power-ups and shrines of the ground that went, at the start of the one that came (one that stood farther
    /// along the old way: beside the new start, for its old place may be nowhere now).</summary>
    private void YotdPowersFollow(YearOfTheDragonLevel level, YotdAreaEdits main, Vector3f from)
    {
        var to = YotdStart(level, main);
        foreach (var f in main.Foreign.Where(f => YotdPowers.IsPower(f.Kind)).ToList()) main.MoveForeign(f.Id, AtYotdStart(f.Position, from, to));
    }

    private static Vector3f AtYotdStart(Vector3f p, Vector3f from, Vector3f to)
    {
        float x = p.X - from.X, y = p.Y - from.Y, far = MathF.Max(MathF.Abs(x), MathF.Abs(y));
        return far <= YotdPowersNearStart ? new(p.X + to.X - from.X, p.Y + to.Y - from.Y, p.Z + to.Z - from.Z) : new(to.X + x / far * 160, to.Y + y / far * 160, to.Z);
    }

    /// <summary>The metal chests of <paramref name="left"/> beside their power-ups again, each with the gems of one of the
    /// level's own gems (taken out, so its gems still add up); one the level can't take stays out, in words (null: none).</summary>
    private string? YotdPowerChestsFollow(YearOfTheDragonLevel level, YotdAreaEdits main, (List<YotdForeignObject> Chests, Vector3f Start) left)
    {
        if (left.Chests.Count == 0 || _yotdSource?.Disc is not { } disc) return null;
        var to = YotdStart(level, main);
        int without = 0;
        foreach (var chest in left.Chests)
        {
            if (YotdBoxGem(disc, level, main) is not { } gem) { without++; continue; }
            main.Remove(gem.Index);
            var again = main.AddForeign(chest.Kind, AtYotdStart(chest.Position, left.Start, to), chest.Heading, gem.Value);
            if (YotdLevelRefusal(level) is null) continue;
            main.Foreign.Remove(again);
            main.Change(gem.Index).Removed = false;
            without++;
        }
        return without == 0 ? null : "The metal chest beside its power-up had no place here and was taken out.";
    }

    /// <summary>The level's key as the logic map names levels ("sunnyvilla").</summary>
    private static string YotdLogicKey(YearOfTheDragonLevel level) =>
        new([.. level.Name.Replace(" Home", "", StringComparison.Ordinal).ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);

    /// <summary>Where a Random Game's power-up and the metal chest it is for stand in a level's main area
    /// (<see cref="PowerPlaces"/>), and how many defeated creatures it waits for (<paramref name="asked"/>, or as many as the
    /// area still has); null: it has no such places.</summary>
    private static (Vector3f Gate, Vector3f Chest, int Creatures)? YotdPowerPlace(Spyro.Editor.Core.Music.YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdAreaEdits main, int asked, Random rng)
    {
        try
        {
            var data = YearOfTheDragonRandomObjects.MainArea(level, YearOfTheDragonLevels.ReadEntry(disc, level), main);
            float fall = YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), level);
            var floor = YearOfTheDragonRandomObjects.FloorOf(data, fall > 0 ? fall + YearOfTheDragonRandomObjects.FallClearance : float.MinValue);
            var start = main.Start?.Position ?? data.Start;
            var standing = data.Objects.Where(o => main.Find(o.Index)?.Removed != true).Select(o => (o.Class, At: main.Find(o.Index)?.Position ?? o.Position)).ToList();
            var foes = standing.Where(o => YearOfTheDragonClasses.Find(o.Class).Kind is "enemy" or "fodder").Select(o => o.At).ToList();
            int creatures = Math.Min(foes.Count, asked);
            List<Vector3f> taken = [start, .. standing.Select(o => o.At), .. main.Added.Select(o => o.Position), .. main.Foreign.Select(f => f.Position), .. YearOfTheDragonTasks.Places(main.NewGround)];
            return PowerPlaces.Find(PowerPlaces.Cells(floor, start), foes, taken, creatures, rng, p => YearOfTheDragonSubDoorways.InApproach(main.NewGround?.SubDoors, p, 96)) is var (gate, chest)
                ? (gate, chest, creatures) : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { return null; }
    }
}
