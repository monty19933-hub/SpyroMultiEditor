using Spyro.Editor.Core.Spyro2;

// Spyro 2: Ripto's Rage! ground (terrain) writer checks.
//   --source-free             the codec and writer on synthetic levels (no disc)
//   --disc SPYRO2.bin         every level's terrain round-trips byte for byte; sample edits on every level are written,
//                             read back and checked (manual: needs the user's disc)
//   --build SPYRO2.bin edits.json out.bin [--any-gems]   a playable image (for the emulator)
//   --faces SPYRO2.bin level x y radius                    near faces around a point (editor units), for research
//   --edit SPYRO2.bin edits.json level OP ...              adds ground edits to an edits file (emulator tests):
//        raise|lower|smooth|flatten x y z radius strength; paint x y z radius texture; ground x y z radius water|sink|deadly|hot|ice|solid
static int Fail(string message) { Console.WriteLine("FAILED: " + message); return 1; }

if (args.Length == 1 && args[0] == "--source-free") return Free.Run();
if (args.Length == 2 && args[0] == "--disc") return Disc.Run(args[1]);
if (args.Length == 2 && args[0] == "--layout-stats")
{
    // --layout-stats SPYRO2.bin: each level's layout measured from its collision (editor units): floor area, the
    // shares of it that are swimming water, sinking and burning ground; the floor's height span (2nd to 98th
    // percentile, by area) and how many terraces it stands on (32-unit height bands holding 4% of the floor or more);
    // walls against floor; how much of its outline's box the floor fills; the water's height against the middle floor.
    var disc = new Spyro2Disc(args[1]);
    Console.WriteLine("level              kind       floor(k) water% sink% hot%  span terraces walls/floor fill  waterBelowMid");
    foreach (var level in Spyro2Levels.All)
        try
        {
            var data = Spyro2LevelData.Read(disc, level);
            double floor = 0, water = 0, sink = 0, hot = 0, walls = 0, wz = 0;
            var heights = new List<(double Z, double A)>();
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var t in data.Collision)
            {
                double ux = t.B.X - t.A.X, uy = t.B.Y - t.A.Y, uz = t.B.Z - t.A.Z, vx = t.C.X - t.A.X, vy = t.C.Y - t.A.Y, vz = t.C.Z - t.A.Z;
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len <= 0) continue;
                double area = len / 2, up = Math.Abs(nz) / len, z = (t.A.Z + t.B.Z + t.C.Z) / 3.0;
                if (up < 0.3) { walls += area; continue; }
                if (up < 0.75) continue;
                if (t.Water) { water += area; wz += area * z; continue; }
                int type = t.Kind >= 0 && t.Kind < data.GroundKinds.Count ? data.GroundKinds[t.Kind].Type : -1;
                if (type == 0) sink += area; else if (type == 1) hot += area;
                floor += area; heights.Add((z, area));
                foreach (var p in new[] { t.A, t.B, t.C }) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            }
            heights.Sort((a, b) => a.Z.CompareTo(b.Z));
            double At(double q) { double run = 0, total = heights.Sum(h => h.A); foreach (var h in heights) { run += h.A; if (run >= q * total) return h.Z; } return heights[^1].Z; }
            double total = floor + water;
            int terraces = heights.GroupBy(h => (int)Math.Floor(h.Z / 32)).Count(g => g.Sum(h => h.A) >= 0.04 * floor);
            Console.WriteLine($"{level.Name,-18} {level.Kind,-10} {total / 1000,8:0} {100 * water / total,6:0.0} {100 * sink / total,5:0.0} {100 * hot / total,5:0.0} {At(0.98) - At(0.02),5:0} {terraces,8} {walls / Math.Max(1, floor),11:0.00} {total / ((x1 - x0) * (y1 - y0)),5:0.00} {(water > 0 ? At(0.5) - wz / water : 0),8:0}");
        }
        catch (Exception e) when (e is InvalidDataException or IOException) { Console.WriteLine($"{level.Name}: {e.Message}"); }
    return 0;
}
if (args.Length == 2 && args[0] == "--grounds")
{
    // --grounds SPYRO2.bin: each level's ground kinds and its swimming water's area (which levels Spyro swims in).
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.All)
        try
        {
            var map = Spyro2TerrainMap.Read(disc, level);
            Console.WriteLine($"{level.Index,2} {level.Name,-18} {level.Kind,-10} {string.Join(",", map.Grounds)}");
        }
        catch (Exception e) when (e is InvalidDataException or IOException) { Console.WriteLine($"{level.Index,2} {level.Name,-18} {e.Message}"); }
    return 0;
}
if (args.Length is 4 or 5 && args[0] == "--build")
{
    var edits = Spyro2Edits.Read(args[2]);
    var result = Spyro2Export.Build(args[1], edits, args[3], new Spyro2ExportOptions { AllowGemTotalChange = args.Length == 5 && args[4] == "--any-gems" });
    foreach (var l in result.Levels)
        Console.WriteLine($"{l.Level.Name}: memory +{l.MemoryGrowth} of {l.MemoryRoom}, entry {l.ReleaseEntryBytes} -> {l.EntryBytes}");
    Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors), WAD {result.ReleaseWadBytes} -> {result.WadBytes}");
    return 0;
}
if (args.Length >= 5 && args[0] == "--edit") return Disc.Edit(args[1], args[2], args[3], args[4], [.. args.Skip(5)]);
if (args.Length == 4 && args[0] == "--pictures")
{
    // --pictures SPYRO2.bin level folder: the level's textures as 64x64 PNGs (as the view shows them)
    var r = Spyro2Scene.Build(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]), args[3]);
    Console.WriteLine(string.Join("\n", r.Report));
    // and a sheet of them all, 8 to a row, texture n at column n % 8, row n / 8
    int n = r.Data.Textures.Count, rows = (n + 7) / 8, w = 8 * 68, h = rows * 68;
    var sheet = new Spyro.Editor.Core.Editing.Rgba32[w * h];
    for (int t = 0; t < n; t++)
    {
        var pic = r.Data.Picture(t);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) sheet[(t / 8 * 68 + y) * w + t % 8 * 68 + x] = pic[y * 64 + x];
    }
    await Spyro.Editor.Core.Editing.TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(args[3], "sheet.png"), w, h, sheet);
    return 0;
}
if (args.Length == 9 && args[0] == "--view")
    // --view SPYRO2.bin edits.json level x y radius out.png heading(-1: from above): the editor's view of a level's
    // ground with the edits applied, around a point
    return await View.RunAsync(args[1], args[2], args[3], float.Parse(args[4]), float.Parse(args[5]), float.Parse(args[6]), args[7], int.Parse(args[8]));
if (args.Length == 6 && args[0] == "--faces") return Disc.Faces(args[1], args[2], float.Parse(args[3]), float.Parse(args[4]), float.Parse(args[5]));
return Fail("usage: --source-free | --disc SPYRO2.bin | --build SPYRO2.bin edits.json out.bin | --faces SPYRO2.bin level x y radius");
