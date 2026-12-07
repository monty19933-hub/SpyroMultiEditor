using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Spyro2ScatterSmoke;

// Spyro 2 random objects (Spyro2Scatter): checks and research.
if (args.Length == 1 && args[0] == "--source-free") return Free.Run();
// Objects always stand on the floor (2026-11-28; no disc).
if (args.Length == 1 && args[0] == "--grounding-free") return Grounding.Run();
static int Usage() { Console.WriteLine("usage: --source-free | --classes SPYRO2.bin"); return 2; }
if (args.Length == 2 && args[0] == "--classes") { Console.Write(Spyro2ScatterStudy.Classes(new Spyro2Disc(args[1]))); return 0; }
if (args.Length == 2 && args[0] == "--places")
{
    // --places SPYRO2.bin: every place (home, path point) the creatures of every level keep in their own data, as
    // level, object, class, home and each place's offset from home (world units)
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.All)
    {
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var data = Spyro2LevelData.Parse(level, entry);
        foreach (var (i, list) in Spyro2ScatterPlaces.Of(level, entry).OrderBy(p => p.Key))
        {
            var o = data.Objects[i]; var h = o.WorldPosition;
            Console.WriteLine($"{level.Index} {level.Name} | {i} {o.Class} {Spyro2Classes.Find(o.Class).Name} | home {h.X} {h.Y} {h.Z} | " +
                string.Join(" ", list.Select(q => $"({q.X},{q.Y},{q.Z})")));
        }
    }
    return 0;
}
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
if (args.Length == 3 && args[0] == "--kinds")
{
    var data = Spyro2LevelData.Read(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]));
    for (int k = 0; k < data.GroundKinds.Count; k++) Console.WriteLine($"kind {k}: {data.GroundKinds[k].Label}: {data.Collision.Count(t => t.Kind == k)} triangles, e.g. at {data.Collision.Where(t => t.Kind == k).Select(t => $"{t.A.X:0},{t.A.Y:0},{t.A.Z:0}").FirstOrDefault()}");
    Console.WriteLine($"water triangles {data.Collision.Count(t => t.Water)}");
    return 0;
}
if (args.Length == 7 && args[0] == "--where")
{
    // --where SPYRO2.bin level edits.json x y r: the floors, walls and reach round a point of the level as the edits leave it
    var disc = new Spyro2Disc(args[1]); var level = Spyro2Levels.Find(args[2]);
    var data = Spyro2Export.Preview(disc, level, Spyro2Edits.Read(args[3]).For(level)).Level;
    var floor = Spyro2ScatterFloor.From(data); var survey = floor.Survey(data.Start);
    float x = float.Parse(args[4]), y = float.Parse(args[5]); int r = int.Parse(args[6]);
    for (int j = r; j >= -r; j--)
    {
        for (int i = -r; i <= r; i++)
        {
            var (cx, cy) = Spyro2ScatterFloor.CellOf(x + i * 32, y + j * 32);
            var fl = floor.FloorsIn(cx, cy).ToList();
            if (fl.Count == 0) { Console.Write("    . "); continue; }
            var p = new Spyro2ScatterFloor.Place(cx, cy, fl.Count - 1);
            Console.Write($"{fl[^1].Z,5:0}{(floor.Blocked(cx, cy, fl[^1].Z) ? '#' : survey.Reached(p) ? '*' : ' ')}");
        }
        Console.WriteLine();
    }
    return 0;
}
return Usage();
