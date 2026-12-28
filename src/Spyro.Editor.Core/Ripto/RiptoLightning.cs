using System.Numerics;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Ripto;

/// <summary>What his scepter shoots and the sound of a shot: all made
/// here, in plain colours. Nothing of it is on a disc.</summary>
internal static class RiptoLightning
{
    private static readonly (byte, byte, byte) White = (255, 238, 226), Hot = (255, 104, 72), Red = (238, 22, 26), Deep = (150, 0, 22);

    /// <summary>Collects faces and gives every place one number.</summary>
    private sealed class Shape
    {
        public readonly List<Vector3> Points = []; public readonly List<YotdFace> Faces = [];
        public void Face(bool two, params (Vector3 P, (byte, byte, byte) C)[] corners)
        {
            int[] at = [.. corners.Select(c => { int k = Points.IndexOf(c.P); if (k < 0) { k = Points.Count; Points.Add(c.P); } return k; })];
            Faces.Add(new(at, [.. corners.Select(c => c.C)], two, null));
        }
        public (Vector3[], YotdFace[]) Made => ([.. Points], [.. Faces]);
    }
    private static Vector3 Whole(double x, double y, double z) => new((float)Math.Round(x), (float)Math.Round(y), (float)Math.Round(z));

    /// <summary>A red bolt of lightning: a jagged stem of three sides, white hot along one edge, two forks off it and a burst of
    /// sparks at its head (the player sees it from behind). In flight it rolls, so it never looks the same twice.</summary>
    public static (Vector3[] Shape, YotdFace[] Faces) Bolt { get; } = MadeBolt();
    private static (Vector3[], YotdFace[]) MadeBolt()
    {
        var s = new Shape();
        (double X, double Y, double Z, double Thick)[] way = [(-1000, 0, 0, 0), (-760, 150, -110, 44), (-520, -155, 70, 60), (-260, 140, 150, 72), (0, -145, -110, 78), (240, 105, 50, 66), (440, 0, 0, 0)];
        Vector3 At(int joint, int side)
        {
            var w = way[joint]; double a = Math.Tau * side / 3 + 0.35 * joint;
            return Whole(w.X, w.Y + w.Thick * Math.Sin(a), w.Z - w.Thick * Math.Cos(a));
        }
        (byte, byte, byte)[] edge = [White, Hot, Red];
        for (int j = 0; j + 1 < way.Length; j++)
            for (int k = 0; k < 3; k++)
            {
                int n = (k + 1) % 3; var (a, b, c, d) = (At(j, k), At(j, n), At(j + 1, n), At(j + 1, k));
                if (a == b) s.Face(true, (a, Deep), (c, edge[n]), (d, edge[k])); else if (c == d) s.Face(true, (a, edge[k]), (b, edge[n]), (c, White));
                else s.Face(true, (a, edge[k]), (b, edge[n]), (c, edge[n]), (d, edge[k]));
            }
        // The forks: thin and bent, off the outside of a bend.
        foreach (var (joint, y, z) in new[] { (2, -1.0, 0.5), (3, 0.5, 1.0) })
        {
            var w = way[joint]; Vector3 from = At(joint, 0), under = At(joint, 1), knee = Whole(w.X + 90, w.Y + 200 * y, w.Z + 200 * z), tip = Whole(w.X - 90, w.Y + 390 * y, w.Z + 330 * z);
            s.Face(true, (from, White), (under, Hot), (knee, Red)); s.Face(true, (from, Hot), (knee, Hot), (tip, Deep));
        }
        // The sparks at its head: a star across the way it flies.
        var heart = Whole(330, 0, 0);
        for (int k = 0; k < 5; k++)
        {
            double a = Math.Tau * k / 5, far = k % 2 == 0 ? 330 : 235;
            Vector3 Round(double turn, double r, double x) => Whole(x, r * Math.Sin(a + turn), -r * Math.Cos(a + turn));
            s.Face(true, (heart, White), (Round(-0.34, 95, 280), Hot), (Round(0, far, 170), Red)); s.Face(true, (heart, White), (Round(0.34, 95, 280), Hot), (Round(0, far, 170), Red));
        }
        return s.Made;
    }

    /// <summary>A crack of lightning: it snaps, hisses in shorter and shorter sparks and leaves a buzz behind.</summary>
    public static short[] Crack(int rate, int room)
    {
        int lead = (int)(HunterSound.Drawn * rate) / 28 * 28, n = Math.Min(room / 28 * 28 - lead, (int)(HunterSound.Seconds * rate) / 28 * 28);
        if (n < 28) return new short[Math.Max(28, room / 28 * 28)];
        double[] wave = new double[n];
        uint seed = 0x52495054;
        double Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed / 2147483648.0 - 1; }
        double level = 0, low = 0, turn = 0; int next = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)rate, u = i / (double)n;
            // Sparks: each a burst of noise that dies at once, further apart towards the end.
            if (i == next) { level = 1 - 0.45 * Math.Abs(Noise()); next = i + (int)(rate * (0.004 + 0.030 * u * Math.Abs(Noise()) + 0.012 * u)); }
            level *= Math.Exp(-1 / (rate * 0.0065));
            double noise = Noise(); low += 0.5 * (noise - low);
            // The buzz: a rough low tone that sinks.
            turn += (190 - 95 * u) / rate; double buzz = 2 * (turn - Math.Floor(turn)) - 1;
            wave[i] = (0.95 * (noise - 0.6 * low) * level + 0.42 * buzz * (0.35 + 0.65 * level)) * Math.Pow(1 - u, 1.4) + 1.1 * low * Math.Exp(-t / 0.010);
        }
        double most = Math.Max(1e-6, wave.Max(Math.Abs));
        return [.. new short[lead], .. wave.Select((v, i) => (short)Math.Round(v / most * 25000 * Math.Min(1, (n - 1 - i) / (rate * 0.012))))];
    }
}
