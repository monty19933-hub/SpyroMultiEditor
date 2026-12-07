using Spyro.Editor.Core.Grounding;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>A test image for the emulator: two dragons and an egg in Glimmer, a dragon and two eggs in Hurricos (past object 256: borrowed bits), in a
/// line ahead of Spyro's start (100 editor units apart, at his height); every other level untouched.</summary>
static class DiscBuild
{
    public static void Run(string spyro2, string usa, string repo, string yotd, string output)
    {
        var lib = new UniversalSourceLibrary(usa, LevelCatalog.Load(repo));
        YotdIntoSpyro1.Attach(lib, new YearOfTheDragonDisc(yotd));
        var disc = new Spyro2Disc(spyro2);
        string source = Spyro2Objectives.DragonSource(lib) ?? throw new InvalidDataException("no dragon statue model");
        var edits = new Spyro2Edits();
        // OBJECTIVES_PLAN (tests): "glimmer-dragon", "glimmer-egg" or "glimmer-statue" (a talking statue, not an objective) for one object only.
        string plan = Environment.GetEnvironmentVariable("OBJECTIVES_PLAN") ?? "";
        var levelsPlan = plan switch
        {
            "glimmer-dragon" => new[] { ("Glimmer", new[] { 0 }) },
            "glimmer-egg" => new[] { ("Glimmer", new[] { 1 }) },
            "glimmer-statue" => new[] { ("Glimmer", new[] { 2 }) },
            "autumn-plains" => new[] { ("Autumn Plains", new[] { 0, 1 }) },
            "program-only" => new[] { ("Glimmer", new[] { 2 }), ("Autumn Plains", new[] { 0 }) },
            // "spots:<level>:<kinds>" (scene tests): kinds 0 dragon / 1 egg, comma-separated, at the level's quiet reward spots.
            _ when plan.StartsWith("spots:", StringComparison.Ordinal) =>
                new[] { (plan.Split(':')[1], plan.Split(':')[2].Split(',').Select(int.Parse).ToArray()) },
            _ => new[] { ("Glimmer", new[] { 0, 1, 0 }), ("Hurricos", new[] { 1, 0, 1 }) },
        };
        foreach (var (name, kinds) in levelsPlan)
        {
            var level = Spyro2Levels.Find(name);
            var data = Spyro2LevelData.Read(disc, level);
            var l = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, FromSpyro1 = new() };
            var spots = plan == "autumn-plains" || plan.StartsWith("spots:", StringComparison.Ordinal)
                ? new Spyro2RewardGround(data, requireReturn: true).Spots(kinds.Length, 67, data.Objects, forCutscene: true) : null;
            if (spots != null && spots.Count != kinds.Length)
                throw new InvalidDataException($"{name} needs {kinds.Length} reachable reward spots.");
            double a = data.StartHeading / 256.0 * 2 * Math.PI;
            for (int i = 0; i < kinds.Length; i++)
            {
                float d = 100 * (i + 1);
                var at = spots?[i].At
                    ?? new Vector3f(data.Start.X + d * (float)Math.Cos(a), data.Start.Y + d * (float)Math.Sin(a), data.Start.Z);
                if (kinds[i] == 2) l.FromSpyro1.Add(Spyro2Objectives.DragonModelClass, source, at, 0);
                else Spyro2Objectives.Add(l.FromSpyro1, (Spyro2ObjectiveKind)kinds[i], source, at, 0);
                Console.WriteLine($"{name}: {(kinds[i] == 2 ? "talking statue" : ((Spyro2ObjectiveKind)kinds[i]).ToString())} at {at.X:0},{at.Y:0},{at.Z:0} (world {at.X * 16:0},{at.Y * 16:0},{at.Z * 16:0})");
            }
            if (spots != null)
            {
                var grounding = Spyro2Grounding.Ground(disc, level, l);
                if (grounding.WrongAfter > 0) throw new InvalidDataException(grounding.Words(after: true));
                Console.WriteLine($"Grounded {grounding.Checked} reachable collectibles in {level.Name}.");
            }
            edits.Levels.Add(l);
        }
        var problems = Spyro2Export.Check(disc, edits, new Spyro2ExportOptions { Spyro1 = lib, YearOfTheDragonDisc = yotd });
        foreach (var p in problems) Console.WriteLine("problem: " + p);
        var result = Spyro2Export.Build(spyro2, edits, output, new Spyro2ExportOptions { Spyro1 = lib, YearOfTheDragonDisc = yotd });
        foreach (var l in result.Levels) Console.WriteLine($"{l.Level.Name}: {l.PlacedObjects} placed, {l.AddedObjects} added, memory +{l.MemoryGrowth} of {l.MemoryRoom}");
        var built = new Spyro2Disc(output, false);
        var glimmer = Spyro2Levels.Find("Glimmer");
        foreach (var p in Spyro2ObjectiveExe.Read(built.WadEntry(glimmer.OverlayEntry), Spyro2Overlay.Read(disc, glimmer).UpdateReturn)) Console.WriteLine($"table: {Spyro2Levels.All[p.Level].Name} bit {p.Bit} {p.Kind}");
        Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors)");
    }

    /// <summary>Whether a dragon and an egg fit into each level (the import's own refusal, every level).</summary>
    public static void Fit(string spyro2, string usa, string repo, string yotd)
    {
        var lib = new UniversalSourceLibrary(usa, LevelCatalog.Load(repo));
        YotdIntoSpyro1.Attach(lib, new YearOfTheDragonDisc(yotd));
        var disc = new Spyro2Disc(spyro2);
        string source = Spyro2Objectives.DragonSource(lib) ?? throw new InvalidDataException("no dragon statue model");
        foreach (var level in Spyro2Levels.Read(disc))
        {
            var data = Spyro2LevelData.Read(disc, level);
            var l = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, FromSpyro1 = new() };
            Spyro2Objectives.Add(l.FromSpyro1, Spyro2ObjectiveKind.Dragon, source, data.Start, 0);
            Spyro2Objectives.Add(l.FromSpyro1, Spyro2ObjectiveKind.YotdEgg, source, data.Start, 0);
            string verdict;
            try
            {
                var (write, report) = Spyro2Spyro1Import.Preview(disc, level, l, lib);
                verdict = $"fits: models {string.Join(" + ", report.Kinds.Select(k => k.ModelBytes))} bytes, texture {report.TextureHalfwords} halfwords, {report.Palettes} palettes, memory {report.MemoryGrowth:N0} of {write.MemoryRoom:N0}"
                    + (report.Warnings.Count > 0 ? "; " + string.Join(" ", report.Warnings) : "");
            }
            catch (InvalidDataException e) { verdict = e.Message; }
            Console.WriteLine($"{level.Index,2} {level.Name,-18} {verdict}");
        }
    }
}
