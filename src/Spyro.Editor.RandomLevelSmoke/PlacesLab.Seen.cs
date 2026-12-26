using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

internal static partial class PlacesLab
{
    /// <summary>What a camera sees: the share of what is not sky that belongs to the games' own places; the share of the picture
    /// that looks through the back of a face (a missing side); the share of what is below the horizon that is sky.</summary>
    private readonly record struct Sight(double Place, double Back, double Sky);

    private static readonly Rgba32 None = new(255, 0, 255, 255);

    /// <summary>A view's eye brought in before what stands between it and Spyro (<paramref name="p"/>), as the games' camera is.</summary>
    private static Vector3f Near(List<CutFace> faces, List<int> all, Vector3f p, Vector3f eye)
    {
        double x = p.X, y = p.Y, z = p.Z + 70, dx = eye.X - x, dy = eye.Y - y, dz = eye.Z - z, far = Math.Sqrt(dx * dx + dy * dy + dz * dz); dx /= far; dy /= far; dz /= far;
        double hit = far;
        foreach (double side in new[] { -26.0, 0, 26 }) { var r = Ray(faces, all, 1, x - side * dy, y + side * dx, z, dx, dy, dz); hit = Math.Min(hit, Math.Min(r.Hit, r.Back)); }
        double t = Math.Max(50, hit < far ? hit - 24 : far);
        return new((float)(x + dx * t), (float)(y + dy * t), (float)(z + dz * t));
    }

    /// <summary>The faces of a made level that are its places'.</summary>
    private static bool[] OfPlaces(RandomLevelResult result, IReadOnlyList<CutFace> faces)
    {
        static (double, double, double, int) Key(Vector3f[] c) => (c.Sum(p => (double)p.X), c.Sum(p => (double)p.Y), c.Sum(p => (double)p.Z), c.Length);
        var own = result.Report.Places.Where(p => p.Where != null).SelectMany(p => p.Where!.Pieces(0)).Select(p => Key(p.Corners)).ToHashSet();
        return [.. faces.Select(f => own.Contains(Key(f.Corners)))];
    }

    private static Sight Eye(List<CutFace> faces, bool[] own, Vector3f eye, Vector3f at, double fov)
    {
        const int w = 160, h = 120;
        var front = new PlacesView(w, h, None).Told(); front.Look(faces, 1, _ => null, eye, at, fov);
        var all = new PlacesView(w, h, None).Told(); all.Look(faces, 1, _ => null, eye, at, fov, backs: true);
        int shown = 0, place = 0, back = 0, sky = 0, low = 0;
        // (The horizon's row, from how far down the camera looks.)
        double down = (eye.Z - at.Z) / Math.Sqrt((at.X - eye.X) * (at.X - eye.X) + (at.Y - eye.Y) * (at.Y - eye.Y)), focal = w / 2.0 / Math.Tan(fov / 2); int horizon = (int)(h / 2.0 - focal * down) + 2;
        var under = new bool[w];
        for (int k = 0; k < w * h; k++)
        {
            int f = front.Faces![k];
            // (Open sky over a low hill is no hole: one has something above it.)
            if (all.Faces![k] != -1) under[k % w] = true;
            if (f >= 0) { shown++; if (own[f]) place++; }
            if (all.Faces![k] < -1) back++;
            if (k / w > horizon) { low++; if (f == -1 && under[k % w]) sky++; }
        }
        return new(place / (double)Math.Max(1, shown), back / (double)(w * h), sky / (double)Math.Max(1, low));
    }

