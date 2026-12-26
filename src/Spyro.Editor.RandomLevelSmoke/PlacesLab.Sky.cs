using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

internal static partial class PlacesLab
{
    /// <summary>What Spyro sees through a level's ground: from all over the floor he walks to, looking level every way, how much of
    /// the picture below the horizon is sky (a closed level: none). The worst views are drawn, the sky in them magenta.</summary>
    public static void Sky(RandomLevelResult result, List<CutFace> faces, Func<int, Rgba32[]?> pixels, string path)
    {
        const int w = 160, h = 120, turns = 6;
        var find = new PlaceFinder(new PlaceLevel { Game = SceneryGame.SpyroTheDragon, Level = "made", Name = "made", Index = 0, Entry = 0, Faces = faces, UpSign = 1, Usable = _ => true, Pixels = _ => null }, rooms: false);
        var walk = find.Walk(n => SceneryCutter.Up(faces[find.Nodes[n].Face].Corners, faces[find.Nodes[n].Face].FrontReversed) < PlaceWalk.WalkUp);
        var spawn = result.Scene.Spawn;
        int start = Enumerable.Range(0, walk.Length).Where(n => walk[n] != null).MinBy(n => { var p = find.Pos(n); return Math.Abs(p.X - spawn.X) + Math.Abs(p.Y - spawn.Y) + Math.Abs(p.Z - spawn.Z); });
        var seen = new HashSet<int> { start }; var queue = new Queue<int>(seen); var at = new List<(double X, double Y, double Z)>();
        while (queue.TryDequeue(out int n))
        {
            var p = find.Pos(n);
            if (at.All(q => Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) + Math.Abs(q.Z - p.Z) > 380)) at.Add(p);
            foreach (int m in walk[n]!) if (seen.Add(m)) queue.Enqueue(m);
        }
        var views = new (double X, double Y, double Z, int Turn, int Sky)[at.Count * turns];
        Vector3f To(double x, double y, double z, int t) => new((float)(x + 300 * Math.Cos(t * 2 * Math.PI / turns)), (float)(y + 300 * Math.Sin(t * 2 * Math.PI / turns)), (float)z);
        var none = new Rgba32(255, 0, 255, 255);
        Parallel.For(0, views.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            var (x, y, z) = at[k / turns]; z += 110;
            var v = new PlacesView(w, h, none);
            v.Look(faces, 1, _ => null, new((float)x, (float)y, (float)z), To(x, y, z, k % turns), 2 * Math.PI / turns);
            var all = new PlacesView(w, h, none);
            all.Look(faces, 1, _ => null, new((float)x, (float)y, (float)z), To(x, y, z, k % turns), 2 * Math.PI / turns, backs: true);
            // (Open sky over a low hill is no hole: one has something above it.)
            int sky = 0; var under = new bool[w];
            for (int i = 0; i < v.Image.Length; i++) { if (all.Image[i] != none) under[i % w] = true; if (i >= w * (h / 2 + 2) && v.Image[i] == none && under[i % w]) sky++; }
            views[k] = (x, y, z, k % turns, sky);
        });
        double all = views.Sum(v => (double)v.Sky) / ((double)views.Length * w * (h / 2 - 2));
        Console.WriteLine($"sky: {100 * all:0.000}% of what is below the horizon, seen in {views.Count(v => v.Sky > 12)} of {views.Length} views from {at.Count} points; worst {string.Join(" ", views.OrderByDescending(v => v.Sky).Take(6).Where(v => v.Sky > 0).Select(v => $"{v.X:0},{v.Y:0}/{v.Turn}:{v.Sky}"))}");
        var worst = views.Where(v => v.Sky > 6).OrderByDescending(v => v.Sky).DistinctBy(v => ((int)v.X / 500, (int)v.Y / 500, v.Turn)).Take(12).ToList();
        if (worst.Count == 0) return;
        var sheet = new PlacesView(4 * 480, (worst.Count + 3) / 4 * 360);
        for (int k = 0; k < worst.Count; k++)
        {
            var v = new PlacesView(480, 360, none); var e = worst[k];
            v.Look(faces, 1, pixels, new((float)e.X, (float)e.Y, (float)e.Z), To(e.X, e.Y, e.Z, e.Turn), 2 * Math.PI / turns);
            v.Text(4, 4, $"{e.X:0},{e.Y:0}/{e.Turn}: {e.Sky}", new Rgba32(255, 255, 0, 255), 2);
            sheet.Paste(v, k % 4 * 480, k / 4 * 360);
        }
        sheet.Save(path + "-sky.png");
    }
}
