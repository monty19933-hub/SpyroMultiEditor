using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>--icon-faces SPYRO2.bin level [class hex]: research for the editor's object pictures. Per model of the level:
/// animated or static, animations and frames, the animation bytes its objects are placed with, and its faces by kind
/// (textured or plain, the texture page's blend mode bits 5-6 and flags, static modes, two-sided).</summary>
internal static class IconFaces
{
    public static int Run(string discPath, int levelIndex, int? only)
    {
        var disc = new Spyro2Disc(discPath);
        var level = Spyro2Levels.All[levelIndex];
        var models = Spyro2Models.Read(disc, level);
        var data = Spyro2LevelData.Read(disc, level);
        foreach (var cls in data.Objects.Select(o => o.Class).Distinct().Order())
        {
            if (only is { } c && c != cls) continue;
            var placed = data.Objects.Where(o => o.Class == cls).ToList();
            string bytes = string.Join(",", placed.Select(o => o.Record[0x3C]).Distinct().Order());
            string name = Spyro2Classes.Find(cls).Name;
            if (models.Find(cls) is not { } entry) { Console.WriteLine($"{cls:X3} {name}: no model (x{placed.Count}, anim bytes {bytes})"); continue; }
            if (entry.Animated)
            {
                var anims = models.Animations(entry);
                var faces = anims.Count > 0 ? anims[0].Faces : [];
                Console.WriteLine($"{cls:X3} {name}: animated, {anims.Count} anims (frames {string.Join(",", anims.Select(a => a.Frames.Count))}), x{placed.Count}, anim bytes {bytes}");
                Console.WriteLine("     faces " + Summ(faces.Select(f => (f.Texture, (int?)null, f.TwoSided, f.Colours))));
            }
            else
            {
                var parts = Spyro2StaticModels.Read(models.ModelBytes(entry));
                Console.WriteLine($"{cls:X3} {name}: static, {parts.Count} parts, x{placed.Count}, anim bytes {bytes}");
                for (int p = 0; p < parts.Count; p++)
                    Console.WriteLine($"     part {p}: {parts[p].Vertices.Count} vertices, faces " + Summ(parts[p].Faces.Select(f => (f.Texture, (int?)f.Mode, false, f.Colours))));
            }
        }
        return 0;
    }

    private static string Summ(IEnumerable<(Spyro.Editor.Core.YearOfTheDragon.YotdTexture? T, int? Mode, bool Two, (byte R, byte G, byte B)[] C)> faces)
    {
        var list = faces.ToList();
        var groups = list.GroupBy(f => f.T == null ? "plain" : $"tex page {f.T.Page:X2} abr {(f.T.Page >> 5) & 3} flags {f.T.Flags:X2} depth {f.T.Depth}" + (f.Mode is { } m ? $" mode {m}" : ""))
            .Select(g => $"{g.Count()} {g.Key}" + (g.Key == "plain" && list.First().Mode is { } ? $" modes {string.Join("/", g.Select(f => f.Mode).Distinct())}" : ""));
        return $"{list.Count}: " + string.Join("; ", groups) + $"; two-sided {list.Count(f => f.Two)}; colours avg {(list.Count == 0 ? 0 : list.Average(f => f.C.Average(c => (c.R + c.G + c.B) / 3.0))):0}";
    }
}
