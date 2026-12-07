using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 tab's levels with the extra homeworld's places (Spyro2NewWorld.Places: 29, 30, 31): listed in Your game
/// under the new homeworld once the game has one, opened, edited, measured and built like the game's own.</summary>
public partial class MainWindow
{
    /// <summary>The Spyro 2 tab's levels: the game's, then the extra homeworld's places (when the game has one).</summary>
    private IReadOnlyList<Spyro2LevelRow> Spyro2LevelRows() =>
        _spyro2Source is not { } source ? [] : [.. source.Levels, .. Spyro2NewWorld.Places(_spyro2Edits.NewWorld).Select(p => new Spyro2LevelRow(p.Index, p.Name, p.Homeworld, p.Kind.ToString()))];

    /// <summary>A Spyro 2 level by index: one of the game's, or a place of the extra homeworld (null: none).</summary>
    private Spyro2Level? Spyro2LevelOf(int index) => Spyro2NewWorld.FindLevel(index, _spyro2Edits.NewWorld);

    /// <summary>A Spyro 2 level by index; throws when the game has none (the index came from the game's edits or record).</summary>
    private Spyro2Level Spyro2LevelAt(int index) => Spyro2NewWorld.LevelOf(index, _spyro2Edits.NewWorld);

    /// <summary>Takes out the edits of the extra homeworld's places that are no longer what the plan makes them from (all of
    /// them with no plan): a place whose template changed starts again from its new template.</summary>
    private void DropSpyro2Places(Spyro2NewWorldPlan? before)
    {
        var now = Spyro2NewWorld.Places(_spyro2Edits.NewWorld);
        foreach (int index in new[] { Spyro2NewWorld.HomeIndex }.Concat(Spyro2NewWorld.LevelIndices))
        {
            var was = Spyro2NewWorld.FindLevel(index, before);
            var is_ = now.FirstOrDefault(p => p.Index == index);
            if (is_ is null || was is null || was.TemplateIndex != is_.TemplateIndex) _spyro2Edits.Levels.RemoveAll(l => l.Level == index);
        }
        // An open place that is gone: the tab shows no level (the edits saved first: opening the game again reads them).
        if (_spyro2Level is { } open && Spyro2NewWorld.IsPlace(open.Index) && Spyro2LevelOf(open.Index) is null)
        {
            _spyro2Unsaved = true; SaveSpyro2Edits();
            CloseSpyro2Game(); OpenSpyro2Source();
        }
    }

    /// <summary>The extra homeworld's places that still have their template's ground (made new by <see cref="MakeSpyro2PlacesAsync"/>).</summary>
    private IReadOnlyList<Spyro2Level> Spyro2PlacesWithoutGround() =>
        [.. Spyro2NewWorld.Places(_spyro2Edits.NewWorld).Where(p => _spyro2Edits.Find(p.Index)?.NewGround is null)];

    /// <summary>The extra homeworld's places made new (Create › Extra Homeworld…): each a random ground of its own, made as a
    /// Random Game makes a level (the homeworld with all its doorways, measured with the code the game puts in every
    /// level), from <paramref name="seed"/>; then the orbs its tasks can't give on the new ground placed as collectibles
    /// (Spyro2Rewards). Returns the words for the status line.</summary>
    internal async Task<string> MakeSpyro2PlacesAsync(IReadOnlyList<Spyro2Level> places, long seed)
    {
        if (_spyro2Source?.Disc is not { } disc || places.Count == 0) return "";
        var looks = RandomLevelLookChoices("").Where(c => c.Theme == null && !c.Heading).ToList();
        var options = new RandomGameOptions { Seed = seed, Looks = looks.Count > 0 ? looks[AllGamesLooks(looks)].Games : null, Kinds = LookGames.AllGames };
        var code = _spyro2GameCode;
        _spyro2GameCode ??= Spyro2GameCodeOfProject();
        List<string> words = [];
        try
        {
            foreach (var place in places)
            {
                if (_spyro2Source?.Disc != disc || Spyro2LevelOf(place.Index) is null) break;
                _spyro2Status.Text = $"Extra homeworld: {place.Name}'s new ground…";
                var made = await MakeSpyro2RandomGameLevelAsync(place, disc, options, fill: true, ownSky: false);
                if (!made.Made)
                {
                    words.Add($"{place.Name} keeps {Spyro2Levels.All[place.TemplateIndex].Name}'s ground ({string.Join(" ", made.Notes)})");
                    continue;
                }
                var (rows, _) = await PlaceSpyro2RewardsAsync(disc, place, [], RandomGamePlanner.Spyro2ObjectsSeed(options, place.Index));
                words.Add($"{place.Name}: {made.Name} ({made.Look}){(rows.Count > 0 ? $", {Count(rows.Count, "orb")} its tasks can't give placed on its walk" : "")}");
                EditorDiagnostics.RecordAction($"Spyro 2 extra homeworld: {place.Name} ({place.Index}): {made.Name}, seed {made.Seed}, orbs placed {rows.Count}");
            }
        }
        finally { _spyro2GameCode = code; }
        SaveSpyro2Edits();
        RefreshSpyro2Navigator();
        return words.Count == 0 ? "" : $"New grounds (seed {seed}): " + string.Join("; ", words) + ".";
    }
}
