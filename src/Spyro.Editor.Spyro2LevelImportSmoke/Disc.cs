using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Manual check with both discs (the Spyro 2 disc and the original Spyro the Dragon disc): every Spyro 2 level (the
/// big ones in halves) is rebuilt for Stone Hill's place with the real carriers and texture memory, and the outcome is
/// held to the release's: every level and homeworld and the three boss arenas import, with Spyro starting at or near
/// Spyro 2's own start; Glimmer and Colossus as measured, water and lava where Spyro 2 has them; the speedways that have no floor to start on are refused in
/// words. Prints one line per level.</summary>
static class Disc
{
    public static async Task<int> Run(string spyro2, string usa, string workspace)
    {
        int checks = 0;
        void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
        var catalog = LevelCatalog.Load(workspace);
        var disc = new Spyro2Disc(spyro2);
        var lib = new UniversalSourceLibrary(usa, catalog);
        var carriers = YearOfTheDragonLevelImport.Carriers(lib, catalog, [.. catalog.Levels.Select(l => l.Key)], usa);
        var binding = Survey.Binding(usa, catalog, "stonehill");
        var vram = await NativeAuthoredPictureVram.CaptureAsync(usa, new(carriers[0].Wad, carriers[0].Id), lib.Get("stonehill").Data.Vram().ToArray());
        float kill = NativeKillHeights.Minimum(lib.Disc.Exe, binding.LevelId);
        string folder = Path.Combine(Path.GetTempPath(), "spyro2-import-disc-" + Guid.NewGuid().ToString("N"));
        Dictionary<string, YearOfTheDragonImportReport> done = [];
        Dictionary<string, string> refused = [];
        try
        {
            foreach (var level in Spyro2Levels.Read(disc))
            {
                byte[] entry = Spyro2Levels.ReadEntry(disc, level);
                var data = Spyro2LevelData.Parse(level, entry);
                var moving = Spyro2LevelImport.MovingTriangles(entry, level.Name);
                foreach (var part in Spyro2LevelImport.TooBigWhole.Contains(level.Name) ? new[] { Spyro2LevelPart.StartHalf, Spyro2LevelPart.OtherHalf } : [Spyro2LevelPart.Whole])
                {
                    string label = level.Name + (part == Spyro2LevelPart.Whole ? "" : part == Spyro2LevelPart.StartHalf ? " 1/2" : " 2/2");
                    try
                    {
                        var r = (await Spyro2LevelImport.BuildAsync(data, binding, carriers, vram.Test, new() { PictureFolder = folder, Part = part }, killHeight: kill, moving: moving)).Report;
                        done[label] = r;
                        Console.WriteLine($"{level.Index,2} {label,-20} faces {r.Faces,5} (drawn only {r.DrawnOnlyFaces,4}, undrawn collision {r.UndrawnCollisionFaces,5}) sectors {r.NativeSectors,3} " +
                            $"textures {r.Textures,3}->{r.KeptTextures,3} terrain {r.TerrainBytes,7:N0} ground [{string.Join(", ", r.GroundKinds.Select(k => $"{k.Value} {k.Key}"))}] " +
                            $"swim-only {r.SwimOnlyPlaces.Count} places {r.SwimOnlyPlaces.Sum(p => p.Area):N0} sq, gem places {r.SwimOnlyGemPlaces} start: {r.SpawnSource}");
                        Console.WriteLine("     " + string.Join(" | ", r.Swimming));
                    }
                    catch (Spyro2LevelImportException e) { refused[label] = e.Message; Console.WriteLine($"{level.Index,2} {label,-20} REFUSED {e.Message}"); }
                }
                if (Spyro2LevelImport.TooBigWhole.Contains(level.Name))
                {
                    bool whole = false;
                    try { await Spyro2LevelImport.BuildAsync(data, binding, carriers, null, new() { PictureFolder = folder, CheckTextureMemory = false }, killHeight: kill, moving: moving); }
                    catch (Spyro2LevelImportException e) { whole = e.Message.Contains("halves") || e.Message.Contains("larger than the game can load"); }
                    Check(whole, $"{level.Name} is refused whole");
                }
            }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        foreach (var level in Spyro2Levels.All.Where(l => l.Kind != Spyro2LevelKind.Speedway))
            Check(Spyro2LevelImport.TooBigWhole.Contains(level.Name) ? done.ContainsKey(level.Name + " 1/2") && done.ContainsKey(level.Name + " 2/2") : done.ContainsKey(level.Name),
                $"{level.Name} imports for Stone Hill's place");
        bool Speedway(string label) => Spyro2Levels.All.Any(l => l.Kind == Spyro2LevelKind.Speedway && label.StartsWith(l.Name, StringComparison.Ordinal));
        Check(done.Where(d => !d.Key.EndsWith(" 2/2") && !Speedway(d.Key)).All(d => d.Value.SpawnSource.Contains("Spyro 2's own start")), "every first half and whole level but the speedways starts at or near Spyro 2's own start");
        Check(done.Where(d => d.Key.EndsWith(" 2/2")).All(d => d.Value.SpawnSource.Contains("where the first half ends")), "every second half starts where its first half ends");
        Check(done.Values.All(r => r.Swimming.Count > 0), "every level says what only swimming reaches (or that nothing does)");
        Check(done.Values.All(r => r.NativeSectors <= 127 && r.TerrainBytes <= 0xA0000 && r.Faces <= 7167 && r.KeptTextures <= 127), "within the game's limits");
        var glimmer = done["Glimmer"];
        Check(glimmer.Faces == 6399 && glimmer.Spawn.X == 4294 && glimmer.Spawn.Y == 2073 && glimmer.Heading == 101 && glimmer.SpawnSource.Contains("landing pad"), "Glimmer: 6,399 faces; Spyro starts where Spyro 2 starts him, on a landing pad");
        var colossus = done["Colossus"];
        Check(colossus.Faces == 6513 && colossus.SpawnSource.Contains("as it is") && colossus.Warnings.Any(w => w.Contains("icy")) && !colossus.GroundKinds.ContainsKey("water"),
            "Colossus: its ice is ground, its start as it is (its 220 water-bit triangles are not flat: no water)");
        Check(done["Idol Springs"].GroundKinds.ContainsKey("water") && done["Mystic Marsh"].GroundKinds.ContainsKey("deadly water") && done["Magma Cone"].GroundKinds.ContainsKey("lava"),
            "Idol Springs' water, Mystic Marsh's deadly sinking ground, Magma Cone's lava");
        Check(refused.Keys.All(k => k.StartsWith("Canyon Speedway") || k.StartsWith("Metro Speedway")) && refused.Values.All(m => m.Contains("Spyro flies through")), "only speedways are refused, in words");
        Console.WriteLine($"{done.Count} imported, {refused.Count} refused");
        Console.WriteLine($"SPYRO2_IMPORT_DISC_OK checks={checks}");
        return 0;
    }
}
