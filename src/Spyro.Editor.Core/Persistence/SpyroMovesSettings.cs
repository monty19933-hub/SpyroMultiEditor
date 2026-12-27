using System.Text.Json;
using System.Text.Json.Nodes;

namespace Spyro.Editor.Core.Persistence;

/// <summary>The project's choice of moves and helps from later Spyro games for the games Create BIN makes: Spyro 3's hover
/// (<see cref="Exporting.NativeHover"/>), Sparx pointing to treasure (<see cref="Exporting.NativeSparxFinder"/>) and skill points
/// (<see cref="SkillPoints.NativeSkillPoints"/>). Saved as
/// spyro-moves.json in the project folder; no file means none, the original game's moves.</summary>
public static class SpyroMovesSettings
{
    public const string FileName = "spyro-moves.json";
    public const int SchemaVersion = 1;
    private const string HoverKey = "hover", SparxKey = "sparxTreasure", SkillPointsKey = "skillPoints";

    public static string PathFor(string workspaceRoot) => Path.Combine(workspaceRoot, FileName);

    /// <summary>Whether the games Create BIN makes have Spyro 3's hover.</summary>
    public static bool LoadHover(string workspaceRoot) => Load(workspaceRoot).Hover;
    /// <summary>Whether Sparx points to treasure in the games Create BIN makes.</summary>
    public static bool LoadSparxTreasure(string workspaceRoot) => Load(workspaceRoot).SparxTreasure;
    /// <summary>Whether the levels of the games Create BIN makes have skill points.</summary>
    public static bool LoadSkillPoints(string workspaceRoot) => Load(workspaceRoot).SkillPoints;

    private readonly record struct Choices(bool Hover, bool SparxTreasure, bool SkillPoints)
    {
        public bool None => !Hover && !SparxTreasure && !SkillPoints;
    }

    private static Choices Load(string workspaceRoot)
    {
        string path = PathFor(workspaceRoot);
        if (!File.Exists(path)) return default;
        var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new InvalidDataException($"{FileName} is not a settings object.");
        if ((root["schemaVersion"] as System.Text.Json.Nodes.JsonValue)?.TryGetValue(out int version) != true || version != SchemaVersion)
            throw new InvalidDataException($"{FileName} has an unknown version.");
        bool hover = (root[HoverKey] as System.Text.Json.Nodes.JsonValue)?.TryGetValue(out bool h) == true ? h
            : throw new InvalidDataException($"{FileName} has no hover setting.");
        // Files from before the later ones have no line for them.
        bool Later(string key, string what) => root[key] is { } node && ((node as System.Text.Json.Nodes.JsonValue)?.TryGetValue(out bool on) == true ? on
            : throw new InvalidDataException($"{FileName} has an unknown {what} setting."));
        return new(hover, Later(SparxKey, "Sparx"), Later(SkillPointsKey, "skill points"));
    }

    /// <summary>Saves the choice; with everything off the file goes, so a project that never turned a move on is unchanged.</summary>
    public static void SaveHover(string workspaceRoot, bool hover) => Save(workspaceRoot, Other(workspaceRoot) with { Hover = hover });
    /// <summary>As <see cref="SaveHover"/>, for Sparx's help.</summary>
    public static void SaveSparxTreasure(string workspaceRoot, bool sparx) => Save(workspaceRoot, Other(workspaceRoot) with { SparxTreasure = sparx });
    /// <summary>As <see cref="SaveHover"/>, for the skill points.</summary>
    public static void SaveSkillPoints(string workspaceRoot, bool on) => Save(workspaceRoot, Other(workspaceRoot) with { SkillPoints = on });

    /// <summary>The choices not being saved now; a file that can't be read is replaced (the choice made again counts).</summary>
    private static Choices Other(string workspaceRoot)
    {
        try { return Load(workspaceRoot); }
        catch (Exception e) when (e is InvalidDataException or JsonException) { return default; }
    }

    private static void Save(string workspaceRoot, Choices choices)
    {
        string path = PathFor(workspaceRoot);
        if (choices.None) { if (File.Exists(path)) File.Delete(path); return; }
        var root = new JsonObject { ["schemaVersion"] = SchemaVersion, [HoverKey] = choices.Hover };
        if (choices.SparxTreasure) root[SparxKey] = true;
        if (choices.SkillPoints) root[SkillPointsKey] = true;
        string temp = path + ".tmp";
        File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, overwrite: true);
    }
}
