using System.Buffers.Binary;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Year of the Dragon as a Random Game host and Random objects (no disc): the levels a game makes anew and what each
/// gets (sixteen new grounds, or all re-laid when asked; the rest kept and why), each level's seeds from the game's (one level made again
/// another way alone), the record file; a synthetic Sunny Villa's objects re-laid over its own ground (only its gems, gem
/// holders, animals and creatures; the same seed the same places; floors under the fall height left out); the other games'
/// kinds swapped in (gems of the same value, holders giving the same gems, an animal only for its donor's own kind; eggs
/// never; the gems still adding up; the room for remembered objects), taken back, and fewer roles tried when the level
/// can't take them; the songs and skies shuffled within the game's limits; an ordinary copy of a creature taking its home
/// along.</summary>
static class RandomGameFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    static readonly YearOfTheDragonLevel Villa = YearOfTheDragonLevels.All[1];

    public static int Run()
    {
        Plan();
        Record();
        byte[] entry = RandomFree.Level();
        Relay(entry);
        Mixed(entry);
        Songs();
        Skies();
        CopyHome();
        Console.WriteLine($"YOTD_RANDOM_GAME_FREE_OK checks={checks}");
        return 0;
    }

    static void Plan()
    {
        var ordinary = YotdRandomGame.Ordinary.Select(l => l.Index).ToList();
        Check(ordinary.SequenceEqual([1, 2, 3, 4, 10, 11, 12, 13, 19, 20, 21, 22, 28, 29, 30, 31]), "sixteen ordinary levels, four a homeworld");
        var randomized = YotdRandomGame.Randomized.Select(l => l.Index).ToList();
        Check(randomized.SequenceEqual([1, 2, 3, 4, 6, 10, 11, 12, 13, 15, 19, 20, 21, 22, 24, 28, 29, 30, 31]) && ordinary.All(randomized.Contains),
            "a game makes anew the sixteen ordinary levels and three friends' levels (not Agent 9's Lab)");
        Check(YotdRandomGame.NewGroundLevels.Order().SequenceEqual(randomized) && YotdRandomGame.RelaidLevels.Count == 0
            && YotdRandomGame.NewGroundLevels.All(i => YearOfTheDragonTerrainCompiler.Refusal(YearOfTheDragonLevels.All[i]) == null),
            "every one of them takes a new ground (Icy Peak, the six that keep their collision with their models, the friends' levels and the homeworlds too)");
        Check(YearOfTheDragonLevels.All.Where(l => !randomized.Contains(l.Index)).All(l => YotdRandomGame.Kept(l) is { } why && why.EndsWith("it stays.", StringComparison.Ordinal))
            && YotdRandomGame.Kept(YearOfTheDragonLevels.All[5])!.Contains("speedway") && YotdRandomGame.Kept(YearOfTheDragonLevels.All[8])!.Contains("Sparx")
            && YotdRandomGame.Kept(YearOfTheDragonLevels.All[36])!.Contains("bonus") && YotdRandomGame.Kept(YearOfTheDragonLevels.All[33])!.Contains("could not be tested")
            && YotdRandomGame.Kept(YearOfTheDragonLevels.All[0])!.Contains("homeworld"), "the other 18 levels stay, each saying why");
        var o = new YotdRandomGameOptions { Game = new RandomGameOptions { Seed = 77 } };
        var plan = YotdRandomGame.Plan(o);
        Check(plan.Count == 19 && plan.All(p => p.Way == YotdRandomGameWay.NewGround),
            "a game makes the nineteen anew, each with a new ground");
        Check(YotdRandomGame.Plan(o with { NewGrounds = false }).All(p => p.Way == YotdRandomGameWay.Relaid), "every ground kept when asked: all re-laid");
        Check(YotdRandomGame.Plan(o with { Game = o.Game with { Levels = [1, 4, 0, 5] } }).Select(p => p.Level.Index).SequenceEqual([1, 4]), "only the levels ticked (a homeworld or speedway never)");
        Check(YotdRandomGame.GroundOptions(o.Game, 0).Size == LevelSize.Medium && plan.Single(p => p.Level.Index == 6).Ground.Size == LevelSize.Small,
            "a homeworld's random level would be medium at least (room for its doorways)");
        var seeds = plan.Select(p => p.Ground.Seed).ToList();
        Check(seeds.Distinct().Count() == 19 && seeds.All(s => s is >= 1 and <= 999_999_999) && YotdRandomGame.Plan(o).Select(p => p.Ground.Seed).SequenceEqual(seeds)
            && plan.All(p => p.ObjectsSeed != p.Ground.Seed), "each level its own seeds from the game's, the same every time");
        var again = YotdRandomGame.Plan(o with { Game = o.Game with { Turns = new Dictionary<int, int> { [3] = 1 } } });
        Check(again.Single(p => p.Level.Index == 3).Ground.Seed != plan.Single(p => p.Level.Index == 3).Ground.Seed
            && again.Where(p => p.Level.Index != 3).Select(p => p.Ground.Seed).SequenceEqual(plan.Where(p => p.Level.Index != 3).Select(p => p.Ground.Seed)),
            "one level made again another way changes its seed alone");
        Check(plan[0].Ground.Size == LevelSize.Small && YotdRandomGame.Plan(o with { Game = o.Game with { Size = LevelSize.Medium } })[0].Ground.Size == LevelSize.Medium
            && YotdRandomGame.Plan(o with { Game = o.Game with { Size = LevelSize.Large } })[0].Ground.Size == LevelSize.Small, "new grounds small or medium (a level's memory holds no more)");
        Check(YotdRandomGame.NotRandomized.Contains("homeworlds") && YotdRandomGame.NotRandomized.Contains("speedways") && YotdRandomGame.NotRandomized.Contains("eggs")
            && YotdRandomGame.NotRandomized.Contains("skill points"), "what isn't randomized is said plainly");
    }

    static void Record()
    {
        var o = new YotdRandomGameOptions
        {
            Game = new RandomGameOptions { Seed = 5, AllGamesObjects = true, Powers = true, Size = LevelSize.Medium, Levels = [1, 10], Turns = new Dictionary<int, int> { [10] = 2 }, Looks = LookGames.AllGames },
            NewGrounds = false, Songs = YotdSongShuffle.AllGames, Skies = YotdSkyShuffle.Shuffle, FlyIn = true, Dragons = 3, Orbs = 4,
        };
        var record = YotdRandomGameRecord.From(o).With(new RandomGameMade { LevelId = 10, Place = "Icy Peak", Made = true, Treasure = 400, TreasureWanted = 400 });
        string root = Directory.CreateTempSubdirectory("yotd-random-game-free-").FullName;
        try
        {
            record.Save(root);
            var back = YotdRandomGameRecord.Read(root)!;
            var options = back.Options();
            Check(File.Exists(Path.Combine(root, "random-game-yotd.json")) && back.Made.Single().Place == "Icy Peak" && options.NewGrounds == false && options.Songs == YotdSongShuffle.AllGames
                && options.Skies == YotdSkyShuffle.Shuffle && options.FlyIn && options.Dragons == 3 && options.Orbs == 4 && options.Game.Powers && options.Game.AllGamesObjects && options.Game.Levels!.SequenceEqual([1, 10]) && options.Game.TurnOf(10) == 2 && options.Game.Looks == LookGames.AllGames,
                "random-game-yotd.json keeps the choices and what each level got");
            Check(back.With(new RandomGameMade { LevelId = 10, Place = "Icy Peak", Made = false }).Made.Single().Made == false, "a level made again replaces its row");
        }
        finally { Directory.Delete(root, true); }
    }

    static YearOfTheDragonAreaData Main(byte[] entry) => YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), entry);

    static void Relay(byte[] entry)
    {
        var data = Main(entry);
        var main = new YotdAreaEdits { Level = 1, Area = 0 };
        var report = YearOfTheDragonRandomObjects.Fill(main, data, 21);
        var moved = main.Objects.Where(c => c.Position != null).Select(c => c.Index).Order().ToList();
        Check(moved.SequenceEqual([0, 1, 3, 4]) && report.Placed == 4, "on its own ground its gems, gem holder and animal are placed afresh; its egg and helper stay");
        Check(main.Objects.All(c => c.Position is { } p && p.X is >= 900 and <= 1400 && p.Y is >= 1900 and <= 2400 && p.Z is >= 290 and <= 330), "each on the level's own floor");
        Check(main.Find(3)!.PlacesFollow == true && main.Find(0)!.PlacesFollow == null && main.Start == null, "the animal takes its home along; Spyro's start stays");
        var same = new YotdAreaEdits { Level = 1, Area = 0 };
        YearOfTheDragonRandomObjects.Fill(same, data, 21);
        Check(same.Objects.Select(c => c.Position).SequenceEqual(main.Objects.Select(c => c.Position)), "the same seed places them the same way");
        Check(report.Notes.Any(n => n.Contains("its eggs, people and everything else stay")), "it says what stays");
        bool refused = false;
        try { YearOfTheDragonRandomObjects.Fill(new YotdAreaEdits { Level = 1, Area = 0 }, data, 21, fallHeight: 400); }
        catch (InvalidDataException e) { refused = e.Message.Contains("no plain floor"); }
        Check(refused, "floors under the level's fall height are left out (here all of them: refused in words)");
        Check(YearOfTheDragonRandomObjects.FloorOf(data, 250).Survey(data.Start).Order.Count > 0 && YearOfTheDragonRandomObjects.FloorOf(data, 400).Survey(data.Start).Order.Count == 0,
            "the floor keeps what lies over the fall height and drops what lies under it");
    }

    static IReadOnlyList<YotdForeignChoice> Choices() =>
    [
        .. YearOfTheDragonForeign.Kinds.Where(k => k.Role == YotdForeignRole.Gem).Select(k => new YotdForeignChoice(k, 1, "Gem", null)),
        new(YearOfTheDragonForeign.Find("spyro1:chest")!, 200, "Gem basket", null),
        new(YearOfTheDragonForeign.Find("spyro2:pot")!, 200, "Gem basket", "Spyro 2's objects come from your Spyro 2 disc."),
        new(YearOfTheDragonForeign.Find("spyro1:sheep")!, 0x0F1, "Frog", null),
        new(YearOfTheDragonForeign.Find("spyro1:gnorc")!, 0x0FD, "Rhynoc", null),
    ];

    /// <summary>The level's gems as written (every area: its own objects as edited, the other games' objects' gems) less
    /// the release's: 0 when they still add up.</summary>
    static int GemsOff(byte[] entry, YotdAreaEdits main)
    {
        var own = main.Clone();
        own.Foreign.Clear();
        var r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [own], null);
        return r.Gems + main.Foreign.Sum(YearOfTheDragonForeign.Gems) - r.ReleaseGems;
    }

    static void Mixed(byte[] entry)
    {
        var data = Main(entry);
        var main = new YotdAreaEdits { Level = 1, Area = 0 };
        YearOfTheDragonRandomObjects.Fill(main, data, 21);
        string before = new YotdEdits { Areas = [main] }.ToJson();
        var report = YearOfTheDragonRandomObjects.Mix(main, data.Objects, Choices(), 9);
        var kinds = main.Foreign.Select(f => f.Kind).ToList();
        Check(report.Swapped == 3 && kinds.Count(k => k.StartsWith("spyro1:", StringComparison.Ordinal) && k.EndsWith("-gem", StringComparison.Ordinal)) == 1 && kinds.Contains("spyro1:chest") && kinds.Contains("spyro1:sheep"),
            "one gem, the vase and the frog swapped: for a Spyro the Dragon gem, chest and sheep");
        Check(!kinds.Contains("spyro2:pot") && !kinds.Contains("spyro1:gnorc"), "a kind the level can't take is never used, nor a creature with no donor of its own here");
        Check(main.Foreign.All(f => main.Objects.Single(c => c.Removed && c.Position == f.Position) is { }), "each takes the place of the object it swaps (that one taken out)");
        Check(main.Find(5) == null && main.Find(2) == null, "the egg and the unseen helper are never swapped");
        Check(main.Foreign.Single(f => f.Kind == "spyro1:sheep").Donor == 3 && main.Foreign.Where(f => f.Kind != "spyro1:sheep").All(f => f.Donor == null)
            && YotdEdits.FromJson(new YotdEdits { Areas = [main] }.ToJson()).Areas[0].Foreign.Single(f => f.Kind == "spyro1:sheep").Donor == 3,
            "the sheep is a copy of the very frog it replaces (kept in the edits file); gems and chests copy the level's first");
        var gem = main.Foreign.Single(f => f.Kind.EndsWith("-gem", StringComparison.Ordinal));
        var swappedGem = data.Objects[main.Objects.Single(c => c.Removed && c.Position == gem.Position).Index];
        Check(YearOfTheDragonForeign.Gems(gem) == swappedGem.Byte50 && main.Foreign.Single(f => f.Kind == "spyro1:chest").GemValue == 10, "a gem keeps its value, a holder gives the vase's 10");
        Check(GemsOff(entry, main) == 0, "the level's gems still add up");
        Check(report.KindWords.Contains("Spyro the Dragon gem") && report.KindWords.Contains("chest (Spyro the Dragon)") && report.Notes.Count == 1, "the swaps said in words");
        string mixed = new YotdEdits { Areas = [main] }.ToJson();
        var again = YotdEdits.FromJson(before).Areas[0];
        YearOfTheDragonRandomObjects.Mix(again, data.Objects, Choices(), 9);
        Check(new YotdEdits { Areas = [again] }.ToJson() == mixed, "the same seed swaps the same objects");
        YearOfTheDragonRandomObjects.Unmix(main);
        Check(new YotdEdits { Areas = [main] }.ToJson() == before, "taken back: the other games' objects go, the level's own come back");
        // A swap the grounding pass stood a few units off the place of the object it took out is still taken back (left behind,
        // it kept its gems: Sunrise Spring made again held 420 of its 400).
        YearOfTheDragonRandomObjects.Mix(main, data.Objects, Choices(), 9);
        foreach (var f in main.Foreign.Take(2).ToList()) main.MoveForeign(f.Id, f.Position with { X = f.Position.X + 7, Y = f.Position.Y - 4, Z = f.Position.Z + 3 });
        YearOfTheDragonRandomObjects.Unmix(main);
        Check(new YotdEdits { Areas = [main] }.ToJson() == before, "taken back when the grounding pass stood a swap a few units off");
        main.AddForeign("spyro1:tree", new(1000, 2000, 300), 0);
        YearOfTheDragonRandomObjects.Mix(main, data.Objects, Choices(), 9);
        YearOfTheDragonRandomObjects.Unmix(main);
        Check(main.Foreign.Single().Kind == "spyro1:tree", "an object of another game added by hand stays when the swaps are taken back");
        main.Foreign.Clear();

        // Fewer roles when the level can't take them all.
        var moved = YotdEdits.FromJson(mixed).Areas[0];
        var replacement = moved.Foreign.Single(f => f.Kind == "spyro1:chest");
        int target = replacement.Replaces ?? -1;
        var old = replacement.Position;
        moved.MoveForeign(replacement.Id, new(5000, 5000, 300));
        var hand = moved.AddForeign("spyro1:chest", old, 16, 10);
        moved.Change(77).Position = old;
        moved.Remove(77);
        var loaded = moved.Clone();
        YearOfTheDragonRandomObjects.Unmix(loaded);
        Check(target >= 0 && loaded.Find(target)?.Removed != true && loaded.Find(77)?.Removed == true &&
            loaded.Foreign.Single().Id == hand.Id, "distant generated swap restores its exact row beside a manual chest and removal");
        var legacy = YotdEdits.FromJson(mixed).Areas[0];
        foreach (var f in legacy.Foreign) { f.Replaces = null; f.Random = null; f.Position = f.Position with { X = f.Position.X + 4 }; }
        YearOfTheDragonRandomObjects.Unmix(legacy);
        Check(new YotdEdits { Areas = [legacy] }.ToJson() == before, "older grounded swaps still round-trip");
        var full = YotdEdits.FromJson(before).Areas[0];
        while (full.Foreign.Count + full.Added.Count + data.Objects.Count < YearOfTheDragonLevelWriter.MaxRememberedIndex + 1)
            full.AddForeign("spyro1:chest", new(0, 0, 0), 0);
        var capacity = full.Foreign.Count;
        Check(YearOfTheDragonRandomObjects.Mix(full, data.Objects, Choices(), 9).Swapped == 0 &&
            full.Foreign.Count == capacity, "no swaps exceed a full remembered-object table");
        var retry = YotdEdits.FromJson(mixed);
        YearOfTheDragonRandomObjects.MixWithin(retry.Areas[0], data.Objects, Choices(), 9, () => "no space");
        Check(retry.ToJson() == mixed, "failed memory retries preserve replacement indices and all previous edits");
        var denied = YotdEdits.FromJson(mixed);
        bool failed = false;
        try { YearOfTheDragonRandomObjects.Fill(denied.Areas[0], data, 21, fallHeight: 400); }
        catch (InvalidDataException) { failed = true; }
        Check(failed && denied.ToJson() == mixed, "refused reroll leaves the previous swaps untouched");
        var deleted = YotdEdits.FromJson(before).Areas[0];
        deleted.Remove(0);
        YearOfTheDragonRandomObjects.Fill(deleted, data, 31);
        Check(deleted.Find(0)?.Removed == true, "reroll preserves hand deletions");
        var (fewer, refused) = YearOfTheDragonRandomObjects.MixWithin(main, data.Objects, Choices(), 9, () => main.Foreign.Any(f => f.Kind == "spyro1:sheep") ? "no memory for the sheep" : null);
        Check(refused.Count == 2 && fewer.Swapped == 2 && !main.Foreign.Any(f => f.Kind == "spyro1:sheep") && main.Find(3) is not { Removed: true }, "creatures and animals are left out first when the level has no room for them");
        Check(GemsOff(entry, main) == 0, "the gems still add up with fewer kinds");
        YearOfTheDragonRandomObjects.Unmix(main);
        var (none, all) = YearOfTheDragonRandomObjects.MixWithin(main, data.Objects, Choices(), 9, () => "never");
        Check(none.Swapped == 0 && all.Count == 4 && new YotdEdits { Areas = [main] }.ToJson() == before, "when nothing fits the level is as it was");

        // Room: remembered objects only among an area's first 255.
        var many = Enumerable.Range(0, 250).Select(i => new YotdAreaObject(i, 1, new Vector3f(1000 + i, 2000, 300), 0, 0, 1) { Remembered = true }).ToList();
        var crowded = new YotdAreaEdits { Level = 1, Area = 0 };
        crowded.Add(0, new(1, 1, 1), 0); crowded.Add(1, new(1, 1, 1), 0);
        YearOfTheDragonRandomObjects.Mix(crowded, many, Choices(), 9);
        Check(crowded.Foreign.Count == 3, "swaps stop where the game stops remembering (object 254)");
    }

    static void Songs()
    {
        var levels = YotdRandomGame.Ordinary;
        var edits = new YotdEdits();
        var said = YotdRandomGame.SetSongs(edits, levels, YotdSongShuffle.Shuffle, 31, false, false);
        Check(levels.All(l => edits.LookOf(l.Index) is { Song: { } s, OtherSong: null } && s != YearOfTheDragonSongs.ReleaseLevelSongs[l.Index]) && said.Count == 16,
            "Year of the Dragon's songs shuffled: each level plays another level's song");
        Check(levels.Select(l => edits.LookOf(l.Index)!.Song!.Value).Order().SequenceEqual(levels.Select(l => YearOfTheDragonSongs.ReleaseLevelSongs[l.Index]).Order()), "the same songs, shuffled");
        var all = new YotdEdits();
        YotdRandomGame.SetSongs(all, levels, YotdSongShuffle.AllGames, 31, true, true);
        var (plan, problem) = YearOfTheDragonSongs.Plan(all);
        int others = levels.Count(l => all.LookOf(l.Index)?.OtherSong != null);
        Check(problem == null && plan != null && others >= 2 && plan.Songs.Count <= others && plan.ImageSectors <= YearOfTheDragonSongs.MaxImageSectors,
            $"songs of all three games ({others} levels play {plan?.Songs.Count} of the other games' songs, the disc {YearOfTheDragonSongs.Minutes(plan?.ImageSectors ?? 0)}), within the song places and a 74-minute CD-R");
        Console.WriteLine($"  songs: {others} levels, {plan!.Songs.Count} other games' songs, {YearOfTheDragonSongs.Minutes(plan.ImageSectors)}");
        var twice = new YotdEdits();
        YotdRandomGame.SetSongs(twice, levels, YotdSongShuffle.AllGames, 31, true, true);
        Check(twice.ToJson() == all.ToJson(), "the same seed gives the same songs");
        var none = new YotdEdits();
        YotdRandomGame.SetSongs(none, levels, YotdSongShuffle.AllGames, 31, false, false);
        Check(levels.All(l => none.LookOf(l.Index)?.OtherSong == null), "without the other discs only Year of the Dragon's songs");
        Check(YotdRandomGame.SetSongs(new YotdEdits(), levels, YotdSongShuffle.Own, 31, true, true).Count == 0, "each level its own song: nothing changes");
    }

    static void Skies()
    {
        var clear = new ColorRgba(150, 150, 181);
        var panorama = new SkyImage(32, 16, Enumerable.Repeat(new Spyro.Editor.Core.Editing.Rgba32(150, 153, 179, 255), 512).ToArray());
        for (int x = 0; x < 32; x++)
            for (int y = 0; y < 5; y++) panorama.Pixels[y * 32 + x] = new(216, 177, 122, 255);
        Check(!YotdRandomGame.HasOpenHorizon(panorama, clear), "a detailed zenith with a blank horizon is a fallback");
        for (int x = 0; x < 32; x++)
            for (int y = 5; y < 7; y++) panorama.Pixels[y * 32 + x] = new(190, 145, 168, 255);
        Check(YotdRandomGame.HasOpenHorizon(panorama, clear), "a shaded horizon suits an open level");
        Check(YotdRandomGame.SkyChoices(Villa, YotdSkyShuffle.Own, 3, true).Count == 0, "each level its own sky: none tried");
        var yotd = YotdRandomGame.SkyChoices(Villa, YotdSkyShuffle.Shuffle, 3, true);
        Check(yotd.Count == 4 && yotd.All(c => c.Game == OtherGameSky.YearOfTheDragon && c.Level != Villa.Index && c.Level != 36), "Year of the Dragon's skies: four other levels' to try");
        Check(YotdRandomGame.SkyChoices(Villa, YotdSkyShuffle.Shuffle, 3, true).SequenceEqual(yotd), "the same seed tries the same skies");
        var both = Enumerable.Range(1, 12).SelectMany(s => YotdRandomGame.SkyChoices(Villa, YotdSkyShuffle.AllGames, s, true)).ToList();
        Check(both.Any(c => c.Game == OtherGameSky.Spyro2) && YotdRandomGame.SkyChoices(Villa, YotdSkyShuffle.AllGames, 3, false).All(c => c.Game == OtherGameSky.YearOfTheDragon),
            "Spyro 2's skies too with its disc, never without");
    }

    /// <summary>Add a Copy of a creature: the copy's home and the other places its own data keeps move with it (it walked back
    /// to the original's place before).</summary>
    static void CopyHome()
    {
        byte[] entry = WriteFree.Level(Villa, 2);
        var e = new YotdAreaEdits { Level = 1, Area = 0 };
        e.Add(3, new(1500, 2500, 360), 20);
        var r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [e], null);
        var subs = YearOfTheDragonAreaData.Subfiles(r.Entry, Villa.Name);
        byte[] logic = r.Entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var file = YearOfTheDragonLogicFile.Parse(logic, "t");
        var (at, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        int copy = I32(logic, at + 8 + 6 * 0x58), source = I32(logic, at + 8 + 3 * 0x58);
        Check(I32(logic, copy) == 1500 * 16 && I32(logic, copy + 4) == 2500 * 16 && I32(logic, copy + 8) == 360 * 16, "a copied creature's home is where the copy stands");
        Check(I32(logic, source) == 1250 * 16 && I32(logic, source + 4) == 2300 * 16 && I32(logic, source + 16) == 1250 * 16 + 100 && I32(logic, copy + 16) == 1500 * 16 + 100 && I32(logic, copy + 20) == 2500 * 16,
            "the original keeps its places; the copy's other places (its path's point) move with it, its pointer stays");
    }
}
