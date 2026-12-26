using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

internal static partial class PlacesLab
{
    /// <summary>What Spyro sees of where a level's water ends: from all over the floor he walks to, looking level every way, the views in
    /// which nothing (the sky below the horizon) lies right behind water, over a twentieth of the picture's breadth or more. With
    /// <paramref name="shows"/> (the water's face, the degrees under the horizon, the way looked, radians): only where that says so (nothing in the water's own
    /// colour is no end).</summary>
    /// <returns>The views with water in them, those that show its end, the columns of the picture that do, of all with water, and how far under
    /// the horizon the ends lie (degrees, the least first).</returns>
    internal static (int Wet, int Ends, double Share, List<(double X, double Y, double Z, int Turn, int Columns)> Worst, List<double> Under) WaterEnds(List<CutFace> faces, Func<int, bool> water, Vector3f spawn, Func<int, double, double, bool>? shows = null)
    {
        const int w = 160, h = 120, turns = 12;
        var find = new PlaceFinder(new PlaceLevel { Game = SceneryGame.SpyroTheDragon, Level = "made", Name = "made", Index = 0, Entry = 0, Faces = faces, UpSign = 1, Usable = _ => true, Pixels = _ => null }, rooms: false);
        var walk = find.Walk(n => SceneryCutter.Up(faces[find.Nodes[n].Face].Corners, faces[find.Nodes[n].Face].FrontReversed) < PlaceWalk.WalkUp || water(find.Nodes[n].Face));
        int start = Enumerable.Range(0, walk.Length).Where(n => walk[n] != null).MinBy(n => { var p = find.Pos(n); return Math.Abs(p.X - spawn.X) + Math.Abs(p.Y - spawn.Y) + Math.Abs(p.Z - spawn.Z); });
        List<int> From(int node)
        {
            var seen = new HashSet<int> { node }; var all = new List<int> { node };
            for (int i = 0; i < all.Count; i++) foreach (int m in walk[all[i]]!) if (seen.Add(m)) all.Add(m);
            return all;
        }
        // (A start on a floor of its own, in a place its level's steps lead out of in the drawn faces' gaps: the widest floor there is.)
        var reached = From(start); var left = Enumerable.Range(0, walk.Length).Where(n => walk[n] != null).ToHashSet(); var widest = reached;
        while (left.Count > widest.Count) { var part = From(left.First()); left.ExceptWith(part); if (part.Count > widest.Count) widest = part; }
        if (reached.Count * 4 < widest.Count) reached = widest;
        var at = new List<(double X, double Y, double Z)>();
        foreach (int n in reached)
        {
            var p = find.Pos(n);
            if (at.All(q => Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) + Math.Abs(q.Z - p.Z) > 380)) at.Add(p);
        }
        var views = new (int Wet, int Ends)[at.Count * turns]; var none = new Rgba32(255, 0, 255, 255); var under = new List<double>();
        double focal = w / 2.0 / Math.Tan(1.1 / 2);
        Parallel.For(0, views.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            var (x, y, z) = at[k / turns]; z += 150; double a = k % turns * 2 * Math.PI / turns;
            var v = new PlacesView(w, h, none).Told();
            v.Look(faces, 1, _ => null, new((float)x, (float)y, (float)z), new((float)(x + 300 * Math.Cos(a)), (float)(y + 300 * Math.Sin(a)), (float)z), 1.1);
            int wet = 0, ends = 0;
            for (int i = 0; i < w; i++)
            {
                bool any = false, end = false;
                for (int j = h / 2 + 3; j < h; j++)
                    if (v.Faces![j * w + i] is >= 0 and int f && water(f))
                    {
                        any = true;
                        if (v.Faces[(j - 1) * w + i] != -1) continue;
                        double degrees = Math.Atan((j - h / 2.0) / Math.Sqrt(focal * focal + (i - w / 2.0) * (i - w / 2.0))) * 180 / Math.PI;
                        if (i % 8 == 0) lock (under) under.Add(degrees);
                        if (shows == null || shows(f, degrees, a - Math.Atan((i + 0.5 - w / 2.0) / focal))) end = true;
                    }
                if (any) wet++; if (end) ends++;
            }
            views[k] = (wet, ends);
        });
        var worst = Enumerable.Range(0, views.Length).Where(k => views[k].Ends >= w / 20).OrderByDescending(k => views[k].Ends).Select(k => (at[k / turns].X, at[k / turns].Y, at[k / turns].Z, k % turns, views[k].Ends)).ToList();
        under.Sort();
        return (views.Count(v => v.Wet >= w / 20), worst.Count, views.Sum(v => (double)v.Ends) / Math.Max(1, views.Sum(v => v.Wet)), worst, under);
    }

    /// <summary><c>--water-built &lt;disc, made or original&gt; &lt;out folder&gt; &lt;level index&gt; ...</c>: a level on a Spyro 2 disc (<c>--water-built-y3</c>: Year of the
    /// Dragon) from above (nothing: magenta) and the worst views of where its water ends: at nothing at all, and at the level's own sky in another
    /// colour than the water's, as both are on the disc (the game's fog over far ground is not in it).</summary>
    internal static int WaterBuilt(string[] args)
    {
        if (args[0] == "--water-built-y3") return WaterBuiltThird(args);
        var disc = new Spyro2Disc(args[1], false); Directory.CreateDirectory(args[2]);
        foreach (string arg in args[3..])
        {
            var level = Spyro2Levels.All[int.Parse(arg)]; var data = Spyro2LevelData.Parse(level, disc.WadEntry(level.DataEntry));
            var made = PlaceLevel.Sectors(SceneryGame.Spyro2, level.Name, level.Name, level.Index, level.DataEntry, data.Sectors, data.Collision, data.Textures, data.Picture);
            var faces = made.UpSign == 1 ? [.. made.Faces] : made.Faces.Select(f => f with { FrontReversed = !f.FrontReversed }).ToList();
            var textures = Liquids(faces, data.Collision.Where(t => t.Water || t.Kind >= 0 && t.Kind < data.GroundKinds.Count && data.GroundKinds[t.Kind].Type is 0 or 1).Select(t => (t.A, t.B, t.C)));
            bool Water(int f) => textures.Contains(faces[f].Picture) && Math.Abs(SceneryCutter.Up(faces[f].Corners, faces[f].FrontReversed)) > 0.99;
            byte[] whole = disc.WadEntry(level.DataEntry); var file = Spyro2LevelData.Subfile(whole, level.Name)[1];
            static int Band(bool low) => Spyro.Editor.Core.Sky.Spyro1SkyConvert.ToSpyro2(Spyro.Editor.Core.Sky.NativeSkyBuilder.SeaBand((1, 2, 3), (4, 5, 6), low)).Block.Length - 12;
            Console.WriteLine($"{level.Name}: room left for the sky's sea {file.Size - Spyro2Memory.Kept(whole.AsSpan(file.Offset, file.Size))} in its file, {Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntry(level.OverlayEntry).Length, level, whole) - Spyro2LevelWriter.MemoryMargin} in memory; it takes {Band(false)}, with the ground under it {Band(true)}");
            Against(level.Name, faces, Water, data.Start, made.Pixels, Path.Combine(args[2], $"water-{level.Index:00}"), Spyro2Sky.Read(level, disc.WadEntry(level.DataEntry)));
        }
        return 0;
    }

    /// <summary>The pictures of the level's liquid: of flat faces with a liquid's collision at every corner, or no deeper than Spyro sinks under it
    /// (a deadly liquid's lies under what is seen).</summary>
    private static HashSet<int> Liquids(List<CutFace> faces, IEnumerable<(Vector3f A, Vector3f B, Vector3f C)> collision)
    {
        var wet = collision.SelectMany(t => new[] { t.A, t.B, t.C }).ToLookup(c => ((int)MathF.Round(c.X), (int)MathF.Round(c.Y)), c => c.Z);
        var flat = faces.Where(f => f.Picture >= 0 && Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) > 0.99).ToList();
        var found = flat.Where(f => f.Corners.All(c => wet[((int)MathF.Round(c.X), (int)MathF.Round(c.Y))].Any(z => c.Z - z is > -8 and < 400))).GroupBy(f => f.Picture).Where(g => g.Count() > 5).Select(g => g.Key).ToHashSet();
        if (found.Count > 0) return found;
        // (Shallow water in a level without a liquid of its own is plain floor to the game: the picture of its lowest wide plane.)
        var planes = flat.GroupBy(f => (f.Picture, Z: (int)MathF.Round(f.Corners[0].Z))).Where(g => g.Count() >= 100).ToList();
        return planes.Count == 0 ? [] : [planes.MinBy(g => g.Key.Z)!.Key.Picture];
    }

    private static int WaterBuiltThird(string[] args)
    {
        // (Its entries as they are: a made disc's levels are not the release's, which ReadEntry would refuse.)
        var disc = new Spyro.Editor.Core.Music.YearOfTheDragonDisc(args[1]); Directory.CreateDirectory(args[2]);
        foreach (string arg in args[3..])
        {
            var level = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevels.All.First(l => l.Index == int.Parse(arg)); byte[] entry = disc.WadEntry(level.WadEntry); var data = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevelData.Parse(level, entry);
            var made = PlaceLevel.Sectors(SceneryGame.YearOfTheDragon, level.Name, level.Name, level.Index, level.WadEntry, data.Sectors, data.Collision, data.Textures, data.Picture);
            var faces = made.UpSign == 1 ? [.. made.Faces] : made.Faces.Select(f => f with { FrontReversed = !f.FrontReversed }).ToList();
            var textures = Liquids(faces, data.Collision.Where(t => t.Water || t.Kind >= 0 && t.Kind < data.GroundKinds.Count && data.GroundKinds[t.Kind].Type is 0 or 1).Select(t => (t.A, t.B, t.C)));
            bool Water(int f) => textures.Contains(faces[f].Picture) && Math.Abs(SceneryCutter.Up(faces[f].Corners, faces[f].FrontReversed)) > 0.99;
            var start = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonAreaData.Parse(new Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonArea(level, 0), entry).Start;
            Against(level.Name, faces, Water, start, made.Pixels, Path.Combine(args[2], $"water-y{level.Index:00}"), Spyro2Sky.Decode(Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonSkies.Read(level, entry)));
        }
        return 0;
    }

    private static void Against(string name, List<CutFace> faces, Func<int, bool> water, Vector3f start, Func<int, Rgba32[]?> pixels, string path, Spyro2SkyData sky)
    {
        var seen = Spyro2Sky.Render(sky, 720); var colours = new Dictionary<int, (double R, double G, double B)>();
        for (int f = 0; f < faces.Count; f++)
            if (water(f))
            {
                var p = pixels(faces[f].Picture) is { Length: > 0 } all ? (R: all.Average(c => c.R), G: all.Average(c => c.G), B: all.Average(c => c.B)) : (R: 128.0, G: 128.0, B: 128.0);
                // (No brighter than the screen goes.)
                colours[f] = (Math.Min(255, p.R * faces[f].Paint.Average(c => c.R) / 128), Math.Min(255, p.G * faces[f].Paint.Average(c => c.G) / 128), Math.Min(255, p.B * faces[f].Paint.Average(c => c.B) / 128));
            }
        Rgba32 At(double degrees, double way)
        {
            var (u, v) = Spyro.Editor.Core.Sky.SkyDirections.ToUv(new(Math.Cos(degrees * Math.PI / 180) * Math.Cos(way), Math.Cos(degrees * Math.PI / 180) * Math.Sin(way), -Math.Sin(degrees * Math.PI / 180)));
            return seen.Pixels[Math.Min(seen.Height - 1, (int)(v * seen.Height)) * seen.Width + Math.Min(seen.Width - 1, (int)(u * seen.Width))];
        }
        Console.WriteLine($"{name}: the sky 1, 3, 5, 8, 12, 20 degrees under the horizon {string.Join(" ", new[] { 1.0, 3, 5, 8, 12, 20 }.Select(d => { var c = At(d, 0.3); return $"{c.R},{c.G},{c.B}"; }))}; the water {(colours.Count == 0 ? "none" : $"{colours.Values.Average(c => c.R):0},{colours.Values.Average(c => c.G):0},{colours.Values.Average(c => c.B):0}")}; {sky.Parts} sky parts");
        if (colours.Count == 0) return;
        var (wet, bare, _, _, _) = WaterEnds(faces, water, start);
        Console.WriteLine($"{name}: nothing behind the water in {bare} of {wet} views");
        Report(name, faces, water, start, pixels, path, (f, degrees, way) =>
        {
            if (degrees < 1.5) return false;
            var s = At(degrees, way); var c = colours[f]; double r = c.R - s.R, g = c.G - s.G, b = c.B - s.B;
            return Math.Sqrt(r * r + g * g + b * b) > 40;
        });
    }

    /// <summary><c>--water-made &lt;repo&gt; &lt;out folder or -&gt; &lt;s1|s2&gt; &lt;style,...&gt; &lt;size&gt; &lt;from&gt; &lt;to&gt;</c>: levels made of the seeds named, without a disc: in how many
    /// views with water its end shows (as nothing at all; and as nothing in another colour), how far under the horizon, how many faces
    /// each has and (Spyro the Dragon) its heaviest view. WATER_AS_BEFORE=1: as 2.0 made them.
    /// <para>Year of the Dragon's ground is made by the same generator with the same choices as Spyro 2's (only its scenery differs, which this
    /// has none of): it is not a third measurement. And the sky under the horizon is taken as painted (<see cref="Shows"/>); whether a sequel's level had
    /// room for it only its built disc tells.</para></summary>
    internal static int WaterMade(string[] a)
    {
        FarSea.Off = Environment.GetEnvironmentVariable("WATER_AS_BEFORE") == "1";
        var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(a[1]); int wetAll = 0, bareAll = 0, showsAll = 0, facesAll = 0, levels = 0; var angles = new List<double>(); double heaviest = 0;
        foreach (string style in a[4].Split(','))
            for (long seed = long.Parse(a[6]); seed <= long.Parse(a[7]); seed++)
            {
                bool one = a[3] == "s1" || (a[3] == "s2" ? false : throw new ArgumentException("s1 or s2"));
                var options = new RandomLevelOptions { Seed = seed, Style = Enum.Parse<LevelStyle>(style), Size = Enum.Parse<LevelSize>(a[5]), ForGame = one ? SceneryGame.SpyroTheDragon : SceneryGame.Spyro2, Swimming = seed % 2 == 0 };
                RandomLevelResult result;
                try { result = RandomLevelGenerator.Generate(options, catalog, compile: one); }
                catch (InvalidDataException e) { Console.WriteLine($"{style} {seed}: refused, {e.Message[..Math.Min(120, e.Message.Length)]}"); continue; }
                var (faces, pixels) = Shown(result, catalog, ""); var made = result.Scene.Surfaces;
                bool Water(int f) => made[f].Job is SurfaceRole.Water or SurfaceRole.Goo or SurfaceRole.Lava && Math.Abs(SceneryCutter.Up(faces[f].Corners, faces[f].FrontReversed)) > 0.99;
                if (!Enumerable.Range(0, faces.Count).Any(Water)) continue;
                var (wet, bare, _, _, under) = WaterEnds(faces, Water, result.Scene.Spawn);
                var (_, ends, share, worst, _) = WaterEnds(faces, Water, result.Scene.Spawn, (f, degrees, _) => Shows(result.Scene, made[f], degrees));
                double load = one ? Spyro.Editor.Core.Exporting.NativeAuthoredMeshRenderer.LastDrawPlan?.Worst.Whole ?? 0 : 0; heaviest = Math.Max(heaviest, load);
                Console.WriteLine($"{style} {seed}: {faces.Count} faces, {Enumerable.Range(0, faces.Count).Count(Water)} water; nothing behind water in {bare} of {wet} views, another colour in {ends} ({100 * share:0.0}% of its breadth), under the horizon {(under.Count > 0 ? $"{under[under.Count / 2]:0.0}, 95% {under[under.Count * 95 / 100]:0.0}, most {under[^1]:0.0}" : "-")}{(one ? $"; heaviest view {load:N0}" : "")}");
                wetAll += wet; bareAll += bare; showsAll += ends; facesAll += faces.Count; levels++; angles.AddRange(under);
                if (a[2] != "-") { Directory.CreateDirectory(a[2]); Report($"{style} {seed}", faces, Water, result.Scene.Spawn, pixels, Path.Combine(a[2], $"{a[3]}-{style}-{seed}"), (f, degrees, _) => Shows(result.Scene, made[f], degrees)); }
            }
        angles.Sort();
        Console.WriteLine($"ALL {a[3]}: {levels} levels, {facesAll / Math.Max(1, levels)} faces each; nothing behind water in {bareAll} of {wetAll} views ({100.0 * bareAll / Math.Max(1, wetAll):0.0}%), another colour in {showsAll} ({100.0 * showsAll / Math.Max(1, wetAll):0.0}%); under the horizon {(angles.Count > 0 ? $"{angles[angles.Count / 2]:0.0}, 95% {angles[angles.Count * 95 / 100]:0.0}, 99% {angles[angles.Count * 99 / 100]:0.0}" : "-")}; heaviest view {heaviest:N0}");
        return 0;
    }

    /// <summary>The views with water of a made level, and those in which its end shows as another colour (<see cref="FarSeaCases"/>).</summary>
    internal static (int Wet, int Ends) WaterShows(RandomLevelResult result, Spyro.Editor.Core.Levels.LevelCatalog catalog)
    {
        var (faces, _) = Shown(result, catalog, ""); var made = result.Scene.Surfaces;
        var (wet, ends, _, _, _) = WaterEnds(faces, f => made[f].Job is SurfaceRole.Water or SurfaceRole.Goo or SurfaceRole.Lava && Math.Abs(SceneryCutter.Up(faces[f].Corners, faces[f].FrontReversed)) > 0.99,
            result.Scene.Spawn, (f, degrees, _) => Shows(result.Scene, made[f], degrees));
        return (wet, ends);
    }

    /// <summary>Whether the sky so far under the horizon is seen beside the water: another colour than the water's from afar.</summary>
    private static bool Shows(Spyro.Editor.Core.Editing.SceneDocument scene, AuthoredSurface water, double degrees)
    {
        if (degrees < 1.5) return false;
        if (scene.SkyBelow is not { } ground) return true;
        // (As the sky is painted: the sea's colour down to SeaTo, the ground's from SeaGone.)
        double part = scene.SeaBelow == null ? 0 : Math.Clamp((degrees + Spyro.Editor.Core.Sky.NativeSkyBuilder.SeaGone) / (Spyro.Editor.Core.Sky.NativeSkyBuilder.SeaGone - Spyro.Editor.Core.Sky.NativeSkyBuilder.SeaTo), 0, 1);
        var sea = scene.SeaBelow ?? ground; byte Mix(byte g, byte s) => (byte)Math.Round(g + (s - g) * part);
        var below = new ColorRgba(Mix(ground.R, sea.R), Mix(ground.G, sea.G), Mix(ground.B, sea.B));
        var c = water.DistantColors ?? water.NearColors ?? [water.Color];
        double r = c.Average(x => x.R) - below.R, g = c.Average(x => x.G) - below.G, b = c.Average(x => x.B) - below.B;
        return Math.Sqrt(r * r + g * g + b * b) > 40;
    }

    private static void Report(string name, List<CutFace> faces, Func<int, bool> water, Vector3f start, Func<int, Rgba32[]?> pixels, string path, Func<int, double, double, bool>? shows = null)
    {
        var (wet, ends, share, worst, _) = WaterEnds(faces, water, start, shows);
        Console.WriteLine($"{name}: {Enumerable.Range(0, faces.Count).Count(water)} of {faces.Count} faces water; its end shows in {ends} of {wet} views with water ({100.0 * ends / Math.Max(1, wet):0.0}%), along {100 * share:0.0}% of it; worst {string.Join(" ", worst.Take(5).Select(v => $"({v.X:0},{v.Y:0},{v.Z:0})/{v.Turn}:{v.Columns}"))}");
        var none = new Rgba32(255, 0, 255, 255);
        double x0 = faces.Min(f => f.Corners.Min(c => c.X)), y0 = faces.Min(f => f.Corners.Min(c => c.Y)), x1 = faces.Max(f => f.Corners.Max(c => c.X)), y1 = faces.Max(f => f.Corners.Max(c => c.Y)), scale = 1000 / Math.Max(x1 - x0, y1 - y0);
        var map = new PlacesView((int)((x1 - x0) * scale) + 1, (int)((y1 - y0) * scale) + 1, none);
        map.Map(faces, 1, pixels, x0, y0, scale);
        foreach (var v in worst.Take(40)) map.Text((int)((v.X - x0) * scale), (int)(map.H - (v.Y - y0) * scale), "x", new Rgba32(255, 255, 0, 255), 1);
        map.Save(path + "-map.png");
        Console.WriteLine($"{name}: the map from {x0:0},{y0:0} (bottom left), {1 / scale:0.00} units a dot, {map.H} high");
        var shown = worst.DistinctBy(v => ((int)v.X / 700, (int)v.Y / 700)).Take(6).ToList();
        if (shown.Count == 0) return;
        var sheet = new PlacesView(3 * 480, (shown.Count + 2) / 3 * 360);
        for (int k = 0; k < shown.Count; k++)
        {
            var e = shown[k]; double a = e.Turn * 2 * Math.PI / 12; var v = new PlacesView(480, 360, none);
            v.Look(faces, 1, pixels, new((float)e.X, (float)e.Y, (float)e.Z + 150), new((float)(e.X + 300 * Math.Cos(a)), (float)(e.Y + 300 * Math.Sin(a)), (float)e.Z + 150), 1.1);
            v.Text(4, 4, $"{e.X:0},{e.Y:0},{e.Z:0}/{e.Turn}: {e.Columns}", new Rgba32(255, 255, 0, 255), 2);
            sheet.Paste(v, k % 3 * 480, k / 3 * 360);
        }
        sheet.Save(path + "-views.png");
    }
}
