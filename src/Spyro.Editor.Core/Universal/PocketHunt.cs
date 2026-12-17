using System.Text.Json;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Universal;

/// <summary>A physical collected flag, after row allocation. Never a palette, model or preview row.</summary>
public readonly record struct HuntEgg(int Level, int Bit);

public sealed record PocketHunt(string Format, int Host, HuntEgg[] Eggs)
{
    private const string Version = "spyro-multi-editor/dragonfly-hunt/1";
    public static string PathFor(string image) => Path.ChangeExtension(image, ".eggs.json");
    public static PocketHunt Read(string path)
    {
        if (new FileInfo(path).Length > 1024 * 1024) throw new InvalidDataException("Choose the .eggs.json beside your exported game.");
        var hunt = JsonSerializer.Deserialize<PocketHunt>(File.ReadAllBytes(path));
        if (hunt?.Format != Version || hunt.Host is < 1 or > 3 || hunt.Eggs is not { Length: > 0 } ||
            hunt.Eggs.Distinct().Count() != hunt.Eggs.Length || hunt.Eggs.Any(e => e.Bit is < 0 or >= 256 ||
                e.Level < 0 || e.Level >= (hunt.Host == 1 ? 36 : 64)))
            throw new InvalidDataException("This is not a valid dragonfly hunt map. Select the .eggs.json created with your game.");
        return hunt;
    }

    public static IEnumerable<HuntEgg> First(IEnumerable<(int LevelIndex, int Row, int Colour)> rows) =>
        rows.Where(e => (uint)e.Colour < UniversalDragonflyEggs.Variants.Length).Select(e => new HuntEgg(e.LevelIndex, e.Row));

    // Keep the map in the export transaction. Never replace unrelated files sharing the extension.
    public static IEnumerable<ExportArtifactReplacement> Stage(string output, string staging, int host, IEnumerable<HuntEgg> eggs)
    {
        string target = PathFor(output);
        if (File.Exists(target)) _ = Read(target);
        var rows = eggs.Distinct().OrderBy(e => e.Level).ThenBy(e => e.Bit).ToArray();
        if (rows.Length == 0)
        {
            if (File.Exists(target)) yield return new(target, null);
            yield break;
        }
        string tmp = staging + ".hunt.tmp";
        using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            JsonSerializer.Serialize(stream, new PocketHunt(Version, host, rows));
        _ = Read(tmp);
        yield return new(target, tmp);
    }

    internal static IEnumerable<ExportArtifactReplacement> Forward(string output, string staged)
    {
        var dest = PathFor(output);
        if (File.Exists(dest)) _ = Read(dest);
        if (File.Exists(PathFor(staged))) yield return new(dest, PathFor(staged));
        else if (File.Exists(dest)) yield return new(dest, null);
    }
}
