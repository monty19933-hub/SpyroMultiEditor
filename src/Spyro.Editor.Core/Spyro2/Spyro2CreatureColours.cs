using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A kind of creature or thing in a Spyro 2 level that can be given a colour: its class, what it is, its own
/// colour (the average of the colours that are "its colour") and how much of it that colour covers.</summary>
public sealed record Spyro2CreatureKind(int Class, string Name, Spyro2ClassCategory Category, ColorRgba Colour, double Weight);

/// <summary>This level's colours on the Spyro 2 tab (the Look tab): an enemy, a vase or basket, an animal or a
/// character given a colour of its own, in one level, the way Spyro the Dragon's levels' creatures are
/// (<see cref="NativeCreatureColours"/>, whose method this follows).
/// <list type="bullet">
/// <item>A kind's colours are those of its registered model (<see cref="Spyro2Models"/>): the colour-table entries its
/// plain faces use, in every animation (an animated model; Year of the Dragon's face layout), and the sixteen colours of
/// the palettes its 4-bit textured faces read in the level's half of texture memory (not Spyro's palettes).</item>
/// <item>"Its colour" is the vivid colours about the hue most of them have (eyes, teeth, metal and the like keep theirs);
/// a thing with no colour to speak of has every colour that is neither black nor white. Each takes the chosen hue, its
/// shade kept: the part's average lightness becomes the chosen colour's, every colour scaled towards black or white with
/// it, and its saturation difference from the average kept.</item>
/// <item>Each palette is a stack of <see cref="FadeRows"/> rows: the palette, then the same colours faded step by step
/// towards the level's fog colour, which the game draws with as the thing gets further away (it adds whole rows to the
/// CLUT word, up to seven: a palette whose stack runs past the bottom of texture memory overflows that addition and stops
/// the game). Every row is recoloured, each keeping its own light and fade.</item>
/// <item>Its palettes are not changed where they are: other things may read them too (another kind, the ground, the
/// game's own effects). Recoloured copies of the whole stack go into texture memory the level leaves empty and unread (as
/// pictures of objects brought from other levels do, <see cref="Spyro2TextureSpace"/>) and the kind's faces are aimed at
/// them. Its colour tables are its own and are recoloured in place.</item>
/// </list>
/// Gems keep their colours (a gem's colour is its value). Refusals are <see cref="InvalidDataException"/>s in words.</summary>
public static class Spyro2CreatureColours
{
    private const double Band = 0.14;           // of the hue circle, either side of the kind's hue
    /// <summary>Rows in a palette's stack: the palette and its faded copies under it (seen in every level's models).</summary>
    public const int FadeRows = Spyro2TextureSpace.PaletteRows;
    public const int MinimumWeight = 6;
    /// <summary>Spyro's own palettes (rows 257-262 at x 960-1023, the level's half as x 448-511).</summary>
    private static bool IsSpyros(int x, int y) => y is >= Spyro2SpyroColours.FirstRow and < Spyro2SpyroColours.FirstRow + Spyro2SpyroColours.Rows && x >= Spyro2SpyroColours.PaletteX - 512;

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static int U16(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b[at..]);

    private sealed record Sample(int At, bool Palette, int Clut, double R, double G, double B, double Weight)
    {
        public (double H, double S, double L) Hsl => NativeSpyroColours.ToHsl(R, G, B);
        /// <summary>A colour that is a colour (not a grey, a white or a near black), as Spyro the Dragon's side counts it.</summary>
        public bool Vivid
        {
            get
            {
                double high = Math.Max(R, Math.Max(G, B)), low = Math.Min(R, Math.Min(G, B));
                return high - low >= 2 / 31.0 && high - low >= 0.22 * high;
            }
        }
    }

    /// <summary>A registered model: its class, where it lies in the data entry and its length.</summary>
    public readonly record struct ModelPlace(int Class, int Offset, int Length);

    /// <summary>The level's registered models with their extent (each up to the next model, the last up to the end
    /// marker), as <see cref="Spyro2ObjectImport"/> reads them.</summary>
    public static List<ModelPlace> Models(byte[] entry)
    {
        var regs = Spyro2Models.Registered(entry);
        int end = regs.Where(r => r.Slot > 0 && r.Class == 0).Select(r => r.EntryOffset).DefaultIfEmpty(0).First();
        List<ModelPlace> result = [];
        foreach (var r in regs)
        {
            if (r.Slot == 0) continue;
            if (r.Class == 0) break;
            int next = regs.Where(x => x.EntryOffset > r.EntryOffset).Select(x => x.EntryOffset).DefaultIfEmpty(end).Min();
            if (next <= r.EntryOffset || next > entry.Length) continue;
            result.Add(new(r.Class, r.EntryOffset, next - r.EntryOffset));
        }
        return result;
    }

