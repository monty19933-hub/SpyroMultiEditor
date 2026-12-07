using System.Text.RegularExpressions;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;

namespace Spyro.Editor.Core.Universal;

/// <summary>Create BIN's words when an object added to a Spyro the Dragon level finds no room in the level's texture
/// memory (its pictures, or their colour tables): the level and the object by name, in plain words, with the repair that
/// leaves that object out of the game (<see cref="ExportRepair.LeaveOutAdded"/>, Fix It For Me). Add Object refuses such
/// an object, but a project can still hold one (added while the level had room that later objects took, or copied in).
/// Found 2026-12-06 filming the 1.0 tutorial: Year of the Dragon eggs in Artisans stopped Create BIN with the composer's
/// "32x32 texture region (class 0x075 from objectives)", and Fix It For Me then blamed the disc.</summary>
public static class UniversalTextureRoomRefusal
{
    private static readonly Regex What = new(@"class 0x(?<class>[0-9A-Fa-f]+) from (?<source>[^,)]+)(?<helper>, a helper object it spawns)?",
        RegexOptions.CultureInvariant);

    /// <summary>Whether the composer's <paramref name="error"/> is texture memory (pictures or colour tables) running out.</summary>
    public static bool IsTextureRoom(string error) =>
        error.Contains("free texture memory", StringComparison.Ordinal) || error.Contains("free CLUT", StringComparison.Ordinal);

    /// <summary>The refusal to throw in place of the composer's <paramref name="error"/> for <paramref name="level"/>, or null
    /// when the error is not texture room or names no object added there. <paramref name="classOf"/> reads a placed
    /// object's class (null: unreadable); <paramref name="special"/> gives a special object's asset by id.</summary>
    public static InvalidDataException? For(LevelDefinition level, IReadOnlyList<UniversalMobyPlacement> placements, string error,
        Func<UniversalMobyPlacement, int?> classOf, Func<string, UniversalSpecialAsset?>? special)
    {
        if (!IsTextureRoom(error)) return null;
        var m = What.Match(error);
        // (A helper object another one makes: which of the added objects makes it is not known here.)
        if (!m.Success || m.Groups["helper"].Success) return null;
        int cls = Convert.ToInt32(m.Groups["class"].Value, 16);
        string source = m.Groups["source"].Value.Trim();
        string? name = null;
        List<string> ids = [];
        foreach (var p in placements)
        {
            if (p.Retired || string.IsNullOrEmpty(p.EditorId)) continue;
            if (p.SpecialId is { } id)
            {
                if (special?.Invoke(id) is not { } asset || !string.Equals(asset.SourceKey, source, StringComparison.OrdinalIgnoreCase) ||
                    asset.ClassId != cls && asset.Companions.All(c => c.ClassId != cls)) continue;
                ids.Add(p.EditorId);
                name ??= asset.Name;
            }
            else if (string.Equals(LevelCatalog.NormalizeKey(p.SourceLevelKey), LevelCatalog.NormalizeKey(source), StringComparison.OrdinalIgnoreCase) &&
                     classOf(p) == cls)
            {
                ids.Add(p.EditorId);
                name ??= $"object you added from {source}";
            }
        }
        if (ids.Count == 0 || name == null) return null;
        string what = ids.Count == 1 ? $"the {name} you added" : $"the {name} you added ({ids.Count} of them)";
        string message = $"{level.DisplayName} has no room left in its texture memory for {what}: the level's free texture memory " +
            $"is all in pieces too small for its pictures. Take {(ids.Count == 1 ? "it" : "them")} out of {level.DisplayName} (another level may have room).";
        return ExportRepair.Refusal(message, new ExportRepair.LeaveOutAdded(level.Key, ids, name));
    }
}
