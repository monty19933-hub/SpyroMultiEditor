using System.Text.Json;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Persistence;

/// <summary>The project's choice for Year of the Dragon eggs added to the first two games.</summary>
public static class CrossoverHatchlingSettings
{
    public const string FileName = "crossover-hatchling.json";

    public static CrossoverHatchling Load(string workspace)
    {
        string path = Path.Combine(workspace, FileName);
        if (!File.Exists(path)) return CrossoverHatchling.Miles;
        using var json = JsonDocument.Parse(File.ReadAllBytes(path));
        if (json.RootElement.ValueKind == JsonValueKind.Object &&
            json.RootElement.TryGetProperty("hatchling", out var value) &&
            value.ValueKind == JsonValueKind.String)
        {
            string? name = value.GetString();
            if (Enum.TryParse(name, ignoreCase: true, out CrossoverHatchling hatchling) && Enum.IsDefined(hatchling) &&
                name == hatchling.ToString().ToLowerInvariant())
                return hatchling;
            throw new InvalidDataException("Unknown crossover hatchling.");
        }
        throw new InvalidDataException("The crossover hatchling setting is missing.");
    }

    public static void Save(string workspace, CrossoverHatchling hatchling)
    {
        if (!Enum.IsDefined(hatchling))
            throw new ArgumentOutOfRangeException(nameof(hatchling));
        string name = hatchling.ToString().ToLowerInvariant();
        string path = Path.Combine(workspace, FileName);
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(pending, JsonSerializer.SerializeToUtf8Bytes(new { hatchling = name }));
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(pending)) File.Delete(pending);
        }
    }
}
