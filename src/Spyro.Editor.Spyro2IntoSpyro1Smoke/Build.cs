using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Test images: Spyro 2 kinds placed in a Spyro the Dragon level and the image written (emulator tests).</summary>
static class Build
{
    /// <summary>layout: {"level": key, "objects": [{"kind": id, "x", "y", "z" (editor units), "yaw"?, "reward"? (hex byte)}],
    /// "native": [{"level": key, "row": n, "x","y","z"}] (Spyro the Dragon objects placed with them, for comparison)}.</summary>
    /// <remarks>A kind "yotd:&lt;id&gt;" is a Year of the Dragon kind (<see cref="YotdIntoSpyro1"/>; YOTD_DISC names the disc).</remarks>
    public static void Run(string usa, string catalogRoot, string spyro2, string output, string layoutPath)
    {
        var catalog = LevelCatalog.Load(catalogRoot);
        var lib = new UniversalSourceLibrary(usa, catalog);
        if (spyro2 != "-") Spyro2IntoSpyro1.Attach(lib, new Spyro2Disc(spyro2));
        if (Environment.GetEnvironmentVariable("YOTD_DISC") is { Length: > 0 } yotd) YotdIntoSpyro1.Attach(lib, new Spyro.Editor.Core.Music.YearOfTheDragonDisc(yotd));
        using var layout = JsonDocument.Parse(File.ReadAllBytes(layoutPath));
        string levelKey = layout.RootElement.GetProperty("level").GetString()!;
        List<UniversalMobyPlacement> placements = [];
        foreach (var o in layout.RootElement.GetProperty("objects").EnumerateArray())
        {
            string id = o.GetProperty("kind").GetString()!;
            var kind = (id.StartsWith(YotdIntoSpyro1.KeyPrefix, StringComparison.Ordinal) ? YotdIntoSpyro1.Find(id) : Spyro2IntoSpyro1.Find(id)) ?? throw new ArgumentException("unknown kind " + id);
            byte? reward = o.TryGetProperty("reward", out var r) ? Convert.ToByte(r.GetString(), 16) : null;
            placements.Add(Spyro2IntoSpyro1.Placement(kind, o.GetProperty("x").GetInt32() * 16, o.GetProperty("y").GetInt32() * 16, o.GetProperty("z").GetInt32() * 16,
                o.TryGetProperty("yaw", out var yaw) ? yaw.GetInt32() : null, reward));
        }
        if (layout.RootElement.TryGetProperty("native", out var native))
            foreach (var o in native.EnumerateArray())
                placements.Add(new(o.GetProperty("level").GetString()!, o.GetProperty("row").GetInt32(), o.GetProperty("x").GetInt32() * 16,
                    o.GetProperty("y").GetInt32() * 16, o.GetProperty("z").GetInt32() * 16));
        var result = UniversalMobyExport.Apply(lib, usa, output, catalog, new Dictionary<string, IReadOnlyList<UniversalMobyPlacement>> { [levelKey] = placements });
        var c = result.Levels.Single().Compose;
        Console.WriteLine($"exported {result.OutputImagePath} sha256={result.OutputImageSha256}");
        Console.WriteLine($"treasure {c.TreasureDelta:+0;-0} new rows {string.Join(",", c.NewRowIndices)} save rows {string.Join(",", c.PlacementSaveRows)} vram used {c.VramBytesUsed} ram headroom {c.Ram.FinalHeadroom}");
        Console.WriteLine($"ram: overlay +{c.Ram.OverlayGrowth} models +{c.Ram.ModelGrowth} scene +{c.Ram.SceneGrowth} data +{c.Ram.DataGrowth}; behaviour {string.Join(", ", c.Behavior.Select(b => b.ToString()))}");
        foreach (var k in c.Classes) Console.WriteLine($"  {k.SourceLevelKey} class 0x{k.ClassId:X3} -> 0x{k.DestinationClassId:X3} model={k.ModelImported} behaviour={k.BehaviorImported} bytes={k.ModelBytes} tex={k.Textures} snd={k.Sounds}");
        foreach (var w in c.Warnings) Console.WriteLine("  warning: " + w);
        Console.WriteLine("SPYRO2_INTO1_EXPORT_OK");
    }

    public static void Rows(string usa, string catalogRoot, string levelKey)
    {
        var catalog = LevelCatalog.Load(catalogRoot);
        var lib = new UniversalSourceLibrary(usa, catalog);
        var data = lib.Get(levelKey).Data;
        for (int i = 0; i < data.Scene().RowCount; i++)
        {
            byte[] row = data.Row(i);
            Console.WriteLine($"row {i,3} class 0x{BinaryPrimitives.ReadUInt16LittleEndian(row.AsSpan(0x36)):X3} at {BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(0xC)) / 16},{BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(0x10)) / 16},{BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(0x14)) / 16} reward {row[0x53]:X2}");
        }
    }
}

static class CatalogDump
{
    public static void Run(string usa, string catalogRoot, string spyro2)
    {
        var lib = new UniversalSourceLibrary(usa, LevelCatalog.Load(catalogRoot));
        Spyro2IntoSpyro1.Attach(lib, new Spyro2Disc(spyro2));
        foreach (var e in Spyro2IntoSpyro1Catalog.Entries(true, lib))
            Console.WriteLine($"{e.Id,-22} {e.Name,-38} {e.Category,-12} class 0x{e.ClassId:X3} {e.Default.SourceLevelKey}#{e.Default.SourceRow} model {e.Default.ModelBytes} code {e.Default.BehaviorBytes} props {e.Default.PropertiesBytes} {e.RestrictionReason}");
        foreach (var r in Spyro2IntoSpyro1Catalog.Refused) Console.WriteLine($"refused: {r.Name}: {r.Reason}");
    }
}
