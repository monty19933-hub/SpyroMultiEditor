using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Sunny Villa's short chicken chase. The two actors wake each other, run along two
/// linked splines and share a camera. If one is outside the other's active area, the camera
/// can stay there indefinitely. Keep their relative timing and use the game's own curve.</summary>
internal static class YearOfTheDragonVillaChase
{
    private const int Chicken = 0x1BB, Runner = 0x1A3, Nodes = 14;
    private const int BirdFirst = 9, RunnerFirst = 7, Camera = 69;

    internal static List<int[]> Fit(byte[] logic, string name, IReadOnlyList<YotdAreaObject> objects,
        Spyro2ScatterSurvey survey, IReadOnlyList<Spyro2TerrainCompiler.Face> faces, IReadOnlyList<int[]>? doors,
        IDictionary<int, (Vector3f At, int Heading)> pins, List<Vector3f> reserved)
    {
        var bird = objects.FirstOrDefault(o => o.Class == Chicken);
        var runner = objects.FirstOrDefault(o => o.Class == Runner);
        if (bird == null || runner == null) return [];
        var rows = YearOfTheDragonEverythingNew.OwnWords(logic, name, Camera + 3);
        if (!rows.TryGetValue(bird.Index, out var a) || !rows.TryGetValue(runner.Index, out var b) ||
            a[1] != runner.Index || b[1] != bird.Index || a[5] != Nodes || b[3] != Nodes || a[65] != 1)
            throw new InvalidDataException($"{name}'s chase and camera do not match the original pair.");

        static Vector3f Point(int[] words, int i) => new(words[i] / 16f, words[i + 1] / 16f, words[i + 2] / 16f);
        static float D(Vector3f p, Vector3f q) => (p.X-q.X)*(p.X-q.X) + (p.Y-q.Y)*(p.Y-q.Y);
        var floor = survey.Floor;
        var avoid = pins.Values.Select(v => v.At).ToList();
        var origin = Point(a, BirdFirst);
        // Trees have wider crowns than their collision. Test visible faces near the
        // lens and down the first stretch of the shot, including non-solid scenery.
        var bounds = faces.Select(f => (Left: f.Points.Min(p => p.X), Right: f.Points.Max(p => p.X),
            Bottom: f.Points.Min(p => p.Y), Top: f.Points.Max(p => p.Y),
            Low: f.Points.Min(p => p.Z), High: f.Points.Max(p => p.Z))).ToArray();
        bool InView(Vector3f eye, Vector3f target)
        {
            float length = Math.Max(1, MathF.Sqrt(D(eye, target)));
            for (int d = 0; d <= Math.Min(length, 448); d += 64)
            {
                float t = d / length;
                float x = eye.X + t * (target.X - eye.X), y = eye.Y + t * (target.Y - eye.Y);
                float z = eye.Z + t * (target.Z + 56 - eye.Z);
                float radius = 150 + d * 0.12f;
                foreach (var b in bounds)
                {
                    if (b.High < z - 96 || b.Low > z + 80) continue;
                    float dx = x - Math.Clamp(x, b.Left, b.Right), dy = y - Math.Clamp(y, b.Bottom, b.Top);
                    if (dx * dx + dy * dy < radius * radius) return false;
                }
            }
            return true;
        }
        // Preserve a successful original placement. If the four compass headings
        // miss a diagonal path, turn the entire scene together in 22.5 degree
        // increments, including the camera and both actors' starting headings.
        var choices = survey.Order.Where(c => survey.Walk[c] > 26 && D(floor.Point(c), survey.Start) > 900*900 &&
                survey.Openness(c) >= 3)
            .OrderBy(c => Math.Abs(survey.Depth(c) - 0.44)).ToList();
        Vector3f[] run = new Vector3f[2 * Nodes];
        // On small islands try shorter versions only after the full sweep.
        // Even the shortest keeps the runners over 110 units apart at the start.
        foreach (bool refine in new[] { false, true })
        foreach (float scale in new[] { 1f, 0.8f, 0.62f, 0.52f, 0.44f, 0.38f })
        foreach (var cell in choices)
        for (int turn = 0; turn < 256; turn += refine ? 16 : 64)
        {
            bool coarse = cell.X % 2 == 0 && cell.Y % 2 == 0 && turn % 64 == 0;
            if (!refine && (!coarse || scale < 0.62f)) continue;
            if (refine && coarse && scale >= 0.62f) continue;
            var home = floor.Point(cell);
            var (sin, cos) = MathF.SinCos((turn % 64) * (MathF.Tau / 256));
            Vector3f Move(Vector3f at, float size)
            {
                float dx = (at.X - origin.X) * size, dy = (at.Y - origin.Y) * size;
                (dx, dy) = (dx * cos - dy * sin, dx * sin + dy * cos);
                for (int i = 0; i < turn / 64; i++) (dx, dy) = (-dy, dx);
                // Check new headings at the precision the game will actually use.
                static float Snap(float f) => MathF.Round(f * 16) / 16;
                return new(refine ? Snap(home.X + dx) : home.X + dx, refine ? Snap(home.Y + dy) : home.Y + dy,
                    home.Z + at.Z - origin.Z);
            }
            bool Free(Vector3f at) => D(at, survey.Start) > 520*520 &&
                !YearOfTheDragonSubDoorways.InApproach(doors, at, 88) && avoid.All(p => D(at, p) > 175*175);
            if (!Free(home)) continue;
            var camera = Move(Point(a, Camera), 1);

            bool Lay(int offset, int[] row, int first)
            {
                var last = home;
                for (int k = 0; k < Nodes; k++)
                {
                    int i = first + k * 4;
                    var q = Move(Point(row, i), scale) with { Z = last.Z };
                    if (floor.Under(q, 36, 36) is not { } at || !survey.Reached(at) || survey.Openness(at) < 1) return false;
                    q = q with { Z = floor.Point(at).Z };
                    if (!Free(q) || !survey.ClearWalk(last, q)) return false;
                    run[offset + k] = q;
                    last = q;
                }
                return true;
            }
            if (!Lay(0, a, BirdFirst) || !Lay(Nodes, b, RunnerFirst)) continue;
            bool Shot(Vector3f eye) => !floor.WallNear(eye, 48, -180, 64) && Free(eye) && InView(eye, run[Nodes - 1]);
            bool TryView(Vector3f eye)
            {
                if (Shot(eye)) { camera = eye; return true; }
                // A low bank may block the shot even when both paths fit.
                if (!refine) return false;
                var raised = eye with { Z = eye.Z + 80 };
                if (!Shot(raised)) return false;
                camera = raised;
                return true;
            }
            // When the tracks shrink the actors stay full size. Leave headroom
            // during the first pan by pulling the camera back along its original
            // bearing. Fall back to the normal eye if the wide view is blocked.
            if (!(refine && scale < 1 && TryView(Move(Point(a, Camera), 1.75f))) && !TryView(camera)) continue;
            List<int[]> words = [];
            void Write(int actor, int word, Vector3f p)
            {
                words.Add([actor, word, (int)MathF.Round(p.X * 16)]);
                words.Add([actor, word + 1, (int)MathF.Round(p.Y * 16)]);
                words.Add([actor, word + 2, (int)MathF.Round(p.Z * 16)]);
            }
            for (int k = 0; k < Nodes; k++) Write(bird.Index, BirdFirst + k * 4, run[k]);
            for (int k = 0; k < Nodes; k++) Write(runner.Index, RunnerFirst + k * 4, run[Nodes + k]);
            Write(bird.Index, Camera, camera);
            pins[bird.Index] = (home, (bird.Heading + turn) & 255);
            pins[runner.Index] = (run[Nodes], (runner.Heading + turn) & 255);
            // Keep scenery (especially tall railings and trees) clear of the lens as well
            // as the runners. The camera looks down the track, not just at its first point.
            // The placer treats each sample as a fixed object with a 95-unit exclusion.
            void ReserveView(Vector3f p)
            {
                reserved.Add(p);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * MathF.PI / 4;
                    reserved.Add(new(p.X + 128 * MathF.Cos(angle), p.Y + 128 * MathF.Sin(angle), p.Z));
                }
            }
            foreach (var p in run) ReserveView(p);
            int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(D(camera, home)) / 96));
            for (int i = 0; i < steps; i++)
            {
                float t = (float)i / steps;
                ReserveView(new(camera.X + t * (home.X - camera.X), camera.Y + t * (home.Y - camera.Y), home.Z));
            }
            return words;
        }
        throw new InvalidDataException($"{name} needs open ground for the chicken chase. Try another seed.");
    }
}
