using System.Buffers.Binary;
using System.Numerics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;
using Face = Spyro.Editor.Core.Spyro2.Spyro2ModelPictures.PictureFace;

/// <summary>Research: a model's animations as a frame sheet (one row per animation, frames evenly spaced through it, all at
/// one scale so moves and size changes show), to tell which animation is the idle, the walk, the attack, the hurt and the
/// defeat: a Spyro 2 model as its level holds it, a Spyro the Dragon donor's model, or a kind's converted package (what
/// the game is given). Rows are printed with their frame counts.</summary>
static class Sheet
{
    const int Cell = 170;

    /// <summary>A Spyro 2 animated model of a level.</summary>
    public static void Run(string spyro2, string levelName, int cls, string png, int frames)
    {
        var models = Spyro2Models.Read(new Spyro2Disc(spyro2), Spyro2Levels.Find(levelName));
        var entry = models.Find(cls) ?? throw new ArgumentException($"{levelName} has no model for class {cls}");
        var anims = models.Animations(entry);
        Draw(png, frames, models.Texel, [.. anims.Select(a => (a.Frames, (IReadOnlyList<Face>)[.. a.Faces.Select(x => new Face(x.Vertices, x.Colours, x.Texture, false, x.TwoSided))]))]);
    }

    /// <summary>A Year of the Dragon animated model of a level's main area.</summary>
    public static void Yotd(string yotd, string levelName, int cls, string png, int frames)
    {
        var disc = new Spyro.Editor.Core.Music.YearOfTheDragonDisc(yotd);
        var level = YearOfTheDragonLevels.Find(levelName);
        var area = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(disc, level));
        var entry = area.FindModel(cls) ?? throw new ArgumentException($"{levelName} has no model for class 0x{cls:X3}");
        var anims = YotdIntoSpyro1.Animations(area, YearOfTheDragonModelPictures.ShiftTable(disc), entry.Offset);
        Draw(png, frames, (t, u, v) => Spyro2ModelPictures.Texel(area.Vram, t, u, v),
            [.. anims.Select(a => (a.Frames, (IReadOnlyList<Face>)[.. a.Faces.Select(x => new Face(x.Vertices, x.Colours, x.Texture, false, x.TwoSided))]))]);
    }

    /// <summary>A Spyro the Dragon package: a kind's converted one (<paramref name="what"/> = kind id) or a level's model of a
    /// class (<paramref name="what"/> = level key, <paramref name="cls"/> hex).</summary>
    public static void Spyro1(string usa, string catalogRoot, string spyro2, string what, string cls, string png, int frames)
    {
        var lib = new UniversalSourceLibrary(usa, LevelCatalog.Load(catalogRoot));
        Spyro2IntoSpyro1.Attach(lib, new Spyro2Disc(spyro2));
        byte[] package, vram;
        if (Spyro2IntoSpyro1.Find(what) is { } kind)
        {
            var data = lib.Get(kind.SourceKey).Data;
            package = data.Package(cls == "-" ? kind.DonorClass : Convert.ToInt32(cls, 16)); vram = data.Vram().ToArray();
        }
        else
        {
            var data = lib.Get(what).Data; int c = Convert.ToInt32(cls, 16);
            package = data.Registrations().Any(r => r.ClassId == c) ? data.Package(c) : lib.SharedModelPackage(c); vram = data.Vram().ToArray();
        }
        var model = Spyro1Models.Read(package);
        List<(IReadOnlyList<(int X, int Y, int Z)[]>, IReadOnlyList<Face>)> anims = [];
        foreach (var a in model.Animations)
        {
            List<Face> faces = [];
            foreach (var f in a.Faces)
            {
                var corners = f.Corners.Length == 4 ? new[] { f.Corners[0], f.Corners[1], f.Corners[3], f.Corners[2] } : f.Corners;
                YotdTexture? texture = null;
                if (f.Textured)
                {
                    int depth = (f.Page >> 7) & 3;
                    texture = new YotdTexture((f.Page & 0x7F) | ((depth & 1) << 7), depth >> 1, (f.Clut & 0x3F) * 16, (f.Clut >> 6) & 0x1FF,
                        [.. corners.Select(c => ((int)c.U, (int)c.V))]);
                }
                faces.Add(new([.. corners.Select(c => c.Vertex)], [.. corners.Select(c => (c.R, c.G, c.B))], texture, false, true));
            }
            anims.Add((a.Frames, faces));
            Console.Write($"speed {a.Speed}{(a.Problem != null ? " (" + a.Problem + ")" : "")}; ");
        }
        Console.WriteLine();
        Draw(png, frames, (t, u, v) => Spyro2ModelPictures.Texel(vram, t, u, v), anims);
    }

    static void Draw(string png, int cols, Func<YotdTexture, int, int, ushort> texel, IReadOnlyList<(IReadOnlyList<(int X, int Y, int Z)[]> Frames, IReadOnlyList<Face> Faces)> anims)
    {
        // Editor axes (x forward, y left, z up) as the icons use.
        static Vector3 P((int X, int Y, int Z) v) => new(v.X, -v.Y, -v.Z);
        // One scale per row (its animation's own reach), so a small move still shows.
        static Vector3[] Box(IEnumerable<Vector3> all)
        {
            var p = all.ToArray();
            var lo = new Vector3(p.Min(v => v.X), p.Min(v => v.Y), p.Min(v => v.Z));
            var hi = new Vector3(p.Max(v => v.X), p.Max(v => v.Y), p.Max(v => v.Z));
            return [.. Enumerable.Range(0, 8).Select(k => new Vector3((k & 1) != 0 ? hi.X : lo.X, (k & 2) != 0 ? hi.Y : lo.Y, (k & 4) != 0 ? hi.Z : lo.Z))];
        }
        int rows = anims.Count;
        var sheet = new Rgba32[cols * Cell * rows * Cell];
        for (int i = 0; i < sheet.Length; i++) sheet[i] = new(30, 30, 40, 255);
        for (int a = 0; a < rows; a++)
        {
            var (frames, faces0) = anims[a];
            if (frames.Count == 0) continue;
            var box = Box(frames.SelectMany(f => f).Select(P));
            Console.WriteLine($"row {a}: {frames.Count} frames, {(frames.Count > 0 ? frames[0].Length : 0)} vertices");
            for (int c = 0; c < cols && frames.Count > 0; c++)
            {
                int f = frames.Count == 1 ? 0 : (int)Math.Round(c * (frames.Count - 1) / (double)Math.Max(1, cols - 1));
                var points = frames[f].Select(P).Concat(box).ToArray();
                int n = frames[f].Length;
                var faces = faces0.Where(x => x.Corners.All(k => k < n)).ToList();
                // Degenerate faces on the bounding box of every frame: drawn as nothing, they fix the picture's scale.
                for (int k = 0; k < 8; k += 2) faces.Add(new([n + k, n + k, n + k + 1], [(0, 0, 0), (0, 0, 0), (0, 0, 0)], null, false, true));
                faces.Add(new([n, n, n + 7], [(0, 0, 0), (0, 0, 0), (0, 0, 0)], null, false, true));
                var pic = Spyro2ModelPictures.Draw(texel, points, faces, null, Cell);
                if (pic == null) continue;
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        var p = pic[y * Cell + x];
                        if (p.A == 0) continue;
                        int at = (a * Cell + y) * cols * Cell + c * Cell + x;
                        var b = sheet[at];
                        sheet[at] = new((byte)((p.R * p.A + b.R * (255 - p.A)) / 255), (byte)((p.G * p.A + b.G * (255 - p.A)) / 255), (byte)((p.B * p.A + b.B * (255 - p.A)) / 255), 255);
                    }
            }
        }
        TerrainTexturePngWriter.WriteRgbaAsync(png, cols * Cell, rows * Cell, sheet).GetAwaiter().GetResult();
        Console.WriteLine($"wrote {png}");
    }
}
