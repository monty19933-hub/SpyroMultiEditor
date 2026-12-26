using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

internal static partial class PlacesLab
{
    /// <summary><c>--doorways &lt;cache&gt; &lt;repo&gt; &lt;out folder&gt; &lt;s1|s2|y3&gt; &lt;style&gt; &lt;first seed&gt; &lt;last&gt; &lt;the homeworld's index or level id&gt; [before]</c>: made
    /// homeworlds' doorways, each seen as Spyro walks up to it (<see cref="DoorwayStyles"/>), a line and a sheet a homeworld.</summary>
    internal static int Doorways(string[] a)
    {
        const int w = 400, h = 300;
        string cache = a[1], folder = Path.GetFullPath(a[3]), host = a[4]; Directory.CreateDirectory(folder); int home = int.Parse(a[8]);
        DoorwayStyles.Off = a.Length > 9 && a[9] == "before";
        var catalog = LevelCatalog.Load(a[2]); var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(cache))!; var looks = RandomLevelCases.Looks()!;
        for (long seed = long.Parse(a[6]); seed <= long.Parse(a[7]); seed++)
        {
            var game = new RandomGameOptions { Seed = seed, Looks = LookGames.AllGames };
            var levels = host switch
            {
                "s1" => RandomGameSlots.SpyroTheDragon.Select(l => (l.LevelId, RandomGamePlanner.LevelOptions(game, l))),
                "s2" => Spyro2Levels.All.Select(l => (l.Index, RandomGamePlanner.Spyro2LevelOptions(game, l.Index) with { ForGame = SceneryGame.Spyro2, HostLevel = l.Name })),
                _ => YearOfTheDragonLevels.All.Select(l => (l.Index, YotdRandomGame.GroundOptions(new YotdRandomGameOptions { Game = game }.Game, l.Index) with { ForGame = SceneryGame.Spyro2, SceneryHome = SceneryGame.YearOfTheDragon })),
            };
            var options = RandomGameDeal.Deal(game, [.. levels], looks).Single(d => d.Place == home).Options with { Size = LevelSize.Medium, SceneryFrom = SceneryFrom.AllGames };
            // (As the editor asks for them: one for each doorway and one for the boss's.)
            if (host != "s1") options = options with { Doorways = options.Doorways + 1 };
            if (a[5] != "-") options = options with { Style = Enum.Parse<LevelStyle>(a[5]) };
            var carriers = new PictureCarriers([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.Combine(folder, "pictures"));
            RandomLevelResult result;
            try { result = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, source: RandomLevelCases.LookSource(), scenery: library, looks: looks); }
            catch (InvalidDataException e) { Console.WriteLine($"{host} {home} seed {seed}: refused, {e.Message}"); continue; }
            Console.WriteLine($"{host} {home} seed {seed}: {result.Report.Theme}, {result.Report.Faces} faces, behind {options.DoorwayLooks}; made {string.Join(", ", result.Report.MadeScenery.Select(m => $"{m.Key} {m.Value}"))}");
            var scene = result.Scene; IReadOnlyList<DoorwaySpot> spots = result.Doorways; var openings = new List<Vector3f[]>(); int doors = spots.Count;
            if (host == "s1")
                foreach (var s in spots)
                {
                    var shape = s.Opening ?? DoorwayShapes.Find(s.Shape)!; static ColorRgba Under(ColorRgba c, ColorRgba? t) => t is { } u ? DoorwayStyles.Under(c, u) : c;
                    openings.Add([.. DoorwayShapes.OutlineInLevel(shape, s.Opening == null ? s.Scale : 1, s.Position, s.Heading).Select(p => new Vector3f((float)p.X, (float)p.Y, (float)p.Z))]);
                    if (s.Arch == null) scene = scene with { Surfaces = [.. scene.Surfaces, .. DoorwayShapes.Frame(shape, s.Scale, s.Position, s.Heading).Select((f, k) => new AuthoredSurface($"d{openings.Count}-{k}", f.Corners, Under(f.Shade, f.Part == DoorwayFramePart.Face ? s.FaceTint : s.SideTint), f.Part == DoorwayFramePart.Face ? s.Face : s.Side))] };
                }
            else
            {
                doors = host == "s2" ? Spyro2Homeworlds.DoorwayCount(Spyro2Levels.All[home]) : YearOfTheDragonTerrainCompiler.DoorwayCount(YearOfTheDragonLevels.All[home]);
                spots = Spyro2Homeworlds.PlacesFor(result, doors + 1); doors = Math.Min(doors, spots.Count);
                // (The release's doorway, as wide at the foot and as high as it is on the disc: DoorwayStyles.SizeOf.)
                Vector3f[] Release(int k)
                {
                    var (wide, high) = DoorwayStyles.SizeOf(options.DoorwayLooks, k, host == "y3"); float foot = (float)wide / 2, top = (float)high;
                    return [new(foot, 0, 0), new(foot * 1.3f, 0, top * 0.62f), new(0, 0, top), new(-foot * 1.3f, 0, top * 0.62f), new(-foot, 0, 0)];
                }
                var (framed, open) = YearOfTheDragonTerrainCompiler.WithDoorways(scene, [.. Enumerable.Range(0, doors).Select(k => new YotdDoorway(k, 0, default, 0, 0, k, Release(k)))], spots);
                scene = framed; openings.AddRange(open.OrderBy(o => o.Key).Select(o => o.Value.Outline.ToArray()));
            }
            var (faces, pixels) = Shown(result with { Scene = scene }, catalog, cache);
            foreach (var o in openings)
                for (int t = 1; t + 1 < o.Length; t++) faces.Add(new CutFace([o[0], o[t], o[t + 1]], -1, [new(70, 120, 210), new(70, 120, 210), new(70, 120, 210)], true, false, false));
            var sheet = new PlacesView(4 * w, (doors + 3) / 4 * h, new(20, 20, 26, 255));
            for (int k = 0; k < doors; k++)
            {
                var s = spots[k]; var (fx, fy) = DoorwayShapes.Facing(s.Heading); var p = s.Position; var v = new PlacesView(w, h, new(150, 180, 220, 255));
                v.Look(faces, 1, pixels, new((float)(p.X - 460 * fx - 120 * fy), (float)(p.Y - 460 * fy + 120 * fx), p.Z + 190), new(p.X, p.Y, p.Z + 120), 0.95);
                string look = k < result.DoorwayLooks.Count ? result.DoorwayLooks[k].Look.ToString() : "-";
                v.Text(4, 4, $"{k}: {look}", Yellow, 2); sheet.Paste(v, k % 4 * w, k / 4 * h);
                Console.WriteLine($"  {k}: {look}, {s.Shape} x{s.Scale:0.00}, {s.Arch ?? "made frame"}{(host == "s1" && s.Arch != null && s.Opening == null ? ", not cut to it" : "")}, {(k < openings.Count && openings[k].Length == 5 ? $"opening {Math.Sqrt(Math.Pow(openings[k][0].X - openings[k][4].X, 2) + Math.Pow(openings[k][0].Y - openings[k][4].Y, 2)):0} wide, {openings[k].Max(q => q.Z) - openings[k][0].Z:0} high" : "")}");
            }
            sheet.Save(Path.Combine(folder, $"doors-{host}-{home}-{seed}{(DoorwayStyles.Off ? "-before" : "")}.png"));
        }
        return 0;
    }

    /// <summary><c>--doors-behind &lt;Spyro 2 disc&gt; &lt;Year of the Dragon disc&gt;</c>: whether each homeworld's doorways lead to its levels in the order
    /// <see cref="RandomLevelOptions.DoorwayLooks"/> takes them in, by the level ids in the release's doorway records.</summary>
    internal static int DoorsBehind(string[] a)
    {
        int wrong = 0;
        void Compare(string name, string? behind, IEnumerable<int?> real, IEnumerable<IReadOnlyList<Vector3f>>? sizes = null)
        {
            var asked = (behind ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries).Select(e => (int?)int.Parse(e.Split('=')[0])).ToList(); var got = real.ToList(); bool same = asked.SequenceEqual(got); if (!same) wrong++;
            Console.WriteLine($"{(same ? "ok  " : "DIFF")} {name}: asked {string.Join(",", asked)}; the disc {string.Join(",", got.Select(g => g?.ToString() ?? "?"))}");
            if (sizes != null) Console.WriteLine("     width, side, top of each: " + string.Join("  ", sizes.Select(o => $"{Math.Sqrt(Math.Pow(o[0].X - o[4].X, 2) + Math.Pow(o[0].Y - o[4].Y, 2)):0}/{Math.Sqrt(Math.Pow(o[1].X - o[3].X, 2) + Math.Pow(o[1].Y - o[3].Y, 2)):0},{o[1].Z - o[0].Z:0},{o[2].Z - o[0].Z:0}")));
        }
        var s2 = new Spyro2Disc(a[1]);
        foreach (var home in Spyro2Levels.All.Where(l => Spyro2Homeworlds.DoorwayCount(l) > 0))
        {
            byte[] entry = Spyro2Levels.ReadEntry(s2, home); var subs = Spyro2LevelData.Subfile(entry, home.Name); var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), home.Name);
            Compare(home.Name, Spyro2Homeworlds.Behind(home), Spyro2Homeworlds.Doorways(Spyro2LevelData.Parse(home, entry), file).Select(d => Spyro2Homeworlds.IndexOfId(Spyro2Homeworlds.PortalLevel(file.Rest, d.Record))), Spyro2Homeworlds.Doorways(Spyro2LevelData.Parse(home, entry), file).Select(d => d.Outline));
        }
        var y3 = new Spyro.Editor.Core.Music.YearOfTheDragonDisc(a[2]);
        foreach (var home in YearOfTheDragonLevels.All.Where(l => YearOfTheDragonTerrainCompiler.DoorwayCount(l) > 0))
        {
            var file = YearOfTheDragonTerrainCompiler.Terrain(home, YearOfTheDragonLevels.ReadEntry(y3, home));
            Compare(home.Name, YearOfTheDragonHomeworlds.Behind(home), YearOfTheDragonTerrainCompiler.Doorways(YearOfTheDragonAreaData.Read(y3, new YearOfTheDragonArea(home, 0)), file).Select(d => YearOfTheDragonHomeworlds.IndexOfId(file.PortalLevel(d.Record))), YearOfTheDragonTerrainCompiler.Doorways(YearOfTheDragonAreaData.Read(y3, new YearOfTheDragonArea(home, 0)), file).Select(d => d.Outline));
        }
        return wrong;
    }
}
