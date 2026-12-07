using Spyro.Editor.App.Views;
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
/// Game place left without its dragons.</summary>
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
        Console.WriteLine($"RELEASE_FIXES_UI_OK checks={checks}");
    }
}
