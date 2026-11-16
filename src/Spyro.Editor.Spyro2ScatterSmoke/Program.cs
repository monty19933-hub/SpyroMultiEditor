using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Spyro2ScatterSmoke;

// Spyro 2 random objects (Spyro2Scatter): checks and research.
if (args.Length == 1 && args[0] == "--source-free") return Free.Run();
static int Usage() { Console.WriteLine("usage: --source-free | --classes SPYRO2.bin"); return 2; }
if (args.Length == 2 && args[0] == "--classes") { Console.Write(Spyro2ScatterStudy.Classes(new Spyro2Disc(args[1]))); return 0; }
if (args.Length == 4 && args[0] == "--own") { Console.Write(Spyro2ScatterStudy.OwnData(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]), int.Parse(args[3]))); return 0; }
if (args.Length == 3 && args[0] == "--study")
{
    // --study SPYRO2.bin out-folder: the figures (study.txt) and the mined groups (arrangements.txt)
    string text = Spyro2ScatterStudy.Report(new Spyro2Disc(args[1]), out string arrangements);
    Directory.CreateDirectory(args[2]);
    File.WriteAllText(Path.Combine(args[2], "study.txt"), text);
    File.WriteAllText(Path.Combine(args[2], "arrangements.txt"), arrangements + "\n");
    Console.Write(text);
    return 0;
}
if (args.Length == 3 && args[0] == "--unreached") { Console.Write(Spyro2ScatterStudy.Unreached(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]))); return 0; }
if (args.Length == 7 && args[0] == "--profile") { Console.Write(Spyro2ScatterStudy.Profile(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]), float.Parse(args[3]), float.Parse(args[4]), float.Parse(args[5]), float.Parse(args[6]))); return 0; }
if (args.Length == 4 && args[0] == "--map")
{
    // --map SPYRO2.bin level out.png: the level from above, Spyro's walk from his start, its objects
    var data = Spyro2LevelData.Read(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]));
    var survey = Spyro2ScatterFloor.From(data).Survey(data.Start);
    await Spyro2ScatterMap.WriteAsync(args[3], survey, data.Objects.Where(o => !o.Removed).Select(o => (o.Position, Spyro2Classes.Colour(o), Spyro2Scatter.Role(o.Class) == Spyro2ScatterRole.Fixed ? 0 : 1)));
    return 0;
}
if (args.Length == 6 && args[0] == "--grid") { Console.Write(Spyro2ScatterStudy.Grid(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]), float.Parse(args[3]), float.Parse(args[4]), int.Parse(args[5]))); return 0; }
if (args.Length >= 6 && args[0] == "--arrange") return await Commands.Arrange(args[1], args[2], args[3], args[4], long.Parse(args[5]), [.. args.Skip(6)]);
if (args.Length == 4 && args[0] == "--build") return Commands.Build(args[1], args[2], args[3]);
return Usage();
