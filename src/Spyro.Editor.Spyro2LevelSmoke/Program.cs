using Spyro.Editor.Core.Spyro2;

// Spyro 2: Ripto's Rage! level reader checks.
//   --source-free          decoders on small synthetic inputs, the level list and the class catalog (no disc)
//   --disc SPYRO2.bin      every level reads: sectors, faces, collision, objects, gem totals against the game's
//   --survey SPYRO2.bin    one line per level
static int Fail(string message) { Console.WriteLine("FAILED: " + message); return 1; }

if (args.Length == 1 && args[0] == "--source-free") return SourceFree.Run();
if (args.Length is 2 or 3 && args[0] == "--disc") return DiscBacked.Run(args[1], args.Length == 3 ? args[2] : null);
if (args.Length == 2 && args[0] == "--survey")
{
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc)) Console.WriteLine($"{level.Index,2} {level.Name,-16} {level.Kind,-9} {level.Homeworld,-14} overlay {level.OverlayEntry} data {level.DataEntry}");
    return 0;
}
return Fail("usage: --source-free | --disc SPYRO2.bin | --survey SPYRO2.bin");
