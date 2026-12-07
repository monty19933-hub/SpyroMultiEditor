using Avalonia.Controls;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>The Year of the Dragon tab's fly-in switch (Look card, main area), and giving it to levels from the Random Level
/// and Random Game windows (Core <see cref="YearOfTheDragonFlyIn"/>), each level measured as Create BIN measures it.</summary>
public partial class MainWindow
{
    internal const string YotdFlyInTip = "When Spyro comes into the level he glides down from the sky onto its start, with \"Entering …\" written at the top in Year of the Dragon's lettering, and every gem already found there flies into a Year of the Dragon basket beside him: its own gems in their colours, Spyro the Dragon's and Spyro 2's gems as their own. Off unless you choose it; the homeworlds, friends' levels, speedways and bosses never have one.";

    /// <summary>The level's fly-in switch on the Look card (main area only).</summary>
    private void AddYotdFlyInControls(StackPanel panel, YotdAreaRow area)
    {
        if (!area.Main) return;
        var level = YearOfTheDragonLevels.All[area.Level];
        panel.Children.Add(ModernSectionHeading("Fly-in"));
        var box = new CheckBox { Name = "YotdFlyIn", Content = FlyInText, IsChecked = _yotdEdits.Find(level.Index, 0)?.FlyIn == true };
        ToolTip.SetTip(box, YotdFlyInTip);
        var note = Spyro2Line(YearOfTheDragonFlyIn.Refusal(level) ?? "Off unless chosen. Create BIN writes it into the level.", true);
        note.Name = "YotdFlyInNote";
        if (YearOfTheDragonFlyIn.Refusal(level) is not null) { box.IsChecked = false; box.IsEnabled = false; }
        box.IsCheckedChanged += (_, _) =>
        {
            bool on = box.IsChecked == true;
            if (on == (_yotdEdits.Find(level.Index, 0)?.FlyIn == true)) return;
            RememberYotdUndo();
            _yotdEdits.For(new YearOfTheDragonArea(level, 0)).FlyIn = on ? true : null;
            if (on && YotdLevelRefusal(level) is { } why) { _yotdEdits.For(new YearOfTheDragonArea(level, 0)).FlyIn = null; box.IsChecked = false; note.Text = why; return; }
            YotdChanged();
            _yotdStatus.Text = on ? $"{level.Name} has a fly-in in your game." : $"{level.Name} has no fly-in again.";
        };
        panel.Children.Add(box); panel.Children.Add(note);
    }

    /// <summary>Gives the levels the fly-in where they can have one and take it, measured as Create BIN measures the whole game
    /// (each level with its sky, and the code every level carries for the other games' dragons and orbs): a level whose
    /// fly-in Create BIN would refuse is left without; how many have it and why the others don't.</summary>
    internal (int Given, List<string> Without) GiveYotdFlyIn(IEnumerable<int> levelIndexes)
    {
        List<string> without = [];
        List<YearOfTheDragonLevel> flying = [];
        foreach (int index in levelIndexes.Distinct())
        {
            var level = YearOfTheDragonLevels.All[index];
            if (YearOfTheDragonFlyIn.Refusal(level) is not null) continue;
            var main = _yotdEdits.For(new YearOfTheDragonArea(level, 0));
            main.FlyIn = true;
            if (YotdLevelRefusal(level) is { } why) { main.FlyIn = null; without.Add($"{level.Name} has no fly-in ({why})"); }
            else flying.Add(level);
        }
        // The whole game as Create BIN checks it: a problem naming a level with a fly-in that the game had no problem with
        // before takes that level's fly-in out (again until none is left).
        if (_yotdSource is { } source && flying.Count > 0)
        {
            var before = new HashSet<string>(source.Check(YotdEdits.FromJson(JsonWithout(flying))));
            for (int round = 0; round < flying.Count + 1; round++)
            {
                var fresh = source.Check(_yotdEdits).Where(p => !before.Contains(p)).ToList();
                var hit = flying.Where(l => fresh.Any(p => p.StartsWith(l.Name, StringComparison.Ordinal) || p.Contains(" " + l.Name + " ", StringComparison.Ordinal))).ToList();
                if (hit.Count == 0) break;
                foreach (var l in hit)
                {
                    _yotdEdits.For(new YearOfTheDragonArea(l, 0)).FlyIn = null;
                    without.Add($"{l.Name} has no fly-in ({fresh.First(p => p.Contains(l.Name, StringComparison.Ordinal))})");
                    flying.Remove(l);
                }
            }
        }
        return (flying.Count, without);

        string JsonWithout(List<YearOfTheDragonLevel> levels)
        {
            var copy = YotdEdits.FromJson(_yotdEdits.ToJson());
            foreach (var l in levels) if (copy.Find(l.Index, 0) is { } m) m.FlyIn = null;
            return copy.ToJson();
        }
    }
}
