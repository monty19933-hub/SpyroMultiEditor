using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary><c>--size-survey SPYRO2.bin SPYRO1.bin repo YOTD.bin</c> (lab, the discs): every kind of another game in every
/// host, its size as its own game draws it against its size as the host draws the converted model (world units; Spyro
/// stands about as high in all three: his origin 352 above the ground in Spyro the Dragon, 360 in Spyro 2). Own game:
/// Spyro the Dragon's animated models at their decoded size, its still ones at twice their stored bytes; Spyro 2's and Year
/// of the Dragon's animated models at their decoded size, still ones at twice their stored size. Host: the converted model
/// decoded the way the host decodes it. One row per kind: height, width, their ratio to its own game's; a gem's against the
/// host's own gem of the same value (gems are drawn at the host's gem size).</summary>
static class SizeSurvey
{
    record Size(double H, double W) { public double M => Math.Max(H, W); public override string ToString() => $"{H,5:0}h {W,5:0}w"; }
    static Size Of(IEnumerable<(int X, int Y, int Z)> v)
    {
        var a = v.ToList();
        if (a.Count == 0) return new(0, 0);
        return new(a.Max(p => p.Z) - a.Min(p => p.Z), Math.Max(a.Max(p => p.X) - a.Min(p => p.X), a.Max(p => p.Y) - a.Min(p => p.Y)));
    }
    static int rows, wrong;
    static void Row(string dir, string kind, Size own, Size host, string note = "")
    {
        // A gem against the host's gem: the mean of height and width (the cuts' shapes differ); anything else its largest side.
        bool gem = note.StartsWith("(gem", StringComparison.Ordinal);
        double r = gem ? Math.Sqrt(host.H * host.W) / Math.Max(1, Math.Sqrt(own.H * own.W)) : own.M > 0 ? host.M / own.M : 0;
        bool bad = Math.Abs(r - 1) > 0.1;
        rows++; if (bad) wrong++;
        Console.WriteLine($"{dir,-7} {kind,-34} own {own}  host {host}  ratio {r,5:0.00}{(bad ? "  WRONG" : "")} {note}");
    }

