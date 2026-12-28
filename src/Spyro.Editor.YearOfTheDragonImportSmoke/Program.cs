using System.Text.Json;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

// Year of the Dragon level importer checks.
//   --source-free                                   decoder, face rules, ground kinds, merging, sector groups and start on
//                                                   a synthetic level (no disc)
//   --disc YOTD.bin USA.bin workspace [reference.scene.json]
//                                                   every level decodes; Lost Fleet's distant meshes match the pinned
//                                                   reader; Lost Fleet imports into Artisans and (with a reference scene)
//                                                   matches the hand-built Lost Fleet's faces, positions and flags
//   --import YOTD.bin USA.bin workspace level target out-dir
//                                                   one import: out-dir/<target>.scene.json, pictures, report
//   --disc-qa USA.bin workspace                     as --disc, the Year of the Dragon disc from YOTD_DISC or the workspace
//   --survey YOTD.bin                               decode every level, one line each
//   --areas-free                                    the Year of the Dragon tab's reader (main and sub-areas, scene, classes,
//                                                   pictures) on a synthetic level entry (no disc)
//   --write-free                                    the Year of the Dragon write side (edits file, object files, moves,
//                                                   removals, copies from anywhere, refusals, entry layout, memory room,
//                                                   Add Object's choices) on a synthetic level (no disc)
//   --yotd-objects | --yotd-build | --yotd-room     write-side labs with a disc (WriteLab.cs)
//   --random-free                                   random levels hosted in Year of the Dragon on a synthetic level (no disc)
//   --homeworlds-free                               random homeworlds in Year of the Dragon: return places, fixed places (no disc)
//   --logic-stage2-free                             randomizer logic stage 2: sub-area doorways, door code, the checker on made games (no disc)
//   --allnew-free                                   "everything new": task eggs to pick up, groups kept whole, the chase, the checker to 100% (no disc)
//   --yotd-terrain | --yotd-random                  random levels hosted in Year of the Dragon (RandomLab.cs)
//   --random-game-free                              Year of the Dragon as a Random Game host, Random objects (no disc)
//   --yotd-relay-all YOTD S1 catalog S2 [seed] [L,..] every ordinary level re-laid + other games mixed in (RandomGameLab.cs)
//   --areas YOTD.bin [out]                          the Year of the Dragon tab's reader on every area (main and sub-areas);
//                                                   with out: each class's picture and contact sheets (lab)
//   --all YOTD.bin USA.bin workspace target         import every level for the target (pictures to a temporary folder)
//   --vram USA.bin workspace target scene.json      texture memory left after a scene's materials and the rescue scenes
static int Fail(string message) { Console.WriteLine("FAILED: " + message); return 1; }

