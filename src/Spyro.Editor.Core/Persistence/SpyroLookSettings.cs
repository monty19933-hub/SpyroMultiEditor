using System.Text.Json;
using System.Text.Json.Nodes;

namespace Spyro.Editor.Core.Persistence;

/// <summary>Which Spyro the games Create BIN makes draw (<see cref="Exporting.NativeSpyroLook"/>).</summary>
public enum SpyroLook
{
    /// <summary>The game's own Spyro (no file: a project that never chose is unchanged).</summary>
    SpyroTheDragon = 0,
    /// <summary>Spyro 2's own Spyro, with his animations, where the look covers his moves.</summary>
    Spyro2 = 1,
    /// <summary>Hunter the cheetah from Year of the Dragon, with his bow, his run on all fours and his speedway wings.</summary>
    Hunter = 2,
    /// <summary>Ripto from Spyro 2, with the lightning of his scepter, and its blow in a charge.</summary>
    Ripto = 3,
}

/// <summary>The project's choice of Spyro's look, for the Game tab. Saved as spyro-look.json in the project folder:
/// {"schemaVersion": 1, "look": "spyro2"} (or "hunter", "ripto"); no file means Spyro the Dragon's own look.</summary>
public static class SpyroLookSettings
{
    public const string FileName = "spyro-look.json";
    public const int SchemaVersion = 1;
    public const string Spyro2Key = "spyro2", HunterKey = "hunter", RiptoKey = "ripto";

    public static string PathFor(string workspaceRoot) => Path.Combine(workspaceRoot, FileName);

    public static SpyroLook Load(string workspaceRoot)
    {
        string path = PathFor(workspaceRoot);
        if (!File.Exists(path)) return SpyroLook.SpyroTheDragon;
        var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new InvalidDataException($"{FileName} is not a settings object.");
        if ((root["schemaVersion"] as System.Text.Json.Nodes.JsonValue)?.TryGetValue(out int version) != true || version != SchemaVersion)
            throw new InvalidDataException($"{FileName} has an unknown version.");
        string? look = (root["look"] as System.Text.Json.Nodes.JsonValue)?.TryGetValue(out string? name) == true ? name : null;
        return look switch
        {
            Spyro2Key => SpyroLook.Spyro2,
            HunterKey => SpyroLook.Hunter,
            RiptoKey => SpyroLook.Ripto,
            _ => throw new InvalidDataException($"{FileName} names a look this editor does not know.")
        };
    }

    /// <summary>Saves the choice; Spyro the Dragon's own look removes the file.</summary>
    public static void Save(string workspaceRoot, SpyroLook look)
    {
        string path = PathFor(workspaceRoot);
        if (look == SpyroLook.SpyroTheDragon) { if (File.Exists(path)) File.Delete(path); return; }
        var root = new JsonObject { ["schemaVersion"] = SchemaVersion, ["look"] = look switch { SpyroLook.Hunter => HunterKey, SpyroLook.Ripto => RiptoKey, _ => Spyro2Key } };
        string temp = path + ".tmp";
        File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, overwrite: true);
    }
}
