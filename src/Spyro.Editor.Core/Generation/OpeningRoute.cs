using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The room centre is sometimes behind a pond, the lip of a stair or
/// a steep bank. Keep the intended exit in view, but aim down a clear approach.
/// Use the welded floor, after portal arrival checks and before trees are placed.</summary>
internal static class OpeningRoute
{
    internal readonly record struct Result(int Original, int Heading, int Before, int After, int BackBefore, int BackAfter);

    internal static Result Aim(PlannedLevel level, TerrainMesher mesh)
    {
        var (sx, sy) = level.Start;
        int original = (int)Math.Round(Math.Atan2(level.Facing.Y - sy, level.Facing.X - sx) / Math.Tau * 256) & 255;
        if (!LevelFeel.On || level.FacingAt != null) return new(original, original, 0, 0, 0, 0);
        var origin = new Vector3f((float)Math.Round(sx), (float)Math.Round(sy),
            (float)Math.Round(level.Plan.Height(level.StartZone, sx, sy)));
        var floors = mesh.Floors.Where(f => f.Layer >= 0 && f.Piece.Collides &&
            (f.Piece.Kind == null || f.Piece.Kind == AuthoredSurfaceKind.Supercharge) &&
            !SpyroPlanner.IsBuilt(level.Plan.Zones[f.Layer].Kind)).Select(f => f.Piece.Corners);
        var result = Choose(origin, original, floors);
        if (result.Heading != original)
        {
            double angle = result.Heading * Math.Tau / 256;
            level.Facing = (sx + 800 * Math.Cos(angle), sy + 800 * Math.Sin(angle));
        }
        return result;
    }

    internal static Result Choose(Vector3f origin, int original, IEnumerable<Vector3f[]> floors)
    {
        const int step = 24, forward = 600, behind = 336;
        var triangles = new List<Floor>();
        foreach (var face in floors)
        {
            if (face.Length < 3 || face.All(v => v.X < origin.X - 650) || face.All(v => v.X > origin.X + 650) ||
                face.All(v => v.Y < origin.Y - 650) || face.All(v => v.Y > origin.Y + 650)) continue;
            for (int i = 2; i < face.Length; i++)
            {
                var triangle = new Floor(face[0], face[i - 1], face[i]);
                if (triangle.Walkable) triangles.Add(triangle);
            }
        }

        int Clear(int heading, int reach)
        {
            double angle = heading * Math.Tau / 256;
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            float z = origin.Z;
            for (int d = step; d <= reach; d += step)
            {
                float x = origin.X + dx * d, y = origin.Y + dy * d;
                if (!FloorAt(x, y, z, out z) ||
                    !FloorAt(x - dy * SpyroMoves.Radius, y + dx * SpyroMoves.Radius, z, out _) ||
                    !FloorAt(x + dy * SpyroMoves.Radius, y - dx * SpyroMoves.Radius, z, out _)) return d - step;
            }
            return reach;
        }

        bool FloorAt(float x, float y, float z, out float height)
        {
            foreach (var t in triangles)
                if (t.TryHeight(x, y, out height) && Math.Abs(height - z) <= 12) return true;
            height = 0;
            return false;
        }

        int start = Clear(original, forward), rear = Clear(original + 128, behind);
        var best = new Result(original, original, start, start, rear, rear);
        if (start >= 528 || start == 0) return best;
        int bestScore = start + 48;
        // Limit the correction to 31 degrees. Don't turn away from the route
        // for a longer dead end, or trade space behind the camera for a run-up.
        for (int turn = 2; turn <= 22; turn += 2)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int heading = (original + sign * turn) & 255;
                int lane = Clear(heading, forward), score = lane - 5 * turn;
                if (score <= bestScore) continue;
                int rearLane = Clear(heading + 128, behind);
                if (rearLane < rear) continue;
                bestScore = score;
                best = new(original, heading, start, lane, rear, rearLane);
            }
        return best;
    }

    private readonly struct Floor(Vector3f a, Vector3f b, Vector3f c)
    {
        private static readonly float Slope = MathF.Tan(SpyroMoves.MaxWalkSlopeDegrees * MathF.PI / 180);
        private readonly float x0 = Math.Min(a.X, Math.Min(b.X, c.X)), x1 = Math.Max(a.X, Math.Max(b.X, c.X));
        private readonly float y0 = Math.Min(a.Y, Math.Min(b.Y, c.Y)), y1 = Math.Max(a.Y, Math.Max(b.Y, c.Y));
        private readonly float det = (b.X-a.X)*(c.Y-a.Y) - (b.Y-a.Y)*(c.X-a.X);
        public bool Walkable
        {
            get
            {
                float nx = (b.Y-a.Y)*(c.Z-a.Z) - (b.Z-a.Z)*(c.Y-a.Y);
                float ny = (b.Z-a.Z)*(c.X-a.X) - (b.X-a.X)*(c.Z-a.Z);
                return det > 0 && nx * nx + ny * ny <= det * det * Slope * Slope;
            }
        }
        public bool TryHeight(float x, float y, out float z)
        {
            z = 0;
            if (x < x0 || x > x1 || y < y0 || y > y1) return false;
            float u = ((x-a.X)*(c.Y-a.Y) - (y-a.Y)*(c.X-a.X)) / det;
            float v = ((y-a.Y)*(b.X-a.X) - (x-a.X)*(b.Y-a.Y)) / det;
            if (u < -0.0001f || v < -0.0001f || u + v > 1.0001f) return false;
            z = a.Z + u*(b.Z-a.Z) + v*(c.Z-a.Z);
            return true;
        }
    }
}
