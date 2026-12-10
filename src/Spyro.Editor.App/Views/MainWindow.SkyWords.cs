using Avalonia.Controls;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.App.Views;

/// <summary>Plain words for a sky the Look tab can't put in a level, on all three tabs: what is wrong in the user's terms and
/// what they can do instead. The technical reason goes to the log and to the status bar's Details.</summary>
public partial class MainWindow
{
    private readonly Dictionary<TextBlock, (string Shown, string Technical)> _statusTechnical = [];

    /// <summary>Shows <paramref name="words"/> on a status line; Details adds <paramref name="technical"/> while it is shown.</summary>
    private void ShowStatusWithTechnical(TextBlock status, string words, string technical, string action)
    {
        status.Text = words;
        _statusTechnical[status] = (words, technical);
        EditorDiagnostics.RecordWarning(action, technical);
    }

    /// <summary>What Details shows for a status line: its words, and the technical reason when that line still shows them.</summary>
    private string StatusDetailsText(TextBlock status)
    {
        string text = status.Text ?? "";
        return _statusTechnical.TryGetValue(status, out var t) && t.Shown == text ? $"{text}\n\nTechnical details: {t.Technical}" : text;
    }

    /// <summary>Spyro the Dragon's tab: why the chosen sky (<paramref name="chosenSky"/>, e.g. "Dark Hollow's sky") can't go in
    /// <paramref name="levelName"/>, in plain words, or null for a refusal these words don't cover. <paramref name="levels"/> (the
    /// disc's sky layouts) lets the words name smaller skies that do fit.</summary>
    internal static string? Spyro1SkyRefusalWords(Exception error, string levelName, string chosenSky,
        IReadOnlyList<Spyro1LevelSkyBlockLayout>? levels)
    {
        string own = $"recolor {LevelLinks.Possessive(levelName)} own sky instead (Recolor this sky)";
        switch (error)
        {
            case NativeSkyFlightDonorException flight:
                return $"{LevelLinks.Possessive(flight.DonorLevelName)} sky is made for a flying level: in {flight.TargetLevelName} parts of it " +
                    $"could pop in and out. Choose the sky of a level Spyro walks in, or {own}.";
            case NativeSkyLinkedPortalCapacityException big:
            {
                var risk = big.Risk;
                var target = levels?.FirstOrDefault(l => string.Equals(l.Key, risk.TargetLevelKey, StringComparison.OrdinalIgnoreCase));
                var smaller = target == null ? [] : levels!
                    .Where(l => l.SkyBlocks.Count > 0 && !string.Equals(l.Key, target.Key, StringComparison.OrdinalIgnoreCase) &&
                        (NativeSkyGeometrySafety.IsFlight(target.Key) || !NativeSkyGeometrySafety.IsFlight(l.Key)) &&
                        NativeSkyLinkedPortalSafety.FindUnprovenExpansions(target, l.SkyBlocks[0].ByteLength, l.DisplayName).Count == 0)
                    .OrderByDescending(l => l.SkyBlocks[0].ByteLength).ThenBy(l => l.DisplayName, StringComparer.Ordinal)
                    .Take(3).Select(l => LevelLinks.Possessive(l.DisplayName)).ToList();
                string such = smaller.Count switch
                {
                    0 => "",
                    1 => $", such as {smaller[0]}",
                    _ => $", such as {string.Join(", ", smaller.Take(smaller.Count - 1))} or {smaller[^1]}",
                };
                return $"{chosenSky} is too big for {risk.TargetLevelName}: {risk.StorageLevelName} keeps a copy of " +
                    $"{LevelLinks.Possessive(risk.TargetLevelName)} sky to show through its doorway, and a bigger one there could stop " +
                    $"{risk.StorageLevelName} from loading. Choose a smaller sky{such}, or {own}.";
            }
            default:
                return null;
        }
    }

    /// <summary>Spyro 2's and Year of the Dragon's tabs: why <paramref name="levelName"/> keeps its sky when the chosen one
    /// (<paramref name="sky"/>) needs more memory than the level has left, in plain words, or null for another refusal. The
    /// level writers say it as "… has no memory for the sky of …" or "… has no memory for X's sky: it is …", with byte counts.
    /// <paramref name="smallest"/>: the game's own smallest skies, named when the level is not one of them.</summary>
    internal static string? OtherGameSkyRefusalWords(string levelName, string sky, string refusal, string game, IReadOnlyList<string>? smallest)
    {
        if (!refusal.Contains(" has no memory for the sky of ", StringComparison.Ordinal) &&
            !(refusal.Contains(" has no memory for ", StringComparison.Ordinal) && refusal.Contains(" sky: it is ", StringComparison.Ordinal)))
            return null;
        var others = (smallest ?? []).Where(n => !n.Equals(levelName, StringComparison.Ordinal)).Select(LevelLinks.Possessive).ToList();
        string hint = others.Count switch
        {
            0 => "",
            1 => $" ({game}'s smallest is {others[0]})",
            _ => $" ({game}'s smallest are {string.Join(", ", others.Take(others.Count - 1))} and {others[^1]})",
        };
        return $"{levelName} keeps its own sky: {sky} needs more memory than {levelName} has left. Choose a smaller sky{hint}.";
    }
}
