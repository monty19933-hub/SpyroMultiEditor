using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Spyro.Editor.App;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Music.NewSongs;

/// <summary>Step <c>newsongs</c> of <c>--showcase-film</c>: "Make a new song…" with the three real discs on every tab: the level's Look
/// tab, the window while a song plays (into a player that makes no sound), the song saved as a WAV file and used in the level.</summary>
internal static partial class ShowcaseFilm
{
    private sealed class NoSound : ISongPlayer
    {
        public int Played;
        public bool Playing { get; private set; }
        public string? Play(string wavePath) { Played++; Playing = true; return null; }
        public void Stop() => Playing = false;
        public event Action? Ended { add { } remove { } }
        public void Dispose() { }
    }

    private static bool NewSongs(string step)
    {
        if (step != "newsongs") return false;
        var player = new NoSound();
        SongPlayers.ForTesting = () => player;
        try
        {
            // (All three discs open before the first song: the same number with fewer games' sounds is another song.)
            OpenSpyro2("Glimmer"); OpenYotd("Sunny Villa");
            ToGame(EditorGame.Spyro1);
            var choose = (Task)Invoke(_w, "ChooseSourceDiscImageAsync")!; WaitTask(choose, 1800);
            OpenSpyro1("artisans");
            One("1 Spyro the Dragon", "LevelNewSong", _w.MakeNewSongForLevelAsync, NewSongMood.Meadow, NewSongEnergy.Calm, 4101, player, () => Status1());
            OpenSpyro2("Glimmer");
            One("2 Spyro 2", "Spyro2NewSong", _w.MakeSpyro2NewSongAsync, NewSongMood.Ice, NewSongEnergy.Medium, 4117, player, () => Status2());
            OpenYotd("Sunny Villa");
            One("3 Year of the Dragon", "YotdNewSong", () => _w.MakeYotdNewSongAsync(Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevels.All[1]), NewSongMood.Water, NewSongEnergy.Medium, 4138, player,
                () => Find<TextBlock>(_w, "YotdStatus").Text ?? "");
        }
        finally { SongPlayers.ForTesting = null; MainWindow.NewSongWaveForTesting = null; }
        return true;
    }

    private static void One(string name, string button, Func<Task> make, NewSongMood mood, NewSongEnergy energy, int number, NoSound player, Func<string> status)
    {
        Card(button, name + ", the tab.png");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var making = make();
        WaitFor(() => _w.OwnedWindows.Any(w => w.Name == "NewSongDialog"), 60);
        var dialog = _w.OwnedWindows.First(w => w.Name == "NewSongDialog");
        Settle(4);
        Find<ComboBox>(dialog, "NewSongMood").SelectedIndex = (int)mood; Find<ComboBox>(dialog, "NewSongEnergy").SelectedIndex = (int)energy;
        Find<TextBox>(dialog, "NewSongSeed").Text = number.ToString(); Settle(2);
        int before = player.Played;
        clock.Restart();
        Click(Find<Button>(dialog, "NewSongPlay")); WaitFor(() => player.Played > before, 300);
        double first = clock.Elapsed.TotalSeconds;
        clock.Restart();
        Click(Find<Button>(dialog, "NewSongAnother")); WaitFor(() => player.Played > before + 1, 300);
        double another = clock.Elapsed.TotalSeconds;
        Click(Find<Button>(dialog, "NewSongBack")); WaitFor(() => player.Played > before + 2, 300);
        Settle(4);
        Picture(dialog, name + ", the window.png");
        Say($"{name}: first song heard after {first:0.0} s, another after {another:0.0} s; {Find<TextBlock>(dialog, "NewSongStatus").Text}");
        string wave = Path.Combine(_out, $"{mood}-{number}-{energy}.wav".ToLowerInvariant());
        MainWindow.NewSongWaveForTesting = () => wave;
        Click(Find<Button>(dialog, "NewSongSave")); WaitFor(() => Find<TextBlock>(dialog, "NewSongStatus").Text?.StartsWith("Saved", StringComparison.Ordinal) == true, 300);
        Click(Find<Button>(dialog, "NewSongUse")); WaitFor(() => making.IsCompleted, 300);
        making.GetAwaiter().GetResult();
        Settle(10);
        Say($"{name}: {status()}");
        Card(button, name + ", used.png");
    }

    private static void Card(string button, string file)
    {
        var at = Find<Button>(_w, button);
        for (var up = at.GetLogicalParent(); up != null; up = up.GetLogicalParent())
        {
            if (up is TabItem tab) tab.IsSelected = true;
            if (up is Expander card) card.IsExpanded = true;
        }
        Settle(10); at.BringIntoView(); Settle(10);
        Picture(_w, file);
    }

    private static void Picture(Window window, string file) { window.InvalidateVisual(); Settle(3); using var image = window.CaptureRenderedFrame(); image?.Save(Path.Combine(_out, file)); }
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
}
