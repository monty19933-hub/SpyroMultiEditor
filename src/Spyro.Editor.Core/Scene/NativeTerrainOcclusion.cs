using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Scene;

/// <summary>
/// Source-exact environment sector lists plus the collision-triangle byte that
/// Spyro 1 uses to choose the current environment occlusion group.
/// </summary>
public sealed class NativeTerrainOcclusionData
{
    public NativeTerrainOcclusionData(
        IReadOnlyList<IReadOnlyList<int>> environmentGroups,
        IReadOnlyList<NativeTerrainOcclusionTriangle> collisionTriangles)
    {
        EnvironmentGroups = environmentGroups
            .Select(group => (IReadOnlyList<int>)group.ToArray())
            .ToArray();
        CollisionTriangles = collisionTriangles.ToArray();
    }

    public IReadOnlyList<IReadOnlyList<int>> EnvironmentGroups { get; }
    public IReadOnlyList<NativeTerrainOcclusionTriangle> CollisionTriangles { get; }

    public bool TryResolveGroup(
        double x,
        double y,
        double z,
        out int groupIndex,
        out int triangleIndex,
        out double floorZ)
    {
        groupIndex = -1;
        triangleIndex = -1;
        floorZ = double.NegativeInfinity;

        // Retail chooses the highest collision triangle strictly below the
        // camera and copies that triangle's one-byte occlusion assignment.
        // Iterating in source-table order also preserves the retail tie rule:
        // the first triangle at an already-selected height wins.
        foreach (NativeTerrainOcclusionTriangle triangle in CollisionTriangles)
        {
            if (!triangle.TryInterpolateZ(x, y, out double candidateZ) ||
                candidateZ <= 0 ||
                candidateZ >= z ||
                candidateZ <= floorZ)
            {
                continue;
            }

            floorZ = candidateZ;
            triangleIndex = triangle.Index;
            groupIndex = triangle.GroupIndex < EnvironmentGroups.Count
                ? triangle.GroupIndex
                : -1;
        }

        return triangleIndex >= 0;
    }

    /// <summary>True when the straight line between two points passes through any collision triangle (a wall, a ledge or
    /// a rise in the floor between them).</summary>
    public bool SegmentCrossesCollision(double x0, double y0, double z0, double x1, double y1, double z1)
    {
        double dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
        foreach (NativeTerrainOcclusionTriangle t in CollisionTriangles)
        {
            double e1x = t.P2.X - t.P1.X, e1y = t.P2.Y - t.P1.Y, e1z = t.P2.Z - t.P1.Z;
            double e2x = t.P3.X - t.P1.X, e2y = t.P3.Y - t.P1.Y, e2z = t.P3.Z - t.P1.Z;
            double px = (dy * e2z) - (dz * e2y), py = (dz * e2x) - (dx * e2z), pz = (dx * e2y) - (dy * e2x);
            double det = (e1x * px) + (e1y * py) + (e1z * pz);
            if (Math.Abs(det) < 0.000001)
                continue;
            double sx = x0 - t.P1.X, sy = y0 - t.P1.Y, sz = z0 - t.P1.Z;
            double u = ((sx * px) + (sy * py) + (sz * pz)) / det;
            if (u < 0 || u > 1)
                continue;
            double qx = (sy * e1z) - (sz * e1y), qy = (sz * e1x) - (sx * e1z), qz = (sx * e1y) - (sy * e1x);
            double v = ((dx * qx) + (dy * qy) + (dz * qz)) / det;
            if (v < 0 || u + v > 1)
                continue;
            double along = ((e2x * qx) + (e2y * qy) + (e2z * qz)) / det;
            if (along > 0 && along < 1)
                return true;
        }

        return false;
    }

    public IReadOnlySet<int>? VisibleSectorsForGroup(int groupIndex)
    {
        if (groupIndex < 0 || groupIndex >= EnvironmentGroups.Count)
            return null;

        return EnvironmentGroups[groupIndex].ToHashSet();
    }
}

public sealed record NativeTerrainOcclusionTriangle(
    int Index,
    int GroupIndex,
    SpyroCollisionPoint P1,
    SpyroCollisionPoint P2,
    SpyroCollisionPoint P3)
{
    public static NativeTerrainOcclusionTriangle FromWords(
        int index,
        uint xWord,
        uint yWord,
        uint zWord,
        int groupIndex)
    {
        int p1X = (int)(xWord & 0x3FFF);
        int p1Y = (int)(yWord & 0x3FFF);
        int p1Z = (int)(zWord & 0x3FFF);
        return new NativeTerrainOcclusionTriangle(
            index,
            groupIndex & 0xFF,
            new SpyroCollisionPoint(p1X, p1Y, p1Z),
            new SpyroCollisionPoint(
                p1X + SignedBits((int)((xWord >> 14) & 0x1FF), 9),
                p1Y + SignedBits((int)((yWord >> 14) & 0x1FF), 9),
                p1Z + (int)((zWord >> 16) & 0xFF)),
            new SpyroCollisionPoint(
                p1X + SignedBits((int)((xWord >> 23) & 0x1FF), 9),
                p1Y + SignedBits((int)((yWord >> 23) & 0x1FF), 9),
                p1Z + (int)((zWord >> 24) & 0xFF)));
    }

    public bool TryInterpolateZ(double x, double y, out double z)
    {
        double denominator = ((P2.Y - P3.Y) * (double)(P1.X - P3.X)) +
            ((P3.X - P2.X) * (double)(P1.Y - P3.Y));
        if (Math.Abs(denominator) < 0.000001)
        {
            z = 0;
            return false;
        }

        double a = (((P2.Y - P3.Y) * (x - P3.X)) +
            ((P3.X - P2.X) * (y - P3.Y))) / denominator;
        double b = (((P3.Y - P1.Y) * (x - P3.X)) +
            ((P1.X - P3.X) * (y - P3.Y))) / denominator;
        double c = 1.0 - a - b;
        const double edgeTolerance = 0.000001;
        if (a < -edgeTolerance || b < -edgeTolerance || c < -edgeTolerance)
        {
            z = 0;
            return false;
        }

        z = (a * P1.Z) + (b * P2.Z) + (c * P3.Z);
        return true;
    }

    private static int SignedBits(int value, int bits)
    {
        int sign = 1 << (bits - 1);
        int modulus = 1 << bits;
        return (value & sign) != 0 ? value - modulus : value;
    }
}
