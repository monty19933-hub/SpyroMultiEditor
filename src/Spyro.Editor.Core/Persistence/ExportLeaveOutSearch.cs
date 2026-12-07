namespace Spyro.Editor.Core.Persistence;

/// <summary>Fix It For Me's search for the part of a project that stops Create BIN, kept short. Each try is a whole
/// Create BIN (six minutes in a Random Game of seventeen levels), so the old search, one part at a time and then
/// everything out and back one part at a time, ran past an hour (found 2026-11-29). Now the parts the refusal names go
/// first, one at a time (the caller), and the rest are found in halves: everything out once, then the half that still gets
/// past the stop, and so on (about twice the binary logarithm of the parts in all, at most).</summary>
public static class ExportLeaveOutSearch
{
    /// <summary>How a try ended: the game was made; Create BIN stopped on something else (past this stop); or the same stop.</summary>
    public enum Outcome { Made, Past, Same }

    /// <summary>The parts of <paramref name="parts"/> to leave out together to get past the stop, found by halves, and how the
    /// last try with exactly those parts left out ended. <paramref name="without"/> makes the game with exactly the given
    /// parts left out (the rest put back) and says how it ended; <paramref name="mayRun"/> says whether another try may run
    /// (a cap on tries and on time; asked once before each try). Null when leaving all of them out does not get past the
    /// stop; an outcome of <see cref="Outcome.Same"/> when the tries ran out before the game was made without the parts found.
    /// When the stop needs parts from both halves left out, the search stops there and leaves out the whole stretch.</summary>
    public static async Task<(IReadOnlyList<T> Out, Outcome Last)?> FindAsync<T>(IReadOnlyList<T> parts, Func<IReadOnlyList<T>, Task<Outcome>> without, Func<bool> mayRun)
    {
        if (parts.Count == 0) return null;
        if (!mayRun()) return (parts, Outcome.Same);
        var all = await without(parts);
        if (all == Outcome.Same) return null;
        List<T> suspects = [.. parts];
        var known = all;
        bool onDisk = true; // the last try made is the one with exactly the suspects left out
        while (suspects.Count > 1 && mayRun())
        {
            var a = suspects.Take(suspects.Count / 2).ToList();
            var b = suspects.Skip(suspects.Count / 2).ToList();
            var withoutA = await without(a);
            if (withoutA != Outcome.Same) { suspects = a; known = withoutA; onDisk = true; continue; }
            onDisk = false;
            if (!mayRun()) break;
            var withoutB = await without(b);
            if (withoutB != Outcome.Same) { suspects = b; known = withoutB; onDisk = true; continue; }
            break;
        }
        if (!onDisk)
        {
            // The game on disk is from a try that did not get past the stop: make it once more as it now stands.
            if (!mayRun()) return (suspects, Outcome.Same);
            known = await without(suspects);
        }
        return (suspects, known);
    }
}
