using Spyro.Editor.Core.Spyro2;

// Spyro 2: Ripto's Rage! level reader checks.
//   --source-free          decoders on small synthetic inputs, the level list and the class catalog (no disc)
//   --disc SPYRO2.bin      every level reads: sectors, faces, collision, objects, gem totals against the game's
//   --survey SPYRO2.bin    one line per level
static int Fail(string message) { Console.WriteLine("FAILED: " + message); return 1; }

if (args.Length == 1 && args[0] == "--source-free") return SourceFree.Run();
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
return Fail("usage: --source-free | --disc SPYRO2.bin | --survey SPYRO2.bin");
