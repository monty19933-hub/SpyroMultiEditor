using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Generation;

/// <summary>The floors of a made level of Spyro the Dragon as <see cref="Spyro2ScatterFloor"/> reads the later games' collision, for
/// laying its objects out in pieces (<see cref="SetPieces"/>).</summary>
internal static class ScenePieces
{
    internal static Spyro2ScatterFloor Floor(SceneDocument scene)
    {
        static Spyro2ScatterFloor.Ground Ground(AuthoredSurfaceKind? kind) =>
            kind == null ? Spyro2ScatterFloor.Ground.Plain : kind == AuthoredSurfaceKind.SwimWater ? Spyro2ScatterFloor.Ground.Water : Spyro2ScatterFloor.Ground.Hazard;
        IEnumerable<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)> Triangles()
        {
            foreach (var s in scene.Surfaces)
            {
                var v = s.Vertices;
                if (v.Length < 3 || s.NoCollision) continue;
                for (int t = 1; t + 1 < v.Length; t++)
                {
                    // (A roof's or a bridge's underside is no floor: the games' own collision has none there.)
                    var (a, b, c) = s.FrontReversed ? (v[0], v[t + 1], v[t]) : (v[0], v[t], v[t + 1]);
                    float up = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X), nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y), ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
                    if (!s.TwoSided && up < 0 && up * up >= 0.5f * (nx * nx + ny * ny + up * up)) continue;
                    yield return (a, b, c, Ground(s.Kind));
                }
            }
            foreach (var f in scene.CollisionFaces ?? [])
                for (int t = 1; t + 1 < f.Vertices.Length; t++) yield return (f.Vertices[0], f.Vertices[t], f.Vertices[t + 1], Ground(f.Kind));
        }
        return new(Triangles());
    }
}
