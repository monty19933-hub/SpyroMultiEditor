using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary><c>--spyro1-skies-lab &lt;out folder&gt; &lt;Spyro the Dragon disc&gt; &lt;Spyro 2 disc|-&gt; &lt;Year of the Dragon disc|-&gt;
/// [spyro2 plan] [yotd plan]</c> (lab, the discs): Spyro the Dragon's skies in the other games as the user gives them, on a
/// throwaway workspace. A plan is "level=sky,level=sky,level=look@seed" (Spyro 2 levels by name, Year of the Dragon levels by
/// index; a sky by Spyro the Dragon key; a look@seed makes a random level in that look, which brings its own sky): Look › Sky
/// for the first kind, Random Level Here for the second, then Create BIN. Writes the made games (for the emulator), the edits
/// and the status lines into the out folder.</summary>
internal static class Spyro1SkiesLab
{
    internal static void Run(string outFolder, string spyro1Disc, string? spyro2Disc, string? yotdDisc, string spyro2Plan, string yotdPlan)
    {
        Directory.CreateDirectory(outFolder);
        string root = Directory.CreateTempSubdirectory("spyro1-skies-").FullName;
        string previous = Environment.CurrentDirectory;
        File.Copy(Path.Combine(Environment.CurrentDirectory, "spyro-level-catalog.json"), Path.Combine(root, "spyro-level-catalog.json"));
        var log = new List<string>();
        void Say(string line) { Console.WriteLine(line); log.Add(line); }
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            var window = new MainWindow();
            window.Show(); Pump();
            ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Text = spyro1Disc;
            string games = Path.Combine(root, "made-games"); Directory.CreateDirectory(games);

            if (spyro2Disc != null)
            {
                Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), spyro2Disc); return Task.CompletedTask; };
                var open = ((MenuFlyout)Find<Button>(window, "Spyro2Menu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…");
                open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
                foreach (var step in spyro2Plan.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var (levelName, what) = (step[..step.IndexOf('=')], step[(step.IndexOf('=') + 1)..]);
                    var level = Spyro2Levels.Find(levelName);
                    Find<Button>(window, "Spyro2NavigatorLevel_" + level.Index).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Wait(() => window.Spyro2LevelForTesting?.Index == level.Index, 300);
                    if (what.Contains('@'))
                    {
                        string look = what[..what.IndexOf('@')]; long seed = long.Parse(what[(what.IndexOf('@') + 1)..]);
                        window.Spyro2GroundChoiceForTesting = () => new(new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = look }, null, Spyro2ObjectsOnNewGround.KeepStanding);
                        var ground = window.NewSpyro2GroundAsync(random: true); Wait(() => ground.IsCompleted, 1800);
                        window.Spyro2GroundChoiceForTesting = null;
                        Say($"Spyro 2 {level.Name}: random level in {look}: {Spyro2Status(window)}");
                    }
                    else
                    {
                        var s1 = Spyro1Skies.Find(what) ?? throw new ArgumentException("No Spyro the Dragon level " + what);
                        var row = window.Spyro2SkyChoices(level).Single(r => r.Spyro1Level == s1.Index);
                        var choose = window.ChooseSpyro2SkyAsync(level, row); Wait(() => choose.IsCompleted, 300);
                        Say($"Spyro 2 {level.Name}: Look › Sky {row.Text}: {Spyro2Status(window)}");
                    }
                    var sky = Spyro2OtherSkies.SkyOf(window.Spyro2EditsForTesting, level);
                    if (sky?.Game != OtherGameSky.Spyro1) throw new InvalidOperationException($"{level.Name} did not get a Spyro the Dragon sky.");
                    Say($"  {level.Name} holds {sky.Name}: {sky.Bytes().Length:N0} bytes, {Spyro2Sky.Decode(sky.Bytes()).Parts} parts");
                    File.WriteAllBytes(Path.Combine(outFolder, $"spyro2-{level.Index:00}.s2sky"), sky.Bytes());
                }
                MainWindow.Spyro2OutputFolderForTesting = games;
                var build = window.CreateSpyro2BinAsync(); Wait(() => build.IsCompleted, 1800);
                Say("Spyro 2 Create BIN: " + Spyro2Status(window));
                string bin = Path.ChangeExtension(window.Spyro2LastCueForTesting ?? throw new InvalidOperationException("No Spyro 2 game was made: " + Spyro2Status(window)), ".bin");
                Keep(bin, Path.Combine(outFolder, "skies-spyro2.bin"));
                File.WriteAllText(Path.Combine(outFolder, "skies-spyro2-edits.json"), window.Spyro2EditsForTesting.ToJson());
            }

            if (yotdDisc != null)
            {
                window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
                YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), yotdDisc);
                MainWindow.YotdDiscPickerForTesting = () => Task.CompletedTask;
                MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { Say("NOTICE " + h + ": " + t); return 0; };
                MainWindow.YotdOutputFolderForTesting = games;
                ((MenuFlyout)Find<Button>(window, "YotdMenu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Pump();
                foreach (var step in yotdPlan.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var (index, what) = (int.Parse(step[..step.IndexOf('=')]), step[(step.IndexOf('=') + 1)..]);
                    var level = YearOfTheDragonLevels.All[index];
                    Find<Button>(window, $"YotdNavigatorArea_{index}_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Wait(() => window.YotdAreaForTesting?.Key == $"{index:00}.0", 300);
                    if (what.Contains('@'))
                    {
                        string look = what[..what.IndexOf('@')]; long seed = long.Parse(what[(what.IndexOf('@') + 1)..]);
                        window.YotdGroundChoiceForTesting = () => new MainWindow.RandomLevelChoice(new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = look }, MainWindow.RandomLevelPlace.YotdGround);
                        var making = window.NewYotdGroundAsync(); Wait(() => making.IsCompleted, 1800);
                        window.YotdGroundChoiceForTesting = null;
                        Say($"Year of the Dragon {level.Name}: random level in {look}: {YotdStatus(window)}");
                    }
                    else
                    {
                        var s1 = Spyro1Skies.Find(what) ?? throw new ArgumentException("No Spyro the Dragon level " + what);
                        var row = window.YotdSkyChoices(level).Single(r => r.Game == OtherGameSky.Spyro1 && r.Level == s1.Index);
                        var choose = window.ChooseYotdSkyAsync(level, row); Wait(() => choose.IsCompleted, 300);
                        Say($"Year of the Dragon {level.Name}: Look › Sky {row.Text}: {YotdStatus(window)}");
                    }
                    var sky = window.YotdEditsForTesting.LookOf(index)?.Sky;
                    if (sky?.Game != OtherGameSky.Spyro1) throw new InvalidOperationException($"{level.Name} did not get a Spyro the Dragon sky.");
                    Say($"  {level.Name} holds {sky.Name}: {sky.Bytes().Length:N0} bytes, {Spyro2Sky.Decode(sky.Bytes()).Parts} parts");
                    File.WriteAllBytes(Path.Combine(outFolder, $"yotd-{index:00}.s2sky"), sky.Bytes());
                }
                Find<Button>(window, "YotdCreateBinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(() => !window.YotdBuildingForTesting && window.YotdLastCueForTesting != null, 1800);
                Say("Year of the Dragon Create BIN: " + YotdStatus(window));
                Keep(Path.ChangeExtension(window.YotdLastCueForTesting!, ".bin"), Path.Combine(outFolder, "skies-yotd.bin"));
                File.WriteAllText(Path.Combine(outFolder, "skies-yotd-edits.json"), window.YotdEditsForTesting.ToJson());
            }
            window.Close(); Pump();
            Console.WriteLine("SPYRO1_SKIES_LAB_OK");
        }
        finally
        {
            File.WriteAllLines(Path.Combine(outFolder, "spyro1-skies-lab.log"), log);
            MainWindow.Spyro2DiscPickerForTesting = null; MainWindow.Spyro2OutputFolderForTesting = null;
            MainWindow.YotdDiscPickerForTesting = null; MainWindow.YotdNoticeAnswerForTesting = null; MainWindow.YotdOutputFolderForTesting = null;
            Environment.CurrentDirectory = previous;
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static void Keep(string bin, string target)
    {
        File.Move(bin, target, overwrite: true);
        File.WriteAllText(Path.ChangeExtension(target, ".cue"), $"FILE \"{Path.GetFileName(target)}\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");
    }

    private static string Spyro2Status(MainWindow w) => Find<TextBlock>(w, "Spyro2Status").Text ?? "";
    private static string YotdStatus(MainWindow w) => Find<TextBlock>(w, "YotdStatus").Text ?? "";
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
