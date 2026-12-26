using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spyro.Editor.App;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary><c>--new-songs-ui [pictures folder] [the three discs]</c>: Look › Music › "Make a new song…" on the three tabs with
/// made-up games, a player that makes no sound and made-up recordings (no disc): Another One plays at once while one is heard,
/// The One Before and the songs heard so far, a number typed in, whose sounds, a WAV file, a song used in the level, kept by the
/// project and taken back, and why it can't be used in words.</summary>
internal static class NewSongsUiCases
{
    /// <summary>A player that only notes what it was given.</summary>
    private sealed class Silent : ISongPlayer
    {
        public List<(long Bytes, DateTime At)> Played { get; } = [];
        public bool Playing { get; private set; }
        public event Action? Ended;
        public string? Play(string wavePath) { Played.Add((new FileInfo(wavePath).Length, DateTime.UtcNow)); Playing = true; return null; }
        public void Stop() => Playing = false;
        public void Finish() { Playing = false; Ended?.Invoke(); }
        public void Dispose() { }
    }

    private sealed class Hum : INewSongSource
    {
        public NewSongGame Games => NewSongGame.All;
        public float[] Read(NewSongGame game, int song, int firstFrame, int frames)
        {
            double hz = 110 * Math.Pow(2, ((int)game * 7 + song * 5) % 24 / 12.0);
            var y = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                double t = (firstFrame + i) / (double)XaAudio.SampleRate;
                y[i] = firstFrame + i < 0 ? 0 : (float)(0.3 * Math.Sin(2 * Math.PI * hz * t) + 0.1 * Math.Sin(4 * Math.PI * hz * t) + 0.3 * Math.Exp(-(t % 0.25) * 40) * Math.Sin(9000 * t * t));
            }
            return y;
        }
    }

    private sealed class NoYotd : IYotdSource
    {
        private readonly SongsSkiesUiCases.MadeUpGame _game = new();
        public IReadOnlyList<YotdAreaRow> Areas => _game.Areas;
        public Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token) => _game.LoadAsync(area, pictureFolder, token);
        public YearOfTheDragonDisc? Disc => null;
        public IReadOnlyList<string> Check(YotdEdits edits) => [];
        public Task<string> BuildAsync(YotdEdits edits, string output, CancellationToken token) => _game.BuildAsync(edits, output, token);
        public string? Refusal(int level, IEnumerable<YotdAreaEdits> edits) => null;
        public (int Now, int Release)? LevelGems(int level, IEnumerable<YotdAreaEdits> edits) => (5, 5);
    }

    internal static void Run(string? pictures = null)
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (Environment.GetEnvironmentVariable("NEW_SONGS_UI_TRACE") == "1") Console.WriteLine($"  {checks}: {message}"); }
        string root = Directory.CreateTempSubdirectory("new-songs-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        var catalog = LevelCatalog.Load(RandomGameUiCases.FindCatalogFolder());
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        string stand = Path.Combine(root, "stand-in.bin");
        File.WriteAllText(stand, "stand-in");
        if (pictures != null) Directory.CreateDirectory(pictures);
        MainWindow? window = null;
        var player = new Silent();
        var games = NewSongGame.All;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            SongPlayers.ForTesting = () => player;
            MainWindow.NewSongSoundsForTesting = () => (games, new Hum());
            MainWindow.YotdSourceForTesting = () => new NoYotd();
            MainWindow.YotdOtherDiscsForTesting = () => new YotdOtherDiscs(stand, stand);
            MainWindow.Spyro2SourceForTesting = () => new Spyro2TabUiCases.MadeUpGame(root);
            window = new MainWindow { Width = 1440, Height = 900 };
            window.Show(); Pump();
            Set(window, "_retailCatalog", catalog); Set(window, "_catalog", catalog);

            // A level of the user's own: greyed, with why.
            Invoke(window, "ApplyFreshScene", SceneDocument.New("MY OWN LEVEL")); Pump();
            var level = Find<Button>(window, "LevelNewSong");
            Check(level.Content as string == "Make a new song…" && !level.IsEnabled && ToolTip.GetTip(level) is string tip && tip.Contains("Spyro the Dragon's own tracks only"), "A level of the user's own says why it can't have one.");

            // Spyro the Dragon's tab: Stone Hill made anew.
            var stoneHill = catalog.FindByKey("stonehill")!;
            Set(window, "_currentLevel", stoneHill);
            Invoke(window, "ApplyFreshScene", SceneDocument.New("STONE HILL") with { TargetBinding = new SceneTargetBinding("stonehill", 11, 12, 11, UniversalSourceLibrary.OriginalUsaSha256, 0) }); Pump();
            Set(window, "_currentLevel", stoneHill);
            if (pictures != null) Card(window, "LevelNewSong", Path.Combine(pictures, "tab 1 spyro the dragon.png"));
            var giving = window.MakeNewSongForLevelAsync();
            var dialog = Dialog(window);
            var play = Find<Button>(dialog, "NewSongPlay"); var another = Find<Button>(dialog, "NewSongAnother"); var back = Find<Button>(dialog, "NewSongBack");
            var seed = Find<TextBox>(dialog, "NewSongSeed"); var mood = Find<ComboBox>(dialog, "NewSongMood"); var energy = Find<ComboBox>(dialog, "NewSongEnergy");
            var heard = Find<ComboBox>(dialog, "NewSongHeard"); var status = Find<TextBlock>(dialog, "NewSongStatus"); var use = Find<Button>(dialog, "NewSongUse");
            Check(mood.Items.Count == 9 && mood.SelectedIndex == (int)NewSongMood.Meadow && energy.Items.Count == 3, "Nine moods, the one that suits Stone Hill chosen; three speeds.");
            Check(use.IsEnabled && !back.IsEnabled && !heard.IsEnabled && int.Parse(seed.Text!) is > 0 and < 100_000, "A song is ready to be made at once; none has been heard yet.");
            Check(Find<TextBlock>(dialog, "NewSongLength").Text!.Contains("then it starts again by itself"), "Its length is told before it is made.");
            seed.Text = "4101"; Pump();
            string[] crooked = [.. dialog.GetVisualDescendants().OfType<Button>().Where(b => b.Name?.StartsWith("NewSong", StringComparison.Ordinal) == true && b.IsVisible)
                .Select(b => (b.Name, Off: b.GetVisualDescendants().OfType<TextBlock>().First() is var t && t.TranslatePoint(new(0, t.Bounds.Height / 2), b) is { } at ? at.Y - b.Bounds.Height / 2 : 99))
                .Where(b => Math.Abs(b.Off) > 1).Select(b => $"{b.Name} {b.Off:0.0}")];
            Button cancelling = Find<Button>(dialog, "NewSongCancel"), using_ = Find<Button>(dialog, "NewSongUse");
            Check(crooked.Length == 0 && cancelling.Bounds.Y == using_.Bounds.Y && cancelling.Bounds.Height == using_.Bounds.Height, "Every button's words are in its middle, and Cancel and Use stand level: " + string.Join(", ", crooked));
            if (pictures != null) Snapshot(dialog, Path.Combine(pictures, "1 the window.png"));
            Click(play);
            Wait(() => player.Played.Count == 1);
            Check(play.Content as string == "Stop" && status.Text == "Playing Sunny meadow 4101, twice through." && player.Played[0].Bytes > 2 * 80 * 4 * XaAudio.SampleRate, "Play makes the song and plays it twice through: " + status.Text);
            Check(heard.IsEnabled && heard.Items.Count == 1 && !back.IsEnabled, "It is the first of the songs heard so far.");
            Click(another);
            Wait(() => player.Played.Count == 2);
            string second = seed.Text!;
            Check(second != "4101" && play.Content as string == "Stop" && heard.Items.Count == 2 && heard.SelectedIndex == 0 && back.IsEnabled, "Another One plays at once while one is heard, and both are kept.");
            Click(another);
            Wait(() => player.Played.Count == 3);
            if (pictures != null) Snapshot(dialog, Path.Combine(pictures, "2 after three songs.png"));
            Click(back);
            Wait(() => player.Played.Count == 4);
            Check(seed.Text == second && heard.Items.Count == 3 && heard.SelectedIndex == 1, "The One Before goes back one and plays it.");
            Click(back);
            Wait(() => player.Played.Count == 5);
            Check(seed.Text == "4101" && !back.IsEnabled && player.Played[4].Bytes == player.Played[0].Bytes, "And back to the first; there is none before it.");
            heard.SelectedIndex = 0;
            Wait(() => player.Played.Count == 6);
            Check(seed.Text != "4101" && seed.Text != second && heard.Items.Count == 3, "The list plays any of them again.");
            mood.SelectedIndex = (int)NewSongMood.Ice;
            Wait(() => player.Played.Count == 7);
            Check(status.Text!.StartsWith("Playing Ice and snow", StringComparison.Ordinal) && heard.Items.Count == 4, "Another mood while one plays: that one plays.");
            player.Finish(); Pump(); Pump();
            Check(play.Content as string == "Play" && status.Text == "", "Played to its end, the button says Play again.");
            // A number typed in: nothing plays till asked; no number: told.
            seed.Text = "x"; Pump();
            Check(!use.IsEnabled && !play.IsEnabled && status.Text!.Contains("0 to 99,999"), "No number: " + status.Text);
            if (pictures != null) Snapshot(dialog, Path.Combine(pictures, "3 no number.png"));
            seed.Text = "48213"; Pump();
            Check(use.IsEnabled && player.Played.Count == 7 && back.IsEnabled, "A number typed in waits for Play; the last one heard can be gone back to.");
            foreach (var game in new[] { NewSongGame.Spyro2, NewSongGame.YearOfTheDragon, NewSongGame.Spyro1 }) { Find<CheckBox>(dialog, "NewSongFrom" + game).IsChecked = false; Pump(); }
            Check(Find<CheckBox>(dialog, "NewSongFromSpyro1").IsChecked == true, "One game's sounds always stay ticked.");
            string wave = Path.Combine(root, "song.wav");
            MainWindow.NewSongWaveForTesting = () => wave;
            Click(Find<Button>(dialog, "NewSongSave"));
            Wait(() => status.Text!.StartsWith("Saved", StringComparison.Ordinal));
            var typed = new NewSong(48213, NewSongMood.Ice, NewSongEnergy.Medium, NewSongGame.Spyro1);
            byte[] saved = File.ReadAllBytes(wave);
            double Loud(int from, int bytes) => Enumerable.Range(0, bytes / 2).Average(i => Math.Pow(BitConverter.ToInt16(saved, from + 2 * i), 2));
            double down = 10 * Math.Log10(Loud(saved.Length / 2 & ~3, 400_000) / Loud(saved.Length - 30_000, 30_000));
            Check(saved.Length == 44 + 4L * XaAudio.FramesPerSector * NewSongMaker.Sectors(typed) && down > 25, $"Save as WAV writes it once through, and it fades away at its end ({down:0} dB down over its last fifth of a second; eight in ten of the games' own songs: 28 to 61).");
            Click(use);
            Wait(() => giving.IsCompleted);
            giving.GetAwaiter().GetResult();
            var scene = Get<SceneDocument>(window, "_freshSceneDocument");
            Check(scene.MusicTrack == typed.TrackId && Text(window, "_statusText").Contains("Ice and snow 48213 (brand-new)"), "Use puts it in the level, and the status says so: " + Text(window, "_statusText"));
            Check(!player.Playing && !Directory.EnumerateDirectories(Path.GetTempPath(), "spyro-new-song-*").Any(d => Directory.EnumerateFiles(d).Any()), "Closed: nothing plays on and no sound files stay behind.");
            var put = Find<Button>(window, "LevelSongBefore");
            Check(put.Content as string == "Put Back the Song Before", "The way back is beside it.");
            Click(put); Wait(() => Get<SceneDocument>(window, "_freshSceneDocument").MusicTrack != typed.TrackId);
            bool Gone(string name) => window!.GetLogicalDescendants().OfType<Button>().All(b => b.Name != name);
            Wait(() => Gone("LevelSongBefore"));   // (the card is drawn anew once the song is saved)
            Check(Gone("LevelSongBefore"), "Put back once.");

            // Year of the Dragon's tab: Sunny Villa.
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Click(Find<Button>(window, "YotdNavigatorArea_1_0"));
            Wait(() => window.YotdAreaForTesting?.Key == "01.0");
            Check(Find<Button>(window, "YotdNewSong").IsEnabled, "Year of the Dragon's Look › Music has it too.");
            if (pictures != null) Card(window, "YotdNewSong", Path.Combine(pictures, "tab 3 year of the dragon.png"));
            var villa = YearOfTheDragonLevels.All[1];
            giving = window.MakeYotdNewSongAsync(villa); dialog = Dialog(window);
            Find<TextBox>(dialog, "NewSongSeed").Text = "4102"; Pump();
            if (pictures != null) Snapshot(dialog, Path.Combine(pictures, "4 year of the dragon.png"));
            int before = player.Played.Count;
            Click(Find<Button>(dialog, "NewSongPlay")); Wait(() => player.Played.Count == before + 1);
            Click(Find<Button>(dialog, "NewSongUse")); Wait(() => giving.IsCompleted);
            Check(window.YotdEditsForTesting.LookOf(1)?.OtherSong is int given && NewSong.Of(given) is { Seed: 4102 } && Find<TextBlock>(window, "YotdStatus").Text!.Contains("4102 (brand-new)"), "Sunny Villa plays it: " + Find<TextBlock>(window, "YotdStatus").Text);
            Check(Find<ComboBox>(window, "YotdSong").SelectedItem is ComboBoxItem { Tag: MainWindow.YotdSongChoice { Other: int shown } } && NewSong.IsNew(shown), "Its Music list shows the new song.");
            // Sheila's Alp has no song place of its own: the window says so in words, and can't use one.
            giving = window.MakeYotdNewSongAsync(YearOfTheDragonLevels.All[6]); dialog = Dialog(window);
            Check(!Find<Button>(dialog, "NewSongUse").IsEnabled && Find<TextBlock>(dialog, "NewSongStatus").Text is { } full && full.StartsWith("It can't be used in Sheila's Alp.", StringComparison.Ordinal) && full.Contains("Every place for a new song in this game is taken (Old castle 4102 in Sunny Villa)") && full.Contains("levels can share a song"),
                "No song place left: " + Find<TextBlock>(dialog, "NewSongStatus").Text);
            if (pictures != null) Snapshot(dialog, Path.Combine(pictures, "5 no room.png"));
            Click(Find<Button>(dialog, "NewSongCancel")); Wait(() => giving.IsCompleted);
            Click(Find<Button>(window, "YotdSongBefore")); Pump();
            Check(window.YotdEditsForTesting.LookOf(1) == null, "Taken back.");

            // The Spyro 2 tab: Glimmer.
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            Click(Find<Button>(window, "Spyro2NavigatorLevel_1"));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            // (The Look tab shows its cards with the player's own disc open only: here its Music card is made by itself.)
            StackPanel Music() { var card = new StackPanel(); Invoke(window!, "AddSpyro2SongControls", card, Spyro2Levels.All[1]); return card; }
            Check(Find<Button>(Music(), "Spyro2NewSong") is { IsEnabled: true, Content: "Make a new song…" } && Music().GetLogicalDescendants().OfType<Button>().All(b => b.Name != "Spyro2SongBefore"), "Spyro 2's Look › Music has it too.");
            giving = window.MakeSpyro2NewSongAsync(); dialog = Dialog(window);
            Find<TextBox>(dialog, "NewSongSeed").Text = "4117"; Pump();
            if (pictures != null) Snapshot(dialog, Path.Combine(pictures, "6 spyro 2.png"));
            Click(Find<Button>(dialog, "NewSongUse")); Wait(() => giving.IsCompleted);
            var edits = Get<Spyro2Edits>(window, "_spyro2Edits");
            Check(Spyro2LookEditing.Spyro1SongOf(edits, Spyro2Levels.All[1]) is int song2 && NewSong.Of(song2) is { Seed: 4117 } && Find<TextBlock>(window, "Spyro2Status").Text!.Contains("4117 (brand-new)"), "Glimmer plays it: " + Find<TextBlock>(window, "Spyro2Status").Text);
            Check(Find<ComboBox>(Music(), "Spyro2Song").SelectedItem is ComboBoxItem { Content: string row } && row.Contains("4117"), "Its Music list shows the new song.");
            Click(Find<Button>(Music(), "Spyro2SongBefore")); Pump();
            Check(Spyro2LookEditing.Spyro1SongOf(edits, Spyro2Levels.All[1]) == null, "Taken back.");

            // A Random Game's songs: each level's of its own mood and unlike its homeworld's others; one level made again is
            // unlike what the others play, which stay.
            var asked = new RandomGameOptions { Seed = 344705217, NewSongs = true };
            NewSongMood[] moods = [NewSongMood.Ice, NewSongMood.Water, NewSongMood.Metal, NewSongMood.Water, NewSongMood.Desert, NewSongMood.Ice, NewSongMood.Swamp, NewSongMood.Ice, NewSongMood.Desert, NewSongMood.Metal, NewSongMood.Metal, NewSongMood.Castle];
            int[] places = [1, 2, 3, 4, 5, 6, 10, 11, 12, 13, 15, 16];
            var record = RandomGameRecord.From(asked, "spyro2", places.Select((p, i) => new RandomGameMade { LevelId = p, Place = Spyro2Levels.All[p].Name, Seed = RandomGamePlanner.SlotSeed(asked.Seed, p), SongMood = moods[i], Made = true }));
            string Deal(RandomGameRecord from, int? only) { var task = (Task<string>)Invoke(window!, "GiveSpyro2NewSongsAsync", from, asked, only)!; Wait(() => task.IsCompleted); return task.GetAwaiter().GetResult(); }
            NewSong Plays(int p) => NewSong.Of(Spyro2LookEditing.Spyro1SongOf(edits, Spyro2Levels.All[p])!.Value)!;
            bool Unlike() => (from a in places from b in places where a < b && Spyro2Levels.All[a].Homeworld == Spyro2Levels.All[b].Homeworld select NewSongTraits.Of(Plays(a)).Clashes(NewSongTraits.Of(Plays(b)))).All(c => !c);
            string words = Deal(record, null);
            // (With so few levels given a new song this game has a place less than they need: two of different homeworlds share one.)
            Check(words.StartsWith("11 brand-new songs for 12 levels", StringComparison.Ordinal) && places.Select(Plays).Distinct().Count() == 11 && places.Select((p, i) => Plays(p).Mood == moods[i]).All(m => m) && Unlike(), "A Spyro 2 game's levels play songs of their mood, unlike their homeworld's others: " + words);
            var was = places.ToDictionary(p => p, Plays);
            words = Deal(record.With(record.Made[3] with { Seed = 99 }), places[3]);
            Check(words.StartsWith("It plays Beach and water", StringComparison.Ordinal) && NewSong.Of(Spyro2LookEditing.Spyro1SongOf(edits, Spyro2Levels.All[places[3]])!.Value) != was[places[3]] && places.Where(p => p != places[3]).All(p => Plays(p) == was[p]) && Unlike(), "One level again gets another song, the others keep theirs: " + words);
            foreach (int p in places) Spyro2LookEditing.SetSpyro1Song(edits, Spyro2Levels.All[p], null);
            // Spyro the Dragon's are made one by one: each knows what the levels before it play.
            foreach (var (key, song) in new[] { ("stonehill", 4117), ("darkhollow", 4118), ("clifftown", 4119) })
            {
                string at = SceneDocumentStore.PathForTarget(root, key);
                Directory.CreateDirectory(Path.GetDirectoryName(at)!);
                File.WriteAllText(at, $"{{\"MusicTrack\":{new NewSong(song, NewSongMood.Castle, NewSongEnergy.Calm, NewSongGame.All).TrackId}}}");
            }
            var beside = (IReadOnlyCollection<NewSongNeighbour>)Invoke(window, "NewSongsBeside", new[] { "stonehill", "darkhollow", "clifftown", "townsquare" }.Select(k => new RandomGameMade { LevelId = RandomGameSlots.Find(k)!.LevelId, Made = true }).ToArray(), RandomGameSlots.Find("stonehill")!)!;
            Check(beside.Count == 2 && beside.Single(b => b.Near).Song.Seed == 4118 && beside.Single(b => !b.Near).Song.Seed == 4119, "A Spyro the Dragon level is dealt beside the songs of the levels made before it, its own homeworld's known as such.");

            // One disc: its sounds only, and which are missing; none: told which to open.
            games = NewSongGame.Spyro2;
            giving = window.MakeSpyro2NewSongAsync(); dialog = Dialog(window);
            var only = Find<CheckBox>(dialog, "NewSongFromSpyro2");
            only.IsChecked = false; Pump();
            Check(only.IsChecked == true && Find<CheckBox>(dialog, "NewSongWithoutSpyro1") is { IsEnabled: false, IsChecked: false, Content: "Spyro the Dragon (its disc isn't open)" } && !Find<CheckBox>(dialog, "NewSongWithoutYearOfTheDragon").IsEnabled
                && Find<Button>(dialog, "NewSongUse").IsEnabled, "With one disc open its sounds are used; the other games are listed as not open.");
            Check(Find<TextBlock>(dialog, "NewSongMissing") is { IsVisible: true, Text: { } note } && note.Contains("Open Spyro the Dragon and Spyro: Year of the Dragon on their tabs") && note.Contains("different song without them"), "It says which games to open and why.");
            if (pictures != null) Snapshot(dialog, Path.Combine(pictures, "6b one disc.png"));
            Click(Find<Button>(dialog, "NewSongCancel")); Wait(() => giving.IsCompleted);
            // A song of the project made with three games' sounds, opened with fewer discs: the window says which is missing; so does its Music list.
            Spyro2LookEditing.SetSpyro1Song(edits, Spyro2Levels.All[1], new NewSong(4117, NewSongMood.Ice, NewSongEnergy.Calm, NewSongGame.All).TrackId);
            games = NewSongGame.Spyro1 | NewSongGame.Spyro2;
            giving = window.MakeSpyro2NewSongAsync(); dialog = Dialog(window);
            string own = Find<TextBlock>(dialog, "NewSongStatus").Text ?? "";
            Check(own.StartsWith("Glimmer plays Ice and snow 4117 with sounds from Spyro: Year of the Dragon too.", StringComparison.Ordinal) && own.Contains("different song"), "A song that needs a disc that isn't open: " + own);
            if (pictures != null) Snapshot(dialog, Path.Combine(pictures, "6c its song needs a disc.png"));
            Find<TextBox>(dialog, "NewSongSeed").Text = "4118"; Pump();
            Check(Find<TextBlock>(dialog, "NewSongStatus").Text == "", "Another number: nothing to say.");
            Click(Find<Button>(dialog, "NewSongCancel")); Wait(() => giving.IsCompleted);
            Check(((System.Collections.IEnumerable)Invoke(window, "Spyro2SongChoices", Spyro2Levels.All[1])!).Cast<object>().Any(r => r.ToString()!.Contains("4117") && r.ToString()!.Contains("also uses sounds from your Spyro: Year of the Dragon disc")), "Its Music list says so too.");
            games = NewSongGame.None;
            giving = window.MakeSpyro2NewSongAsync();
            Wait(() => window.OwnedWindows.Any(w => w.Name == "NewSongNoDisc"));
            var none = window.OwnedWindows.First(w => w.Name == "NewSongNoDisc"); Pump();
            if (pictures != null) Snapshot(none, Path.Combine(pictures, "7 no disc.png"));
            none.Close(); Wait(() => giving.IsCompleted);
            Check(giving.IsCompletedSuccessfully, "Without a disc it says to open one.");
            Console.WriteLine($"NEW_SONGS_UI_OK checks={checks}");
        }
        finally
        {
            SongPlayers.ForTesting = null; MainWindow.NewSongSoundsForTesting = null; MainWindow.NewSongWaveForTesting = null;
            MainWindow.YotdSourceForTesting = null; MainWindow.YotdOtherDiscsForTesting = null; MainWindow.Spyro2SourceForTesting = null;
            try { window?.Close(); Pump(); } catch { }
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>A picture of the whole editor with the button's tab open and the button in view.</summary>
    private static void Card(MainWindow window, string button, string path)
    {
        var at = Find<Button>(window, button);
        for (var up = at.GetLogicalParent(); up != null; up = up.GetLogicalParent()) 
        {
            if (up is TabItem tab) tab.IsSelected = true;
            if (up is Expander card) card.IsExpanded = true;
        }
        Pump(); window.CaptureRenderedFrame()?.Dispose(); at.BringIntoView(); Pump();
        Snapshot(window, path);
    }

    private static Window Dialog(MainWindow window)
    {
        Wait(() => window.OwnedWindows.Any(w => w.Name == "NewSongDialog"));
        Pump();
        return window.OwnedWindows.First(w => w.Name == "NewSongDialog");
    }
    private static void Snapshot(Window window, string path) { window.InvalidateVisual(); Pump(); Pump(); using var image = window.CaptureRenderedFrame(); image?.Save(path); }
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static T Get<T>(object from, string field) => (T)from.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(from)!;
    private static string Text(object from, string field) => Get<TextBlock>(from, field).Text ?? "";
    private static void Set(object on, string field, object? value) => on.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(on, value);
    private static object? Invoke(object on, string method, params object?[] args) => on.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)!.Invoke(on, args);
    private static void Pump() => Dispatcher.UIThread.RunJobs();
    private static void Wait(Func<bool> predicate, int seconds = 120, Func<string>? seen = null) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException("New songs window: waited too long. " + seen?.Invoke()); Thread.Sleep(5); } Pump(); }
}
