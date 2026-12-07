namespace Spyro.Editor.App;

/// <summary>Where a sentence of the editor's words ends, for the places that show only the first one: a full stop after a
/// short title ("Sgt. Byrd's Base", "Dr. Shemp", "Mt. ...", an initial) does not end it. (A Spyro 2 Random Game named a level's
/// look "Year of the Dragon's Sgt", the rest cut at the stop after "Sgt".)</summary>
internal static class PlainSentences
{
    private static readonly HashSet<string> Titles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Sgt", "Dr", "Mr", "Mrs", "Ms", "St", "Mt", "Jr", "Sr", "Prof", "Capt", "Lt", "Gen", "Col", "No", "vs", "etc", "e.g", "i.e",
    };

    /// <summary>The index of the first character of <paramref name="text"/> from <paramref name="from"/> that ends its
    /// sentence: a full stop that is not a title's, or one of <paramref name="alsoStops"/>; -1 when there is none.</summary>
    public static int End(string text, int from = 0, params char[] alsoStops)
    {
        for (int i = Math.Max(0, from); i < text.Length; i++)
        {
            char c = text[i];
            if (Array.IndexOf(alsoStops, c) >= 0) return i;
            if (c != '.') continue;
            if (IsTitleStop(text, i)) continue;
            return i;
        }
        return -1;
    }

    /// <summary>True when the full stop at <paramref name="at"/> belongs to a short title or an initial (followed by a space
    /// and more words), not the end of a sentence; a stop inside a number or a name ("1.5", "spyro2.bin") is not an end either.</summary>
    internal static bool IsTitleStop(string text, int at)
    {
        if (at + 1 < text.Length && !char.IsWhiteSpace(text[at + 1])) return true;
        int start = at;
        while (start > 0 && (char.IsLetter(text[start - 1]) || text[start - 1] == '.')) start--;
        string word = text[start..at];
        if (word.Length == 0) return false;
        if (word.Length == 1 && char.IsUpper(word[0])) return at + 1 < text.Length; // an initial: "J. Smith"
        return Titles.Contains(word) && at + 1 < text.Length;
    }

    /// <summary>The first sentence of <paramref name="text"/> (without its stop), or all of it.</summary>
    public static string First(string text, params char[] alsoStops)
    {
        int end = End(text, 0, alsoStops);
        return end > 0 ? text[..end] : text;
    }
}
