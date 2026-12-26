using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Product;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

/// <summary>The fixes for what filming the 1.0 tutorial found (2026-12-06), without a disc: the welcome card's product name,
/// Create BIN's plain refusal and Fix It For Me's repair when an added object finds no texture room, Fix It's halves search
/// when leaving everything out makes nothing, Spyro 2's full-level note, the export check's fitting additions, and a Random
/// Game place left without its dragons. 1.0.1 (fix101): a typed Random Level name everywhere, the made-up name from the seed
/// alone, the export check's notes, Create BIN's game files named after the app, and Add Object's source and disc words.</summary>
internal static class ReleaseFixesUiCases
{
    internal static void Run()
    {
        int checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }

        // 3. The welcome card names the product the user opened.
        var multi = MainWindow.WelcomeWords(ProductIdentity.MultiEditor);
        Check(multi.Title == "Welcome to Spyro Multi-Editor", $"Multi-Editor welcome title: {multi.Title}");
        Check(multi.Subtitle.Contains("Year of the Dragon", StringComparison.Ordinal) && multi.Steps.Count == 3, "Multi-Editor welcome names all three games");
        Check(MainWindow.WelcomeWords(ProductIdentity.SpyroEditor).Title == "Welcome to Spyro Editor", "Spyro Editor keeps its own title");

        // A random level put in a level's place brings all the generator gave it (2026-12-23: the colour the sky takes beyond the sea
        // stayed behind, so the sea ended in the ground's colour).
        var brown = new Spyro.Editor.Core.Primitives.ColorRgba(90, 70, 40); var blue = new Spyro.Editor.Core.Primitives.ColorRgba(10, 20, 90);
        var random = SceneDocument.New("BLUE BAY") with { SkyBelow = brown, SeaBelow = blue, SkyColor = blue, CustomSky = [1, 2], GemSpots = [new(1, 2, 3)], Ways = [[new(1, 2, 3), new(4, 5, 6)]], Swimming = true };
        var put = MainWindow.Placed(SceneDocument.New("ARTISANS") with { WorldLevelId = 71 }, random);
        Check(put.SeaBelow == blue && put.SkyBelow == brown && put.SkyColor == blue && put.CustomSky == random.CustomSky && put.GemSpots == random.GemSpots && put.Ways == random.Ways && put.Swimming && put.WorldLevelId == 71,
            "a random level in a level's place keeps the colours of its ground and its sea under the horizon");

        // 1. Create BIN: an added egg with no texture room is named in plain words, with the repair that leaves it out.
        var artisans = new LevelDefinition { Key = "artisans", DisplayName = "Artisans" };
        static UniversalSpecialAsset Asset(string id, string name, int cls) =>
            new(id, name, cls, UniversalSpecialBehavior.Objective, [], [], null!, []) { SourceKey = "objectives" };
        var egg = Asset("yotd-egg", "Year of the Dragon egg", 0x75);
        var dragon = Asset("s1-dragon", "Spyro the Dragon dragon", 0x76);
        UniversalSpecialAsset? Special(string id) => id == egg.Id ? egg : id == dragon.Id ? dragon : null;
        List<UniversalMobyPlacement> placed =
        [
            new("objectives", 0, 0, 0, 0, EditorId: "egg-1", SpecialId: egg.Id),
            new("objectives", 0, 0, 0, 0, EditorId: "egg-2", SpecialId: egg.Id),
            new("objectives", 0, 0, 0, 0, EditorId: "egg-3", SpecialId: egg.Id, Retired: true),
            new("objectives", 0, 0, 0, 0, EditorId: "dragon-1", SpecialId: dragon.Id),
            new("stonehill", 4, 0, 0, 0, EditorId: "sheep-1"),
        ];
        const string composer = "Not enough free texture memory in the destination level for a 32x32 texture region (class 0x075 from objectives).";
        var refusal = UniversalTextureRoomRefusal.For(artisans, placed, composer, _ => null, Special);
        Check(refusal != null, "texture room stop names the added egg");
        var repair = ExportRepair.Find(refusal) as ExportRepair.LeaveOutAdded;
        Check(repair is { LevelKey: "artisans" } && repair.PlacementIds.SequenceEqual(["egg-1", "egg-2"]), "repair leaves out exactly the two live eggs");
        Check(refusal!.Message.Contains("Artisans has no room left in its texture memory for the Year of the Dragon egg you added (2 of them)", StringComparison.Ordinal),
            $"plain refusal: {refusal.Message}");
        Check(!refusal.Message.Contains("disc", StringComparison.OrdinalIgnoreCase) && !refusal.Message.Contains("0x", StringComparison.Ordinal),
            "the refusal neither blames the disc nor shows class numbers");
        var sheep = UniversalTextureRoomRefusal.For(artisans, placed,
            "Not enough free CLUT space in the destination level (class 0x02A from stonehill).", p => p.SourceRowIndex == 4 ? 0x2A : null, Special);
        Check(ExportRepair.Find(sheep) is ExportRepair.LeaveOutAdded { PlacementIds: ["sheep-1"] }, "a copied object's colour tables are found by its class");
        Check(UniversalTextureRoomRefusal.For(artisans, placed, "Not enough free texture memory (class 0x075 from objectives, a helper object it spawns).", _ => null, Special) == null,
            "a helper object is not blamed on one placement");
        Check(UniversalTextureRoomRefusal.For(artisans, placed, "The level's object table is full.", _ => null, Special) == null, "other stops are left as they were");

