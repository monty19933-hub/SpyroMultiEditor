// Objectives (Spyro 2 orbs and Year of the Dragon eggs in Spyro the Dragon): free checks and research tools.
//   (no arguments) / --source-free                         checks that need no disc (the regression gate's)
//   --yotd-look YOTD.bin level class outPrefix               a Year of the Dragon model drawn (PNG per animation/part)
//   --s2-look SPYRO2.bin level class outPrefix               a Spyro 2 model drawn (PNG per animation/part)
//   --disc USA.bin catalogRoot SPYRO2.bin YOTD.bin             checks on the user's discs (manual)
//   --survey USA.bin catalogRoot SPYRO2.bin YOTD.bin           every level: an orb, an egg, both fit (2 MB, 8 MB)
//   --free-classes USA.bin catalogRoot                       class numbers no retail level or code uses
//   --build USA.bin catalogRoot SPYRO2.bin YOTD.bin out.bin layout.json   a test image (Build.cs)
//   --build-whole USA.bin catalogRoot SPYRO2.bin YOTD.bin out.bin layout.json   a whole game with a New Level (Build.RunWhole)
//   --doorway USA.bin catalogRoot homeworld destination        where a homeworld's doorway is (game units) and the way in
//   --rows USA.bin catalogRoot level                         a level's rows
//   --totals image.bin                                       what a finished game holds
//   --column image.bin                                       every place's orbs and eggs against the column's list (the saved rows the
//                                                            game marks, through each level's save map as the game finds it)
if (args.Length == 2 && args[0] == "--pocket") { PocketCases.Run(args[1]); return; }
if (args.Length == 5 && args[0] == "--yotd-look") { Research.YotdLook(args[1], args[2], int.Parse(args[3]), args[4]); return; }
if (args.Length == 5 && args[0] == "--s2-look") { Research.Spyro2Look(args[1], args[2], int.Parse(args[3]), args[4]); return; }
if (args.Length == 7 && args[0] == "--build") { Build.Run(args[1], args[2], args[3], args[4], args[5], args[6]); return; }
if (args.Length == 7 && args[0] == "--build-whole") { await Build.RunWhole(args[1], args[2], args[3], args[4], args[5], args[6]); return; }
if (args.Length == 5 && args[0] == "--disc") { Environment.Exit(DiscChecks.Run(args[1], args[2], args[3], args[4]) == 0 ? 0 : 1); }
if (args.Length == 5 && args[0] == "--survey") { Survey.Run(args[1], args[2], args[3], args[4]); return; }
if (args.Length == 5 && args[0] == "--doorway")
{
    var t = Spyro.Editor.Core.Exporting.NativeHubPortals.Templates(args[1], Spyro.Editor.Core.Levels.LevelCatalog.Load(args[2]), args[3])[int.Parse(args[4])];
    Console.WriteLine($"{{\"bottom\": [{t.BottomMiddle.X:0}, {t.BottomMiddle.Y:0}, {t.BottomMiddle.Z:0}], \"walkIn\": {t.WalkInAngle:0.0000}}}");
    return;
}
if (args.Length == 4 && args[0] == "--rows") { Build.Rows(args[1], args[2], args[3]); return; }
if (args.Length == 2 && args[0] == "--column")
{
    var places = Spyro.Editor.Core.Objectives.ObjectiveColumnRows.Check(args[1]);
    foreach (var p in places)
    {
        string name = Spyro.Editor.Core.Generation.RandomGameSlots.Find(p.LevelId)?.Name ?? $"level {p.LevelId}";
        Console.WriteLine($"{name,-16} ({p.LevelId}, index {p.LevelIndex,2}): {p.Objects} orbs/eggs standing, {p.Listed} listed, rows saved {(p.Mapped ? "through its save map" : "as they stand")}" +
            $"{(p.TakenOver.Count > 0 ? ", update taken over by " + string.Join(" and ", p.TakenOver) : "")}: {(p.Problems.Count == 0 ? "counted" : "NOT COUNTED: " + string.Join("; ", p.Problems))}");
    }
    Console.WriteLine($"the column's counter (a0 level index or -1, a1 kind 0x7F orb / 0x7E egg -> v0 found, v1 placed) is at 0x{Spyro.Editor.Core.Universal.UniversalSpecialBehaviors.ObjectiveCountKindAddress:X8}");
    int faults = places.Count(p => p.Problems.Count > 0);
    Console.WriteLine(faults == 0 ? $"OBJECTIVE_COLUMN_OK places={places.Count} objects={places.Sum(p => p.Objects)}" : $"OBJECTIVE_COLUMN_FAULTS places={faults} of {places.Count}");
    Environment.Exit(faults == 0 ? 0 : 1);
}
if (args.Length == 2 && args[0] == "--totals") { Console.WriteLine(Spyro.Editor.Core.Objectives.ObjectiveTotals.Read(args[1]).Describe()); return; }
if (args.Length == 3 && args[0] == "--free-classes") { FreeClasses.Run(args[1], args[2]); return; }
if (args.Length == 0 || args[0] == "--source-free") { Console.WriteLine($"OBJECTIVES_FREE_OK checks={SourceFree.Run()} gameChecks={SaveRows.GameChecks}"); return; }
Console.WriteLine("usage: see Program.cs");