    public static int Run(string s2Path, string s1Path, string repo, string yotdPath)
    {
        var s2 = new Spyro2Disc(s2Path);
        var yotd = new YearOfTheDragonDisc(yotdPath);
        var lib = new UniversalSourceLibrary(s1Path, LevelCatalog.Load(repo));
        Spyro2IntoSpyro1.Attach(lib, s2);
        YotdIntoSpyro1.Attach(lib, yotd);
        uint[] s2Steps = Spyro2Models.ShiftTable(s2.Executable()), ySteps = YearOfTheDragonForeignWriter.Steps(yotd.Executable());

        Size Spyro1Own(byte[] package, int anim = 0) { var m = Spyro1Models.Read(package); return Of(m.Animations[Math.Min(anim, m.Animations.Count - 1)].Frames[0]); }
        Size Spyro2Own(string level, int cls, int part, int anim)
        {
            var models = Spyro2Models.Read(s2, Spyro2Levels.Find(level));
            var e = models.Find(cls) ?? throw new InvalidDataException($"{level} has no model {cls}");
            if (e.Animated) { var a = models.Animations(e); return Of(a[Math.Min(anim, a.Count - 1)].Frames[0]); }
            var p = Spyro2StaticModels.Read(models.ModelBytes(e))[part];
            return Of(p.Vertices.Select(v => (v.X * 2, v.Y * 2, v.Z * 2)));
        }
        Size YotdOwn(string level, int cls, int part, int anim)
        {
            var area = YotdIntoSpyro1.Area(yotd, level);
            var e = area.FindModel(cls) ?? throw new InvalidDataException($"{level} has no model 0x{cls:X3}");
            if (e.Animated) { var a = YotdIntoSpyro1.Animations(area, ySteps, e.Offset); return Of(a[Math.Min(anim, a.Count - 1)].Frames[0]); }
            var p = Spyro2StaticModels.Read(area.ModelBytes(e))[part];
            return Of(p.Vertices.Select(v => (v.X * 2, v.Y * 2, v.Z * 2)));
        }
        // A Spyro the Dragon-shaped model converted for Spyro 2 or Year of the Dragon and decoded as that game decodes it.
        Size Converted(Spyro1Model m, byte[] vram, Spyro2Spyro1Kind kind, uint[] steps, int radiusUnit, byte[]? host = null, int anim = 0)
        {
            byte[] dest = new byte[Spyro2LevelData.VramBytes];
            var spec = Spyro2Spyro1Convert.Spec(m, vram, new Spyro2TextureSpace(dest), dest, Spyro2PaletteStacks.Read(dest, []), kind, host, steps, kind.Name, "the survey", out _, out _, out _);
            byte[] model = Spyro2ModelWriter.Write(spec, steps, radiusUnit);
            var a = YearOfTheDragonModels.FromBlock(model, dest, steps).Animated(0);
            return Of(a[Math.Min(anim, a.Count - 1)].Frames[0]);
        }
        // Gems are drawn at the host's own gem size (the owner: "resized to match"): the host's gem of the same value.
        var glimmer = Spyro2Models.Read(s2, Spyro2Levels.Find("Glimmer"));
        byte[] s2Gem = glimmer.ModelBytes(glimmer.Find(1)!);
        var ruins = YotdIntoSpyro1.Area(yotd, "Desert Ruins");
        byte[] yGem = ruins.ModelBytes(ruins.FindModel(1)!);
        Size HostGem(byte[] gemModel, int value) { var p = Spyro2StaticModels.Read(gemModel)[value]; return Of(p.Vertices.Select(v => (v.X * 2, v.Y * 2, v.Z * 2))); }
        int ValueIndex(int s1Class) => Math.Clamp(s1Class - 0x53, 0, 4);
        Size Spyro1Gem(int s1Class) => Spyro1Own(Spyro2Spyro1Import.Model(lib, s1Class, "").Package);

        // 1. Spyro 2 -> Spyro the Dragon, and 2. Year of the Dragon -> Spyro the Dragon: the converted package in the donor's place.
        foreach (var kind in Spyro2IntoSpyro1.Kinds.Concat(YotdIntoSpyro1.Kinds).Where(k => k.Offered))
        {
            string dir = kind.FromYotd ? "Y->S1" : "S2->S1";
            try
            {
                int anim = kind.Animations.Count > 0 ? kind.Animations[0] : 0;
                var own = kind.Category == Spyro2IntoSpyro1Category.Gem ? Spyro1Gem(kind.DonorClass)
                    : kind.FromYotd ? YotdOwn(kind.Spyro2Level, kind.Spyro2Class, kind.Part, anim) : Spyro2Own(kind.Spyro2Level, kind.Spyro2Class, kind.Part, anim);
                var host = Spyro1Own(lib.Get(kind.SourceKey).Data.Package(kind.DonorClass));
                Row(dir, kind.Id, own, host, kind.Category == Spyro2IntoSpyro1Category.Gem ? "(gem: against the host's own gem)" : "");
            }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { Console.WriteLine($"{dir,-7} {kind.Id,-34} not measured: {e.Message}"); }
        }
        // 3. Spyro the Dragon -> Spyro 2.
        foreach (var kind in Spyro2Spyro1Catalog.Kinds)
        {
            try
            {
                string level = Spyro2Spyro1Catalog.GemValue(kind.Class) != null ? "" : Spyro2Spyro1Import.ModelLevel(lib, kind.Class) ?? "";
                var (package, vram) = Spyro2Spyro1Import.Model(lib, kind.Class, level);
                var m = Spyro1Models.Read(package);
                if (kind.Role == Spyro2Spyro1Role.Gem)
                    Row("S1->S2", kind.Name, HostGem(s2Gem, ValueIndex(kind.Class)), Converted(m, vram, kind, s2Steps, 16, s2Gem, ValueIndex(kind.Class)), "(gem: against the host's own gem)");
                else Row("S1->S2", kind.Name, Spyro1Own(package), Converted(m, vram, kind, s2Steps, 16));
            }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { Console.WriteLine($"S1->S2  {kind.Name,-34} not measured: {e.Message}"); }
        }
        // 4. Year of the Dragon -> Spyro 2 (through its Spyro the Dragon conversion).
        foreach (var kind in YotdIntoSpyro1.Spyro2Kinds)
        {
            try
            {
                int anim = kind.Animations.Count > 0 ? kind.Animations[0] : 0;
                var own = YotdOwn(kind.Spyro2Level, kind.Spyro2Class, kind.Part, anim);
                var (_, data, _) = lib.Get(kind.SourceKey);
                var m = Spyro1Models.Read(data.Package(kind.DonorClass));
                var s1 = Spyro2Spyro1Catalog.Find(kind.DonorClass)!;
                Row("Y->S2", kind.Id, own, Converted(m, data.Vram().ToArray(), new Spyro2Spyro1Kind(kind.DonorClass, kind.Name, s1.Role), s2Steps, 16));
            }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { Console.WriteLine($"Y->S2   {kind.Id,-34} not measured: {e.Message}"); }
        }
        // 5. Spyro the Dragon -> Year of the Dragon and 6. Spyro 2 -> Year of the Dragon.
        var sources = new YotdForeignSources(lib, s2);
        foreach (var kind in YearOfTheDragonForeign.Kinds)
        {
            string dir = kind.Game == YotdForeignGame.SpyroTheDragon ? "S1->Y" : "S2->Y";
            try
            {
                Size own;
                if (kind.Game == YotdForeignGame.SpyroTheDragon)
                {
                    string level = kind.Role == YotdForeignRole.Gem ? "" : Spyro2Spyro1Import.ModelLevel(lib, kind.SourceClass) ?? "";
                    own = Spyro1Own(Spyro2Spyro1Import.Model(lib, kind.Role == YotdForeignRole.Gem ? 0x53 : kind.SourceClass, level).Package);
                }
                else own = Spyro2Own(kind.SourceLevel, kind.SourceClass, kind.Part, 0);
                var (m, vram) = YearOfTheDragonForeignWriter.SourceModel(kind, sources, kind.Name);
                var role = kind.Role switch
                {
                    YotdForeignRole.Gem => Spyro2Spyro1Role.Gem, YotdForeignRole.Holder => Spyro2Spyro1Role.Basket, YotdForeignRole.Fodder => Spyro2Spyro1Role.Fodder,
                    YotdForeignRole.Enemy => Spyro2Spyro1Role.Enemy, _ => Spyro2Spyro1Role.Prop,
                };
                if (role == Spyro2Spyro1Role.Gem)
                    Row(dir, kind.Key, HostGem(yGem, ValueIndex(kind.SourceClass)), Converted(m, vram, new Spyro2Spyro1Kind(kind.SourceClass, kind.Name, role), ySteps, 8, yGem, ValueIndex(kind.SourceClass)), "(gem: against the host's own gem)");
                else Row(dir, kind.Key, own, Converted(m, vram, new Spyro2Spyro1Kind(kind.SourceClass, kind.Name, role), ySteps, 8));
            }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { Console.WriteLine($"{dir,-7} {kind.Key,-34} not measured: {e.Message}"); }
        }
        Console.WriteLine($"SIZE_SURVEY rows={rows} wrong={wrong}");
        return 0;
    }
}