        // 1. Fix It For Me: leaving everything out and making nothing is past the stop, so the stop is not the disc's.
        Check(MainWindow.LeaveOutTry(false, null, "stop") == ExportLeaveOutSearch.Outcome.Past, "nothing made, no stop = past the stop");
        Check(MainWindow.LeaveOutTry(false, "stop", "stop") == ExportLeaveOutSearch.Outcome.Same, "the same stop is the same");
        Check(MainWindow.LeaveOutTry(true, null, "stop") == ExportLeaveOutSearch.Outcome.Made, "a made game is made");
        string[] parts = ["music", "egg"];
        var found = ExportLeaveOutSearch.FindAsync<string>(parts, without => Task.FromResult(
                without.Count == parts.Length ? MainWindow.LeaveOutTry(false, null, "stop")
                : MainWindow.LeaveOutTry(without.Contains("egg"), without.Contains("egg") ? null : "stop", "stop")),
            () => true).GetAwaiter().GetResult();
        Check(found is { } f && f.Out.SequenceEqual(["egg"]) && f.Last == ExportLeaveOutSearch.Outcome.Made, "the halves search finds the egg, not the disc");

        // 4. Spyro 2: a level numbering 256 or more objects says why nothing that is collected or defeated comes in.
        Check(Spyro2LevelWriter.FullNote("Summer Forest", 255) == null, "a level with room has no note");
        string? full = Spyro2LevelWriter.FullNote("Summer Forest", 272);
        Check(full != null && full.Contains("Summer Forest already has 272 objects", StringComparison.Ordinal) && full.Contains("first 256", StringComparison.Ordinal) &&
              full.Contains("other levels have room", StringComparison.Ordinal), $"full-level note: {full}");

        // 5. The export check: an added object the level has room for is a plain note, not "exceeds capacity".
        MobyBuildSafetyIssue Issue(string code, MobyBuildSafetyStatus status) => new(code, status, "old words", "artisans", "Artisans", 300, "Red Gem");
        MobyBuildSafetyLevelReport Level(int headroom, params MobyBuildSafetyIssue[] issues) => new("artisans", "Artisans", issues.Max(i => i.Status),
            0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 40, 39, 1, headroom, 0, false, issues, [], []);
        MobyBuildSafetyReport Report(params MobyBuildSafetyLevelReport[] levels) => new(DateTimeOffset.Now, "", levels.Max(l => l.Status), levels, []);
        var fits = MainWindow.FittingAddsAsNotes(Report(Level(10, Issue("source-row-append", MobyBuildSafetyStatus.Review))));
        Check(fits.Status == MobyBuildSafetyStatus.Stable && fits.Levels[0].Issues[0].Message.Contains("This added object fits", StringComparison.Ordinal) &&
              fits.Levels[0].Issues[0].Message.Contains("39 objects", StringComparison.Ordinal), "a fitting addition is a note");
        var blocked = MainWindow.FittingAddsAsNotes(Report(Level(10, Issue("source-row-append-blocked", MobyBuildSafetyStatus.Blocked))));
        Check(blocked.Status == MobyBuildSafetyStatus.Blocked, "a real over-capacity addition stays blocked");
        var noHeadroom = MainWindow.FittingAddsAsNotes(Report(Level(0, Issue("source-row-append", MobyBuildSafetyStatus.Review))));
        Check(noHeadroom.Status == MobyBuildSafetyStatus.Review, "no save-number room still asks for a look");

