// Spyro 2: Ripto's Rage! Look and Game tabs (Core): level names, songs, skies, Spyro's colours.
//
// Modes:
//   --source-free                          names, songs, skies, colours and the edits on synthetic data (no disc)
//   --yotd-doorways YOTD.bin               the skies in Year of the Dragon's doorways and flights (YearOfTheDragonDoorwaySkies)
//   --disc SPYRO2.bin [out-folder]         the real game: names, font widths, songs, every sky decoded, every sky into every
//                                          level (memory), the executable written and read back, look-only edits leave the
//                                          object file byte for byte; with a folder, each sky as a panorama picture
//   --build SPYRO2.bin edits.json out.bin  a playable image with the edits (for the emulator)
//   --creature-colours SPYRO2.bin          This level's colours on the real game (Glimmer's kinds recoloured, checked)
//   --creature-survey SPYRO2.bin           every level's kinds: how much colour of their own, palettes (study)
//   --into-spyro1 USA.bin SPYRO2.bin workspace out-prefix level=song …
//                                          Spyro 2 songs into a Spyro the Dragon image through Create BIN's music step, read back
//   --read-spyro1 image.bin SPYRO2.bin workspace level=song …   the same read-back of an image the app made
//   --from-spyro1 SPYRO2.bin USA.bin workspace out.bin Level=track …   Spyro the Dragon's songs into a Spyro 2 image (Create
//                                          BIN, Spyro2Export.Build), read back
using Spyro.Editor.Core.Spyro2;

if (args.Length == 1 && args[0] == "--source-free") return LookFree.Run();
if (args.Length == 2 && args[0] == "--yotd-doorways") return DoorwaySkyCases.YearOfTheDragon(args[1]);
if (args.Length is 2 or 3 && args[0] == "--disc") return LookDisc.Run(args[1], args.Length == 3 ? args[2] : null);
if (args.Length == 2 && args[0] == "--creature-survey")
{
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.All)
        foreach (string line in Spyro2CreatureColours.Survey(Spyro2Levels.ReadEntry(disc, level), level.Name)) Console.WriteLine(line);
    return 0;
}
if (args.Length == 2 && args[0] == "--creature-colours") return CreatureColoursDisc.Run(args[1]);
if (args.Length >= 6 && args[0] == "--yotd-into-spyro1") return await YotdSongs.IntoSpyro1(args[1], args[2], args[3], args[4], args[5..]);
if (args.Length >= 5 && args[0] == "--yotd-into-spyro2") return YotdSongs.IntoSpyro2(args[1], args[2], args[3], args[4..]);
if (args.Length >= 6 && args[0] == "--into-spyro1") return await SongsAcross.IntoSpyro1(args[1], args[2], args[3], args[4], args[5..]);
if (args.Length >= 6 && args[0] == "--from-spyro1") return SongsAcross.FromSpyro1(args[1], args[2], args[3], args[4], args[5..]);
if (args.Length >= 5 && args[0] == "--read-spyro1") return await SongsAcross.IntoSpyro1("", args[2], args[3], args[1], args[4..], build: false);
if (args.Length == 4 && args[0] == "--build")
{
    var edits = Spyro2Edits.Read(args[2]);
    var problems = Spyro2Export.Check(new Spyro2Disc(args[1]), edits);
    foreach (string p in problems) Console.WriteLine("REFUSED: " + p);
    if (problems.Count > 0) return 1;
    var result = Spyro2Export.Build(args[1], edits, args[3]);
    Console.WriteLine($"built {result.BinPath}: {result.SectorsWritten} sectors written, WAD {result.WadBytes:N0} bytes (release {result.ReleaseWadBytes:N0})");
    foreach (var l in result.Levels) Console.WriteLine($"  {l.Level.Name}: entry {l.EntryBytes:N0} bytes (release {l.ReleaseEntryBytes:N0}), memory room {l.MemoryRoom:N0}");
    return 0;
}
Console.WriteLine("usage: --source-free | --disc SPYRO2.bin [out-folder] | --build SPYRO2.bin edits.json out.bin");
return 2;
