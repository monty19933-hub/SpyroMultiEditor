using Spyro.Editor.Core.Spyro2;

// Spyro 2: Ripto's Rage! level reader checks.
//   --source-free          decoders on small synthetic inputs, the level list and the class catalog (no disc)
//   --disc SPYRO2.bin      every level reads: sectors, faces, collision, objects, gem totals against the game's
//   --survey SPYRO2.bin    one line per level
static int Fail(string message) { Console.WriteLine("FAILED: " + message); return 1; }

if (args.Length == 1 && args[0] == "--source-free") return SourceFree.Run();
if (args.Length == 4 && args[0] == "--sizes") return SizeProbe.Run(args[1], args[2], int.Parse(args[3]));
if (args.Length == 4 && args[0] == "--palette-stack") return PaletteStackProbe.Run(args[1], int.Parse(args[2]), Convert.ToInt32(args[3], 16));
if (args.Length == 3 && args[0] == "--colour-probe") return ColourProbe.Run(args[1], int.Parse(args[2]));
if (args.Length == 4 && args[0] == "--record") return RecordProbe.Run(args[1], int.Parse(args[2]), int.Parse(args[3]));
if (args.Length is 2 or 3 && args[0] == "--disc") return DiscBacked.Run(args[1], args.Length == 3 ? args[2] : null);
if (args.Length is 3 or 4 && args[0] == "--render")
{
    // --render SPYRO2.bin out-folder [level]: top-down and oblique pictures of every level (or one) with objects marked
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in args.Length == 4 ? [Spyro2Levels.Find(args[3])] : Spyro2Levels.Read(disc))
    {
        var scene = Spyro2Scene.Build(disc, level, Path.Combine(args[2], "pictures", Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevelImport.Slug(level.Name)));
        await Render.LevelAsync(scene, args[2]);
        Console.WriteLine($"{level.Index,2} {level.Name}: rendered");
    }
    return 0;
}
if (args.Length is 3 or 4 && args[0] == "--models")
{
    // --models SPYRO2.bin out-folder [level]: a sheet of each level's animated models (first frames) with class numbers
    var disc = new Spyro2Disc(args[1]);
    List<string> lines = [];
    foreach (var level in args.Length == 4 ? [Spyro2Levels.Find(args[3])] : Spyro2Levels.Read(disc))
        lines.AddRange(await ModelSheet.LevelAsync(disc, level, args[2]));
    File.WriteAllLines(Path.Combine(args[2], "models.txt"), lines);
    Console.WriteLine($"{lines.Count} models; {lines.Count(l => l.Contains("animated,"))} animated decoded, {lines.Count(l => l.Contains("no decode"))} animated not decoded, {lines.Count(l => l.Contains("static"))} static");
    return 0;
}
if (args.Length == 2 && args[0] == "--survey")
{
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc)) Console.WriteLine($"{level.Index,2} {level.Name,-16} {level.Kind,-9} {level.Homeworld,-14} overlay {level.OverlayEntry} data {level.DataEntry}");
    return 0;
}
if (args.Length is 4 or 5 && args[0] == "--build")
{
    // --build SPYRO2.bin edits.json out.bin [--any-gems]: a playable image with the edits (for the emulator)
    var edits = Spyro2Edits.Read(args[2]);
    var result = Spyro2Export.Build(args[1], edits, args[3], new Spyro2ExportOptions { AllowGemTotalChange = args.Length == 5 && args[4] == "--any-gems" });
    foreach (var l in result.Levels)
        Console.WriteLine($"{l.Level.Name}: {l.PlacedObjects} placed, {l.AddedObjects} added, {l.RemovedObjects} removed, gems {l.Gems}/{l.ReleaseGems}, dynamic slots {l.DynamicSlots}, memory +{l.MemoryGrowth} of {l.MemoryRoom}, entry {l.ReleaseEntryBytes} -> {l.EntryBytes}");
    Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors), WAD {result.ReleaseWadBytes} -> {result.WadBytes}, room left {result.WadRoomSectors} sectors");
    return 0;
}
if (args.Length == 6 && args[0] == "--kinds")
{
    // --kinds SPYRO2.bin level x y radius (world units): collision triangles with a ground kind near a point
    var data = Spyro2LevelData.Read(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]));
    float cx = float.Parse(args[3]) / 16, cy = float.Parse(args[4]) / 16, r = float.Parse(args[5]) / 16;
    foreach (var group in data.Collision.Where(t => t.Kind >= 0 && t.Kind < data.GroundKinds.Count).Select(t => (T: t, C: new Spyro.Editor.Core.Primitives.Vector3f((t.A.X + t.B.X + t.C.X) / 3, (t.A.Y + t.B.Y + t.C.Y) / 3, (t.A.Z + t.B.Z + t.C.Z) / 3)))
        .Where(x => MathF.Abs(x.C.X - cx) < r && MathF.Abs(x.C.Y - cy) < r).GroupBy(x => x.T.Kind))
    {
        var k = data.GroundKinds[group.Key];
        Console.WriteLine($"kind {group.Key} type {k.Type} ({k.Label}) params [{string.Join(",", k.Parameters)}]: {group.Count()} triangles, centre (world) {group.Average(x => x.C.X) * 16:0} {group.Average(x => x.C.Y) * 16:0} {group.Average(x => x.C.Z) * 16:0}");
    }
    return 0;
}
if (args.Length == 3 && args[0] == "--doorways")
{
    // --doorways SPYRO2.bin level: centres of the level's doorway (ground kind 6) collision triangles, by portal number
    var data = Spyro2LevelData.Read(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]));
    foreach (var group in data.Collision.Where(t => t.Kind >= 0 && t.Kind < data.GroundKinds.Count && data.GroundKinds[t.Kind].Type == 6).GroupBy(t => data.GroundKinds[t.Kind].Parameters.FirstOrDefault()))
    {
        var c = group.Select(t => new Spyro.Editor.Core.Primitives.Vector3f((t.A.X + t.B.X + t.C.X) / 3, (t.A.Y + t.B.Y + t.C.Y) / 3, (t.A.Z + t.B.Z + t.C.Z) / 3)).ToList();
        Console.WriteLine($"portal {group.Key}: {group.Count()} triangles, centre (world) {c.Average(v => v.X) * 16:0} {c.Average(v => v.Y) * 16:0} {c.Average(v => v.Z) * 16:0}");
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--write-disc") return WriteChecks.Disc(args[1]);
// --superfly GAME.bin: a game Create BIN made: wherever superfly can start, Spyro can fly.
if (args.Length == 2 && args[0] == "--superfly") return SuperflyChecks.Built(args[1]);
// --icons SPYRO2.bin out-folder: the editor's object pictures drawn from every level's own models, sheets and coverage.
if (args.Length == 3 && args[0] == "--icons") return await IconSurvey.RunAsync(args[1], args[2]);
if (args.Length == 4 && args[0] == "--icons-spyro1") return await IconSurveySpyro1.RunAsync(args[1], args[2], args[3]);
// --icon-faces SPYRO2.bin level [class hex]: each model's faces by kind (research for the pictures).
if (args.Length is 3 or 4 && args[0] == "--icon-faces") return IconFaces.Run(args[1], int.Parse(args[2]), args.Length == 4 ? Convert.ToInt32(args[3], 16) : null);
if (args.Length == 1 && args[0] == "--write-free") return WriteChecks.Free();
if (args.Length == 1 && args[0] == "--new-world-free") return NewWorldChecks.Free();
return Fail("usage: --source-free | --write-free | --new-world-free | --disc SPYRO2.bin | --write-disc SPYRO2.bin | --superfly GAME.bin | --survey SPYRO2.bin | --build SPYRO2.bin edits.json out.bin");
