// Spyro 2 objects in Spyro the Dragon levels (Core Spyro2ToSpyro1): free checks and research tools.
//   (no arguments) / --source-free                         checks that need no disc (the regression gate's)
//   --disc USA.bin catalogRoot SPYRO2.bin                 every kind built, dry-run into Stone Hill, Jacques, Sunny Flight (manual)
//   --look USA.bin catalogRoot SPYRO2.bin kind out.png [anim frame]   a converted model drawn (PNG)
//   --catalog USA.bin catalogRoot SPYRO2.bin              the catalogue with converted sizes
//   --survey USA.bin catalogRoot SPYRO2.bin [class ...]   Spyro the Dragon rows of those classes, with their models
//   --spyro2 SPYRO2.bin [class ...]                        Spyro 2 models of those classes in every level
//   --rows USA.bin catalogRoot level                       a Spyro the Dragon level's rows
//   --build USA.bin catalogRoot SPYRO2.bin out.bin layout.json   a test image with Spyro 2 kinds placed
//   --sizes USA.bin catalogRoot SPYRO2.bin                every kind's size in Spyro 2, converted, and its donor's
//   --sheet SPYRO2.bin level class out.png [frames]        every animation of a Spyro 2 model as a row of frames (PNG)
//   --sheet1 USA.bin catalogRoot SPYRO2.bin kind|level class|- out.png [frames]   the same for a converted package or a donor
if (args.Length >= 4 && args[0] == "--survey") { Survey.Run(args[1], args[2], args[3], [.. args.Skip(4).Select(a => Convert.ToInt32(a, 16))]); return; }
if (args.Length >= 2 && args[0] == "--spyro2") { Survey.Spyro2(args[1], [.. args.Skip(2).Select(int.Parse)]); return; }
if (args.Length == 4 && args[0] == "--simple") { SimpleDump.Run(args[1], args[2], Convert.ToInt32(args[3], 16)); return; }
if (args.Length >= 6 && args[0] == "--look") { Look.Run(args[1], args[2], args[3], args[4], args[5], args.Length > 6 ? int.Parse(args[6]) : 0, args.Length > 7 ? int.Parse(args[7]) : 0); return; }
if (args.Length == 4 && args[0] == "--disc") { DiscChecks.Run(args[1], args[2], args[3]); return; }
if (args.Length == 4 && args[0] == "--catalog") { CatalogDump.Run(args[1], args[2], args[3]); return; }
if (args.Length == 4 && args[0] == "--rows") { Build.Rows(args[1], args[2], args[3]); return; }
if (args.Length == 6 && args[0] == "--build") { Build.Run(args[1], args[2], args[3], args[4], args[5]); return; }
if (args.Length == 4 && args[0] == "--sizes") { Sizes.Run(args[1], args[2], args[3]); return; }
if (args.Length >= 5 && args[0] == "--sheet") { Sheet.Run(args[1], args[2], int.Parse(args[3]), args[4], args.Length > 5 ? int.Parse(args[5]) : 6); return; }
if (args.Length >= 7 && args[0] == "--sheet1") { Sheet.Spyro1(args[1], args[2], args[3], args[4], args[5], args[6], args.Length > 7 ? int.Parse(args[7]) : 6); return; }
if (args.Length >= 5 && args[0] == "--yotd-sheet") { Sheet.Yotd(args[1], args[2], Convert.ToInt32(args[3], 16), args[4], args.Length > 5 ? int.Parse(args[5]) : 6); return; }
if (args.Length >= 2 && args[0] == "--yotd-survey") { YotdSurvey.Run(args[1], [.. args.Skip(2).Select(a => Convert.ToInt32(a, 16))]); return; }
if (args.Length == 3 && args[0] == "--yotd-sizes") { YotdSurvey.Compare(args[1], args[2]); return; }
if (args.Length == 0 || args[0] == "--source-free") { Console.WriteLine($"SPYRO2_INTO1_FREE_OK checks={SourceFree.Run()}"); return; }
Console.WriteLine("usage: see Program.cs");