    /// <summary>An animated model's colour tables (entry offsets, each once) with the entries its plain faces use (and
    /// how often), and its 4-bit textured faces' palettes (CLUT words, how many faces read each).</summary>
    private static (List<int> Tables, Dictionary<int, int> Plain, Dictionary<int, int> Palettes, List<int> Fields) Faces(byte[] entry, ModelPlace m)
    {
        List<int> tables = []; Dictionary<int, int> plain = [], palettes = []; List<int> fields = [];
        var model = entry.AsSpan(m.Offset, m.Length);
        int count = I32(model, 0);
        if (count < 0)
        {
            // A static model (a vase, a basket, a prop): its textured faces' palettes (its plain faces' colours are not read).
            try
            {
                foreach (var f in Spyro2ModelFaces.TextureFields(model))
                    if (f.Depth == 4 && f.ClutX >= 0 && !IsSpyros(f.ClutX, f.ClutY)) { palettes[f.Clut] = palettes.GetValueOrDefault(f.Clut) + 1; fields.Add(f.Offset); }
            }
            catch (InvalidDataException) { return ([], [], [], []); }
            return (tables, plain, palettes, fields);
        }
        if (count is < 1 or > 64) return (tables, plain, palettes, fields);
        int data = I32(model, 0x38);
        HashSet<int> lists = [];
        for (int a = 0; a < count; a++)
        {
            int h = I32(model, 0x3C + 4 * a);
            if (h <= 0 || h + 0x18 > m.Length) return ([], [], [], []);
            int list = data + I32(model, h + 0x10), colours = data + I32(model, h + 0x14);
            if (list < 0 || list + 4 > m.Length || colours < 0 || colours >= m.Length) return ([], [], [], []);
            if (!tables.Contains(colours)) tables.Add(colours);
            if (!lists.Add(list)) continue;
            int p = list + 4, end = p + U16(model, list);
            while (p < end)
            {
                if (p + 8 > m.Length) return ([], [], [], []);
                uint idx = BinaryPrimitives.ReadUInt32LittleEndian(model[p..]), e = BinaryPrimitives.ReadUInt32LittleEndian(model[(p + 4)..]);
                bool textured = (e >> 31) != 0, triangle = (idx & 0xFF) == (idx >> 8 & 0xFF);
                int[] used = triangle ? [(int)(e >> 10 & 0x7F), (int)(e >> 17 & 0x7F), (int)(e >> 24 & 0x7F)]
                    : [(int)(e >> 10 & 0x7F), (int)(e >> 17 & 0x7F), (int)(e >> 24 & 0x7F), (int)(e >> 3 & 0x7F)];
                if (textured)
                {
                    if (p + 20 > m.Length) return ([], [], [], []);
                    var f = Spyro2ModelFaces.Field(model, p + 8);
                    if (f.Depth == 4 && f.ClutX >= 0 && !IsSpyros(f.ClutX, f.ClutY)) { palettes[f.Clut] = palettes.GetValueOrDefault(f.Clut) + 1; fields.Add(p + 8); }
                    p += 20;
                }
                else
                {
                    if (!(triangle && (e & 0x10) != 0))
                        foreach (int c in used) plain[c] = plain.GetValueOrDefault(c) + 1;
                    p += 8;
                }
            }
            if (p != end) return ([], [], [], []);
        }
        return (tables, plain, palettes, fields);
    }

    private static int VramAt(byte[] entry, string name) => Spyro2LevelData.Subfile(entry, name)[0].Offset;

