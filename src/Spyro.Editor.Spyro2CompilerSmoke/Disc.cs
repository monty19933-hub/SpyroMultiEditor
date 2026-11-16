using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Spyro2CompilerSmoke;

/// <summary>Checks on the user's Spyro 2 disc (manual; not in the gate): every level's drawing tree decodes; every
/// level's own faces compile back into it within the game's limits (or are refused in words); a random level compiles
/// into every level that has room; with the editor's repository (its level catalog) and level cache, Spyro the
/// Dragon levels compile into Glimmer.</summary>
internal static class Disc
{
    private static int _checks, _failed;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) { _failed++; Console.WriteLine("FAIL " + what); }
    }

    public static int Run(string discPath, string? repo)
    {
        var disc = new Spyro2Disc(discPath);
        string pictures = Path.Combine(Path.GetTempPath(), "spyro2-compiler-disc-" + Environment.ProcessId);
        try
        {
            foreach (var level in Spyro2Levels.Read(disc))
            {
                byte[] entry = Spyro2Levels.ReadEntry(disc, level);
                var sub = Spyro2LevelData.Subfile(entry, level.Name)[1];
                var file = Spyro2TerrainFile.Parse(entry.AsSpan(sub.Offset, sub.Size).ToArray(), level.Name);
                // The release's drawing tree.
                if (file.Block2.Length > 4)
                {
                    var nodes = Spyro2Visibility.Decode(file.Block2.AsSpan(4));
                    var data = Spyro2LevelData.Parse(level, entry);
                    var drawn = Spyro2Visibility.DrawnFrom(nodes, new(data.Start.X, data.Start.Y, data.Start.Z + 300));
                    Check(nodes.Count > 1 && nodes.All(n => n.Drawn.All(s => s < file.Sectors.Count)) && drawn.Count > 0,
                        $"{level.Name}: the drawing tree decodes ({nodes.Count} nodes, {drawn.Count} sectors drawn near the start)");
                }
                else Check(level.Name == "Icy Speedway", $"{level.Name}: no drawing tree (only Icy Speedway has none)");

                // Its own faces back into it.
                var scene = Spyro2Scene.Build(disc, level, Path.Combine(pictures, level.Index.ToString())).Scene with { ViewOnlyGame = null };
                try
                {
                    var r = Spyro2TerrainCompiler.Compile(disc, level, scene, new Spyro2TerrainCompileOptions { MaterialColour = Spyro2TerrainCompiler.PictureColours(), Water = Spyro2WaterRule.Swim });
                    var built = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(file, r.Ground), level.Name);
                    Check(built.Sectors.Sum(s => s.NearFaces.Length) == scene.Surfaces.Count, $"{level.Name}: its own {scene.Surfaces.Count} faces compiled back");
                    Check(built.Sectors.All(s => s.FarWords <= 255 && s.NearVertices.Length <= 128 && s.NearFaces.Length <= 255 && s.FarVertices.Length <= 128), $"{level.Name}: every sector within the game's limits");
                    Check(built.Sectors.SelectMany(s => s.NearFaces).All(f => (f[12] & 0x7F) < file.TextureBlock.Length / 48), $"{level.Name}: only the level's own textures");
                    var w = Spyro2TerrainCompiler.Write(level, entry, r.Ground, null);
                    var back = Spyro2LevelData.Parse(level, w.Entry);
                    Check(back.Sectors.Count == r.Report.Sectors && back.Collision.Count == r.Report.Triangles, $"{level.Name}: the reader reads the written level");
                    Console.WriteLine($"{level.Index,2} {level.Name,-16} own faces: {r.Report.Faces} faces, {r.Report.Sectors} sectors, {r.Report.Triangles} triangles, tree {r.Report.TreeNodes} nodes, memory {r.Report.MemoryGrowth:+#,0;-#,0;0} of {r.Report.MemoryRoom:N0}");
                }
                catch (InvalidDataException e)
                {
                    Check(e.Message.Contains(level.Name) && !e.Message.Contains("Exception"), $"{level.Name}: refused in words ({e.Message})");
                    Console.WriteLine($"{level.Index,2} {level.Name,-16} own faces refused: {e.Message}");
                }
            }

            if (repo is not null)
            {
                var catalog = LevelCatalog.Load(repo);
                // With Spyro the Dragon's disc (SPYRO1_IMAGE) the new grounds bring their own pictures.
                var own = Spyro2TerrainCompiler.Pictures(Environment.GetEnvironmentVariable("SPYRO1_IMAGE"));
                static string Pictures(Spyro2TerrainCompileReport report) => string.Join(" ", report.Notes.Where(n => n.Contains("own pictures") || n.Contains("did not fit")));
                foreach (var level in Spyro2Levels.Read(disc).Where(l => l.Kind is Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld))
                {
                    var made = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 1000 + level.Index, Style = LevelStyle.Valley, Size = LevelSize.Small, Hazards = false, Rivers = false }, catalog, compile: false);
                    try
                    {
                        var r = Spyro2TerrainCompiler.Compile(disc, level, made.Scene, new Spyro2TerrainCompileOptions { MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), MaterialPicture = own });
                        var edits = new Spyro2Edits();
                        r.ApplyTo(edits.For(level));
                        var problems = Spyro2Export.Check(disc, edits);
                        Check(problems.Count == 0, $"{level.Name}: a random valley builds ({string.Join("; ", problems)})");
                        Console.WriteLine($"{level.Index,2} {level.Name,-16} random valley: {r.Report.Faces} faces, {r.Report.Sectors} sectors, objects {r.Report.ObjectsKept} kept / {r.Report.ObjectsMoved} moved / {r.Report.ObjectsTakenOut} out, memory {r.Report.MemoryGrowth:+#,0;-#,0;0} {Pictures(r.Report)}");
                    }
                    catch (InvalidDataException e)
                    {
                        Check(e.Message.Contains(level.Name), $"{level.Name}: random valley refused in words ({e.Message})");
                        Console.WriteLine($"{level.Index,2} {level.Name,-16} random valley refused: {e.Message}");
                    }
                }
                string cache = CompileCommands.Cache;
                if (Directory.Exists(cache))
                    foreach (string key in new[] { "darkhollow", "artisans", "stonehill", "townsquare", "toasty" })
                    {
                        string path = Path.Combine(cache, key + "-runtime-scene-editor-overlay.json");
                        if (!File.Exists(path) || catalog.FindByKey(key) is not { } def) continue;
                        var scene = Spyro2CrossoverScenes.FromSpyro1(Spyro.Editor.Core.Scene.GeometryOverlayLoader.LoadFirstCandidate(path), def.DisplayName, def.SourceWadEntry);
                        var glimmer = Spyro2Levels.All[1];
                        try
                        {
                            var r = Spyro2TerrainCompiler.Compile(disc, glimmer, scene, new Spyro2TerrainCompileOptions { MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), MaterialPicture = own });
                            Check(r.Report.Faces > 0, $"Spyro the Dragon's {def.DisplayName} into Glimmer");
                            Console.WriteLine($"Spyro the Dragon's {def.DisplayName} -> Glimmer: {r.Report.Faces} faces, {r.Report.Sectors} sectors, memory {r.Report.MemoryGrowth:+#,0;-#,0;0} of {r.Report.MemoryRoom:N0} {Pictures(r.Report)}");
                        }
                        catch (InvalidDataException e)
                        {
                            Check(e.Message.Contains("Glimmer"), $"Spyro the Dragon's {def.DisplayName}: refused in words ({e.Message})");
                            Console.WriteLine($"Spyro the Dragon's {def.DisplayName} -> Glimmer refused: {e.Message}");
                        }
                    }
            }
        }
        finally { try { Directory.Delete(pictures, true); } catch (IOException) { } }
        Console.WriteLine(_failed == 0 ? $"SPYRO2_COMPILER_DISC_OK checks={_checks}" : $"SPYRO2_COMPILER_DISC_FAILED {_failed} of {_checks}");
        return _failed == 0 ? 0 : 1;
    }
}