    /// <summary>What Spyro sees on the main way of a level: at its start, and both ways along each way of its layout.</summary>
    public static void Seen(RandomLevelResult result, List<CutFace> faces)
    {
        Floating(result, faces);
        Pits(result, faces);
        var own = OfPlaces(result, faces); var s = result.Scene.Spawn; double angle = result.Scene.Heading * Math.PI / 128;
        (Vector3f, Vector3f) View(Vector3f from, double dx, double dy) => (new((float)(from.X - 200 * dx), (float)(from.Y - 200 * dy), from.Z + 170), new((float)(from.X + 300 * dx), (float)(from.Y + 300 * dy), from.Z + 90));
        var (eye, at) = View(s, Math.Cos(angle), Math.Sin(angle)); var start = Eye(faces, own, eye, at, 1.0);
        var along = new List<Sight>();
        foreach (var l in result.Report.Links)
        {
            double dx = l.To.X - l.From.X, dy = l.To.Y - l.From.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)); dx /= d; dy /= d;
            for (double t = 0; t <= 1; t += 0.5)
            {
                var p = new Vector3f((float)(l.From.X + (l.To.X - l.From.X) * t), (float)(l.From.Y + (l.To.Y - l.From.Y) * t), (float)(l.From.Z + (l.To.Z - l.From.Z) * t));
                foreach (int way in new[] { 1, -1 }) { (eye, at) = View(p, dx * way, dy * way); along.Add(Eye(faces, own, eye, at, 1.0)); }
            }
        }
        // The arrival as it is and with what is missing: backs cyan, sky under something magenta (PLACES_ARRIVAL=file).
        if (Environment.GetEnvironmentVariable("PLACES_ARRIVAL") is { Length: > 0 } file)
        {
            const int w = 640, h = 480; var (e0, a0) = View(s, Math.Cos(angle), Math.Sin(angle)); var sheet = new PlacesView(2 * w, h, new(20, 20, 26, 255));
            var plain = new PlacesView(w, h, new(110, 140, 200, 255)).Told(); plain.Look(faces, 1, _ => null, e0, a0, 1.0); sheet.Paste(plain, 0, 0);
            var back = new PlacesView(w, h, new(110, 140, 200, 255)).Told(); back.Look(faces, 1, _ => null, e0, a0, 1.0, backs: true); var by = new Dictionary<string, int>();
            for (int k = 0; k < w * h; k++) if (back.Faces![k] < -1)
            {
                back.Image[k] = new(0, 255, 255, 255); int f = -2 - back.Faces[k]; var c = faces[f].Corners[0];
                string whose = own[f] ? "place " + result.Report.Places.MinBy(p => p.Where!.Sdf(c.X, c.Y))!.Name : "land or its things"; by[whose] = by.GetValueOrDefault(whose) + 1;
            }
            sheet.Paste(back, w, 0); sheet.Save(file);
            // (What is at some points of it: PLACES_AT=x,y;x,y.)
            foreach (var q in (Environment.GetEnvironmentVariable("PLACES_AT") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var xy = q.Split(','); int f = plain.Faces![int.Parse(xy[1]) * w + int.Parse(xy[0])]; if (f < 0) { Console.WriteLine($"at {q}: sky"); continue; }
                var c = faces[f].Corners; string whose = "land or its things";
                if (own[f]) { var p = result.Report.Places.MinBy(p => p.Where!.Sdf(c[0].X, c[0].Y))!; whose = $"place {p.Name}, {p.Where!.Sdf(c[0].X, c[0].Y):0} from its edge, {c.Min(v => v.Z) - p.Where.Z:0}..{c.Max(v => v.Z) - p.Where.Z:0} over its floor"; }
                else foreach (var p in result.Report.Places.Where(p => Math.Abs(p.Where!.Sdf(c[0].X, c[0].Y)) < 400)) whose += $"; {p.Where!.Sdf(c[0].X, c[0].Y):0} from {p.Name}'s edge";
                Console.WriteLine($"at {q}: face {f} {string.Join(" ", c.Select(v => $"{v.X:0},{v.Y:0},{v.Z:0}"))} | {whose} | nearest corner {c.Min(v => Math.Sqrt(Math.Pow(v.X - e0.X, 2) + Math.Pow(v.Y - e0.Y, 2))):0} from the eye");
            }
            Console.WriteLine($"arrival backs: {string.Join("; ", by.OrderByDescending(b => b.Value).Select(b => $"{b.Key} {100.0 * b.Value / (w * h):0.0}%"))}");
        }
        if (along.Count == 0) return;
        Console.WriteLine($"seen: arrival {100 * start.Place:0}% place; along the ways {100 * along.Average(v => v.Place):0}% place ({100.0 * along.Count(v => v.Place > 0.25) / along.Count:0}% of views over a quarter), through backs {100 * along.Average(v => v.Back):0.0}%, sky below the horizon {100 * along.Average(v => v.Sky):0.00}%");
    }

    /// <summary>What Spyro sees on the whole walk through a level (to every place and way, each stretch once), about every 160 of it, looking
    /// where he goes: how much of it is real place. Drawn in order: twenty of the views, the worst ones marked.</summary>
    public static void Along(RandomLevelResult result, List<CutFace> faces, Func<int, Rgba32[]?> pixels, List<Vector3f> walk, string output)
    {
        var own = OfPlaces(result, faces); var at = new List<(Vector3f P, double Dx, double Dy)>(); double gone = 160;
        for (int k = 1; k + 9 < walk.Count; k++)
        {
            gone += Math.Sqrt(Math.Pow(walk[k].X - walk[k - 1].X, 2) + Math.Pow(walk[k].Y - walk[k - 1].Y, 2)); if (gone < 160) continue;
            double dx = walk[k + 9].X - walk[k].X, dy = walk[k + 9].Y - walk[k].Y, d = Math.Sqrt(dx * dx + dy * dy); if (d < 120) continue;
            dx /= d; dy /= d; var p = walk[k];
            if (at.Any(q => Math.Abs(q.P.X - p.X) + Math.Abs(q.P.Y - p.Y) + Math.Abs(q.P.Z - p.Z) < 130)) continue;
            at.Add((p, dx, dy)); gone = 0;
        }
        if (at.Count == 0) return;
        var all = Enumerable.Range(0, faces.Count).ToList();
        (Vector3f, Vector3f) View((Vector3f P, double Dx, double Dy) v) => (Near(faces, all, v.P, new((float)(v.P.X - 200 * v.Dx), (float)(v.P.Y - 200 * v.Dy), v.P.Z + 170)), new((float)(v.P.X + 300 * v.Dx), (float)(v.P.Y + 300 * v.Dy), v.P.Z + 90));
        var seen = new Sight[at.Count]; Parallel.For(0, at.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k => { var (e, t) = View(at[k]); seen[k] = Eye(faces, own, e, t, 1.0); });
        bool In(Vector3f p) => result.Report.Places.Any(q => q.Where!.Sdf(p.X, p.Y) < 0); int inside = at.Count(v => In(v.P));
        double Mean(IEnumerable<Sight> v) => v.Select(q => q.Place).DefaultIfEmpty(0).Average();
        Console.WriteLine($"walk: {100 * Mean(seen):0}% place over {at.Count} views, least {100 * seen.Min(v => v.Place):0}%, {seen.Count(v => v.Place < 0.3)} under 30%; {100.0 * inside / at.Count:0}% of the walk is inside places ({100 * Mean(seen.Where((_, k) => In(at[k].P))):0}% seen there, {100 * Mean(seen.Where((_, k) => !In(at[k].P))):0}% on made ground)");
        const int w = 512, h = 384; int n = Math.Min(20, at.Count); var sheet = new PlacesView(5 * w, (n + 4) / 5 * h, new(40, 44, 56, 255));
        for (int c = 0; c < n; c++)
        {
            int k = c * at.Count / n; var (e, t) = View(at[k]); var v = new PlacesView(w, h, new(110, 140, 200, 255)); v.Look(faces, 1, pixels, e, t, 1.0);
            v.Text(4, 4, $"{c + 1}: {100 * seen[k].Place:0}{(seen[k].Place < 0.3 ? " low" : "")}", Yellow, 2); sheet.Paste(v, c % 5 * w, c / 5 * h);
        }
        sheet.Save(output + "-walk.png");
    }

    /// <summary><c>--places-audit &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out folder&gt; [part/parts] [text in the id]</c>: every kept place stood alone in a small level
    /// and looked at from all over its own floor and from its ways in: how much shows a missing side or the sky through its ground.
    /// Its worst views are drawn, five a row (sky below the horizon magenta, what is seen through a back cyan).</summary>
    public static int Audit(string[] a)
    {
        const int w = 400, h = 300, each = 7, turns = 6;
        string folder = Path.GetFullPath(a[6]); Directory.CreateDirectory(folder);
        var catalog = LevelCatalog.Load(a[5]); var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!; var looks = RandomLevelCases.Looks()!;
        var themes = LevelThemes.All.Concat(looks.Spyro2).Concat(looks.Yotd).DistinctBy(t => t.Key).ToList();
        int part = 0, parts = 1;
        if (a.Length > 7) { var p = a[7].Split('/'); part = int.Parse(p[0]); parts = int.Parse(p[1]); }
        var places = library.Places.Select((p, i) => (Place: p, Index: i)).Where(p => a.Length <= 8 || p.Place.Id.Contains(a[8], StringComparison.OrdinalIgnoreCase)).Where((_, i) => i / each % parts == part).ToList();
        PlacesView? sheet = null; int row = 0, number = 0;
        void Save() { if (sheet != null && row > 0) sheet.Save(Path.Combine(folder, $"audit-{part}-{number++:00}.png")); sheet = null; row = 0; }
        foreach (var (place, index) in places)
        {
            var theme = themes.MinBy(t => PlaceDealer.Apart(place, library, t))!;
            RandomLevelResult? result = null; string wrong = "";
            for (int seed = 1; seed <= 6 && result == null; seed++)
            {
                var options = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = seed <= 3 ? LevelSize.Small : LevelSize.Medium, Theme = theme.Key, GivenPlaces = new([place]) };
                var carriers = new PictureCarriers([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.Combine(folder, "pictures"));
                try { result = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, source: RandomLevelCases.LookSource(), scenery: library, looks: looks); if (result.Report.Places.Count == 0) { wrong += $" | seed {seed}: left out: {string.Join("; ", result.Report.Notes.Where(n => n.Contains("place", StringComparison.OrdinalIgnoreCase)))}"; result = null; }; }
                catch (InvalidDataException e) { wrong += $" | seed {seed}: {e.Message} [{e.StackTrace?.Split('\n').Skip(1).FirstOrDefault()?.Trim().Split(" in ")[0]}]"; }
            }
            if (result == null) { Console.WriteLine($"audit {index}\t{place.Id}\tDOES NOT STAND radius {place.Radius:0} faces {place.Faces.Count} openings {place.Openings.Count}{wrong}"); continue; }
            var (faces, pixels) = Shown(result, catalog, a[1]); var own = OfPlaces(result, faces); var stood = result.Report.Places[0].Where!;
            // Its floor, a point about every 300, and 260 in front of each opening a way comes to.
            var eyes = new List<Vector3f>();
            foreach (var (at, room) in place.Floor.Where(f => f.Room >= 40).OrderByDescending(f => f.Room)) { var p = stood.At(at); if (eyes.Count < 24 && eyes.All(q => Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) + Math.Abs(q.Z - p.Z) > 420)) eyes.Add(p); }
            var views = new List<(Vector3f Eye, Vector3f At)>();
            foreach (var p in eyes) for (int t = 0; t < turns; t++) views.Add((new(p.X, p.Y, p.Z + 120), new((float)(p.X + 300 * Math.Cos(t * 2 * Math.PI / turns)), (float)(p.Y + 300 * Math.Sin(t * 2 * Math.PI / turns)), p.Z + 100)));
            foreach (var (o, _) in stood.Used) { var q = stood.Opening(o); double out1 = 300 + Math.Max(0, q.Front); views.Insert(0, (new((float)(q.X + out1 * q.Dx), (float)(q.Y + out1 * q.Dy), (float)q.Z + 170), new((float)(q.X - 200 * q.Dx), (float)(q.Y - 200 * q.Dy), (float)q.Z + 90))); }
            int ways = stood.Used.Count;
            // (AUDIT_FAIR=1: as Spyro sees it: from its ways in, where he may arrive, and the best views from inside.)
            bool fair = Environment.GetEnvironmentVariable("AUDIT_FAIR") == "1"; int fairFrom = views.Count;
            if (fair)
            {
                var best = new List<PlaceStart.Spot>(); if (PlaceStart.Of(place) is { } first) best.Add(first); best.AddRange(PlaceStart.Best(place, false, 6).Where(b => best.All(q => Math.Abs(q.At.X - b.At.X) + Math.Abs(q.At.Y - b.At.Y) > 300)));
                foreach (var b in best) { var p = stood.At(b.At); var (dx, dy) = stood.Way(b.Fx, b.Fy); views.Add((new((float)(p.X - 200 * dx), (float)(p.Y - 200 * dy), p.Z + 170), new((float)(p.X + 300 * dx), (float)(p.Y + 300 * dy), p.Z + 90))); }
            }
            var seen = new Sight[views.Count]; Parallel.For(0, views.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k => seen[k] = Eye(faces, own, views[k].Eye, views[k].At, 2 * Math.PI / turns));
            Console.WriteLine($"audit {index}\t{place.Id}\tradius {place.Radius:0}\tfaces {place.Faces.Count}\topenings {place.Openings.Count}\tfrom its ways in {100 * seen.Take(ways).Average(v => v.Place):0}% place, sky {100 * seen.Take(ways).Average(v => v.Sky):0.0}%\tbacks {100 * seen.Average(v => v.Back):0.00}% (worst {100 * seen.Max(v => v.Back):0}%)\tsky {100 * seen.Average(v => v.Sky):0.00}% (worst {100 * seen.Max(v => v.Sky):0}%)\tlook {theme.Title}");
            sheet ??= new PlacesView(5 * w, each * h, new(20, 20, 26, 255));
            var draw = Enumerable.Range(0, 1).Concat(Enumerable.Range(ways, views.Count - ways).OrderByDescending(k => seen[k].Sky * 2 + seen[k].Back).Take(4)).ToList();
            if (fair) draw = [.. Enumerable.Range(0, Math.Min(2, ways)).Concat(Enumerable.Range(fairFrom, views.Count - fairFrom)).Take(5)];
            for (int c = 0; c < draw.Count; c++)
            {
                var (eye, at) = views[draw[c]];
                var v = new PlacesView(w, h, new(110, 140, 200, 255)).Told(); v.Look(faces, 1, pixels, eye, at, 2 * Math.PI / turns);
                var b = new PlacesView(w, h).Told(); b.Look(faces, 1, _ => null, eye, at, 2 * Math.PI / turns, backs: true);
                var under = new bool[w];
                for (int k = 0; k < v.Image.Length; k++)
                {
                    if (b.Faces![k] != -1) under[k % w] = true;
                    if (b.Faces![k] < -1 && Environment.GetEnvironmentVariable("AUDIT_PLAIN") != "1" && (k / w + k % w) % 4 == 0) v.Image[k] = new(0, 255, 255, 255);
                    else if (v.Faces![k] == -1 && under[k % w] && k / w > h / 2 + 24) v.Image[k] = None;
                }
                v.Text(4, 4, c == 0 ? $"{index} {place.Name}" : $"sky {100 * seen[draw[c]].Sky:0} back {100 * seen[draw[c]].Back:0} at {eye.X:0},{eye.Y:0}", Yellow, 2);
                sheet.Paste(v, c * w, row * h);
            }
            if (++row == each) Save();
        }
        Save();
        return 0;
    }

    /// <summary>Where Spyro can leave the ground (<see cref="PlacePits"/>), told by where it lies.</summary>
    private static void Pits(RandomLevelResult result, List<CutFace> faces)
    {
        var bare = new List<Vector3f>(); var told = PlacePits.Spots(PlacePits.Find(faces, result.Scene.Spawn, out int walked, bare));
        foreach (var (t, ways) in told)
        {
            string where = "";
            if (result.Report.Places.Count > 0) { var pl = result.Report.Places.MinBy(q => q.Where!.Sdf(t.X, t.Y))!; double door = pl.Where!.Used.Select(u => pl.Where.Opening(u.Opening)).Select(o => Math.Sqrt((o.X - t.X) * (o.X - t.X) + (o.Y - t.Y) * (o.Y - t.Y))).DefaultIfEmpty(9999).Min(); where = $", {pl.Where.Sdf(t.X, t.Y):0} from the edge of {pl.Name}, {door:0} from its opening"; }
            Console.WriteLine($"pit at {t.X:0},{t.Y:0},{t.Z:0}: {ways} ways off{(t.Hop ? " by a hop" : "")}{where}");
        }
        Console.WriteLine($"pits: {told.Count} ({told.Count(t => !t.At.Hop)} by a step) from {walked} points walked");
        // Floor he stands on that is not seen: in spots of 200, the largest first.
        var spots = new List<(Vector3f At, int N)>();
        foreach (var p in bare) { int k = spots.FindIndex(q => Math.Abs(q.At.X - p.X) + Math.Abs(q.At.Y - p.Y) < 200); if (k < 0) spots.Add((p, 1)); else spots[k] = (spots[k].At, spots[k].N + 1); }
        foreach (var (p, n) in spots.OrderByDescending(q => q.N).Take(12))
        {
            string where = ""; if (result.Report.Places.Count > 0) { var pl = result.Report.Places.MinBy(q => q.Where!.Sdf(p.X, p.Y))!; where = $", {pl.Where!.Sdf(p.X, p.Y):0} from {pl.Name}'s edge"; }
            Console.WriteLine($"bare floor at {p.X:0},{p.Y:0},{p.Z:0}: {n} points{where}");
        }
        Console.WriteLine($"bare: {bare.Count} of {walked} points walked, {spots.Count} spots");
    }

    /// <summary>The groups of faces, joined corner to corner, that hang in the air: nothing of the rest of the level comes within 40 of
    /// them, and there is ground under them.</summary>
    private static void Floating(RandomLevelResult result, List<CutFace> faces)
    {
        var own = OfPlaces(result, faces); int[] up = [.. Enumerable.Range(0, faces.Count)];
        int Root(int k) { while (up[k] != k) k = up[k] = up[up[k]]; return k; }
        var at = new Dictionary<(int, int, int), int>();
        for (int f = 0; f < faces.Count; f++) foreach (var c in faces[f].Corners) { var key = ((int)Math.Round(c.X / 6), (int)Math.Round(c.Y / 6), (int)Math.Round(c.Z / 6)); if (at.TryGetValue(key, out int o)) up[Root(f)] = Root(o); else at[key] = f; }
        var groups = Enumerable.Range(0, faces.Count).GroupBy(Root).Where(g => g.Count() < 400).ToList(); int hang = 0;
        foreach (var g in groups)
        {
            var mine = g.ToHashSet(); var c = g.SelectMany(f => faces[f].Corners).ToList(); double low = c.Min(v => v.Z), x0 = c.Min(v => v.X), x1 = c.Max(v => v.X), y0 = c.Min(v => v.Y), y1 = c.Max(v => v.Y);
            if (Math.Max(x1 - x0, y1 - y0) < 60) continue;
            bool held = false; double under = double.MinValue;
            for (int f = 0; f < faces.Count && !held; f++)
            {
                if (mine.Contains(f)) continue; var q = faces[f].Corners;
                if (q.Min(v => v.X) > x1 + 40 || q.Max(v => v.X) < x0 - 40 || q.Min(v => v.Y) > y1 + 40 || q.Max(v => v.Y) < y0 - 40) continue;
                if (q.Max(v => v.Z) >= low - 40 && q.Min(v => v.Z) <= c.Max(v => v.Z)) held = true; else under = Math.Max(under, q.Max(v => v.Z));
            }
            if (held) continue;
            hang++; Console.WriteLine($"floating: {g.Count()} faces at {(x0 + x1) / 2:0},{(y0 + y1) / 2:0},{low:0} size {x1 - x0:0}x{y1 - y0:0} {(under == double.MinValue ? "nothing under it" : $"{low - under:0} over what is under it")} {(g.Any(f => own[f]) ? "of a place" : "of the land or its things")}");
        }
        Console.WriteLine($"floating groups: {hang}");
    }

    /// <summary><c>--places-faces &lt;cache&gt; ... &lt;out folder&gt; &lt;id text or all&gt;</c>: which faces of its level a table place takes, as numbers
    /// (the pictures of the real room beside the cut one are drawn from them).</summary>
    public static int Faces(string[] a)
    {
        Directory.CreateDirectory(a[6]); var levels = Levels(a[1], a[2], a[3], a[4], a[5], []);
        Parallel.ForEach(levels, new ParallelOptions { MaxDegreeOfParallelism = 3 }, level =>
        {
            PlaceFinder? find = null;
            foreach (var def in PlaceTable.All.Where(d => d.Game == level.Game && d.Level == level.Level && (a[7] == "all" || $"{d.Level}:{d.Name}".Contains(a[7], StringComparison.OrdinalIgnoreCase))))
            {
                find ??= new PlaceFinder(level); var cut = PlaceCutter.Cut(find, def); if (cut == null) continue;
                var text = System.Text.Json.JsonSerializer.Serialize(new { level = FileKey(level), name = def.Name, floor = cut.Base, kept = cut.Faces, rim = cut.Rim.Select(r => new[] { r.At.X, r.At.Y, r.At.Z, r.FloorZ, r.Top, r.Floor ? 1 : 0 }),
                    nodes = cut.Nodes.Where((_, k) => k % 3 == 0).Select(n => { var p = find.Pos(n); return new[] { p.X, p.Y, p.Z, find.Room[n] }; }), openings = cut.Openings.Select(o => new[] { o.Middle.X, o.Middle.Y, o.Middle.Z, o.Width, o.Dx, o.Dy }) });
                File.WriteAllText(Path.Combine(a[6], $"{FileKey(level)}-{def.Name.Replace(' ', '_')}.json"), text);
            }
        });
        return 0;
    }

    /// <summary><c>--places-rim &lt;cache&gt; ... &lt;out&gt; &lt;id text&gt;</c>: a kept place's edge, side by side, with its openings and closing walls.</summary>
    public static int Rim(string[] a)
    {
        var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!;
        // (How far below and above its floor each place's own faces reach.)
        if (a[7] == "depths")
        {
            foreach (var p in library.Places.OrderBy(p => p.Faces.Min(f => f.Corners.Min(c => c.Z)))) Console.WriteLine($"{p.Id}\tlowest {p.Faces.Min(f => f.Corners.Min(c => c.Z)):0}\thighest {p.Faces.Max(f => f.Corners.Max(c => c.Z)):0}\tfloor {p.Floor.Min(f => f.At.Z):0}..{p.Floor.Max(f => f.At.Z):0}");
            return 0;
        }
        foreach (var p in library.Places.Where(p => p.Id.Contains(a[7], StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine($"{p.Id}: {p.Rim.Length} sides, {p.Faces.Count} faces");
            foreach (var o in p.Openings) Console.WriteLine($"  opening middle {o.Middle.X:0},{o.Middle.Y:0},{o.Middle.Z:0} way {o.Dx:0.00},{o.Dy:0.00} width {o.Width:0} front {o.Front:0}");
            for (int k = 0; k < p.Rim.Length; k++)
            {
                var (s, e) = (p.Rim[k], p.Rim[(k + 1) % p.Rim.Length]); double len = Math.Sqrt(Math.Pow(e.At.X - s.At.X, 2) + Math.Pow(e.At.Y - s.At.Y, 2));
                Console.WriteLine($"  {k,3} {s.At.X,6:0},{s.At.Y,6:0} -> {e.At.X,6:0},{e.At.Y,6:0} long {len,4:0} land {s.At.Z,5:0}..{e.At.Z,5:0} floor {s.FloorZ,5:0}..{e.FloorZ,5:0} {(s.Floor ? "FLOOR" : "")}");
            }
            foreach (var f in p.Faces.TakeLast(12)) Console.WriteLine($"  face {string.Join(" ", f.Corners.Select(c => $"{c.X:0},{c.Y:0},{c.Z:0}"))} both {f.TwoSided}");
        }
        return 0;
    }

    /// <summary><c>--places-pieces &lt;cache&gt; ... &lt;out&gt; [least share]</c>: the scenery library's pieces that show missing sides to Spyro from round them.</summary>
    public static int Pieces(string[] a)
    {
        var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!; double least = a.Length > 7 ? double.Parse(a[7]) : 0.25; int number = -1, bad = 0;
        foreach (var piece in library.Pieces)
        {
            number++;
            var faces = piece.Faces.Select(f => new CutFace(f.Corners, f.Picture, f.Paint, f.TwoSided, f.FrontReversed, f.Solid)).ToList();
            double r = faces.Max(f => f.Corners.Max(c => Math.Sqrt(c.X * c.X + c.Y * c.Y))), low = faces.Min(f => f.Corners.Min(c => c.Z)), high = faces.Max(f => f.Corners.Max(c => c.Z));
            var shares = new List<double>();
            for (int t = 0; t < 8; t++)
            {
                double d = r + Math.Max(250, (high - low) * 0.9); var eye = new Vector3f((float)(d * Math.Cos(t * Math.PI / 4 + 0.2)), (float)(d * Math.Sin(t * Math.PI / 4 + 0.2)), (float)low + 150);
                var all = new PlacesView(160, 120, None).Told(); all.Look(faces, 1, _ => null, eye, new(0, 0, (float)(low + (high - low) * 0.45)), 1.1, backs: true);
                int shown = all.Faces!.Count(f => f != -1), back = all.Faces!.Count(f => f < -1); shares.Add(shown == 0 ? 0 : back / (double)shown);
            }
            if (shares.Average() < least && shares.Max() < 2.4 * least) continue;
            bad++; Console.WriteLine($"piece {number}\t{piece.Kind}\t{piece.Game}\t{piece.LevelName}\tfaces {faces.Count}\tsize {2 * r:0} x {high - low:0}\tback share {shares.Average():0.00} worst {shares.Max():0.00}");
        }
        Console.WriteLine($"{bad} of {library.Pieces.Count} pieces");
        return 0;
    }
}
