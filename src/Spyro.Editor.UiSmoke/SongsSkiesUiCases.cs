using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Songs and skies of the other games in the editor (no disc: a made-up Year of the Dragon game; the other games'
/// discs and skies stand in): the Year of the Dragon tab's Look › Music (all three games under headings, a Spyro the Dragon and
/// a Spyro 2 song chosen and kept in the edits file, Undo, another of the game's own songs, songs greyed with why when their
/// disc isn't open or no song place is left), its Look › Sky (another Year of the Dragon level's or a Spyro 2 level's, shown in
/// the view; Spyro the Dragon's skies too), Create BIN given the other discs; the Spyro 2 tab's sky list with Year of the
/// Dragon's and Spyro the Dragon's skies after its own (greyed until their discs are found); random levels in Spyro the Dragon's
/// looks bringing their level's sky.</summary>
internal static class SongsSkiesUiCases
{
    internal sealed class MadeUpGame : IYotdSource
    {
        public IReadOnlyList<YotdAreaRow> Areas { get; } =
        [
            new(1, 0, "Sunny Villa", "Sunrise Spring", "level"),
            new(1, 1, "Sub-area 1", "Sunrise Spring", "level") { LevelName = "Sunny Villa" },
            new(6, 0, "Sheila's Alp", "Sunrise Spring", "level", "Sheila"),
        ];
        public List<YotdEdits> Built { get; } = [];

        public async Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token)
        {
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 64, 64, [.. Enumerable.Repeat(new Rgba32(120, 160, 90, 255), 64 * 64)]);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            var surfaces = new List<AuthoredSurface> { new(Guid.NewGuid().ToString("N"), [new(0, 0, 500), new(512, 0, 500), new(512, 512, 500), new(0, 512, 500)], new ColorRgba(128, 128, 128), material) };
            var scene = SceneDocument.New("MADE UP") with { Surfaces = surfaces, ViewOnlyGame = YearOfTheDragonScene.GameName };
            return new YotdAreaShown(scene, [new(0, 0x001, "Gem (5)", "gem", new Vector3f(200, 200, 520), 0, 5)], null, "made up", new Vector3f(300, 300, 520), 64);
        }

        public YearOfTheDragonDisc? Disc => null;
        public IReadOnlyList<string> Check(YotdEdits edits) => edits.Discs is null ? ["the other discs were not given"] : [];
        public Task<string> BuildAsync(YotdEdits edits, string output, CancellationToken token)
        {
            Built.Add(edits);
            File.WriteAllText(output, "made up");
            string cue = Path.ChangeExtension(output, ".cue");
            File.WriteAllText(cue, "FILE");
            return Task.FromResult(cue);
        }
        public string? Refusal(int level, IEnumerable<YotdAreaEdits> edits) => null;
        public (int Now, int Release)? LevelGems(int level, IEnumerable<YotdAreaEdits> edits) => (5, 5);
    }

    /// <summary>The smallest sky the game's layout allows: one part, one triangle, background (r, g, b).</summary>
    internal static byte[] TinySky(byte r, byte g, byte b)
    {
        byte[] s = new byte[60];
        void W32(int at, int v) => BitConverter.GetBytes(v).CopyTo(s, at);
        W32(0, 60); s[4] = r; s[5] = g; s[6] = b; W32(8, 1); W32(12, 12);
        // The part (at 16): 3 vertices, 1 colour, 2 strip-stream bytes, 4 strip-head bytes.
        s[16 + 12] = 3; s[16 + 13] = 1; s[16 + 16] = 2; s[16 + 18] = 4;
        W32(36, 1000 << 21); W32(40, 1000 << 10); W32(44, 1000);
        s[48] = r; s[49] = g; s[50] = b; s[51] = 0x30;
        W32(52, 0);                       // head: first vertex 0, colours 0, no extra triangles
        s[56] = 1; s[57] = 2;             // stream: vertices 1 and 2
        return s;
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (Environment.GetEnvironmentVariable("YOTD_TAB_UI_TRACE") == "1") Console.WriteLine($"  {checks}: {message}"); }
        string root = Directory.CreateTempSubdirectory("songs-skies-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        string usa = Path.Combine(root, "usa.bin"), spyro2 = Path.Combine(root, "spyro2.bin");
        File.WriteAllText(usa, "stand-in"); File.WriteAllText(spyro2, "stand-in");
        var discs = new YotdOtherDiscs(usa, spyro2);
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            var game = new MadeUpGame();
            MainWindow.YotdSourceForTesting = () => game;
            MainWindow.YotdOutputFolderForTesting = Path.Combine(root, "built");
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => 0;
            MainWindow.YotdOtherDiscsForTesting = () => discs;
            MainWindow.YotdSkyForTesting = (g, level) => OtherGameSky.Of(g, level, g == OtherGameSky.Spyro2 ? $"{Spyro2Levels.All[level].Name} (Spyro 2)" : g == OtherGameSky.Spyro1 ? Spyro1Skies.NameOf(Spyro1Skies.All[level]) : $"{YearOfTheDragonLevels.All[level].Name} (Year of the Dragon)", TinySky((byte)(40 + level), 20, 90));
            window = new MainWindow();
            window.Show(); Pump();
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.0");
            var status = Find<TextBlock>(window, "YotdStatus");
            string editsFile = YotdEdits.WorkspacePath(root);

            // Look › Music: the three games under their headings.
            var song = Find<ComboBox>(window, "YotdSong");
            var rows = song.Items.OfType<ComboBoxItem>().Select(i => (MainWindow.YotdSongChoice)i.Tag!).ToList();
            Check(rows.Count == 3 + 34 + 48 + 38 && rows.Count(r => r.Own == null && r.Other == null) == 3 && rows[0].Text == "Spyro: Year of the Dragon"
                && rows.Any(r => r.Text == "Spyro the Dragon") && rows.Any(r => r.Text == "Spyro 2: Ripto's Rage!"), "Look › Music lists Year of the Dragon's 34 songs, Spyro the Dragon's 48 and Spyro 2's 38 under a heading each.");
            Check(song.SelectedIndex == 1 && rows[1].Own == 17 && rows[1].Text.StartsWith("Sunny Villa — its own", StringComparison.Ordinal), "The level's own song is chosen, first in its game's list.");
            Check(song.Items.OfType<ComboBoxItem>().Where(i => ((MainWindow.YotdSongChoice)i.Tag!).Own != null || ((MainWindow.YotdSongChoice)i.Tag!).Other != null).All(i => i.IsEnabled), "With both other discs open every song can come in.");

            // A Spyro the Dragon song.
            int stoneHill = rows.FindIndex(r => r.Other == 2);
            song.SelectedIndex = stoneHill; Pump();
            Check(window.YotdEditsForTesting.LookOf(1) is { OtherSong: 2, Song: null } && status.Text == "Sunny Villa plays Stone Hill (Spyro the Dragon) in your game.", "Choosing Stone Hill records it: " + status.Text);
            Check(Find<TextBlock>(window, "YotdSongNote").Text!.Contains("74-minute CD-R", StringComparison.Ordinal), "The note says it is copied onto the end of the disc, within a 74-minute CD-R.");
            Check(YotdEdits.Read(editsFile).LookOf(1)?.OtherSong == 2, "The song is kept in the project's edits file at once.");
            Find<Button>(window, "YotdUndoButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.YotdEditsForTesting.LookOf(1) == null && YotdEdits.Read(editsFile).Looks.Count == 0, "Undo takes the song back.");

            // A Spyro 2 song, then one of Year of the Dragon's own.
            song = Find<ComboBox>(window, "YotdSong");
            song.SelectedIndex = rows.FindIndex(r => r.Other == MusicTrackCatalog.Spyro2TrackBase + 1); Pump();
            Check(window.YotdEditsForTesting.LookOf(1)?.OtherSong == 201 && status.Text!.Contains("Glimmer (Spyro 2)", StringComparison.Ordinal), "Choosing Spyro 2's Glimmer records it.");
            song.SelectedIndex = rows.FindIndex(r => r.Own == 30); Pump();
            Check(window.YotdEditsForTesting.LookOf(1) is { Song: 30, OtherSong: null } && status.Text == "Sunny Villa plays Icy Peak in your game.", "Another of the game's own songs replaces the other game's: " + status.Text);
            song.SelectedIndex = rows.FindIndex(r => r.Other == 2); Pump();

            // Greyed with why: Sheila's Alp has no song place of its own (Sheila's theme plays in sub-areas), so with Sunny Villa's
            // Stone Hill taking Sunny Villa's place every other song from another game is refused; Stone Hill itself can be shared.
            var sheila = window.YotdSongChoices(YearOfTheDragonLevels.All[6]);
            Check(sheila.Where(r => r.Other is { } t && t != 2).All(r => r.Unavailable?.Contains("room for 1 song", StringComparison.Ordinal) == true) && sheila.Single(r => r.Other == 2).Unavailable == null,
                "Sheila's Alp: other songs greyed (no song place left, said in words); the song Sunny Villa already plays can be shared.");
            MainWindow.YotdOtherDiscsForTesting = () => new YotdOtherDiscs(null, spyro2);
            var noUsa = window.YotdSongChoices(YearOfTheDragonLevels.All[1]);
            Check(noUsa.Where(r => r.Other is < 48).All(r => r.Unavailable?.Contains("Spyro the Dragon (USA) disc", StringComparison.Ordinal) == true) && noUsa.Where(r => r.Other >= 200).All(r => r.Unavailable == null),
                "Without Spyro the Dragon's disc its songs are greyed, saying which disc to open; Spyro 2's stay.");
            MainWindow.YotdOtherDiscsForTesting = () => discs;

            // Look › Sky: another Year of the Dragon level's or a Spyro 2 level's.
            var sky = Find<ComboBox>(window, "YotdSky");
            var skyRows = sky.Items.OfType<ComboBoxItem>().Select(i => (MainWindow.YotdSkyChoice)i.Tag!).ToList();
            Check(skyRows.Count == 3 + 37 + 29 + 35 && skyRows[sky.SelectedIndex].Text == "Its own sky" && skyRows.Count(r => r.Game == null) == 3 && skyRows.Where(r => r.Game == OtherGameSky.Spyro1).Select(r => r.Level).SequenceEqual(Enumerable.Range(0, 35).Select(i => (int?)i)),
                "Look › Sky lists Year of the Dragon's 37 skies (its own chosen), Spyro 2's 29 and Spyro the Dragon's 35 under headings.");
            var view = Find<EditorViewport>(window, "YotdViewport");
            var choose = window.ChooseYotdSkyAsync(YearOfTheDragonLevels.All[1], skyRows.First(r => r.Game == OtherGameSky.Spyro2 && r.Level == 1));
            Wait(() => choose.IsCompleted);
            Check(window.YotdEditsForTesting.LookOf(1)?.Sky is { Game: "spyro2", Level: 1, Name: "Glimmer (Spyro 2)" } && status.Text!.Contains("Glimmer (Spyro 2)", StringComparison.Ordinal), "Choosing Glimmer's sky keeps the sky (its block) in the edits: " + status.Text);
            Wait(() => view.GetType().GetField("_skyPanorama", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(view) != null, 30);
            Check(YotdEdits.Read(editsFile).LookOf(1)?.Sky?.Bytes().Length == 60, "The sky is in the edits file.");
            var back = window.ChooseYotdSkyAsync(YearOfTheDragonLevels.All[1], skyRows.First(r => r.Text == "Its own sky"));
            Wait(() => back.IsCompleted);
            Check(window.YotdEditsForTesting.LookOf(1)?.Sky == null && status.Text == "Sunny Villa has its own sky again.", "Its own sky again.");
            var dark = window.ChooseYotdSkyAsync(YearOfTheDragonLevels.All[1], skyRows.First(r => r.Game == OtherGameSky.Spyro1 && r.Level == 2));
            Wait(() => dark.IsCompleted);
            Check(window.YotdEditsForTesting.LookOf(1)?.Sky is { Game: "spyro1", Level: 2, Name: "Dark Hollow (Spyro the Dragon)" } && status.Text!.Contains("Dark Hollow (Spyro the Dragon)", StringComparison.Ordinal),
                "Choosing Spyro the Dragon's Dark Hollow sky keeps it (turned into this game's layout) in the edits: " + status.Text);
            MainWindow.YotdOtherDiscsForTesting = () => new YotdOtherDiscs(null, spyro2);
            var unread = MainWindow.YotdSkyForTesting; MainWindow.YotdSkyForTesting = null;
            Check(window.YotdSkyChoices(YearOfTheDragonLevels.All[1]).Where(r => r.Game == OtherGameSky.Spyro1).All(r => r.Unavailable?.Contains("Spyro the Dragon (USA) disc", StringComparison.Ordinal) == true),
                "Without Spyro the Dragon's disc its skies are greyed, saying why.");
            MainWindow.YotdSkyForTesting = unread; MainWindow.YotdOtherDiscsForTesting = () => discs;
            var other = window.ChooseYotdSkyAsync(YearOfTheDragonLevels.All[1], skyRows.First(r => r.Game == OtherGameSky.YearOfTheDragon && r.Level == 27));
            Wait(() => other.IsCompleted);
            Check(window.YotdEditsForTesting.LookOf(1)?.Sky is { Game: "yotd", Level: 27 }, "Another Year of the Dragon level's sky.");
            Find<Button>(window, "YotdNavigatorArea_1_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.1");
            var subRows = Find<ComboBox>(window, "YotdSky");
            Check(((MainWindow.YotdSkyChoice)((ComboBoxItem)subRows.SelectedItem!).Tag!).Level == 27 && Find<ComboBox>(window, "YotdSong").SelectedIndex >= 0, "A sub-area shows the level's sky and song.");

            // Create BIN: the other discs go along for the songs.
            Find<Button>(window, "YotdCreateBinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => !window.YotdBuildingForTesting && game.Built.Count == 1);
            Check(game.Built[0].Discs == discs && game.Built[0].LookOf(1) is { OtherSong: 2, Sky.Level: 27 } && status.Text!.Contains("1 level's music or sky", StringComparison.Ordinal),
                "Create BIN gets the other discs and the level's song and sky: " + status.Text);

            // The Spyro 2 tab's sky list: its own levels first (as before), then Year of the Dragon's, greyed until its disc is chosen.
            var glimmer = Spyro2Levels.All[1];
            var s2Rows = window.Spyro2SkyChoices(glimmer);
            Check(s2Rows.Count == 29 + 1 + 37 + 1 + 35 && s2Rows[0].Spyro2Level == 0 && s2Rows[1].Text == "Its own sky" && s2Rows[29].Text == "Spyro: Year of the Dragon's skies"
                && s2Rows.Skip(30).Take(37).All(r => r.YotdLevel != null && r.Unavailable?.Contains("Year of the Dragon disc", StringComparison.Ordinal) == true),
                "The Spyro 2 sky list keeps Spyro 2's skies first and adds Year of the Dragon's 37, greyed until that disc is chosen.");
            Check(s2Rows[67].Text == "Spyro the Dragon's skies" && s2Rows.Skip(68).Select(r => r.Spyro1Level).SequenceEqual(Enumerable.Range(0, 35).Select(i => (int?)i))
                && s2Rows[69].Text == "Stone Hill's sky (Spyro the Dragon)" && s2Rows.Skip(68).All(r => r.Unavailable?.Contains("Spyro the Dragon (USA) disc", StringComparison.Ordinal) == true),
                "Then Spyro the Dragon's 35 skies (turned into Spyro 2's layout when chosen), greyed while the project's disc can't be found.");
            MainWindow.Spyro2YotdSkyForTesting = level => null;
            MainWindow.Spyro2Spyro1SkyForTesting = level => OtherGameSky.Of(OtherGameSky.Spyro1, level, Spyro1Skies.NameOf(Spyro1Skies.All[level]), TinySky(10, 20, (byte)(30 + level)));
            Check(window.Spyro2SkyChoices(glimmer).Skip(30).All(r => r.Unavailable == null || r.Spyro2Level == null && r.YotdLevel == null && r.Spyro1Level == null), "With the other discs their skies can come in.");
            // A random level's look of Spyro the Dragon brings its level's sky (a mix: the floors look's); another game's look doesn't.
            Check(MainWindow.Spyro1LookSky(null, "darkhollow", null).Sky is { Game: "spyro1", Level: 2 } && MainWindow.Spyro1LookSky(RandomLevelLooks.Spyro1Only, "mix:stonehill+darkhollow", null).Sky?.Level == 1
                && MainWindow.Spyro1LookSky(null, "spyro2:glimmer", null) == (null, null) && MainWindow.Spyro1SkyOf("Twilight Harbor", null).Sky?.Level == 32,
                "A random level in a Spyro the Dragon look (or a mix with its floors) brings that level's sky; Spyro 2's and Year of the Dragon's looks don't (they bring their own).");
            MainWindow.Spyro2Spyro1SkyForTesting = null;
            Check(MainWindow.Spyro1LookSky(null, "darkhollow", null) is { Sky: null, Why: { } why } && why.Contains("Spyro the Dragon (USA) disc", StringComparison.Ordinal),
                "Without the disc the level keeps its own sky and the note says why.");
            Console.WriteLine($"SONGS_SKIES_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.YotdSourceForTesting = null; MainWindow.YotdOutputFolderForTesting = null; MainWindow.YotdNoticeAnswerForTesting = null;
            MainWindow.YotdOtherDiscsForTesting = null; MainWindow.YotdSkyForTesting = null; MainWindow.Spyro2YotdSkyForTesting = null; MainWindow.Spyro2Spyro1SkyForTesting = null;
            try { window?.Close(); Pump(); } catch { }
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
