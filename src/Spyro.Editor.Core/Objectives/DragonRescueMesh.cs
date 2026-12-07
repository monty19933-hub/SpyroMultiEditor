using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Objectives;

internal static class DragonRescueMesh
{
    /// <summary>Use existing model edges so reducing the conversation mesh cannot join distinct surfaces,
    /// such as the two lips or a wing and the chest. Keep the surviving vertices' animated trajectories.</summary>
    internal static Spyro1Model? Reduce(Spyro1Model model, int triangleBudget, IReadOnlyList<double>? detail = null,
        IReadOnlyList<(int X, int Y, int Z)[]>? referenceFrames = null)
    {
        var animation = model.Animations[0];
        var faces = new List<Spyro1Face>();
        foreach (var face in animation.Faces)
        {
            var c = face.Corners;
            if (c.Length == 3)
                faces.Add(face);
            else
            {
                faces.Add(face with { Corners = [c[0], c[2], c[1]] });
                faces.Add(face with { Corners = [c[1], c[2], c[3]] });
            }
        }
        int count = animation.VertexCount;
        var scoredPoses = referenceFrames ?? animation.Frames;
        var error = new double[count, count];
        for (int a = 0; a < count; a++)
            for (int b = 0; b < a; b++)
            {
                double distance = scoredPoses.Average(pose =>
                {
                    var (x, y, z) = Vector(pose[a], pose[b]);
                    return (double)x * x + (double)y * y + (double)z * z;
                });
                error[a, b] = error[b, a] = distance;
            }
        var members = Enumerable.Range(0, count).Select(i => new List<int> { i }).ToArray();
        // Keep the same priorities when more compact keys fit. Check the added motion for flipped faces.
        var checkedPoses = referenceFrames != null ? animation.Frames.ToArray()
            : animation.Frames.Skip(1).Where((_, i) => i % 3 == 0).Append(animation.Frames[^1]).ToArray();

        while (faces.Count > triangleBudget)
        {
            var incident = Enumerable.Range(0, count).Select(_ => new List<int>()).ToArray();
            var neighbours = Enumerable.Range(0, count).Select(_ => new HashSet<int>()).ToArray();
            Dictionary<(int A, int B), List<int>> edges = [];
            for (int i = 0; i < faces.Count; i++)
            {
                var c = faces[i].Corners;
                for (int side = 0; side < 3; side++)
                {
                    int a = c[side].Vertex, b = c[(side + 1) % 3].Vertex;
                    incident[a].Add(i);
                    neighbours[a].Add(b);
                    neighbours[b].Add(a);
                    var key = (Math.Min(a, b), Math.Max(a, b));
                    if (!edges.TryGetValue(key, out var opposite)) edges[key] = opposite = [];
                    opposite.Add(c[(side + 2) % 3].Vertex);
                }
            }
            var boundary = new bool[count];
            foreach (var ((a, b), opposite) in edges)
                if (opposite.Count == 1) boundary[a] = boundary[b] = true;

            List<(int From, int To, double Cost)> candidates = [];
            void Consider(int from, int to)
            {
                if (boundary[from] && !boundary[to]) return;
                double cost = members[from].Sum(i => (detail?[i] ?? 1) * (error[i, to] - error[i, from]));
                candidates.Add((from, to, cost));
            }
            foreach (var ((a, b), opposite) in edges)
            {
                if (opposite.Count > 2 || (opposite.Count == 2 && boundary[a] && boundary[b])) continue;
                if (incident[a].Count == opposite.Count && incident[b].Count == opposite.Count) continue;
                if (!opposite.ToHashSet().SetEquals(neighbours[a].Intersect(neighbours[b]))) continue;
                Consider(a, b);
                Consider(b, a);
            }
            bool KeepsWinding(int from, int to)
            {
                foreach (int i in incident[from])
                {
                    var c = faces[i].Corners;
                    if (c.Any(corner => corner.Vertex == to)) continue;
                    foreach (var pose in checkedPoses)
                    {
                        var normal = Normal(pose[c[0].Vertex], pose[c[1].Vertex], pose[c[2].Vertex]);
                        var next = Normal(pose[c[0].Vertex == from ? to : c[0].Vertex],
                            pose[c[1].Vertex == from ? to : c[1].Vertex], pose[c[2].Vertex == from ? to : c[2].Vertex]);
                        if ((double)normal.X * next.X + (double)normal.Y * next.Y + (double)normal.Z * next.Z < 0)
                            return false;
                    }
                }
                return true;
            }
            var choice = candidates.OrderBy(c => c.Cost).FirstOrDefault(c => KeepsWinding(c.From, c.To), (From: -1, To: -1, Cost: 0d));
            if (choice.From < 0) return null;
            members[choice.To].AddRange(members[choice.From]);
            for (int i = faces.Count - 1; i >= 0; i--)
            {
                var face = faces[i];
                if (!face.Corners.Any(corner => corner.Vertex == choice.From)) continue;
                if (face.Corners.Any(corner => corner.Vertex == choice.To))
                    faces.RemoveAt(i);
                else
                    faces[i] = face with { Corners = face.Corners.Select(corner =>
                        corner.Vertex == choice.From ? corner with { Vertex = choice.To } : corner).ToArray() };
            }
        }

        var retained = faces.SelectMany(f => f.Corners).Select(c => c.Vertex).Distinct().Order().ToArray();
        var indexes = retained.Select((vertex, index) => (vertex, index)).ToDictionary(pair => pair.vertex, pair => pair.index);
        return model with { Animations = [animation with
        {
            Frames = animation.Frames.Select(pose => retained.Select(i => pose[i]).ToArray()).ToArray(),
            Faces = faces.Select(f => f with { Corners = f.Corners.Select(c => c with { Vertex = indexes[c.Vertex] }).ToArray() }).ToArray(),
        }] };
    }

    private static (int X, int Y, int Z) Vector((int X, int Y, int Z) a, (int X, int Y, int Z) b) =>
        (b.X - a.X, b.Y - a.Y, b.Z - a.Z);

    private static (int X, int Y, int Z) Normal((int X, int Y, int Z) a, (int X, int Y, int Z) b, (int X, int Y, int Z) c)
    {
        var (x, y, z) = Vector(a, b);
        var (u, v, w) = Vector(a, c);
        return (y * w - z * v, z * u - x * w, x * v - y * u);
    }
}
