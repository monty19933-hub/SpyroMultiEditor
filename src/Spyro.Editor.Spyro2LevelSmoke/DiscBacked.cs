using Spyro.Editor.Core.Spyro2;

/// <summary>Checks against the user's Spyro 2 disc.</summary>
internal static class DiscBacked
{
    public static int Run(string image, string? outFolder)
    {
        var disc = new Spyro2Disc(image);
        var levels = Spyro2Levels.Read(disc);
        string folder = outFolder ?? Path.Combine(Path.GetTempPath(), "spyro2-smoke-" + Guid.NewGuid().ToString("N"));
        int checks = 0, failures = 0;
        void Check(bool ok, string what) { checks++; if (!ok) { failures++; Console.WriteLine("FAILED: " + what); } }
        try
        {
            foreach (var level in levels)
            {
                var data = Spyro2LevelData.Read(disc, level);
                var scene = Spyro2Scene.BuildAsync(data, Path.Combine(folder, YearOfTheDragonSlug(level.Name))).GetAwaiter().GetResult();
                int near = data.Sectors.Sum(s => s.NearFaces.Count), farFaces = data.Sectors.Sum(s => s.Far?.Faces.Count ?? 0);
                Console.WriteLine($"{level.Index,2} {level.Name,-16} sectors {data.Sectors.Count,3} near {near,5} far {farFaces,5} faces {scene.Scene.Surfaces.Count,5} " +
                    $"textures {data.Textures.Count,3} collision {data.Collision.Count,5} kinds {data.GroundKinds.Count,2} objects {data.Objects.Count,3} gems {data.PlacedGems,3} " +
                    $"start ({data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}) h{data.StartHeading} sky {(data.SkyBackground is { } c ? $"{c.R},{c.G},{c.B}" : "-")}");
                foreach (string line in scene.Report) Console.WriteLine("     " + line);
                Check(data.Sectors.Count > 0 && near > 0, $"{level.Name} has terrain");
                Check(data.Objects.Count > 0, $"{level.Name} has objects");
                Check(data.SkyBackground != null, $"{level.Name} has a sky");
                var geometry = scene.Scene.ProjectGeometry();
                Check(geometry.Polygons.Count == scene.Scene.Surfaces.Count && scene.Scene.ViewOnlyGame == Spyro2Scene.GameName, $"{level.Name}'s scene projects for the view");
                Check(scene.Scene.Surfaces.All(s => s.Material?.Image is { } png && File.Exists(png)), $"{level.Name}'s pictures are written");
                Check(level.Kind is Spyro2LevelKind.Boss or Spyro2LevelKind.Bonus or Spyro2LevelKind.Speedway ? data.PlacedGems == 0 : data.PlacedGems == 400,
                    $"{level.Name}'s placed gems ({data.PlacedGems}) match the game's total");
            }
        }
        finally
        {
            if (outFolder == null && Directory.Exists(folder)) Directory.Delete(folder, true);
        }
        Console.WriteLine(failures == 0 ? $"SPYRO2_LEVEL_DISC_OK levels={levels.Count} checks={checks}" : $"SPYRO2_LEVEL_DISC_FAILED failures={failures}");
        return failures == 0 ? 0 : 1;
    }

    private static string YearOfTheDragonSlug(string name) => Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevelImport.Slug(name);
}
