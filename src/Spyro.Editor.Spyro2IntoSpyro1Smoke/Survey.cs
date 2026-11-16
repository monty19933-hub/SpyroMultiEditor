using System.Buffers.Binary;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Research: the Spyro the Dragon objects that can lend a behaviour, and the Spyro 2 models of each kind.</summary>
static class Survey
{
    public static void Run(string usa, string catalogRoot, string spyro2, int[] classes)
    {
        var catalog = LevelCatalog.Load(catalogRoot);
        var lib = new UniversalSourceLibrary(usa, catalog);
        foreach (var level in catalog.Levels.Where(l => l.SourceWadEntry > 0))
        {
            var (_, data, overlay) = lib.Get(level.Key);
            var sw = UniversalDispatchAnalysis.FindUpdateSwitch(overlay);
            var sc = data.Scene();
            var seen = new HashSet<int>();
            for (int i = 0; i < sc.RowCount; i++)
            {
                byte[] row = data.Row(i);
                int c = BinaryPrimitives.ReadUInt16LittleEndian(row.AsSpan(0x36));
                if (classes.Length > 0 && !classes.Contains(c)) continue;
                if (!seen.Add(c)) continue;
                bool local = data.Registrations().Any(r => r.ClassId == c);
                string model = "shared/none";
                if (local) model = Describe(data.Package(c));
                Console.WriteLine($"{level.Key,-15} row {i,3} class 0x{c:X3} reward {row[0x53]:X2} 3C={Convert.ToHexString(row.AsSpan(0x3C, 8))} handles={UniversalDispatchAnalysis.Handles(overlay, sw, c)} {model}");
            }
        }
    }

    public static string Describe(byte[] p)
    {
        int n = BinaryPrimitives.ReadInt32LittleEndian(p);
        if (n <= 0) return $"simple model {p.Length} bytes";
        List<string> anims = [];
        for (int a = 0; a < n; a++)
        {
            int h = BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(0x38 + 4 * a));
            if (h <= 0 || h + 0x24 > p.Length) { anims.Add("-"); continue; }
            anims.Add($"{BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(h))}f/s{p[h + 0xC]}/x{1 << p[h + 5]}/v{p[h + 8]}");
        }
        uint trailer = BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0x14));
        string coll = trailer == 0 ? "none" : Convert.ToHexString(p.AsSpan((int)(trailer & 0x7FFFFFFF), Math.Min(24, p.Length - (int)(trailer & 0x7FFFFFFF))));
        return $"{p.Length} bytes anims[{string.Join(" ", anims)}] sounds {Convert.ToHexString(p.AsSpan(4, 16))} coll {coll}";
    }

    public static void Spyro2(string spyro2, int[] classes)
    {
        var disc = new Spyro2Disc(spyro2);
        foreach (var level in Spyro2Levels.All)
        {
            var models = Spyro2Models.Read(disc, level);
            var entry = Spyro2Levels.ReadEntry(disc, level);
            var (start, _) = Spyro2LevelData.Subfile(entry, level.Name)[2];
            foreach (var m in models.Entries.Where(e => e.Slot > 0 && (classes.Length == 0 || classes.Contains(e.Class))))
            {
                byte[] bytes = entry.AsSpan(start + m.Offset, m.Length).ToArray();
                string text;
                if (!m.Animated)
                {
                    var parts = Spyro2StaticModels.Read(bytes);
                    text = $"static {parts.Count} parts: " + string.Join("; ", parts.Select(pt =>
                        $"{pt.Vertices.Count}v {pt.Faces.Count}f x{pt.Vertices.Min(v => v.X)}..{pt.Vertices.Max(v => v.X)} y{pt.Vertices.Min(v => v.Y)}..{pt.Vertices.Max(v => v.Y)} z{pt.Vertices.Min(v => v.Z)}..{pt.Vertices.Max(v => v.Z)} tex{pt.Faces.Count(f => f.Texture != null)} lit{pt.Faces.Count(f => f.Lit)}"));
                }
                else
                {
                    try
                    {
                        var an = models.Animations(m);
                        var f0 = an[0].Frames[0];
                        text = $"animated {an.Count} anims [{string.Join(",", an.Select(a => a.Frames.Count))}] {f0.Length}v {an[0].Faces.Count}f x{f0.Min(v => v.X)}..{f0.Max(v => v.X)} y{f0.Min(v => v.Y)}..{f0.Max(v => v.Y)} z{f0.Min(v => v.Z)}..{f0.Max(v => v.Z)} sameFaces={an.All(a => a.Faces.Count == an[0].Faces.Count)}";
                    }
                    catch (Exception e) { text = "animated (does not decode: " + e.Message + ")"; }
                }
                Console.WriteLine($"{level.Name,-18} class {m.Class,4} {Spyro2Classes.Find(m.Class).Name,-28} {m.Length,6} bytes {text}");
            }
        }
    }
}

static class SimpleDump
{
    public static void Run(string usa, string catalogRoot, int cls)
    {
        var lib = new UniversalSourceLibrary(usa, Spyro.Editor.Core.Levels.LevelCatalog.Load(catalogRoot));
        byte[] p = lib.SharedModelPackage(cls);
        Console.WriteLine($"class 0x{cls:X3}: {p.Length} bytes header {Convert.ToHexString(p.AsSpan(0, 16))}");
        int n = unchecked((sbyte)p[0]), faces = p[1];
        int vs = BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(4)), rgb = BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(8)), fs = BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(12));
        Console.WriteLine($"vertices {n} at {vs}, rgb at {rgb}, faces {faces} at {fs}");
        for (int i = 0; i < n; i++) Console.Write($"({(sbyte)p[vs + 3 * i]},{(sbyte)p[vs + 3 * i + 1]},{(sbyte)p[vs + 3 * i + 2]}) ");
        Console.WriteLine();
        Console.WriteLine("rgb " + Convert.ToHexString(p.AsSpan(rgb, fs - rgb)));
        for (int f = 0; f < faces; f++)
        {
            uint w = BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(fs + 8 * f)), c = BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(fs + 8 * f + 4));
            Console.WriteLine($"  {w:X8} {c:X8} idx {w >> 23 & 127},{w >> 16 & 127},{w >> 9 & 127},{w >> 2 & 127} flags {w & 3} n ({(sbyte)(c >> 24)},{(sbyte)(c >> 16)},{(sbyte)(c >> 8)})");
        }
    }
}
