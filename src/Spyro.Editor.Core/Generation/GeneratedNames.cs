using System.Text.RegularExpressions;

namespace Spyro.Editor.Core.Generation;

/// <summary>The made-up names of random levels, as the games show them. The editor calls a random level "SOGGY FEN"; Spyro 2
/// and Year of the Dragon went on calling the place Glimmer in the Guidebook, the Atlas, the pause panel, "Complete!" and
/// "Talisman" (2026-12-21). Create BIN gives the game the new name where its list of names has room for it.</summary>
public static partial class GeneratedNames
{
    [GeneratedRegex(@"^a random level \((.+), seed -?\d+\)")]
    private static partial Regex Described();

    /// <summary>The name of a random level, from what its new ground is ("a random level (SOGGY FEN, seed 5)": "Soggy Fen");
    /// null: something else (a level of another game, a blank ground).</summary>
    public static string? Of(string? described)
    {
        if (described == null || Described().Match(described) is not { Success: true } m) return null;
        var letters = m.Groups[1].Value.Trim().ToLowerInvariant().ToCharArray();
        for (int i = 0; i < letters.Length; i++)
            if (i == 0 || letters[i - 1] is ' ' or '-') letters[i] = char.ToUpperInvariant(letters[i]);
        return letters.Length == 0 ? null : new string(letters);
    }

    /// <summary>The names a game shows, in its order: the one the user chose, else the random level's own while the list has
    /// room for it (<paramref name="room"/>: whether the game can hold these) and no other place has it, else the release's.</summary>
    public static IReadOnlyList<string> Fit(IReadOnlyList<string> release, IReadOnlyList<string?> chosen, IReadOnlyList<string?> made,
        Func<string, bool> allowed, Func<IReadOnlyList<string>, bool> room)
    {
        var names = release.Select((n, i) => chosen[i] ?? n).ToArray();
        for (int i = 0; i < names.Length; i++)
        {
            if (chosen[i] != null || made[i] is not { } name || !allowed(name) || names.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
            string before = names[i];
            names[i] = name;
            if (!room(names)) names[i] = before;
        }
        return names;
    }
}
