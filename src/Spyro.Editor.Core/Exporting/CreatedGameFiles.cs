using Spyro.Editor.Core.Product;

namespace Spyro.Editor.Core.Exporting;

/// <summary>The names of the Spyro the Dragon games Create BIN writes into a project's output folder: "<c>{app} - All
/// Saved Edits</c>" (the game's own levels with your changes) and "<c>{app} - Authored Level</c>" (a game with levels you
/// made), each a <c>.bin</c> with its <c>.cue</c> and reports beside them. Spyro Editor names them after itself, as it
/// always has; Spyro Multi-Editor names them after itself from 1.0.1 (its 0.1 and 1.0 used Spyro Editor's names, so a
/// project made or copied in before then may still hold games under those: <see cref="Find"/> looks for both).</summary>
public static class CreatedGameFiles
{
    public enum Kind { AllSavedEdits, AuthoredLevel }

    /// <summary>The app name every game file had before Spyro Multi-Editor 1.0.1 (Spyro Editor keeps it).</summary>
    public const string OlderProductName = "Spyro Editor";

    /// <summary>What follows a game's base name: the image and cue, then the reports Create BIN writes beside them.</summary>
    public static IReadOnlyList<string> Suffixes(Kind kind) => kind == Kind.AllSavedEdits
        ? [".bin", ".cue", ".combined-export-summary.json", ".skipped-edits.txt", ".diagnostics.txt", ".diagnostics.zip", ".build-safety.json", ".build-safety.md"]
        : [".bin", ".cue"];

    private static string Words(Kind kind) => kind == Kind.AllSavedEdits ? "All Saved Edits" : "Authored Level";

    /// <summary>The game's file name without its extension, as <paramref name="product"/> (default: this app) names it.</summary>
    public static string BaseName(Kind kind, ProductIdentity? product = null) => $"{(product ?? ProductIdentity.Current).DisplayName} - {Words(kind)}";

    /// <summary>The name the game had before Spyro Multi-Editor 1.0.1.</summary>
    public static string OlderBaseName(Kind kind) => $"{OlderProductName} - {Words(kind)}";

    /// <summary>The game's path in <paramref name="folder"/> without its extension (add ".bin", ".cue", …).</summary>
    public static string Prefix(string folder, Kind kind, ProductIdentity? product = null) => Path.Combine(folder, BaseName(kind, product));

    /// <summary>Where to look for the game's file (<paramref name="suffix"/>: ".cue", ".bin", …) in <paramref name="folder"/>:
    /// this app's name first, then the older name when it differs.</summary>
    public static IReadOnlyList<string> Candidates(string folder, Kind kind, string suffix = ".cue", ProductIdentity? product = null)
    {
        string own = Prefix(folder, kind, product) + suffix, older = Path.Combine(folder, OlderBaseName(kind)) + suffix;
        return string.Equals(own, older, StringComparison.Ordinal) ? [own] : [own, older];
    }

    /// <summary>The game's file in <paramref name="folder"/> under either name (this app's first), or null.</summary>
    public static string? Find(string folder, Kind kind, string suffix = ".cue", ProductIdentity? product = null) =>
        Candidates(folder, kind, suffix, product).FirstOrDefault(File.Exists);

    /// <summary>After Create BIN made the game under this app's name: the same game under the older name, which an earlier
    /// release made in the same folder and Create BIN would have written over, is the previous one. Its files are removed so
    /// the folder holds only the current game (nothing happens when the names are the same, as in Spyro Editor). Returns the
    /// file names removed.</summary>
    public static IReadOnlyList<string> RemoveOlderNamed(string folder, Kind kind, ProductIdentity? product = null)
    {
        string own = BaseName(kind, product), older = OlderBaseName(kind);
        if (string.Equals(own, older, StringComparison.Ordinal) || !File.Exists(Path.Combine(folder, own + ".bin"))) return [];
        List<string> removed = [];
        foreach (string suffix in Suffixes(kind))
        {
            string path = Path.Combine(folder, older + suffix);
            try
            {
                if (!File.Exists(path)) continue;
                File.Delete(path);
                removed.Add(Path.GetFileName(path));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return removed;
    }
}
