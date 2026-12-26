using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>What Spyro sees first: how much of the picture as he arrives is one of the games' own places. A level laid out from places
/// should begin in one or with one in view, not on made land that could be any level's.</summary>
internal static class PlaceFirst
{
    /// <summary>Enough of it: a plan that shows this much is taken as it is.</summary>
    internal const double Enough = 0.35;
    /// <summary>How many sound plans are looked at for a better one.</summary>
    internal const int Looks = 4;
    /// <summary>Tests only: the first sound plan is taken, whatever it shows.</summary>
    [ThreadStatic] internal static bool RuleOff;

    /// <summary>The share of the picture that is a real place (of what is not sky), from the game's camera behind Spyro at the start.</summary>
    public static double Share(PlannedLevel level, TerrainMesher mesher)
    {
        double sx = level.Start.X, sy = level.Start.Y, fx = level.Facing.X - sx, fy = level.Facing.Y - sy, fl = Math.Sqrt(fx * fx + fy * fy); if (fl < 1) return 0;
        var made = mesher.Pieces.Select(p => (p.Corners, p.TwoSided, p.FrontReversed, Place: false));
        var real = level.Plan.Zones.Where(z => z.Place != null && mesher.Sewn.Contains(z.Id)).SelectMany(z => z.Place!.Pieces(z.Id)).Select(p => (p.Corners, p.TwoSided, p.FrontReversed, Place: true));
        return Seen([.. made, .. real], new((float)sx, (float)sy, (float)level.Plan.Height(level.StartZone, sx, sy)), fx / fl, fy / fl);
    }

    /// <summary>As <see cref="Share"/>, over faces: the camera stands 175 behind and 45 above him and its picture is as wide as the game's.</summary>
    internal static double Seen(IReadOnlyList<(Vector3f[] Corners, bool TwoSided, bool FrontReversed, bool Place)> faces, Vector3f at, double fx, double fy)
    {
        const int Wide = 24, High = 12; const double Far = 6000;
        double ex = at.X - 175 * fx, ey = at.Y - 175 * fy, ez = at.Z + 45; int place = 0, land = 0;
        // (Only what is turned to the camera, as the game draws it.)
        var shown = faces.Where(f => f.TwoSided || Front(f.Corners, f.FrontReversed, ex, ey, ez)).ToList();
        for (int j = 0; j < High; j++)
            for (int i = 0; i < Wide; i++)
            {
                double side = (i + 0.5 - Wide / 2.0) / (Wide / 2.0) * 256 / 336, up = -(j + 0.5 - High / 2.0) / (High / 2.0) * 112 / 210;
                double dx = (fx + side * fy) * Far, dy = (fy - side * fx) * Far, dz = up * Far, near = 2; bool its = false;
                foreach (var f in shown)
                    for (int t = 2; t < f.Corners.Length; t++)
                        if (At(f.Corners[0], f.Corners[t - 1], f.Corners[t], ex, ey, ez, dx, dy, dz) is { } on && on < near) { near = on; its = f.Place; }
                if (near > 1) continue; if (its) place++; else land++;
            }
        return place + land == 0 ? 0 : place / (double)(place + land);
    }

    private static bool Front(Vector3f[] c, bool reversed, double x, double y, double z)
    {
        double nx = 0, ny = 0, nz = 0;
        for (int k = 0; k < c.Length; k++) { var (a, b) = (c[k], c[(k + 1) % c.Length]); nx += (a.Y - b.Y) * (a.Z + b.Z); ny += (a.Z - b.Z) * (a.X + b.X); nz += (a.X - b.X) * (a.Y + b.Y); }
        double on = (x - c[0].X) * nx + (y - c[0].Y) * ny + (z - c[0].Z) * nz; return reversed ? on < 0 : on > 0;
    }

    private static double? At(Vector3f a, Vector3f b, Vector3f c, double x, double y, double z, double dx, double dy, double dz)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        double px = dy * vz - dz * vy, py = dz * vx - dx * vz, pz = dx * vy - dy * vx, det = ux * px + uy * py + uz * pz; if (Math.Abs(det) < 1e-6) return null;
        double tx = x - a.X, ty = y - a.Y, tz = z - a.Z, u = (tx * px + ty * py + tz * pz) / det; if (u < 0 || u > 1) return null;
        double qx = ty * uz - tz * uy, qy = tz * ux - tx * uz, qz = tx * uy - ty * ux, v = (dx * qx + dy * qy + dz * qz) / det; if (v < 0 || u + v > 1) return null;
        double t = (vx * qx + vy * qy + vz * qz) / det; return t is >= 0 and <= 1 ? t : null;
    }
}
