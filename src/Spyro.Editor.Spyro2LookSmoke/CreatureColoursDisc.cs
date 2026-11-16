using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>This level's colours on the real game: every level's kinds listed, Glimmer's enemy, animal, basket and
/// gemcutter recoloured, and only their colours (and empty texture memory) changed.</summary>
internal static class CreatureColoursDisc
{
    private static int s_checks, s_failed;
    private static void Check(bool ok, string what) { s_checks++; if (!ok) { s_failed++; Console.WriteLine("FAIL " + what); } }

    public static int Run(string image)
    {
        var disc = new Spyro2Disc(image);
        int levels = 0, kinds = 0;
        foreach (var level in Spyro2Levels.All)
        {
            var list = Spyro2CreatureColours.Kinds(level, Spyro2Levels.ReadEntry(disc, level));
            levels += list.Count > 0 ? 1 : 0; kinds += list.Count;
            Check(list.All(k => k.Category != Spyro2ClassCategory.Gem && k.Class != Spyro2CreatureColours.Sparx), $"{level.Name}: no gems or Sparx offered");
        }
        Console.WriteLine($"{kinds} kinds can take a colour in {levels} of {Spyro2Levels.Count} levels");
        Check(levels >= 25, "most levels have kinds to colour");

        var glimmer = Spyro2Levels.All[1];
        byte[] entry = Spyro2Levels.ReadEntry(disc, glimmer);
        var shown = Spyro2CreatureColours.Kinds(glimmer, entry);
        foreach (var k in shown) Console.WriteLine($"  Glimmer 0x{k.Class:X3} {k.Name} ({k.Category}) {Spyro2SpyroColours.Format(k.Colour)} weight {k.Weight:0}");
        Dictionary<int, ColorRgba> colours = [];
        void Want(int cls, ColorRgba c) { if (shown.Any(k => k.Class == cls)) colours[cls] = c; else Check(false, $"Glimmer offers 0x{cls:X3}"); }
        Want(0x22B, new(40, 200, 60));    // club-wielding brute: green
        Want(0x0BD, new(40, 90, 230));    // ladybird: blue
        Want(0x22A, new(160, 60, 210));   // gemcutter: purple
        var basket = shown.FirstOrDefault(k => k.Category == Spyro2ClassCategory.Container);
        if (basket != null) colours[basket.Class] = new(230, 230, 40); else Check(false, "Glimmer offers a container");
        var placed = Spyro2LevelData.Parse(glimmer, entry).Objects;
        foreach (var cls in colours.Keys)
            foreach (var o in placed.Where(o => o.Class == cls).Take(3)) Console.WriteLine($"  object {o.Index} 0x{cls:X3} at {o.Position.X:0},{o.Position.Y:0},{o.Position.Z:0}");
        byte[] after = Spyro2CreatureColours.Apply(entry, glimmer.Name, colours);
        Check(after.Length == entry.Length, "the entry keeps its size");
        var models = Spyro2CreatureColours.Models(entry);
        int vram = Spyro2LevelData.Subfile(entry, glimmer.Name)[0].Offset;
        foreach (var m in models.Where(m => !colours.ContainsKey(m.Class)))
            Check(after.AsSpan(m.Offset, m.Length).SequenceEqual(entry.AsSpan(m.Offset, m.Length)), $"model of 0x{m.Class:X3} unchanged");
        // Texture memory: every changed halfword was empty before (the copies), nothing the level drew changed.
        int changed = 0, wasEmpty = 0;
        for (int i = 0; i < Spyro2LevelData.VramBytes; i += 2)
        {
            if (after[vram + i] == entry[vram + i] && after[vram + i + 1] == entry[vram + i + 1]) continue;
            changed++;
            if (entry[vram + i] == 0 && entry[vram + i + 1] == 0) wasEmpty++;
        }
        Console.WriteLine($"texture memory: {changed} halfwords written, {wasEmpty} of them empty before");
        Check(changed > 0 && changed == wasEmpty, "palette copies only into empty texture memory");
        // Outside the models and texture memory nothing changes.
        bool outside = true;
        for (int i = 0; i < entry.Length; i++)
        {
            if (after[i] == entry[i]) continue;
            if (i >= vram && i < vram + Spyro2LevelData.VramBytes) continue;
            if (models.Any(m => colours.ContainsKey(m.Class) && i >= m.Offset && i < m.Offset + m.Length)) continue;
            outside = false; break;
        }
        Check(outside, "only the chosen kinds' models and empty texture memory change");
        var again = Spyro2CreatureColours.Kinds(glimmer, after);
        foreach (var (cls, want) in colours)
        {
            var k = again.First(x => x.Class == cls);
            double wh = NativeHue(want), gh = NativeHue(k.Colour);
            Console.WriteLine($"  0x{cls:X3} {k.Name}: now {Spyro2SpyroColours.Format(k.Colour)} (asked {Spyro2SpyroColours.Format(want)})");
            Check(Math.Min(Math.Abs(wh - gh), 1 - Math.Abs(wh - gh)) < 0.05, $"0x{cls:X3} takes the hue asked for");
        }
        Check(Spyro2CreatureColours.Apply(entry, glimmer.Name, new Dictionary<int, ColorRgba>()) == entry, "no colours: the entry itself");
        try { Spyro2CreatureColours.Apply(entry, glimmer.Name, new Dictionary<int, ColorRgba> { [Spyro2CreatureColours.Sparx] = new(255, 0, 0) }); Check(false, "Sparx refused"); }
        catch (InvalidDataException e) { Check(e.Message.Contains("health"), "Sparx refused in words: " + e.Message); }
        Console.WriteLine(s_failed == 0 ? $"SPYRO2_CREATURE_COLOURS_DISC_OK checks={s_checks}" : $"SPYRO2_CREATURE_COLOURS_DISC_FAILED {s_failed} of {s_checks}");
        return s_failed == 0 ? 0 : 1;
    }

    private static double NativeHue(ColorRgba c) => Spyro.Editor.Core.Exporting.NativeSpyroColours.ToHsl(c.R / 255.0, c.G / 255.0, c.B / 255.0).H;
}