if (args.Length == 2 && args[0] == "--songs")
{
    // --songs <yotd disc>: every song of the song table, its length and the levels that play it.
    var disc = new Spyro.Editor.Core.Music.YearOfTheDragonDisc(args[1]);
    var levels = YearOfTheDragonLevels.All;
    for (int n = 0; n < Spyro.Editor.Core.Music.YearOfTheDragonDisc.Songs; n++)
    {
        string length;
        try { length = disc.Song(n).Length.ToString(); } catch (InvalidDataException e) { length = "unreadable: " + e.Message; }
        var by = levels.Where(l => disc.SongOfLevel(l.Index) == n).Select(l => $"{l.Index}:{l.Name}");
        Console.WriteLine($"song {n,2}: {length} sectors; levels {string.Join(", ", by)}");
    }
    return 0;
}
if (args.Length == 5 && args[0] == "--hurt-measure") return HurtWaterMeasure.Run(args[1], args[2], args[3], args[4]);
if (args.Length == 4 && args[0] == "--host-water-survey") return HostWaterLab.Survey(args[1], args[2], args[3]);
if (args.Length is 9 or 10 && args[0] == "--host-water") return HostWaterLab.Host(args[1], args[2], args[3], args[4], args[5], args[6], args[7], args[8], args.Length == 10 ? args[9] : null);
if (args.Length is 4 or 5 && args[0] == "--host-upgrade") return HostWaterLab.Upgrade(args[1], args[2], args[3], args.Length == 5 ? args[4] : null);
if (args.Length == 6 && args[0] == "--host-places") return HostWaterLab.Places(args[1], args[2], args[3], args[4], args[5]);
if (args.Length >= 6 && args[0] == "--host-texture") return HostWaterLab.Texture(args[1], args[2], args[3], args[4], args.Skip(5).Select(int.Parse));
if (args.Length == 3 && args[0] == "--host-liquids") return HostWaterLab.Liquids(args[1], args[2]);
if (args.Length == 7 && args[0] == "--hurt-yotd") return HurtWaterLab.Run(args[1], args[2], args[3], args[4], args[5], args[6]);
if (args.Length == 3 && args[0] == "--drown-levels") return DrownLevelsLab.Run(args[1], args[2]);
if (args.Length == 3 && args[0] == "--area-models")
{
    // A level's main area models: class, size, still (parts) or animated; which classes its objects are.
    var disc = new Spyro.Editor.Core.Music.YearOfTheDragonDisc(args[1]);
    var level = YearOfTheDragonLevels.Find(args[2]);
    byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
    var data = YearOfTheDragonAreaData.Parse(YearOfTheDragonAreas.Read(level, entry)[0], entry);
    foreach (var m in data.Models.Where(m => m.Slot > 0 && m.Class != 0 && m.Length >= 0x18))
    {
        byte[] b = data.ModelBytes(m);
        string kind = BitConverter.ToInt32(b, 0) < 0 ? $"still, {Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2StaticModels.Read(b).Count} parts" : "animated";
        Console.WriteLine($"class 0x{m.Class:X3}: {m.Length} bytes, {kind}");
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--sound-tables")
{
    // Each level's sound table as Spyro 2's layout reads it (sub-file 1's end, the bank after the texture memory in sub-file 0).
    var disc = new Spyro.Editor.Core.Music.YearOfTheDragonDisc(args[1]);
    foreach (var level in YearOfTheDragonLevels.All)
    {
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        byte[] sub0 = entry.AsSpan(subs[0].Offset, subs[0].Size).ToArray(), sub1 = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        try
        {
            var t = Spyro.Editor.Core.Spyro2.Spyro2SoundTable.Read(sub1, sub0, level.Name, YearOfTheDragonAreaData.VramBytes);
            Console.WriteLine($"{level.Index,2} {level.Name,-20} table at {t.TableAt:X} of sub1 {sub1.Length:X}, {t.Count} sounds, bank used {t.BankUsed:N0} of {sub0.Length - YearOfTheDragonAreaData.VramBytes:N0}");
        }
        catch (Exception e) { Console.WriteLine($"{level.Index,2} {level.Name,-20} {e.Message}"); }
    }
    return 0;
}
if (args.Length == 1 && args[0] == "--source-free") return SourceFree.Run();
if (args.Length == 1 && args[0] == "--areas-free") return AreasFree.Run();
if (args.Length == 1 && args[0] == "--write-free") return WriteFree.Run();
if (args.Length == 1 && args[0] == "--new-world-free") return NewWorldFree.Run();
// Songs and skies from the other games (YearOfTheDragonSongs, YearOfTheDragonSkies, Spyro 2's skies of the other games).
if (args.Length == 1 && args[0] == "--songs-skies-free") return SongsSkiesFree.Run();
// Brand-new songs (Core/Music/NewSongs): the composer, the sound, the song places of the three games.
if (args.Length == 1 && args[0] == "--new-songs-free") return NewSongsFree.Run();
if (args.Length >= 5 && args[0] == "--sky-lab") return SkiesLab.Run(args[1], args[2], args[3], args[4], args[5..]);
if (args.Length >= 5 && args[0] == "--songs-lab") return SongsSkiesLab.Songs(args[1], args[2], args[3], args[4], args[5..]);
if (args.Length == 1 && args[0] == "--foreign-free") return ForeignFree.Run();
if (args.Length == 1 && args[0] == "--objectives-free") return ObjectivesFree.Run();
// New objectives in the levels made anew (YearOfTheDragonTasks; 2026-12-28).
if (args.Length == 1 && args[0] == "--tasks-free") return TasksFree.Run();
if (args.Length == 9 && args[0] == "--yotd-tasks-lab") return TasksLab.Run(args[1], args[2], args[3], args[4], args[5], long.Parse(args[6]), args[7], args[8]);
if (args.Length == 4 && args[0] == "--yotd-objectives-models") return ObjectivesLab.Models(args[1], args[2], args[3]);
if (args.Length == 2 && args[0] == "--yotd-objectives-read") return ObjectivesLab.Read(args[1]);
if (args.Length == 1 && args[0] == "--yotd-objectives-sizes") return ObjectivesLab.Sizes();
if (args.Length == 6 && args[0] == "--yotd-objectives-spread") return ObjectivesLab.Spread(args[1], args[2], int.Parse(args[3]), int.Parse(args[4]), long.Parse(args[5]));
if (args.Length == 4 && args[0] == "--yotd-objects") return WriteLab.Objects(args[1], args[2], int.Parse(args[3]));
if (args.Length == 4 && args[0] == "--yotd-build") return WriteLab.Build(args[1], args[2], args[3]);
if (args.Length == 2 && args[0] == "--yotd-room") return WriteLab.Room(args[1]);
if (args.Length is >= 2 and <= 4 && args[0] == "--unread-pictures") return UnreadPicturesLab.Run(args[1], args.Length > 2 && args[2] == "spyro2", args.Length > 3 ? args[3] : null);
if (args.Length == 6 && args[0] == "--yotd-foreign-choices") return ForeignLab.Choices(args[1], args[2], args[3], args[4], args[5]);
if (args.Length == 7 && args[0] == "--yotd-foreign-build") return ForeignLab.Build(args[1], args[2], args[3], args[4], args[5], args[6]);
if (args.Length == 5 && args[0] == "--yotd-foreign-rescue") return ForeignLab.Rescue(args[1], args[2], args[3], args[4]);
if (args.Length == 5 && args[0] == "--yotd-foreign-all") return ForeignLab.All(args[1], args[2], args[3], args[4]);
if (args.Length == 1 && args[0] == "--random-free") return RandomFree.Run();
// Objects always stand on the floor (2026-11-28; no disc).
if (args.Length == 1 && args[0] == "--grounding-free") return GroundingFree.Run();
if (args.Length == 1 && args[0] == "--homeworlds-free") return HomeworldsFree.Run();
if (args.Length == 1 && args[0] == "--logic-stage2-free") return LogicStageFree.Run();
if (args.Length == 1 && args[0] == "--allnew-free") return AllNewFree.Run();
if (args.Length == 1 && args[0] == "--arrival-talk-free") return ArrivalTalkFree.Run();
if (args.Length is 2 or 3 && args[0] == "--yotd-arrival-talk") return ArrivalTalkLab.Run(args[1], args.Length > 2 ? args[2] : null);
if (args.Length == 1 && args[0] == "--random-game-free") return RandomGameFree.Run();
if (args.Length == 3 && args[0] == "--yotd-homeworld-facts") return HomeworldLab.Facts(args[1], int.Parse(args[2]));
if (args.Length == 3 && args[0] == "--yotd-doorways") return RandomGameLab.Doorways(args[1], int.Parse(args[2]));
if (args.Length is >= 5 and <= 7 && args[0] == "--yotd-relay-all") return RandomGameLab.RelayAll(args[1], args[2], args[3], args[4], args.Length > 5 ? long.Parse(args[5]) : 1, args.Length > 6 ? args[6] : null);
if (args.Length == 2 && args[0] == "--yotd-terrain") return RandomLab.Terrain(args[1]);
if (args.Length == 3 && args[0] == "--yotd-tree") return RandomLab.Tree(args[1], args[2]);
if (args.Length is 3 or 4 && args[0] == "--yotd-reindex") return RandomLab.Reindex(args[1], args[2], args.Length > 3 ? args[3] : null);
if (args.Length == 5 && args[0] == "--yotd-variant") return RandomLab.Variant(args[1], args[2], args[3], args[4]);
if (args.Length is >= 6 and <= 8 && args[0] == "--yotd-random") return RandomLab.Random(args[1], args[2], long.Parse(args[3]), args[4], args[5], args.Length > 6 ? args[6] : null, args.Length > 7 ? args[7] : null);
if (args.Length == 2 && args[0] == "--yotd-write-disc") return WriteDisc.Run(args[1]);
if (args.Length == 1 && args[0] == "--level-fill") { LevelFillCases.Run(); return 0; }
if (args.Length is 2 or 3 && args[0] == "--areas") return await AreaLab.Run(args[1], args.Length == 3 ? args[2] : null);
if (args.Length == 2 && args[0] == "--survey")
{
    var disc = new YearOfTheDragonDisc(args[1]);
    foreach (var level in YearOfTheDragonLevels.Read(disc)) Console.WriteLine(Survey.Line(disc, level));
    return 0;
}
if (args.Length == 7 && args[0] == "--import")
{
    var catalog = LevelCatalog.Load(args[3]);
    var level = YearOfTheDragonLevels.Find(args[4]);
    var binding = Survey.Binding(args[2], catalog, args[5]);
    Directory.CreateDirectory(args[6]);
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var result = await YearOfTheDragonLevelImport.ImportAsync(args[1], level, args[2], catalog, binding,
        new() { PictureFolder = Path.Combine(args[6], YearOfTheDragonLevelImport.Slug(level.Name)) }, new Progress<string>(m => Console.WriteLine($"[{watch.Elapsed.TotalSeconds,5:0.0}s] {m}")));
    File.WriteAllBytes(Path.Combine(args[6], args[5] + ".scene.json"), result.Scene.Serialize());
    File.WriteAllLines(Path.Combine(args[6], args[5] + ".report.txt"), result.Report.Lines());
    foreach (string line in result.Report.Lines()) Console.WriteLine(line);
    Console.WriteLine($"imported in {watch.Elapsed.TotalSeconds:0}s");
    return 0;
}
if (args.Length == 5 && args[0] == "--vram")
{
    // --vram USA.bin workspace target scene.json: texture memory left after a scene's materials and the rescue scenes
    var catalog = LevelCatalog.Load(args[2]);
    var scene = JsonSerializer.Deserialize<SceneDocument>(File.ReadAllText(args[4]))!;
    var materials = scene.Surfaces.Where(s => s.Material != null).Select(s => s.Material!).Distinct().ToList();
    var lib = new UniversalSourceLibrary(args[1], catalog);
    var vram = await NativeAuthoredPictureVram.CaptureAsync(args[1], materials[0], lib.Get(args[3]).Data.Vram().ToArray());
    for (int n = materials.Count; n >= Math.Max(1, materials.Count - 30); n -= 6)
        Console.WriteLine($"{n} materials: {vram.Test(materials.Take(n).ToList())}");
    return 0;
}
if (args.Length is 4 or 5 && args[0] == "--disc") return await DiscBacked.Run(args[1], args[2], args[3], args.Length == 5 ? args[4] : null);
if (args.Length == 5 && args[0] == "--all")
{
    // --all YOTD.bin USA.bin workspace target: every level imported for the target (pictures in a temporary folder)
    var catalog = LevelCatalog.Load(args[3]);
    var disc = new YearOfTheDragonDisc(args[1]);
    var lib = new UniversalSourceLibrary(args[2], catalog);
    var carriers = YearOfTheDragonLevelImport.Carriers(lib, catalog, [.. catalog.Levels.Select(l => l.Key)], args[2]);
    var binding = Survey.Binding(args[2], catalog, args[4]);
    var vram = await NativeAuthoredPictureVram.CaptureAsync(args[2], new(carriers[0].Wad, carriers[0].Id), lib.Get(args[4]).Data.Vram().ToArray());
    string folder = Path.Combine(Path.GetTempPath(), "yotd-all-" + Guid.NewGuid().ToString("N"));
    try
    {
        foreach (var level in YearOfTheDragonLevels.Read(disc))
        {
            try
            {
                var r = await YearOfTheDragonLevelImport.BuildAsync(YearOfTheDragonLevelData.Read(disc, level), binding, carriers, vram.Test, new() { PictureFolder = folder },
                    killHeight: NativeKillHeights.Minimum(lib.Disc.Exe, binding.LevelId));
                var p = r.Report;
                Console.WriteLine($"{level.Index,2} {level.Name,-23} OK  faces {p.Faces,5} sectors {p.YotdSectors,3}->{p.NativeSectors,3} textures {p.Textures,3}->{p.KeptTextures,3} " +
                    $"free {p.FreeTextureBytes,7:N0} terrain {p.TerrainBytes,7:N0} lift {p.Lift,4:0} ground [{string.Join(", ", p.GroundKinds.Select(k => $"{k.Value} {k.Key}"))}] start {p.SpawnSource.Split(' ').Skip(5).FirstOrDefault()} warnings {p.Warnings.Count}");
            }
            catch (YearOfTheDragonImportException e) { Console.WriteLine($"{level.Index,2} {level.Name,-23} REFUSED {e.Message}"); }
        }
    }
    finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    return 0;
}
if (args.Length == 3 && args[0] == "--disc-qa")
{
    // The regression runner's source QA: USA.bin workspace; the Year of the Dragon disc is YOTD_DISC or the workspace's.
    string yotd = Environment.GetEnvironmentVariable("YOTD_DISC") is { Length: > 0 } configured ? configured
        : YearOfTheDragonDiscLocator.Find(new Spyro.Editor.Core.Workspace.EditorWorkspace(args[2]));
    if (yotd.Length == 0) return Fail("No Spyro: Year of the Dragon disc: set YOTD_DISC or choose it in the editor (Music > Year of the Dragon disc).");
    return await DiscBacked.Run(yotd, args[1], args[2], null);
}
Console.WriteLine("usage: --source-free | --disc YOTD.bin USA.bin workspace [reference.scene.json] | --import YOTD.bin USA.bin workspace level target out | --survey YOTD.bin");
return 2;

static class Survey
{
    public static string Line(YearOfTheDragonDisc disc, YearOfTheDragonLevel level)
    {
        var d = YearOfTheDragonLevelData.Read(disc, level);
        var faces = d.Sectors.SelectMany(s => s.NearFaces).ToList();
        var pts = faces.SelectMany(f => f.Corners).ToList();
        return $"{level.Index,2} {level.WadEntry} {level.Name,-24} {level.Kind,-9} sectors {d.Sectors.Count,3} ({d.Sectors.Count(s => s.FarOnly)} far-only) faces {faces.Count,5} " +
            $"textures {d.Textures.Count,3}/{faces.Select(f => f.Texture).Distinct().Count(),3} collision {d.Collision.Count,5} kinds [{string.Join("; ", d.GroundKinds.Select(k => k.Label))}] " +
            $"objects {d.Objects.Count} sky {d.SkyBackground} x {pts.Min(p => p.X)}..{pts.Max(p => p.X)} y {pts.Min(p => p.Y)}..{pts.Max(p => p.Y)} z {pts.Min(p => p.Z)}..{pts.Max(p => p.Z)}";
    }

    /// <summary>A blank-level binding for a retail level (as Start Blank makes it).</summary>
    public static SceneTargetBinding Binding(string usa, LevelCatalog catalog, string key)
    {
        var target = catalog.FindByKey(key) ?? throw new ArgumentException("Unknown target " + key);
        int prefix = new UniversalLevelData(UniversalDiscImage.Read(usa).EntryBytes(target.SourceWadEntry)).Scene().RowCount;
        return new(target.Key, target.LevelId, target.SourceWadEntry, target.SourceWadEntry - 1, UniversalSourceLibrary.OriginalUsaSha256, prefix);
    }
}
