using Spyro.Editor.Core.Spyro2;

internal static partial class PlacesLab
{
    /// <summary><c>--places-facing &lt;spyro2 disc&gt;</c>: how the original levels store their solid triangles: which way each faces (the solid side is
    /// the one it is clockwise from), by its slope. A wall that leans over the room it closes can only face the room if it faces down a little.</summary>
    public static int Facing(string bin)
    {
        var disc = new Spyro2Disc(bin); int[] all = new int[6]; string[] names = ["floor", "wall leaning back", "upright", "wall leaning over", "ceiling", "flat sliver"];
        foreach (var level in Spyro2Levels.Read(disc))
        {
            byte[] entry = Spyro2Levels.ReadEntry(disc, level); var subs = Spyro2LevelData.Subfile(entry, level.Name);
            var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name); int[] n = new int[6];
            for (int i = 0; i < file.Collision.Count; i++)
            {
                var (a, b, c, _) = file.Collision.Triangle(i); double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, l = Math.Sqrt(nx * nx + ny * ny + nz * nz), up = l == 0 ? 9 : -nz / l;
                n[up == 9 ? 5 : up > 0.5 ? 0 : up > 0.02 ? 1 : up >= -0.02 ? 2 : up >= -0.5 ? 3 : 4]++;
            }
            for (int k = 0; k < 6; k++) all[k] += n[k];
            Console.WriteLine($"FACING {level.Name}: {string.Join(", ", n.Select((c, k) => $"{c} {names[k]}"))}");
        }
        Console.WriteLine($"FACING all: {string.Join(", ", all.Select((c, k) => $"{c} {names[k]}"))}");
        return 0;
    }
}
