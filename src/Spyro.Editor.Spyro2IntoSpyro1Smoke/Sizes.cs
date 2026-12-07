using System.Buffers.Binary;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Research: every kind's height and width (world units) as Spyro 2 draws it (its stored coordinates x
/// <see cref="Spyro2IntoSpyro1.Spyro2DrawScale"/> for a static model), as the converted Spyro the Dragon package holds it, and the donor's own
/// model, so a size mistake shows as a ratio.</summary>
static class Sizes
{
    public static void Run(string usa, string catalogRoot, string spyro2)
    {
        var lib = new UniversalSourceLibrary(usa, LevelCatalog.Load(catalogRoot));
        var disc = new Spyro2Disc(spyro2);
        Spyro2IntoSpyro1.Attach(lib, disc);
        var spyro = Spyro2SpyroModel.Read(disc, Spyro2SpyroModel.SwimmingLevel);
        var (spyroH, spyroW) = Measure(spyro.Frames(Spyro2SpyroModel.Idle)[0]);
        Console.WriteLine($"Spyro 2's Spyro, idle: stored {spyroH}/{spyroW}, drawn at {Spyro2SpyroModel.Size} {spyroH * Spyro2SpyroModel.Size:0}/{spyroW * Spyro2SpyroModel.Size:0}");
        Console.WriteLine($"{"kind",-12} {"spyro2 stored h/w",18} {"spyro2 drawn h/w",17} {"converted h/w",14} {"ratio",6} {"donor h/w",10}");
        foreach (var kind in Spyro2IntoSpyro1.Kinds)
        {
            var level = Spyro2Levels.Find(kind.Spyro2Level);
            var models = Spyro2Models.Read(disc, level);
            var entry = models.Find(kind.Spyro2Class)!;
            IEnumerable<(int X, int Y, int Z)> stored;
            if (entry.Animated) stored = models.Animations(entry)[kind.Animations.Count > 0 ? kind.Animations[0] : 0].Frames[0];
            else stored = Spyro2StaticModels.Read(models.ModelBytes(entry))[kind.Part].Vertices;
            var (sh, sw) = Measure(stored);
            var data = lib.Get(kind.SourceKey).Data;
            var (ch, cw) = Measure(Spyro1Models.Read(data.Package(kind.DonorClass)).Animations[0].Frames[0]);
            var (_, donorData, _) = lib.Get(kind.DonorLevel);
            bool local = donorData.Registrations().Any(r => r.ClassId == kind.DonorClass);
            byte[] donorPackage = local ? donorData.Package(kind.DonorClass) : lib.SharedModelPackage(kind.DonorClass);
            var (dh, dw) = Measure(Spyro1Models.Read(donorPackage).Animations[0].Frames[0]);
            // Spyro 2 draws a static model at twice its stored coordinates, an animated one at its decoded size (the
            // decoder applies the animation's own scale shift, as the game does through the translation).
            double k = entry.Animated ? 1 : Spyro2IntoSpyro1.Spyro2DrawScale, drawn = sh * k;
            Console.WriteLine($"{kind.Id,-12} {sh,8}/{sw,-9} {drawn,8:0}/{sw * k,-8:0} {ch,6}/{cw,-7} {ch / drawn,6:0.00} {dh,5}/{dw} {(entry.Animated ? "animated, shifts " + string.Join(",", models.Animations(entry).Select(a => a.Shift)) : "static")}  x Spyro 2's Spyro {drawn / spyroH / Spyro2SpyroModel.Size:0.00}");
        }
    }

    /// <summary>Height (lowest to highest point, z down) and width (the larger of x and y across).</summary>
    public static (int Height, int Width) Measure(IEnumerable<(int X, int Y, int Z)> points)
    {
        var p = points.ToArray();
        return (p.Max(v => v.Z) - p.Min(v => v.Z), Math.Max(p.Max(v => v.X) - p.Min(v => v.X), p.Max(v => v.Y) - p.Min(v => v.Y)));
    }
}