    private static List<Sample> Samples(byte[] entry, ModelPlace m, int vram)
    {
        List<Sample> samples = [];
        var (tables, plain, palettes, _) = Faces(entry, m);
        foreach (int table in tables)
            foreach (var (index, uses) in plain)
            {
                int at = m.Offset + table + 4 * index;
                if (at + 4 > m.Offset + m.Length) continue;
                samples.Add(new(at, false, 0, entry[at] / 255.0, entry[at + 1] / 255.0, entry[at + 2] / 255.0, uses / (double)tables.Count));
            }
        foreach (var (clut, faces) in palettes)
        {
            int at = vram + PaletteOffset(clut);
            for (int i = 0; i < 16; i++)
            {
                ushort word = BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(at + 2 * i));
                if ((word & 0x7FFF) == 0) continue;
                // Three corners' worth for every face the palette colours, shared among its colours.
                samples.Add(new(at + 2 * i, true, clut, (word & 31) / 31.0, (word >> 5 & 31) / 31.0, (word >> 10 & 31) / 31.0, faces * 3 / 16.0));
            }
        }
        return samples;
    }

    /// <summary>Where a CLUT word's palette lies in the level's half of texture memory (bytes from its start).</summary>
    public static int PaletteOffset(int clut) => (((clut >> 6) & 0x1FF) * Spyro2TextureSpace.Side + (clut & 0x3F) * 16 - 512) * 2;

    /// <summary>The samples that are the kind's colour: the vivid ones about the hue most of them have.</summary>
    private static List<Sample> Own(List<Sample> samples)
    {
        var vivid = samples.Where(s => s.Vivid).ToList();
        if (vivid.Sum(s => s.Weight) < MinimumWeight)
            return [.. samples.Where(s => s.Hsl.L is > 0.07 and < 0.93)];
        double[] bins = new double[24];
        foreach (var s in vivid) bins[(int)(s.Hsl.H * 24) % 24] += s.Weight * (0.4 + s.Hsl.S);
        int best = Enumerable.Range(0, 24).OrderByDescending(i => bins[(i + 23) % 24] + bins[i] + bins[(i + 1) % 24]).ThenBy(i => i).First();
        double centre = (best + 0.5) / 24;
        static double Apart(double a, double b) => Math.Min(Math.Abs(a - b), 1 - Math.Abs(a - b));
        var near = vivid.Where(s => Apart(s.Hsl.H, centre) <= 2.0 / 24).ToList();
        double sx = near.Sum(s => Math.Cos(s.Hsl.H * 2 * Math.PI) * s.Weight), sy = near.Sum(s => Math.Sin(s.Hsl.H * 2 * Math.PI) * s.Weight);
        double hue = (Math.Atan2(sy, sx) / (2 * Math.PI) + 1) % 1;
        return [.. vivid.Where(s => Apart(s.Hsl.H, hue) <= Band)];
    }

    private static ColorRgba Mean(List<Sample> own)
    {
        double w = own.Sum(s => s.Weight);
        return new((byte)Math.Round(own.Sum(s => s.R * s.Weight) / w * 255), (byte)Math.Round(own.Sum(s => s.G * s.Weight) / w * 255), (byte)Math.Round(own.Sum(s => s.B * s.Weight) / w * 255));
    }

    /// <summary>Sparx: his colours say how much health Spyro has.</summary>
    public const int Sparx = 0x078;

    /// <summary>Kinds whose colour can't be chosen: gems (their colour is their value), orbs, talismans, portals and
    /// Sparx (his colours are Spyro's health).</summary>
    public static bool Offered(Spyro2ClassCategory category) => category is Spyro2ClassCategory.Enemy or Spyro2ClassCategory.Container
        or Spyro2ClassCategory.Fodder or Spyro2ClassCategory.Npc or Spyro2ClassCategory.Other;

    public static bool Offered(int cls) => cls != Sparx && Offered(Spyro2Classes.Find(cls).Category);

    /// <summary>Why a kind keeps its own colours (for one that isn't <see cref="Offered(int)"/>).</summary>
    public static string KeepsWhy(int cls)
    {
        var kind = Spyro2Classes.Find(cls);
        return cls == Sparx ? "Sparx keeps his colours: they show how much health Spyro has."
            : $"{kind.Name} keeps its own colours: a {kind.Category.ToString().ToLowerInvariant()}'s colour says what it is.";
    }

    /// <summary>The kinds placed in the level (a data entry, with whatever objects were brought into it) that can be
    /// given a colour: every class with a model that has enough colour to recolour, gems and the like left out.</summary>
    public static IReadOnlyList<Spyro2CreatureKind> Kinds(Spyro2Level level, byte[] entry)
    {
        string name = level.Name;
        int vram = VramAt(entry, name);
        var placed = Spyro2LevelData.Parse(level, entry).Objects.Where(o => !o.Removed).Select(o => o.Class).ToHashSet();
        List<Spyro2CreatureKind> result = [];
        foreach (var group in Models(entry).GroupBy(m => m.Class))
        {
            var cls = Spyro2Classes.Find(group.Key);
            if (!Offered(group.Key) || !placed.Contains(group.Key)) continue;
            var own = Own([.. group.SelectMany(m => Samples(entry, m, vram))]);
            double weight = own.Sum(s => s.Weight);
            if (weight < MinimumWeight) continue;
            result.Add(new(group.Key, cls.Name, cls.Category, Mean(own), weight));
        }
        return result;
    }

    /// <summary>The colours of the edits (class → colour), checked; empty when none.</summary>
    public static IReadOnlyDictionary<int, ColorRgba> Colours(Spyro2LookEdits? look)
    {
        Dictionary<int, ColorRgba> result = [];
        foreach (var (cls, text) in look?.Colours ?? []) result[cls] = Spyro2SpyroColours.ParseColour(text);
        return result;
    }

    /// <summary>The data entry with the chosen kinds in their colours (the entry itself when nothing changes). A kind
    /// the level has no model for, or none with colour, is refused; so is one whose recoloured palettes find no empty
    /// texture memory.</summary>
    public static byte[] Apply(byte[] entry, string name, IReadOnlyDictionary<int, ColorRgba> colours)
    {
        if (colours.Count == 0) return entry;
        var models = Models(entry);
        int vram = VramAt(entry, name);
        byte[] result = (byte[])entry.Clone();
        byte[] memory = entry.AsSpan(vram, Spyro2LevelData.VramBytes).ToArray();
        var space = new Spyro2TextureSpace(memory) { ScreenPicturesLast = true };
        var parts = Spyro2LevelData.Subfile(entry, name);
        var (objects, objectsSize) = parts[3];
        space.MarkHeaderPictures(entry.AsSpan(objects, objectsSize));
        space.MarkScreenPictures(Spyro2Levels.All.FirstOrDefault(l => l.Name == name)?.Index ?? -1, entry.AsSpan(parts[1].Offset, parts[1].Size));
        // Whatever the level's models read stays where it is (the ground's pictures are not empty, so they are never taken).
        foreach (var m in models)
        {
            try { space.MarkModel(entry.AsSpan(m.Offset, m.Length)); }
            catch (InvalidDataException) { }
        }
        try { foreach (var t in Spyro2LevelData.Parse(Spyro2Levels.All.First(l => l.Name == name), entry).Textures) space.MarkTerrain(t); }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException) { }
        space.KeepUnknown();
        foreach (var (cls, target) in colours.OrderBy(c => c.Key))
        {
            var kind = Spyro2Classes.Find(cls);
            if (!Offered(cls)) throw new InvalidDataException(KeepsWhy(cls));
            var mine = models.Where(m => m.Class == cls).ToList();
            if (mine.Count == 0) throw new InvalidDataException($"{name} has no {kind.Name} to give a colour (its model isn't in the level).");
            var own = Own([.. mine.SelectMany(m => Samples(entry, m, vram))]);
            double total = own.Sum(s => s.Weight);
            if (total < MinimumWeight) throw new InvalidDataException($"{kind.Name} in {name} has no colour of its own to change.");
            var (th, ts, tl) = NativeSpyroColours.ToHsl(target.R / 255.0, target.G / 255.0, target.B / 255.0);
            double meanL = own.Sum(s => s.Hsl.L * s.Weight) / total, meanS = own.Sum(s => s.Hsl.S * s.Weight) / total;
            (double R, double G, double B) New(Sample s)
            {
                var (_, sat, light) = s.Hsl;
                double l = tl <= meanL ? light * tl / Math.Max(meanL, 1e-6) : 1 - (1 - light) * (1 - tl) / Math.Max(1 - meanL, 1e-6);
                double rich = ts < 0.06 ? ts : Math.Clamp(ts + (sat - meanS), 0.02, 1);
                return NativeSpyroColours.FromHsl(th, rich, Math.Clamp(l, 0, 1));
            }
            // Colour tables: the model's own.
            foreach (var s in own.Where(s => !s.Palette))
            {
                var (r, g, b) = New(s);
                result[s.At] = (byte)Math.Round(r * 255); result[s.At + 1] = (byte)Math.Round(g * 255); result[s.At + 2] = (byte)Math.Round(b * 255);
            }
            // Palettes: a recoloured copy of each stack, the kind's faces aimed at it.
            foreach (var group in own.Where(s => s.Palette).GroupBy(s => s.Clut))
            {
                int clut = group.Key, from = PaletteOffset(clut), top = clut >> 6 & 0x1FF;
                int rows = Math.Min(FadeRows, Spyro2TextureSpace.Side - top);
                byte[] stack = new byte[32 * FadeRows];
                for (int k = 0; k < rows; k++) memory.AsSpan(from + k * Spyro2TextureSpace.Side * 2, 32).CopyTo(stack.AsSpan(32 * k));
                var mineIndexes = group.Select(s => (s.At - vram - from) / 2).ToHashSet();
                for (int k = 0; k < rows; k++)
                    foreach (int i in mineIndexes)
                    {
                        ushort old = BinaryPrimitives.ReadUInt16LittleEndian(stack.AsSpan(32 * k + 2 * i));
                        if ((old & 0x7FFF) == 0) continue;   // see-through stays see-through
                        var (r, g, b) = New(new Sample(0, true, clut, (old & 31) / 31.0, (old >> 5 & 31) / 31.0, (old >> 10 & 31) / 31.0, 0));
                        int word = (int)Math.Round(r * 31) | (int)Math.Round(g * 31) << 5 | (int)Math.Round(b * 31) << 10;
                        BinaryPrimitives.WriteUInt16LittleEndian(stack.AsSpan(32 * k + 2 * i), (ushort)((word == 0 ? 1 << 10 : word) | old & 0x8000));
                    }
                var spot = space.Find(16, FadeRows, 512, 16)
                    ?? throw new InvalidDataException($"{name} has no empty texture memory left for {Possessive(kind.Name)} new colours. Give fewer of its kinds a colour.");
                for (int k = 0; k < FadeRows; k++) stack.AsSpan(32 * k, 32).CopyTo(memory.AsSpan(((spot.Y + k) * Spyro2TextureSpace.Side + spot.X) * 2));
                space.Mark(spot.X, spot.Y, spot.X + 15, spot.Y + FadeRows - 1);
                ushort copy = (ushort)(((spot.X + 512) / 16 & 0x3F) | spot.Y << 6);
                foreach (var m in mine)
                    foreach (int field in Faces(entry, m).Fields)
                        if (U16(entry, m.Offset + field + 2) == clut) BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(m.Offset + field + 2), copy);
            }
        }
        memory.CopyTo(result, vram);
        return result.AsSpan().SequenceEqual(entry) ? entry : result;
    }

    private static string Possessive(string name) => Spyro2LookWriter.Possessive(name);

    /// <summary>For study: per class with a model, the weight of its own colour, of its vivid colours and of all, and its
    /// palettes with whether the rows under each hold darker copies of it (as Spyro the Dragon's fade through).</summary>
    public static IEnumerable<string> Survey(byte[] entry, string name)
    {
        int vram = VramAt(entry, name);
        foreach (var group in Models(entry).GroupBy(m => m.Class))
        {
            var samples = group.SelectMany(m => Samples(entry, m, vram)).ToList();
            var own = Own(samples);
            var cluts = group.SelectMany(m => Faces(entry, m).Palettes.Keys).Distinct().ToList();
            int darker = 0;
            foreach (int clut in cluts)
            {
                int at = vram + PaletteOffset(clut), below = at + Spyro2TextureSpace.Side * 2;
                if (below + 32 > vram + Spyro2LevelData.VramBytes) continue;
                bool dim = true, any = false;
                for (int i = 1; i < 16; i++)
                {
                    int a = U16(entry, at + 2 * i), b = U16(entry, below + 2 * i);
                    if ((a & 0x7FFF) == 0) continue;
                    any = true;
                    for (int sh = 0; sh <= 10; sh += 5) if ((b >> sh & 31) > (a >> sh & 31)) dim = false;
                    if (b == a) dim = false;
                }
                if (dim && any) darker++;
            }
            var cls = Spyro2Classes.Find(group.Key);
            yield return $"{name}\t0x{group.Key:X3}\t{cls.Name}\t{cls.Category}\tmodels {group.Count()}\town {own.Sum(s => s.Weight):0.#}\tvivid {samples.Where(s => s.Vivid).Sum(s => s.Weight):0.#}\tall {samples.Sum(s => s.Weight):0.#}\tpalettes {cluts.Count} (darker rows under {darker})\t{(own.Count > 0 ? Spyro2SpyroColours.Format(Mean(own)) : "-")}";
        }
    }
}
