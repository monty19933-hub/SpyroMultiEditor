using System.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.RandomLevelSmoke;

/// <summary><c>--distant &lt;out folder&gt; &lt;level.scene.json&gt;...</c> (proof, not in the gate): each saved Spyro the Dragon level compiled
/// with its distant copy made part by part on a grid (as before 2026-12-22) and together (<see cref="DistantGround"/>), its ground
/// written to &lt;name&gt;-grid.env and &lt;name&gt;-whole.env to be measured (the sky seen through it, far faces covering sky), and what each
/// costs. SPYRO_DISTANT="loose,outward,colour,shared,closed" tries other weights.</summary>
internal static class DistantLab
{
    internal static int Run(string[] args)
    {
        if (Environment.GetEnvironmentVariable("SPYRO_DISTANT") is { Length: > 0 } weights)
        {
            var w = weights.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            (DistantGround.Loose, DistantGround.Outward, DistantGround.Colour, DistantGround.Shared) = (w[0], w[1], w[2], w[3]);
            if (w.Length > 4) DistantGround.Closed = w[4];
        }
        string to = Path.GetFullPath(args[0]); Directory.CreateDirectory(to); bool grids = Environment.GetEnvironmentVariable("DISTANT_GRID") != "0";
        foreach (string path in args[1..])
        {
            var scene = SceneDocument.Read(path); string name = Path.GetFileName(path).Replace(".scene.json", "");
            var materials = scene.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct().ToList();
            foreach (bool off in grids ? new[] { true, false } : [false])
            {
                DistantGround.Off = off; var clock = Stopwatch.StartNew(); NativeAuthoredMeshRenderer.LastTogether = default;
                try
                {
                    byte[] env = NativeAuthoredMeshRenderer.Compile(scene, materials, []).Environment; File.WriteAllBytes(Path.Combine(to, $"{name}-{(off ? "grid" : "whole")}.env"), env);
                    var plan = NativeAuthoredMeshRenderer.LastDrawPlan; var all = NativeAuthoredMeshRenderer.LastTogether;
                    Console.WriteLine($"{name} {(off ? "grid " : "whole")}: {env.Length:N0} bytes, heaviest view {plan?.Worst.Whole:N0} ({plan?.Worst.Far:N0} distant), at most {plan?.FarFaceCap?.ToString() ?? "any"} faces a part, near {plan?.NearDistance}" +
                        (off ? "" : $", {all.OnGrid} parts kept their grid, faces {all.Faces:N0} of {all.GridFaces:N0}, words {all.Words:N0} of {all.GridWords:N0}") + $" ({clock.Elapsed.TotalSeconds:0.0} s)");
                }
                catch (InvalidDataException e) { Console.WriteLine($"{name} {(off ? "grid " : "whole")}: REFUSED {e.Message[..Math.Min(200, e.Message.Length)]}"); }
                finally { DistantGround.Off = false; }
            }
        }
        return 0;
    }
}