        // 6. Random Game: a made place without all its dragons is made again, else keeps the game's own level.
        RandomGameRecord record = new()
        {
            Made =
            [
                new() { LevelId = 21, Name = "Ice Cavern", Made = true, Dragons = 0, DragonsWanted = 5 },
                new() { LevelId = 22, Name = "Doctor Shemp", Made = true, Dragons = 1, DragonsWanted = 1 },
                new() { LevelId = 23, Name = "Twilight Harbor", Made = true, Dragons = 0, DragonsWanted = 3, Notes = [$"Twilight Harbor {MainWindow.KeptOwnDragonsNote}"] },
                new() { LevelId = 24, Name = "Dark Passage", Made = false, Dragons = 0, DragonsWanted = 4 },
            ],
        };
        Check(MainWindow.ShortOfDragons(record).SequenceEqual([21]), "only the made place short of dragons is named");
        Check(MainWindow.KeptOwnLevel(record.Made[2]), "the dragons note reads as keeping the game's own level");
        Check(MainWindow.MayBeLeftOut(new RandomGameMade { Notes = [MainWindow.MayLeaveOutNote + "63 max"] }) && !MainWindow.MayBeLeftOut(record.Made[0]),
            "a level Create BIN may refuse takes nothing more from the game's logic");

        // 1.0.1, Random Level: a typed name is the level's name in its plan's description too, not only its title.
        var made = new RandomLevelResult(SceneDocument.New("RED BLUFFS"), new RandomLevelReport { Summary = "RED BLUFFS: clearings among the hills, 4,268 faces." }, [], []) { Map = [], MapWidth = 0, MapHeight = 0 };
        var named = made.Named("Meadow Fields");
        Check(named.Scene.Name == "MEADOW FIELDS" && named.Report.Summary == "MEADOW FIELDS: clearings among the hills, 4,268 faces.", $"typed name in the description: {named.Report.Summary}");
        Check(ReferenceEquals(made.Named(null), made) && made.Named("RED 2").Scene.Name == "RED BLUFFS", "no name, or one the game can't show, leaves the level as made");
        // 1.0.1, Random Level: the name box shows the seed's made-up name (the window opens on a random seed); only a name
        // that says something else is the user's, so a level made from another seed is named by that seed alone.
        Check(MainWindow.RandomLevelTypedName("RED BLUFFS", "RED BLUFFS") == null && MainWindow.RandomLevelTypedName("  ", "RED BLUFFS") == null,
            "the box still showing the seed's own name is no typed name");
        Check(MainWindow.RandomLevelTypedName("meadow fields", "RED BLUFFS") == "MEADOW FIELDS", "a name of the user's own is kept");

        // 1.0.1, the export check: only notes says there is nothing to fix, the notes under a heading of their own.
        var note = new MobyBuildSafetyIssue("source-row-append", MobyBuildSafetyStatus.Stable, "This added object fits.", "artisans", "Artisans", 300, "Red Gem");
        var review = note with { Code = "skipped-edit", Status = MobyBuildSafetyStatus.Review };
        var onlyNotes = MainWindow.ExportCheckLevelWords([note]);
        Check(onlyNotes.Lead.StartsWith("Nothing to fix.", StringComparison.Ordinal) && onlyNotes.IssuesHeading == null &&
              onlyNotes.NotesHeading == "Notes — double-click an object to locate it", $"only notes: {onlyNotes}");
        var mixed = MainWindow.ExportCheckLevelWords([note, review]);
        Check(mixed.Lead.StartsWith("Review the items below", StringComparison.Ordinal) && mixed.IssuesHeading!.StartsWith("Issues", StringComparison.Ordinal) &&
              mixed.NotesHeading!.StartsWith("Notes", StringComparison.Ordinal), "a level with something to look at keeps its issues, notes apart");
        Check(MainWindow.ExportCheckLevelWords([]).Lead.StartsWith("All saved edits", StringComparison.Ordinal), "a level with nothing to say");

