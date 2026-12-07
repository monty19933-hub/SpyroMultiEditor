using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Test images: orbs and eggs placed in the game's own levels, the image written (emulator tests).</summary>
static class Build
{
    /// <summary>layout: {"levels": {key: [{"kind": "orb"|"egg", "x", "y", "z" (editor units), "yaw"?}]},
    /// "native": {key: [{"level": key, "row": n, "x","y","z"}]} (Spyro the Dragon objects placed with them),
    /// "goal": {"kind": "everything"|"total"|"percent", "value": n}?}.</summary>
    public static void Run(string usa, string catalogRoot, string spyro2, string yotdPath, string output, string layoutPath)
    {
        var catalog = LevelCatalog.Load(catalogRoot);
        var lib = new UniversalSourceLibrary(usa, catalog);
        Spyro2IntoSpyro1.Attach(lib, new Spyro2Disc(spyro2));
        var yotd = new YearOfTheDragonDisc(yotdPath);
        using var layout = JsonDocument.Parse(File.ReadAllBytes(layoutPath));
        Dictionary<string, IReadOnlyList<UniversalMobyPlacement>> placements = new(StringComparer.OrdinalIgnoreCase);
        foreach (var level in layout.RootElement.GetProperty("levels").EnumerateObject())
        {
            List<UniversalMobyPlacement> list = [];
            foreach (var o in level.Value.EnumerateArray())
            {
                var kind = o.GetProperty("kind").GetString() == "orb" ? ObjectiveKind.Orb : ObjectiveKind.Egg;
                int x, y, z;
                if (o.TryGetProperty("nearRow", out var near))
                {
                    // Beside one of the level's own objects (world units of offset).
                    byte[] row = lib.Get(level.Name).Data.Row(near.GetInt32());
                    x = BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(0xC)) + (o.TryGetProperty("dx", out var dx) ? dx.GetInt32() : 0);
                    y = BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(0x10)) + (o.TryGetProperty("dy", out var dy) ? dy.GetInt32() : 0);
                    z = BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(0x14));
                }
                else (x, y, z) = (o.GetProperty("x").GetInt32() * 16, o.GetProperty("y").GetInt32() * 16, o.GetProperty("z").GetInt32() * 16);
                list.Add(ObjectiveCollectibles.Placement(kind, x, y, z, o.TryGetProperty("yaw", out var yaw) ? yaw.GetInt32() : null) with { PersistentSlot = list.Count });
            }
            placements[level.Name] = list;
        }
        if (layout.RootElement.TryGetProperty("native", out var native))
            foreach (var level in native.EnumerateObject())
            {
                var list = placements.TryGetValue(level.Name, out var have) ? have.ToList() : [];
                foreach (var o in level.Value.EnumerateArray())
                    list.Add(new(o.GetProperty("level").GetString()!, o.GetProperty("row").GetInt32(), o.GetProperty("x").GetInt32() * 16,
                        o.GetProperty("y").GetInt32() * 16, o.GetProperty("z").GetInt32() * 16) { });
                placements[level.Name] = list;
            }
        string staged = layout.RootElement.TryGetProperty("goal", out _) ? output + ".objects.bin" : output;
        var result = UniversalMobyExport.Apply(lib, usa, staged, catalog, placements, yotd: yotd);
        foreach (var r in result.Levels)
        {
            var c = r.Compose;
            Console.WriteLine($"{r.LevelName}: new rows {string.Join(",", c.NewRowIndices)} save rows {string.Join(",", c.PlacementSaveRows)} vram used {c.VramBytesUsed} ram headroom {c.Ram.FinalHeadroom}");
            foreach (var k in c.Classes) Console.WriteLine($"  {k.SourceLevelKey} class 0x{k.ClassId:X3} -> 0x{k.DestinationClassId:X3} model={k.ModelImported} bytes={k.ModelBytes} tex={k.Textures} snd={k.Sounds}");
            foreach (var w in c.Warnings) Console.WriteLine("  warning: " + w);
        }
        if (staged != output)
        {
            var goal = Goal(layout.RootElement.GetProperty("goal"));
            ObjectiveEndGoals.ApplyToImage(staged, output, goal);
            File.Delete(staged);
        }
        Console.WriteLine(ObjectiveTotals.Read(output).Describe());
        Console.WriteLine($"exported {output}");
        Console.WriteLine("OBJECTIVES_EXPORT_OK");
    }

    /// <summary>A whole game: retail-level placements ("levels", as in <see cref="Run"/>), and a New Level (the starter
    /// meadow, "newLevel": {"name": ..., "objects": [...]}) built in place 65; New Game starts in "start" (10 or 65);
    /// "goal" as in <see cref="Run"/>.</summary>
    public static async Task RunWhole(string usa, string catalogRoot, string spyro2, string yotdPath, string output, string layoutPath)
    {
        var catalog = LevelCatalog.Load(catalogRoot);
        var lib = new UniversalSourceLibrary(usa, catalog);
        Spyro2IntoSpyro1.Attach(lib, new Spyro2Disc(spyro2));
        var yotd = new YearOfTheDragonDisc(yotdPath);
        using var layout = JsonDocument.Parse(File.ReadAllBytes(layoutPath));
        var root = layout.RootElement;
        List<UniversalMobyPlacement> Objects(JsonElement list)
        {
            List<UniversalMobyPlacement> result = [];
            foreach (var o in list.EnumerateArray())
            {
                var kind = o.GetProperty("kind").GetString() == "orb" ? ObjectiveKind.Orb : ObjectiveKind.Egg;
                result.Add(ObjectiveCollectibles.Placement(kind, o.GetProperty("x").GetInt32() * 16, o.GetProperty("y").GetInt32() * 16, o.GetProperty("z").GetInt32() * 16) with { PersistentSlot = result.Count });
            }
            return result;
        }
        string dir = Path.GetDirectoryName(Path.GetFullPath(output))!, work = Path.Combine(dir, "ws-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            string? staged = null; IReadOnlyList<(int, int, int)> retailColumn = [];
            if (root.TryGetProperty("levels", out var levels))
            {
                Dictionary<string, IReadOnlyList<UniversalMobyPlacement>> placements = new(StringComparer.OrdinalIgnoreCase);
                foreach (var level in levels.EnumerateObject()) placements[level.Name] = Objects(level.Value);
                staged = Path.Combine(work, "retail.bin");
                var retail = UniversalMobyExport.Apply(lib, usa, staged, catalog, placements, yotd: yotd, deferSpecialHooks: true);
                retailColumn = retail.ActiveDragonflyEggs;
            }
            var nl = root.GetProperty("newLevel");
            var meadow = StarterLevel.Create(nl.GetProperty("name").GetString()!, catalog);
            int start = root.TryGetProperty("start", out var st) ? st.GetInt32() : 65;
            string built = root.TryGetProperty("goal", out _) ? Path.Combine(work, "built.bin") : output;
            await NativeAuthoredProjectExporter.ExportAsync(lib, catalog, [new(meadow, Objects(nl.GetProperty("objects")))], null, built, work, start,
                stagedRetailImage: staged, retailEggs: [.. retailColumn], yotd: yotd);
            if (built != output) ObjectiveEndGoals.ApplyToImage(built, output, Goal(root.GetProperty("goal")));
            Console.WriteLine(ObjectiveTotals.Read(output).Describe());
            Console.WriteLine($"exported {output}");
            Console.WriteLine("OBJECTIVES_EXPORT_OK");
        }
        finally { Directory.Delete(work, true); }
    }

    public static ObjectiveEndGoal Goal(JsonElement e)
    {
        string kind = e.GetProperty("kind").GetString()!;
        int value = e.TryGetProperty("value", out var v) ? v.GetInt32() : 0;
        return kind switch
        {
            "total" => ObjectiveEndGoal.Total(value),
            "percent" => ObjectiveEndGoal.Percent(value),
            _ => ObjectiveEndGoal.Everything,
        };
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
