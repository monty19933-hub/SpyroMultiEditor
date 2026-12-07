using System.Text;
using Spyro.Editor.Core.Spyro2;

/// <summary>Measures on the Spyro 2 disc (read only) what the map's regions rest on (--s2-walk): for every level, where
/// Spyro walks on foot from his start (Spyro2ScatterFloor.Walk: steps, ledges and small gaps; no glide, swim, climb or
/// headbash), how many of the level's gems stand there, and whether each doorway, Moneybags, Elora, the Professor and
/// every person stands on that walk.</summary>
static class Spyro2Lab
{
    /// <summary>--s2-gems: a level's gems by where they lie (a line: x or y against a value), for splitting a homeworld's gems
    /// between its halves.</summary>
    public static int Gems(string discPath, string levelName, string axis, float value)
    {
        var data = Spyro2LevelData.Read(new Spyro2Disc(discPath), Spyro2Levels.Find(levelName));
        int below = 0, above = 0;
        foreach (var o in data.Objects.Where(o => o.Gems > 0))
            if ((axis == "x" ? o.Position.X : o.Position.Y) < value) below += o.Gems; else above += o.Gems;
        Console.WriteLine($"{data.Level.Name}: gems with {axis} < {value}: {below}; {axis} >= {value}: {above}");
        return 0;
    }

    public static int Walk(string discPath, string outPath)
    {
        var disc = new Spyro2Disc(discPath);
        var sb = new StringBuilder("# Spyro 2 (USA): what Spyro reaches on foot from each level's start (Spyro2ScatterFloor.Walk; no glide/swim/climb/headbash)\n");
        foreach (var level in Spyro2Levels.All)
        {
            var data = Spyro2LevelData.Read(disc, level);
            var floor = Spyro2ScatterFloor.From(data);
            var survey = floor.Survey(data.Start);
            bool On(Spyro.Editor.Core.Primitives.Vector3f p) => (floor.Under(p, up: 16, down: 300) ?? floor.Nearest(p)) is { } u && survey.Reached(u);
            int gems = data.PlacedGems, reached = data.Objects.Where(o => On(o.Position)).Sum(o => o.Gems);
            sb.AppendLine($"\n## {level.Index} {level.Name}: start ({data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}); walk {survey.Walk.Count} places; gems placed {gems}, on foot {reached}");
            foreach (var o in data.Objects)
            {
                var c = Spyro2Classes.Find(o.Class);
                bool key = o.Class is 1034 or 1045 or 571 or 119 or 544 or 329 or 174 or 254 or 365 or 438 || c.Category is Spyro2ClassCategory.Npc or Spyro2ClassCategory.Orb or Spyro2ClassCategory.Talisman or Spyro2ClassCategory.Portal;
                if (!key || o.Removed) continue;
                string own = "";
                if (o.Class == 1034 && o.PropertiesOffset > 0)
                {
                    int at = (int)o.PropertiesOffset;
                    var entry = Spyro2Levels.ReadEntry(disc, level);
                    var sub = Spyro2LevelData.Subfile(entry, "logic");
                    if (sub.Length > 3 && at + 2 < sub[3].Size) own = $" → {Spyro2Levels.All.ElementAtOrDefault(entry[sub[3].Offset + at])?.Name}" + (entry[sub[3].Offset + at + 1] != 0 ? " (flag)" : "");
                }
                sb.AppendLine($"  {(On(o.Position) ? "foot" : "----")} obj {o.Index,3} class {o.Class,4} {c.Name}{own} at ({o.Position.X:0},{o.Position.Y:0},{o.Position.Z:0}) state {o.Record[0x48]}");
            }
        }
        File.WriteAllText(outPath, sb.ToString());
        Console.WriteLine($"SPYRO2_WALK_DONE {outPath}");
        return 0;
    }
}

/// <summary>--s2-reach &lt;built bin&gt; &lt;level index…&gt;: what Spyro reaches on a built game's level (Spyro2GameLogic.Reach): the
/// gems, and each person off his walk with the floors under them and the spot they would be moved to.</summary>
static class Spyro2ReachLab
{
    public static int Run(string bin, IEnumerable<int> levels)
    {
        var disc = (Spyro2Disc)typeof(Spyro2Disc).GetConstructor(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([bin, false]);
        foreach (int i in levels)
        {
            var level = Spyro2Levels.All[i];
            var data = Spyro2LevelData.Parse(level, disc.WadEntry(level.DataEntry));
            var reach = Spyro.Editor.Core.Logic.Spyro2GameLogic.Reach(data); var (gems, all, off) = (reach.Gems, reach.AllGems, reach.PeopleOff);
            var floor = Spyro2ScatterFloor.From(data);
            Console.WriteLine($"{level.Name}: start ({data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}); gems reached {gems} of {all}; people off the walk {off.Count}");
            var walk = floor.Walk(data.Start);
            int cells = floor.AllCells().Sum(c => floor.Floors(c.X * Spyro2ScatterFloor.Cell + 1, c.Y * Spyro2ScatterFloor.Cell + 1).Count());
            var unreached = floor.AllCells().SelectMany(c => floor.Floors(c.X * Spyro2ScatterFloor.Cell + 1, c.Y * Spyro2ScatterFloor.Cell + 1).Select((f, k) => (c, f, k))).Where(t => !walk.ContainsKey(new Spyro2ScatterFloor.Place(t.c.X, t.c.Y, t.k))).ToList();
            Console.WriteLine($"  floors {cells}, walked {walk.Count}; unreached plain level floors {unreached.Count(t => t.f.Ground == Spyro2ScatterFloor.Ground.Plain && !t.f.Steep)}, steep {unreached.Count(t => t.f.Steep)}; walked steep {walk.Keys.Count(p => !floor.IsLevel(p))}");
            foreach (var band in unreached.Where(t => t.f.Ground == Spyro2ScatterFloor.Ground.Plain && !t.f.Steep).GroupBy(t => (int)(t.f.Z / 100) * 100).OrderBy(g => g.Key))
                Console.WriteLine($"    unreached at z {band.Key}-{band.Key + 99}: {band.Count()} cells");
            foreach (var o in data.Objects.Where(o => !o.Removed && o.Gems > 0 && !(floor.Under(o.Position, 48, 160) is { } at && walk.ContainsKey(at))).Take(8))
                Console.WriteLine($"  gem #{o.Index} class {o.Class} value {o.Gems} at ({o.Position.X:0},{o.Position.Y:0},{o.Position.Z:0}) floors here: [{string.Join(", ", floor.Floors(o.Position.X, o.Position.Y).Select(f => $"{f.Z:0}{(f.Ground != Spyro2ScatterFloor.Ground.Plain ? " " + f.Ground : "")}{(f.Steep ? " steep" : "")}"))}] under {floor.Under(o.Position, 48, 160)}");
            foreach (var (p, spot) in off)
                Console.WriteLine($"  #{p.Index} {Spyro2Classes.Find(p.Class).Name} ({p.Class}) at ({p.Position.X:0},{p.Position.Y:0},{p.Position.Z:0}) floors here: [{string.Join(", ", floor.Floors(p.Position.X, p.Position.Y).Select(f => $"{f.Z:0}{(f.Ground != Spyro2ScatterFloor.Ground.Plain ? " " + f.Ground : "")}{(f.Steep ? " steep" : "")}"))}] -> {(spot is { } s ? $"({s.X:0},{s.Y:0},{s.Z:0})" : "no spot")}");
        }
        return 0;
    }
}