        // 1.0.1, Add Object's list: each object names the game it comes from, and a missing disc is the right one.
        var objectives = Spyro.Editor.Core.Objectives.ObjectiveCollectibles.CatalogEntries(false, false);
        var objectiveOrb = objectives.Single(e => e.ClassId == Spyro.Editor.Core.Objectives.ObjectiveCollectibles.OrbClass);
        var objectiveEgg = objectives.Single(e => e.ClassId == Spyro.Editor.Core.Objectives.ObjectiveCollectibles.EggClass);
        var powers = Spyro.Editor.Core.Powers.Spyro1Powers.CatalogEntries(false);
        var japanese = UniversalSpecialCatalog.Entries(false);
        Check(MainWindow.AddObjectSourceGame(objectiveOrb.Default) == "Spyro 2: Ripto's Rage!" && MainWindow.AddObjectSourceGame(objectiveEgg.Default) == "Spyro: Year of the Dragon",
            $"the orb and egg name their games: {MainWindow.AddObjectSourceGame(objectiveOrb.Default)} / {MainWindow.AddObjectSourceGame(objectiveEgg.Default)}");
        Check(powers.Count == 2 && powers.All(p => MainWindow.AddObjectSourceGame(p.Default) == "Spyro 2: Ripto's Rage!"), "the power-ups name Spyro 2");
        Check(japanese.Where(e => e.Name is "Dragonfly Egg" or "Sign").All(e => MainWindow.AddObjectSourceGame(e.Default) == "Japanese version of the game") &&
              japanese.Count(e => MainWindow.AddObjectSourceGame(e.Default) == "Japanese version of the game") == 2, "only the dragonfly egg and sign are the Japanese version's");
        Check(MainWindow.AddObjectRestrictedStatus(objectiveOrb.Default, objectiveOrb.RestrictionReason!) == "Needs your Spyro 2 disc" &&
              MainWindow.AddObjectRestrictedStatus(objectiveEgg.Default, objectiveEgg.RestrictionReason!) == "Needs your Year of the Dragon disc" &&
              powers.All(p => MainWindow.AddObjectRestrictedStatus(p.Default, p.RestrictionReason!) == "Needs your Spyro 2 disc") &&
              japanese.Where(e => e.Name is "Dragonfly Egg" or "Sign").All(e => MainWindow.AddObjectRestrictedStatus(e.Default, e.RestrictionReason!) == "Needs your Japanese disc"),
            "each missing disc is named right");
        Check(MainWindow.AddObjectRestrictedStatus(objectiveOrb.Default, Spyro.Editor.Core.Objectives.ObjectiveCollectibles.Refusal(70, Spyro.Editor.Core.Objectives.ObjectiveKind.Orb)!) == "See placement details",
            "an orb refused in a new world's level asks for the details, not a disc");

        // 1.0.1, Create BIN's games: named after the app (Spyro Editor's names unchanged); both names are found in a project.
        var all = CreatedGameFiles.Kind.AllSavedEdits;
        Check(CreatedGameFiles.BaseName(all, ProductIdentity.SpyroEditor) == "Spyro Editor - All Saved Edits" &&
              CreatedGameFiles.BaseName(CreatedGameFiles.Kind.AuthoredLevel, ProductIdentity.SpyroEditor) == "Spyro Editor - Authored Level", "Spyro Editor keeps its names");
        Check(CreatedGameFiles.BaseName(all, ProductIdentity.MultiEditor) == "Spyro Multi-Editor - All Saved Edits" &&
              CreatedGameFiles.BaseName(CreatedGameFiles.Kind.AuthoredLevel, ProductIdentity.MultiEditor) == "Spyro Multi-Editor - Authored Level", "the Multi-Editor's names");
        string folder = Directory.CreateTempSubdirectory("fix101-output-").FullName;
        try
        {
            string older = Path.Combine(folder, "Spyro Editor - All Saved Edits"), newer = Path.Combine(folder, "Spyro Multi-Editor - All Saved Edits");
            foreach (var suffix in new[] { ".bin", ".cue", ".build-safety.json" }) File.WriteAllText(older + suffix, "1.0's game");
            Check(CreatedGameFiles.Find(folder, all, ".cue", ProductIdentity.MultiEditor) == older + ".cue", "a 1.0 project's game is found under its old name");
            Check(CreatedGameFiles.RemoveOlderNamed(folder, all, ProductIdentity.MultiEditor).Count == 0 && File.Exists(older + ".bin"),
                "nothing is removed before the new game is made");
            File.WriteAllText(newer + ".bin", "1.0.1's game"); File.WriteAllText(newer + ".cue", "its cue");
            Check(CreatedGameFiles.Find(folder, all, ".cue", ProductIdentity.MultiEditor) == newer + ".cue", "the app's own name is found first");
            Check(CreatedGameFiles.RemoveOlderNamed(folder, all, ProductIdentity.SpyroEditor).Count == 0 && File.Exists(older + ".cue"),
                "Spyro Editor's own game is never taken for an older one");
            Check(CreatedGameFiles.RemoveOlderNamed(folder, all, ProductIdentity.MultiEditor).Count == 3 && !File.Exists(older + ".bin") && File.Exists(newer + ".bin"),
                "after the new game is made, the previous one under the old name is replaced");
        }
        finally { Directory.Delete(folder, recursive: true); }
        Console.WriteLine($"RELEASE_FIXES_UI_OK checks={checks}");
    }
}
