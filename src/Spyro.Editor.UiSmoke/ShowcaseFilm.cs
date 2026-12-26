using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab only (the owner's three discs; never in the gate): <c>--showcase-film &lt;out&gt; &lt;project&gt; &lt;steps&gt;</c> films the
/// editor for the 0.2 showcase video. It drives the real window headless (nothing on screen), one user action at a time,
/// and saves each moment as a picture of the window with any open dialog or menu drawn over it where it would stand,
/// plus a line in <c>&lt;out&gt;/&lt;step&gt;/shots.jsonl</c>: how long to hold it, a caption, and where the pointer goes and
/// clicks. The pointer and captions are drawn afterwards. Steps run on one copy of the project (<c>&lt;out&gt;/project</c>,
/// made from <c>project</c> the first time), so a later step sees an earlier step's work; the games made by Create BIN
/// are kept in <c>&lt;out&gt;/built/&lt;step&gt;</c> for the emulator. Run from the repository root.
/// <c>--showcase-music &lt;out&gt; &lt;Spyro the Dragon disc&gt; &lt;Spyro 2 disc&gt; &lt;Year of the Dragon disc&gt;</c> writes a few of the
/// games' songs as WAV files (decoded from the discs' XA music) for the video's background.</summary>
internal static partial class ShowcaseFilm
{
    private const int W = 1600, H = 900;
    private static string _out = "", _step = "";
    private static StreamWriter? _shots;
    private static int _n;
    private static MainWindow _w = null!;
    private static readonly List<string> Log = [];

    // ---------------------------------------------------------------------------------------------------------------
    // Music.

    internal static void Music(string outDir, string usa, string s2, string yotd)
    {
        Directory.CreateDirectory(outDir);
        void Wav(string name, IReadOnlyList<byte[]> sectors)
        {
            var left = new XaAudio.ChannelState(); var right = new XaAudio.ChannelState();
            var pcm = new short[XaAudio.FramesPerSector * 2];
            using var fs = File.Create(Path.Combine(outDir, name + ".wav"));
            using var bw = new BinaryWriter(fs);
            int bytes = sectors.Count * XaAudio.FramesPerSector * 4;
            bw.Write("RIFF"u8); bw.Write(36 + bytes); bw.Write("WAVE"u8); bw.Write("fmt "u8); bw.Write(16); bw.Write((short)1); bw.Write((short)2);
            bw.Write(XaAudio.SampleRate); bw.Write(XaAudio.SampleRate * 4); bw.Write((short)4); bw.Write((short)16); bw.Write("data"u8); bw.Write(bytes);
            foreach (var sector in sectors) { XaAudio.DecodeSector(sector, ref left, ref right, pcm); foreach (short v in pcm) bw.Write(v); }
            Console.WriteLine($"music {name}: {sectors.Count} sectors, {sectors.Count * XaAudio.FramesPerSector / (double)XaAudio.SampleRate:0.0} s");
        }
        foreach (var (track, name) in new[] { (2, "s1-stone-hill"), (0, "s1-artisans"), (34, "s1-dream-weavers"), (32, "s1-dark-hollow") })
            Wav(name, Spyro1Music.Read(usa, track));
        var disc2 = new Spyro2Disc(s2, false);
        foreach (var (level, name) in new[] { ("Glimmer", "s2-glimmer"), ("Summer Forest", "s2-summer-forest"), ("Autumn Plains", "s2-autumn-plains") })
            if (Spyro2Music.All.FirstOrDefault(s => s.Name.Contains(level, StringComparison.Ordinal)) is { } song) Wav(name, Spyro2Music.SongSectors(disc2, song));
        var disc3 = new YearOfTheDragonDisc(yotd);
        foreach (var (level, name) in new[] { ("Sunny Villa", "y3-sunny-villa"), ("Sunrise Spring", "y3-sunrise-spring"), ("Midday Garden", "y3-midday-garden") })
            if (YearOfTheDragonDisc.LevelSongs.FirstOrDefault(s => s.Name == level) is { } song) Wav(name, disc3.LevelSong(song));
        Console.WriteLine("SHOWCASE_MUSIC_OK " + outDir);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Filming.

    internal static void Run(string outDir, string template, string steps)
    {
        _out = Path.GetFullPath(outDir);
        Directory.CreateDirectory(_out);
        string project = Path.Combine(_out, "project");
        if (!Directory.Exists(project))
        {
            var copy = Process.Start(new ProcessStartInfo("cp", ["-Rc", Path.GetFullPath(template), project]) { UseShellExecute = false })!;
            copy.WaitForExit();
            if (copy.ExitCode != 0) throw new IOException("Could not copy the project.");
        }
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", project);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        Environment.CurrentDirectory = project;
        // (A fresh project has no settings yet: the discs then come from SHOWCASE_USA / _S2 / _YOTD, opened by the film itself.)
        string Disc(string file, string env) => File.Exists(Path.Combine(project, "_local", "settings", file))
            ? JsonDocument.Parse(File.ReadAllText(Path.Combine(project, "_local", "settings", file))).RootElement.GetProperty("imagePath").GetString()!
            : Environment.GetEnvironmentVariable(env) ?? throw new IOException("No disc for " + file);
        string usa = Disc("source-disc.json", "SHOWCASE_USA"), s2 = Disc("spyro2-disc.json", "SHOWCASE_S2"), yotd = Disc("year-of-the-dragon-disc.json", "SHOWCASE_YOTD");
        _w = new MainWindow { Width = W, Height = H };
        _w.Show(); Pump();
        if (S > 1) { _w.SetRenderScaling(S); Settle(4); }
        _w.OpenPathOverrideForTesting = _ => { };
        if (Environment.GetEnvironmentVariable("SHOWCASE_FRESH") != "1") { Get<TextBox>(_w, "_discImagePathBox").Text = usa; Pump(); }
        _w.SourceDiscFilePickerOverrideForTesting = () => Task.FromResult<string?>(usa);
        _usa = usa; _s2 = s2; _yotd = yotd; _project = project;
        MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(_w, "_workspace"), s2); return Task.CompletedTask; };
        MainWindow.YotdDiscPickerForTesting = () => { YearOfTheDragonDiscLocator.Configure(Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(_w, "_workspace"), yotd); return Task.CompletedTask; };
        MainWindow.Spyro2OutputFolderForTesting = Path.Combine(_out, "built", "spyro2");
        MainWindow.YotdOutputFolderForTesting = Path.Combine(_out, "built", "yotd");
        int failures = 0;
        foreach (string step in steps.Split(','))
        {
            Begin(step);
            var clock = Stopwatch.StartNew();
            try
            {
                switch (step)
                {
                    case "intro": Intro(); break;
                    case "edit": Edit(); break;
                    case "s1random": S1Random(); break;
                    case "s1bin": S1Bin(); break;
                    case "s2content": S2Content(); break;
                    case "s2bin": S2Bin("hurt"); break;
                    case "s2game": S2Game(); break;
                    case "s2gamebin": S2Bin("allnew"); break;
                    case "y3content": Y3Content(); break;
                    case "y3game": Y3Game(); break;
                    case "y3gamebin": Y3Bin(); break;
                    case "s1game": S1Game(); break;
                    case "s1lake": S1Lake(); break;
                    case "s1lava": S1Lava(); break;
                    case "s1powers": S1Powers(); break;
                    case "s2content2": S2Content2(); break;
                    case "s2random": S2Random(); break;
                    case "s2crystal": S2Crystal(); break;
                    case "y3content2": Y3Content2(); break;
                    case "y3bin2": Y3Bin(); break;
                    case "y3game2": Y3Game2(); break;
                    case "s1game2": S1Game2(); break;
                    default: if (Tutorial(step) || Tutorial101(step) || FixEdit(step) || NewSongs(step)) break; throw new ArgumentException("Unknown step " + step);
                }
                Say($"STEP {step} done in {clock.Elapsed.TotalMinutes:0.0} min");
            }
            catch (Exception e)
            {
                failures++;
                Say($"STEP {step} FAILED after {clock.Elapsed.TotalMinutes:0.0} min: {e}");
                try { ShotRaw(3, "(failed here)"); } catch { }
            }
            finally { _shots?.Dispose(); _shots = null; File.AppendAllLines(Path.Combine(_out, "film.log"), Log); Log.Clear(); }
        }
        try { _w.Close(); Pump(); } catch { }
        Console.WriteLine(failures == 0 ? "SHOWCASE_FILM_OK " + _out : $"SHOWCASE_FILM_FAILED {failures}");
    }

    private static void Begin(string step)
    {
        _step = step;
        string dir = Path.Combine(_out, "shots", step);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        _shots = new StreamWriter(Path.Combine(dir, "shots.jsonl")) { AutoFlush = true };
        _n = 0;
        Say("STEP " + step);
    }

    private static void Say(string line) { Console.WriteLine(line); Log.Add(DateTime.Now.ToString("HH:mm:ss ") + line); }

    // ---- Step: the three tabs, one editor; the shared menus.
    private static void Intro()
    {
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("stonehill");
        Shot(3.5, "One editor for all three Spyro games");
        Click(Find<Button>(_w, "GameTabSpyro2"), 2.0, "Spyro 2: Ripto's Rage!");
        OpenSpyro2("Summer Forest");
        Shot(2.5, "Spyro 2: Ripto's Rage!");
        Click(Find<Button>(_w, "GameTabYotd"), 2.0, "Spyro: Year of the Dragon");
        OpenYotd("Sunny Villa");
        Shot(2.5, "Spyro: Year of the Dragon");
        Click(Find<Button>(_w, "GameTabSpyro1"), 1.5, "Spyro the Dragon");
        // The same Create ▾ and ☰ on every tab.
        foreach (var (game, create, menu) in new[] { (EditorGame.Spyro1, "EditorCreateMenu", "EditorFileMenu"), (EditorGame.Spyro2, "Spyro2CreateMenu", "Spyro2Menu"), (EditorGame.YearOfTheDragon, "YotdCreateMenu", "YotdMenu") })
        {
            ToGame(game);
            MenuShot(Find<Button>(_w, create), 2.4, "The same Create ▾ menu on every tab");
            MenuShot(Find<Button>(_w, menu), 2.0, "…and the same ☰ menu");
        }
        ToGame(EditorGame.Spyro1);
        // The five task tabs.
        foreach (var field in new[] { "_modernTerrainWorkspaceTab", "_modernObjectWorkspaceTab", "_modernLevelWorkspaceTab", "_modernLinksWorkspaceTab", "_modernGameWorkspaceTab" })
        {
            var tab = Get<TabItem>(_w, field);
            Point(tab); tab.IsSelected = true; Settle(4);
            Shot(1.3, "Ground · Objects · Look · Links · Game", click: true);
        }
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(2);
    }

    // ---- Step: Spyro the Dragon object editing (Town Square).
    private static void Edit()
    {
        ToGame(EditorGame.Spyro1);
        OpenSpyro1(Environment.GetEnvironmentVariable("SHOWCASE_EDIT_LEVEL") ?? "townsquare");
        var view = Get<EditorViewport>(_w, "_viewport");
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(2);
        // Select a gem near the start.
        var gem = view.Mobys.Where(m => m.TreasureValue > 0 && !m.IsRemoved).OrderBy(m => Math.Abs(m.Position.X - view.Mobys.Average(o => o.Position.X)) + Math.Abs(m.Position.Y - view.Mobys.Average(o => o.Position.Y))).First();
        view.SelectMoby(gem, true); Settle(8);
        var at = Project(view, gem.Position.X, gem.Position.Y, gem.Position.Z);
        Shot(1.6, "Click an object to select it", at, click: true);
        Click(Find<Button>(_w, "ViewportActionButton"), 1.2, "Frame Selection");
        at = Project(view, gem.Position.X, gem.Position.Y, gem.Position.Z);
        Shot(2.8, "Click an object to select it", at, click: true);
        // Move it, a little at a time (as a drag would).
        for (int i = 0; i < 16; i++)
        {
            Invoke(_w, "NudgeSelectedMoby", 4f, 2f, 0f); Settle(1);
            var g = Sel();
            ShotRaw(1.0 / 15, "Drag it to move it", g == null ? null : Project(view, g.Position.X, g.Position.Y, g.Position.Z), false);
        }
        Shot(1.2, "Drag it to move it");
        // Copy and paste.
        var copy = Get<Button>(_w, "_objectCopyButton");
        Click(copy, 1.2, "Copy and paste");
        Invoke(_w, "CopySelectedMoby"); Settle(2);
        var paste = Get<Button>(_w, "_objectPasteButton");
        Point(paste);
        var pasted = (Task)Invoke(_w, "PasteMobyClipboardAtViewportAsync", new Avalonia.Point(view.Bounds.Width * 0.58, view.Bounds.Height * 0.62))!;
        WaitTask(pasted, 120); Settle(6);
        Shot(2.0, "Copy and paste", click: true);
        // Remove, then undo.
        var remove = Get<Button>(_w, "_objectRemoveButton");
        Point(remove);
        Invoke(_w, "RemoveSelectedMoby"); Settle(6);
        Shot(2.0, "Remove…", click: true);
        var undo = Get<Button>(_w, "_objectUndoRemoveButton");
        Point(undo);
        Invoke(_w, "UndoLastRemovedMoby"); Settle(6);
        Shot(2.0, "…and Undo", click: true);
        // Add Object: every game's objects.
        var libraryButton = Find<Button>(_w, "UniversalMobyLibraryButton");
        Point(libraryButton);
        var shown = (Task)Invoke(_w, "ShowUniversalMobyLibraryAsync", _w, null, null)!;
        var library = WaitWindow(w => w.Title?.StartsWith("Add object", StringComparison.Ordinal) == true, 300);
        WaitFor(() => Find<ListBox>(library, "UniversalMobyList").ItemCount > 150, 300); Settle(6);
        Shot(2.6, "Add Object: the objects of all three games", click: true);
        var cats = Find<ListBox>(library, "UniversalMobyCategories");
        object? Cat(string word) => cats.Items.Cast<object?>().FirstOrDefault(c => c?.ToString()?.Contains(word, StringComparison.Ordinal) == true);
        var list = Find<ListBox>(library, "UniversalMobyList");
        foreach (var (word, caption) in new[] { ("Year of the Dragon", "Year of the Dragon's objects in Spyro the Dragon"), ("Spyro 2", "Spyro 2's objects in Spyro the Dragon") })
        {
            if (Cat(word) is { } c) { Point(cats.ContainerFromItem(c) as Control ?? cats, library); cats.SelectedItem = c; }
            else { Find<TextBox>(library, "UniversalMobySearch").Text = word; }
            Settle(8);
            Shot(2.4, caption, click: true);
        }
        // Pick one of Spyro 2's (a gem holder or creature) and add it near the selection.
        var entry = list.Items.Cast<object?>().FirstOrDefault(i => i?.ToString() is { } s && (s.Contains("Fodder", StringComparison.OrdinalIgnoreCase) || s.Contains("pot", StringComparison.OrdinalIgnoreCase) || s.Contains("vase", StringComparison.OrdinalIgnoreCase)))
                    ?? list.Items.Cast<object?>().FirstOrDefault();
        if (entry != null)
        {
            Point(list.ContainerFromItem(entry) as Control ?? list, library);
            list.SelectedItem = entry; Settle(10);
            Shot(2.8, "Its picture and what it does", click: true);
            var add = Find<Button>(library, "UniversalMobyAddHere");
            Point(add, library);
            Say("adding " + entry);
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        else library.Close();
        WaitTask(shown, 300); Settle(10);
        if (Sel() is { } added) _pointer = Project(view, added.Position.X, added.Position.Y, added.Position.Z);
        Shot(2.6, "Added: Spyro 2's gem jar, its gem sized for this game", click: false);
        var saved = (Task<bool>)Invoke(_w, "SaveCurrentEditsAsync", new object?[] { null })!;
        WaitTask(saved, 120); Settle(4);
        Shot(1.5, "Saved");
    }

    // ---- Step: Random Level (Spyro the Dragon) in Stone Hill's place.
    private static void S1Random()
    {
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("stonehill");
        var create = Find<Button>(_w, "EditorCreateMenu");
        MenuShot(create, 1.8, "Create ▾ › Random Level…", pick: ShellMenuWords.RandomLevel);
        var task = (Task)Invoke(_w, "RandomLevelAsync")!;
        var dialog = WaitWindow(w => w.Name == "RandomLevelDialog", 300);
        WaitPreview(dialog, "RandomLevel");
        Shot(3.0, "Random Level: a whole new level, like Insomniac's own");
        long seed = long.Parse(Environment.GetEnvironmentVariable("SHOWCASE_S1_SEED") ?? "20261129");
        // Kind (the first one that reads like a valley/meadow), with houses, castle walls, lakes, a supercharge track.
        var kind = Find<ComboBox>(dialog, "RandomLevelKind");
        string wantKind = Environment.GetEnvironmentVariable("SHOWCASE_S1_KIND") ?? "Clearings";
        int k = Enumerable.Range(0, kind.ItemCount).FirstOrDefault(i => (kind.Items[i] as ComboBoxItem)?.Content?.ToString()?.Contains(wantKind, StringComparison.OrdinalIgnoreCase) == true, -1);
        if (k >= 0) { Point(kind, dialog); kind.SelectedIndex = k; Settle(3); Shot(1.6, "Pick a kind of level", click: true); }
        foreach (var (name, caption) in new[] { ("RandomLevelHouses", "The games' own buildings and trees"), ("RandomLevelSwim", "Lakes to swim in"), ("RandomLevelSupercharge", "A supercharge track down to a metal chest") })
        {
            var box = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == name);
            if (box == null) { Say("no " + name); continue; }
            Point(box, dialog); box.IsChecked = true; Settle(2);
            Shot(1.6, caption, click: true);
        }
        var paths = Find<ComboBox>(dialog, "RandomLevelPaths");
        Point(paths, dialog); Settle(1);
        Shot(1.6, "Paths, or no paths: as the real levels have them", click: true);
        var seedBox = Find<TextBox>(dialog, "RandomLevelSeed");
        Point(seedBox, dialog); seedBox.Text = seed.ToString(); Settle(2);
        Shot(1.2, "A seed: the same seed makes the same level", click: true);
        var rebuild = Find<Button>(dialog, "RandomLevelRebuild");
        Point(rebuild, dialog);
        rebuild.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Shot(0.8, "Making it…", click: true);
        WaitPreview(dialog, "RandomLevel");
        Say("preview: " + Find<TextBlock>(dialog, "RandomLevelSummary").Text);
        Shot(4.0, "The plan: rooms, paths, lakes, the track");
        // In place of Stone Hill.
        var place = Find<ComboBox>(dialog, "RandomLevelPlace");
        int p = Enumerable.Range(0, place.ItemCount).FirstOrDefault(i => place.Items[i]?.ToString()?.Contains("Stone Hill", StringComparison.Ordinal) == true, 0);
        place.SelectedIndex = p; Settle(2);
        var make = Find<Button>(dialog, "RandomLevelMake");
        Point(make, dialog);
        Shot(1.4, "Make it, in Stone Hill's place", click: true);
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 1200, "Making the level…", w =>
        {
            if (w.Name == "RandomLevelReadyDialog")
            {
                Settle(4);
                Say("ready: " + (w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "RandomLevelReadySummary")?.Text ?? ""));
                Shot(4.0, "Ready: a new Stone Hill");
                var ok = Find<Button>(w, "RandomLevelReadyOk"); Point(ok, w); Shot(0.8, null, click: true);
                ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return true;
            }
            return false;
        });
        Settle(20); WaitIdle();
        Say("status: " + Status1());
        var made = _w.LastRandomLevelForTesting;
        if (made != null)
        {
            Say("summary: " + made.Report.Summary);
            File.WriteAllText(Path.Combine(_out, "s1-random-scene.json"), JsonSerializer.Serialize(made.Scene));
        }
        var view = Get<EditorViewport>(_w, "_viewport");
        view.SetViewMode(ViewportViewMode.Fly3D); view.RefreshFlyCameraForLoadedLevel(); Settle(10);
        Shot(2.2, "The new level in the editor");
        // Random objects: gems, chests, creatures, a metal chest at the track's foot, and other games' collectibles.
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(4);
        var card = Find<Control>(_w, "RandomObjectsCard");
        card.BringIntoView(); Settle(4);
        Get<NumericUpDown>(_w, "_randomObjectsTreasure").Value = 400;
        Get<NumericUpDown>(_w, "_randomObjectsOrbs").Value = 2;
        Get<NumericUpDown>(_w, "_randomObjectsYotdEggs").Value = 2;
        Settle(3);
        Point(Get<NumericUpDown>(_w, "_randomObjectsOrbs"));
        Shot(2.4, "Random objects: with Spyro 2 orbs and Year of the Dragon eggs too", click: true);
        var randomize = Find<Button>(_w, "RandomObjectsRandomize");
        Point(randomize);
        var choice = Invoke(_w, "ReadRandomObjectsChoice");
        var placing = (Task)Invoke(_w, "RandomizeObjectsAsync", choice)!;
        WaitBusy(placing, 1800, "Placing objects…", _ => false);
        Settle(10);
        Say("random objects: " + Status1());
        Say("placed: " + string.Join(", ", _w.LastRandomObjects.Select(p => $"{p.Value} {p.Key}")));
        Shot(2.6, "Gems, chests, creatures: placed as Insomniac placed theirs", click: true);
        // A gem near the start pushed into the floor: the check at Create BIN finds it.
        var mobys = view.Mobys.Where(m => !m.IsRemoved && m.TreasureValue > 0).ToList();
        var spawn = made?.Scene.Spawn;
        if (spawn != null && mobys.Count > 0)
        {
            var gem = mobys.OrderBy(m => Math.Abs(m.Position.X - spawn.Value.X) + Math.Abs(m.Position.Y - spawn.Value.Y)).Skip(2).First();
            view.SelectMoby(gem, true); Settle(6);
            Invoke(_w, "NudgeSelectedMoby", 0f, 0f, -36f); Settle(8);
            Shot(2.4, "Say a gem ends up half in the floor…", Project(view, gem.Position.X, gem.Position.Y, gem.Position.Z), click: true);
        }
        var save = (Task<bool>)Invoke(_w, "SaveFreshSceneAsync")!;
        WaitTask(save, 300); Settle(4);
        var scene = _w.FreshSceneForTesting;
        if (scene != null)
        {
            var vs = scene.Surfaces.SelectMany(f => f.Vertices).ToList();
            var xs = vs.Select(v => (double)v.X).Order().ToList(); var ys = vs.Select(v => (double)v.Y).Order().ToList(); var zs = vs.Select(v => (double)v.Z).Order().ToList();
            _orbitBox = (xs[xs.Count / 2], ys[ys.Count / 2], zs[zs.Count / 2], Math.Max(xs[(int)(xs.Count * 0.95)] - xs[(int)(xs.Count * 0.05)], ys[(int)(ys.Count * 0.95)] - ys[(int)(ys.Count * 0.05)]));
            Orbit(view, "The games' own buildings and trees, natural hills, matching textures, a lake", 7.0);
            _orbitBox = null;
            view.RefreshFlyCameraForLoadedLevel(); Settle(6);
        }
        if (scene != null)
        {
            File.WriteAllText(Path.Combine(_out, "s1-random-scene.json"), JsonSerializer.Serialize(scene));
            var design = scene.Design ?? [];
            var tops = design.Where(d => d.Kind == Spyro.Editor.Core.Generation.SuperchargeRules.TrackSpot).ToList();
            var tracks = tops.Select(t => (t, c: design.FirstOrDefault(c => c.Kind == Spyro.Editor.Core.Generation.SuperchargeRules.ChestSpot && c.Room == t.Room)))
                .Where(x => x.c != null).Select(x => new { top = new[] { x.t.At.X, x.t.At.Y, x.t.At.Z }, chest = new[] { x.c!.At.X, x.c.At.Y, x.c.At.Z }, room = x.t.Room }).ToList();
            File.WriteAllText(Path.Combine(_out, "s1-supercharge.json"), JsonSerializer.Serialize(new { name = scene.Name, spawn = new[] { scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z }, tracks }));
            Say($"scene {scene.Name}: {tracks.Count} supercharge tracks");
        }
    }

    // ---- Step: Create BIN for Spyro the Dragon (grounding check + Fix It), New Game in the new level.
    private static void S1Bin()
    {
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("stonehill");
        var badge = Find<Button>(_w, "ExportCheckBadge");
        Point(badge);
        var check = (Task)Invoke(_w, "ShowBuildSafetyInspectorAsync")!;
        var inspector = WaitWindow(w => w.Title == "Export Check", 300, check);
        if (inspector != null)
        {
            Settle(10);
            Shot(3.0, "The export check: ready to play?", click: true);
            inspector.Close(); Settle(2);
        }
        WaitTask(check, 300);
        MainWindow.GroundingWindowEvenHeadlessForTesting = true;
        try
        {
            var button = Get<Button>(_w, "_toolbarCreateBinButton");
            Point(button);
            Shot(1.0, "Create BIN", click: true);
            var made = (Task)Invoke(_w, "CreateObjectTestBinAsync")!;
            WaitBusy(made, 2400, "Making the game…", w =>
            {
                if (w.Name == "ProjectExportScope")
                {
                    Settle(4);
                    var start = Find<ComboBox>(w, "ExportStartLevel");
                    int i = Enumerable.Range(0, start.ItemCount).FirstOrDefault(j => start.Items[j]?.ToString() is { } s && s != "Artisans", 0);
                    start.SelectedIndex = i; Settle(2);
                    Shot(2.6, "New Game starts in the new level");
                    var go = Find<Button>(w, "ExportCreate"); Point(go, w); Shot(0.8, null, click: true);
                    go.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return true;
                }
                if (w.Name == "GroundingNotice")
                {
                    Settle(4);
                    Say("grounding: " + string.Join(" ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
                    Shot(4.0, "The grounding check: an object not standing on the floor");
                    var fix = Find<Button>(w, "GroundingButton0"); Point(fix, w); Shot(1.0, "Fix It", click: true);
                    fix.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return true;
                }
                return false;
            });
        }
        finally { MainWindow.GroundingWindowEvenHeadlessForTesting = false; }
        Settle(6);
        Say("status: " + Status1());
        if (_w.FixItVisibleForTesting)
        {
            var fixIt = Find<Button>(_w, "FixItForMe");
            Point(fixIt);
            Shot(4.0, "Create BIN stopped and says why: Fix It For Me puts it right", click: false);
            Shot(0.8, "Fix It For Me", click: true);
            var repair = _w.ApplyPendingRepairForTestingAsync();
            WaitBusy(repair, 3600, "Fix It For Me: making the game…", w =>
            {
                if (w.Name != "LeftOutWindow") return false;
                Settle(6);
                Shot(5.0, "Made: Fix It For Me left out what didn't fit, and says so");
                var ok = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string) is "OK" or "Close" or "Done");
                if (ok != null) ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); else w.Close();
                return true;
            });
            Settle(6);
        }
        string? cue = (string?)Get<object?>(_w, "_createdGameCue") ?? (string?)Get<object?>(_w, "_lastExportedCuePath");
        Say("status: " + Status1());
        Say("cue: " + cue);
        if (cue != null && File.Exists(cue)) Keep(cue, "s1");
        Shot(3.0, "Made: a game to play in any emulator");
    }

    // ---- Step: Spyro 2 tab: other games' objects, songs and skies, collectibles, Spyro the Dragon's deadly water.
    private static void S2Content()
    {
        ToGame(EditorGame.Spyro2);
        OpenSpyro2("Summer Forest");
        var view = Find<EditorViewport>(_w, "Spyro2Viewport");
        // Add Object from the other games.
        TabTo("Spyro2WorkspaceTabs", 1);
        var addButton = Find<Button>(_w, "Spyro2AddObject");
        Point(addButton);
        MainWindow.Spyro2NoticeAnswerForTesting = (_, _, _) => 0;
        var shown = _w.ShowSpyro2AddObjectAsync();
        var dialog = WaitWindow(w => w.Name == "Spyro2AddObjectDialog", 120);
        Settle(6);
        Shot(2.0, "Spyro 2's Add Object", click: true);
        var source = Find<ComboBox>(dialog, "Spyro2AddObjectLevel");
        var list = Find<ListBox>(dialog, "Spyro2AddObjectList");
        foreach (var (index, caption) in new[] { (0, "Spyro the Dragon's objects in Spyro 2"), (30, "Year of the Dragon's objects in Spyro 2") })
        {
            Point(source, dialog); source.SelectedIndex = index;
            WaitFor(() => list.ItemCount > 0, 300); Settle(8);
            Shot(2.6, caption, click: true);
        }
        // A Spyro the Dragon gnorc.
        source.SelectedIndex = 0; WaitFor(() => list.ItemCount > 0, 300); Settle(4);
        var gnorc = list.Items.Cast<object?>().FirstOrDefault(i => i?.ToString()?.Contains("Gnorc", StringComparison.Ordinal) == true) ?? list.Items.Cast<object?>().First();
        Point(list.ContainerFromItem(gnorc!) as Control ?? list, dialog); list.SelectedItem = gnorc; Settle(4);
        Shot(1.8, "A gnorc from Spyro the Dragon", click: true);
        var confirm = Find<Button>(dialog, "Spyro2AddObjectConfirm");
        Point(confirm, dialog);
        confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitTask(shown, 600); Settle(10);
        Shot(2.4, "Added to Summer Forest", click: true);
        Say("status: " + Status2());
        // Collectibles of the other games: a dragon and a dragon egg (counted in Spyro 2's Guidebook).
        foreach (var (kind, caption) in new[] { (Spyro2ObjectiveKind.Dragon, "Spyro the Dragon's dragon, counted in Spyro 2's Guidebook"), (Spyro2ObjectiveKind.YotdEgg, "A Year of the Dragon egg, counted too") })
        {
            var t = _w.AddSpyro2ObjectiveAsync(kind); WaitTask(t, 600); Settle(10);
            Say("status: " + Status2());
            Shot(2.6, caption);
        }
        // Songs and skies from the other games (Look tab).
        TabTo("Spyro2WorkspaceTabs", 2);
        var song = Find<ComboBox>(_w, "Spyro2Song");
        int si = Enumerable.Range(0, song.ItemCount).FirstOrDefault(i => (song.Items[i] as ComboBoxItem)?.Content?.ToString()?.Contains("Dark Hollow", StringComparison.Ordinal) == true, -1);
        if (si < 0) si = Enumerable.Range(0, song.ItemCount).FirstOrDefault(i => (song.Items[i] as ComboBoxItem)?.Content?.ToString()?.Contains("Stone Hill", StringComparison.Ordinal) == true, -1);
        Point(song);
        if (si >= 0) { song.SelectedIndex = si; Settle(6); }
        Shot(2.6, "A song from Spyro the Dragon", click: true);
        var sky = Find<ComboBox>(_w, "Spyro2Sky");
        Point(sky);
        var level = _w.Spyro2LevelForTesting!;
        var choice = _w.Spyro2SkyChoices(Spyro2Levels.All[level.Index]).Where(c => c.Unavailable == null && c.YotdLevel != null).Cast<object?>().FirstOrDefault(c => ((MainWindow.Spyro2SkyChoice)c!).Text.Contains("Sunny Villa", StringComparison.Ordinal))
                     ?? _w.Spyro2SkyChoices(Spyro2Levels.All[level.Index]).Where(c => c.Unavailable == null && c.YotdLevel != null).Cast<object?>().FirstOrDefault();
        if (choice != null) { var t = (Task)Invoke(_w, "ChooseSpyro2SkyAsync", Spyro2Levels.All[level.Index], choice)!; WaitTask(t, 600); Settle(10); }
        Shot(3.0, "…and a sky from Year of the Dragon", click: true);
        Fly(view, "Summer Forest with Year of the Dragon's sky", 4.0);
        // Spyro the Dragon's Dark Hollow as Glimmer's ground: its deadly water stays deadly.
        OpenSpyro2("Glimmer");
        _w.Spyro2GroundChoiceForTesting = () => new(null, "darkhollow", Spyro2ObjectsOnNewGround.KeepStanding);
        var put = (Task)Invoke(_w, "NewSpyro2GroundAsync", false, null, false)!;
        WaitBusy(put, 900, "Putting Dark Hollow in Glimmer's place…", _ => false);
        _w.Spyro2GroundChoiceForTesting = null;
        Settle(12);
        Say("status: " + Status2());
        Shot(3.0, "Spyro the Dragon's Dark Hollow as Glimmer: its water still costs a life");
        Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), "Dark Hollow in Spyro 2", 4.0);
        MainWindow.Spyro2NoticeAnswerForTesting = null;
    }

    private static void S2Bin(string tag)
    {
        ToGame(EditorGame.Spyro2);
        if (_w.Spyro2LevelForTesting == null) OpenSpyro2("Summer Forest");
        MainWindow.Spyro2NoticeAnswerForTesting = (h, t, b) => { Say("  notice " + h + ": " + t); return 0; };
        MainWindow.Spyro2ProblemsForTesting = p => Say("  Spyro 2 Create BIN stopped: " + string.Join(" | ", p));
        MainWindow.GroundingAnswerForTesting = (text, _) => { Say("  grounding: " + text); return 0; };
        try
        {
            var badge = Find<Button>(_w, "Spyro2CheckBadge");
            Point(badge);
            var c = _w.CheckSpyro2Async(false); WaitTask(c, 900); Settle(4);
            Shot(2.0, "Checked: ready to play", click: true);
            var button = Find<Button>(_w, "Spyro2CreateBinButton");
            Point(button);
            Shot(0.8, "Create BIN", click: true);
            var made = (Task)Invoke(_w, "CreateSpyro2BinAsync")!;
            WaitBusy(made, 2400, "Making the game…", _ => false);
            Settle(6);
            Say("status: " + Status2());
            if (_w.Spyro2LastCueForTesting is { } cue && File.Exists(cue)) Keep(cue, "s2-" + tag);
            Shot(2.6, "Made");
        }
        finally { MainWindow.Spyro2NoticeAnswerForTesting = null; MainWindow.Spyro2ProblemsForTesting = null; MainWindow.GroundingAnswerForTesting = null; }
    }

    // ---- Step: Spyro 2 Random Game, everything new, with fly-ins, power-ups, the extra homeworld.
    private static void S2Game()
    {
        ToGame(EditorGame.Spyro2);
        OpenSpyro2("Summer Forest");
        MenuShot(Find<Button>(_w, "Spyro2CreateMenu"), 1.8, "Create ▾ › Random Game…", pick: "Random Game…");
        var task = _w.Spyro2RandomGameAsync();
        var dialog = WaitWindow(w => w.Name == "Spyro2RandomGameDialog", 120);
        Settle(6);
        Shot(3.0, "Spyro 2: Random Game");
        void Tick(string name, string caption)
        {
            var box = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == name);
            if (box == null) { Say("no " + name); return; }
            Point(box, dialog); box.IsChecked = true; Settle(3);
            Shot(1.8, caption, click: true);
        }
        Tick("Spyro2RandomGameEverything", "Everything new: every level and homeworld");
        Tick("Spyro2RandomGameFlyIn", "Fly-ins, like Spyro the Dragon's");
        if (Environment.GetEnvironmentVariable("SHOWCASE_S2_POWERS") != "0") Tick("Spyro2RandomGamePowers", "Power-ups, and power shrines in Winter Tundra");
        if (Environment.GetEnvironmentVariable("SHOWCASE_S2_EXTRA") != "0") Tick("Spyro2RandomGameExtraHomeworld", "An extra homeworld");
        var seed = Find<TextBox>(dialog, "Spyro2RandomGameSeed");
        Point(seed, dialog); seed.Text = Environment.GetEnvironmentVariable("SHOWCASE_S2_SEED") ?? "20261124"; Settle(2);
        Shot(1.4, "A seed", click: true);
        var make = Find<Button>(dialog, "Spyro2RandomGameMake");
        Point(make, dialog); Shot(1.0, "Make", click: true);
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 4 * 3600, "Making every level new… (sped up)", w =>
        {
            if (w.Name == "Spyro2Notice")
            {
                Settle(6);
                string text = string.Join("\n", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text));
                Say("notice: " + text);
                Shot(7.0, "Checked: this game can be finished, every reward placed");
                Find<Button>(w, "Spyro2NoticeButton0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return true;
            }
            return false;
        });
        Settle(10);
        Say("status: " + Status2());
        Shot(3.0, "Every level new");
        OpenSpyro2("Summer Forest");
        Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), "A new Summer Forest, every doorway kept", 5.0);
        // The fly-in card on the Look tab.
        TabTo("Spyro2WorkspaceTabs", 2);
        if (_w.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == "Spyro2FlyIn") is { } fly) { Point(fly); Settle(2); Shot(2.2, "Fly-in on"); }
        OpenSpyro2("Winter Tundra");
        Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), "Winter Tundra: power shrines", 4.0);
    }

    // ---- Step: Year of the Dragon tab: a gnorc, other games' collectibles, a Spyro 2 song.
    private static void Y3Content()
    {
        ToGame(EditorGame.YearOfTheDragon);
        OpenYotd("Sunny Villa");
        TabTo("YotdWorkspaceTabs", 1);
        MainWindow.YotdNoticeAnswerForTesting = (_, _, _) => 0;
        var add = Find<Button>(_w, "YotdAddObjectButton");
        Point(add);
        var shown = _w.ShowYotdAddObjectAsync();
        var dialog = WaitWindow(w => w.Name == "YotdAddObjectDialog", 120);
        Settle(6);
        var area = Find<ComboBox>(dialog, "YotdAddObjectArea");
        foreach (var (index, caption) in new[] { (0, "Spyro the Dragon's objects in Year of the Dragon"), (1, "Spyro 2's objects in Year of the Dragon") })
        {
            Point(area, dialog); area.SelectedIndex = index; Settle(8);
            Shot(2.4, caption, click: true);
        }
        dialog.Close(); WaitTask(shown, 60); Settle(2);
        foreach (var (key, caption) in new[] { ("spyro1:gnorc", "A Spyro the Dragon gnorc in Sunny Villa"), ("spyro1:dragon", "Spyro the Dragon's dragon, counted in the Atlas"), ("spyro2:orb", "A Spyro 2 orb, counted too") })
        {
            MainWindow.YotdForeignChoiceForTesting = () => key;
            Point(add);
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(20); WaitFor(() => !_w.YotdBuildingForTesting, 300); Settle(6);
            Say("status: " + Status3());
            Shot(2.4, caption, click: true);
        }
        MainWindow.YotdForeignChoiceForTesting = null;
        TabTo("YotdWorkspaceTabs", 2);
        var song = Find<ComboBox>(_w, "YotdSong");
        int si = Enumerable.Range(0, song.ItemCount).FirstOrDefault(i => (song.Items[i] as ComboBoxItem)?.Content?.ToString()?.Contains("Glimmer", StringComparison.Ordinal) == true, -1);
        Point(song);
        if (si >= 0) { song.SelectedIndex = si; Settle(6); }
        Shot(2.4, "A song from Spyro 2", click: true);
        MainWindow.YotdNoticeAnswerForTesting = null;
    }

    // ---- Step: Year of the Dragon Random Game, everything new.
    private static void Y3Game()
    {
        ToGame(EditorGame.YearOfTheDragon);
        OpenYotd("Sunny Villa");
        MenuShot(Find<Button>(_w, "YotdCreateMenu"), 1.8, "Create ▾ › Random Game…", pick: "Random Game…");
        var task = _w.YotdRandomGameAsync();
        var dialog = WaitWindow(w => w.Name == "YotdRandomGameDialog", 120);
        Settle(6);
        Shot(2.6, "Year of the Dragon: Random Game");
        var grounds = Find<ComboBox>(dialog, "YotdRandomGameGrounds");
        Point(grounds, dialog); grounds.SelectedIndex = 0; Settle(4);
        Shot(2.0, "Everything new: all 23 places", click: true);
        var seed = Find<TextBox>(dialog, "YotdRandomGameSeed");
        Point(seed, dialog); seed.Text = Environment.GetEnvironmentVariable("SHOWCASE_Y3_SEED") ?? "2611"; Settle(2);
        Shot(1.2, "A seed", click: true);
        var make = Find<Button>(dialog, "YotdRandomGameMake");
        Point(make, dialog); Shot(1.0, "Make", click: true);
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 5 * 3600, "Making every level new… (sped up)", w =>
        {
            if (w.Name == "YotdRandomGameMadeDialog" || w.Name == "YotdNotice")
            {
                Settle(6);
                Say("made: " + string.Join("\n", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
                Shot(7.0, "This game can be finished: eggs to pick up placed");
                var ok = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name is "YotdRandomGameMadeOk" or "YotdNoticeButton0")
                         ?? w.GetLogicalDescendants().OfType<Button>().Last();
                ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return true;
            }
            return false;
        });
        Settle(10);
        Say("status: " + Status3());
        OpenYotd("Sunny Villa");
        Fly(Find<EditorViewport>(_w, "YotdViewport"), "A new Sunny Villa", 5.0);
        // The gnorc and the other games' collectibles go into the new Sunny Villa.
        MainWindow.YotdNoticeAnswerForTesting = (_, _, _) => 0;
        var add = Find<Button>(_w, "YotdAddObjectButton");
        foreach (var key in new[] { "spyro1:gnorc", "spyro1:dragon", "spyro2:orb" })
        {
            MainWindow.YotdForeignChoiceForTesting = () => key;
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(20); WaitFor(() => !_w.YotdBuildingForTesting, 300); Settle(4);
            Say("status: " + Status3());
        }
        MainWindow.YotdForeignChoiceForTesting = null;
        MainWindow.YotdNoticeAnswerForTesting = null;
        Shot(2.0, "A gnorc, a dragon and an orb in the new Sunny Villa");
    }

    private static void Y3Bin()
    {
        ToGame(EditorGame.YearOfTheDragon);
        if (_w.YotdAreaForTesting == null) OpenYotd("Sunny Villa");
        MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { Say("  notice " + h + ": " + t); return 0; };
        MainWindow.GroundingAnswerForTesting = (text, _) => { Say("  grounding: " + text); return 0; };
        try
        {
            var badge = Find<Button>(_w, "YotdCheckBadge");
            Point(badge);
            var c = _w.CheckYotdAsync(false); WaitTask(c, 900); Settle(4);
            Shot(2.0, "Checked: ready to play", click: true);
            var button = Find<Button>(_w, "YotdCreateBinButton");
            Point(button);
            Shot(0.8, "Create BIN", click: true);
            var made = _w.CreateYotdBinAsync();
            WaitBusy(made, 2400, "Making the game…", _ => false);
            WaitFor(() => !_w.YotdBuildingForTesting, 600);
            Settle(6);
            Say("status: " + Status3());
            if (_w.YotdLastCueForTesting is { } cue && File.Exists(cue)) Keep(cue, Environment.GetEnvironmentVariable("SHOWCASE_Y3_TAG") ?? "y3-allnew");
            Shot(2.6, "Made");
        }
        finally { MainWindow.YotdNoticeAnswerForTesting = null; MainWindow.GroundingAnswerForTesting = null; }
    }

    // ---- Step: Spyro the Dragon Random Game ("Everything That Can Be"), filmed, no Create BIN.
    private static void S1Game()
    {
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("artisans");
        MenuShot(Find<Button>(_w, "EditorCreateMenu"), 1.8, "Create ▾ › Random Game…", pick: ShellMenuWords.RandomGame);
        var task = (Task)Invoke(_w, "RandomGameAsync")!;
        var dialog = WaitWindow(w => w.Name == "RandomGameDialog", 120);
        Settle(6);
        Shot(2.6, "Spyro the Dragon: Random Game");
        var everything = Find<Button>(dialog, "RandomGameEverything");
        Point(everything, dialog); everything.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(4);
        Shot(2.0, "Everything that can be new", click: true);
        var seed = Find<TextBox>(dialog, "RandomGameSeed");
        Point(seed, dialog); seed.Text = Environment.GetEnvironmentVariable("SHOWCASE_S1G_SEED") ?? "1129"; Settle(2);
        Shot(1.2, "A seed", click: true);
        var make = Find<Button>(dialog, "RandomGameMake");
        Point(make, dialog); Shot(1.0, "Make", click: true);
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 4 * 3600, "Making every level new… (sped up)", w =>
        {
            if (w.Name == "RandomGameMadeDialog")
            {
                Settle(6);
                Say("made: " + string.Join("\n", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
                Shot(7.0, "This game can be finished");
                Find<Button>(w, "RandomGameMadeOk").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return true;
            }
            return false;
        });
        Settle(10);
        Say("status: " + Status1());
        Shot(2.4, "Every level of Spyro the Dragon new");
        OpenSpyro1("artisans");
        Orbit(Get<EditorViewport>(_w, "_viewport"), "A new Artisans homeworld", 5.0);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Opening things.

    private static void ToGame(EditorGame game) { _w.SelectEditorGame(game); Settle(3); }

    private static void OpenSpyro1(string key)
    {
        ToGame(EditorGame.Spyro1);
        LevelDefinition level = Get<LevelCatalog>(_w, "_retailCatalog").FindByKey(key)!;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            WaitIdle();
            if (_w.CaptureEditorShellSessionSnapshotForTesting().CurrentLevel?.Key == key && attempt > 0) break;
            var load = (Task)Invoke(_w, "SelectLevelAsync", level, null)!;
            WaitFor(() => load.IsCompleted, 600);
            WaitIdle(); Settle(10);
            if (_w.CaptureEditorShellSessionSnapshotForTesting().CurrentLevel?.Key == key) break;
        }
        Say("open: " + _w.CaptureEditorShellSessionSnapshotForTesting().CurrentLevel?.Key);
        Settle(30);
    }

    private static void OpenSpyro2(string name)
    {
        ToGame(EditorGame.Spyro2);
        if (Get<ISpyro2Source?>(_w, "_spyro2Source")?.Disc == null)
        {
            var c = (Task)Invoke(_w, "ChooseSpyro2DiscAsync")!; WaitFor(() => c.IsCompleted, 600);
        }
        var source = Get<ISpyro2Source>(_w, "_spyro2Source");
        var level = source.Levels.First(l => l.Name == name);
        var open = _w.OpenSpyro2LevelAsync(level);
        WaitFor(() => open.IsCompleted && _w.Spyro2LevelForTesting?.Index == level.Index, 600);
        WaitFor(() => _w.Spyro2IconsPendingForTesting == 0, 300);
        Find<Button>(_w, "Spyro2ViewFly").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle(20);
    }

    private static void OpenYotd(string name)
    {
        ToGame(EditorGame.YearOfTheDragon);
        MainWindow.YotdNoticeAnswerForTesting ??= (_, _, _) => 0;
        if (Get<IYotdSource?>(_w, "_yotdSource") == null || !Get<IYotdSource>(_w, "_yotdSource").Areas.Any())
        {
            var c = (Task)Invoke(_w, "ChooseYotdDiscAsync")!; WaitFor(() => c.IsCompleted, 600);
        }
        var source = Get<IYotdSource>(_w, "_yotdSource");
        var area = source.Areas.First(a => a.Main && a.Name == name);
        var open = _w.OpenYotdAreaAsync(area);
        WaitFor(() => open.IsCompleted && _w.YotdAreaForTesting?.Key == area.Key, 600);
        WaitFor(() => _w.YotdIconsPendingForTesting == 0, 300);
        Find<Button>(_w, "YotdViewFly").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle(20);
    }

    private static void TabTo(string tabsName, int index)
    {
        var tabs = Find<TabControl>(_w, tabsName);
        if (tabs.ContainerFromIndex(index) is Control header) Point(header);
        tabs.SelectedIndex = index; Settle(4);
        Shot(1.0, null, click: true);
    }

    private static Spyro.Editor.Core.Scene.Moby? Sel() => Get<Spyro.Editor.Core.Scene.Moby?>(_w, "_selectedMoby");
    private static string Status1() => Get<TextBlock>(_w, "_statusText").Text ?? "";
    private static string Status2() => Find<TextBlock>(_w, "Spyro2Status").Text ?? "";
    private static string Status3() => Find<TextBlock>(_w, "YotdStatus").Text ?? "";

    private static void Keep(string cue, string name)
    {
        string dir = Path.Combine(_out, "built", "keep", name);
        Directory.CreateDirectory(dir);
        string bin = Path.ChangeExtension(cue, ".bin");
        File.Move(bin, Path.Combine(dir, name + ".bin"), true);
        File.WriteAllText(Path.Combine(dir, name + ".cue"), $"FILE \"{name}.bin\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");
        try { File.Delete(cue); } catch (IOException) { }
        Say($"kept {name}: {Path.Combine(dir, name + ".bin")}");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Camera moves.

    private static (double X, double Y, double Z, double Span)? _orbitBox;

    private static void Orbit(EditorViewport view, string caption, double seconds)
    {
        double cx, cy, cz, span;
        if (_orbitBox is { } box) (cx, cy, cz, span) = box;
        else
        {
            var mobys = view.Mobys.Where(m => !m.IsRemoved).ToList();
            if (mobys.Count < 8) { Shot(seconds, caption); return; }
            var xs = mobys.Select(m => (double)m.Position.X).Order().ToList(); var ys = mobys.Select(m => (double)m.Position.Y).Order().ToList();
            var zs = mobys.Select(m => (double)m.Position.Z).Order().ToList();
            cx = xs[xs.Count / 2]; cy = ys[ys.Count / 2]; cz = zs[zs.Count / 2];
            span = Math.Max(xs[(int)(xs.Count * 0.9)] - xs[(int)(xs.Count * 0.1)], ys[(int)(ys.Count * 0.9)] - ys[(int)(ys.Count * 0.1)]);
        }
        double r = Math.Clamp(span * 0.7, 600, 6000), h = r * 0.6;
        int frames = (int)(seconds * 15);
        for (int i = 0; i < frames; i++)
        {
            double t = i / (double)frames, a = 0.6 + t * 1.6;
            view.LookFromForTesting(cx + r * Math.Cos(a), cy + r * Math.Sin(a), cz + h, cx, cy, cz);
            Settle(1);
            ShotRaw(1.0 / 15, caption, null, false);
        }
    }

    /// <summary>A slow fly-over: from above one side of the level's objects towards its middle.</summary>
    private static void Fly(EditorViewport view, string caption, double seconds) => Orbit(view, caption, seconds);

    // ---------------------------------------------------------------------------------------------------------------
    // Pictures.

    private static (double X, double Y)? _pointer;

    /// <summary>The pointer goes to the middle of <paramref name="c"/> (a control of the main window, or of <paramref name="dialog"/>).</summary>
    private static void Point(Control c, Window? dialog = null)
    {
        if (dialog != null || TopLevel.GetTopLevel(c) is Window w0 && w0 != _w) { c.BringIntoView(); Settle(6); }
        Settle(1);
        var host = dialog ?? (TopLevel.GetTopLevel(c) as Window) ?? _w;
        var p = c.TranslatePoint(new Avalonia.Point(c.Bounds.Width / 2, c.Bounds.Height / 2), host);
        if (p == null) { _pointer = null; return; }
        if (host == _w) { _pointer = (p.Value.X, p.Value.Y); return; }
        var (ox, oy, scale) = Placement(host);
        _pointer = (ox + p.Value.X * scale, oy + p.Value.Y * scale);
    }

    private static void Click(Control c, double seconds, string? caption)
    {
        Point(c);
        c.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle(6);
        Shot(seconds, caption, click: true);
    }

    private static (double X, double Y) Project(EditorViewport view, double x, double y, double z)
    {
        var m = typeof(EditorViewport).GetMethod("TryProjectFly", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        object?[] args = [new Rect(view.Bounds.Size), x, y, z, null];
        if (m.Invoke(view, args) is true && args[4] is { } pp)
        {
            var screen = (Avalonia.Point)pp.GetType().GetProperty("Screen")!.GetValue(pp)!;
            var q = view.TranslatePoint(screen, _w);
            if (q != null) return (q.Value.X, q.Value.Y);
        }
        var c = view.TranslatePoint(new Avalonia.Point(view.Bounds.Width / 2, view.Bounds.Height / 2), _w)!.Value;
        return (c.X, c.Y);
    }

    private static void Shot(double seconds, string? caption, (double X, double Y)? at = null, bool click = false)
    {
        if (at != null) _pointer = at;
        ShotRaw(seconds, caption, _pointer, click);
    }

    private static readonly Dictionary<Window, (double X, double Y, double Scale)> Placed = [];

    private static (double X, double Y, double Scale) Placement(Window d)
    {
        double w = Math.Max(1, d.Bounds.Width), h = Math.Max(1, d.Bounds.Height);
        double scale = Math.Min(1.0, Math.Min((W - 40) / w, (H - 30) / h));
        return ((W - w * scale) / 2, (H - h * scale) / 2, scale);
    }

    private static Control? _menuPopup;
    private static Control? _menuButton;

    private static void ShotRaw(double seconds, string? caption, (double X, double Y)? pointer = null, bool click = false)
    {
        string name = $"{++_n:0000}.png";
        _menuRect = null; _dialogRect = null;
        string path = Path.Combine(_out, "shots", _step, name);
        _w.InvalidateVisual(); Settle(1);
        using (var main = _w.CaptureRenderedFrame())
        using (var target = new RenderTargetBitmap(new PixelSize((int)(W * S), (int)(H * S)), new Vector(96 * S, 96 * S)))
        {
            using (var ctx = target.CreateDrawingContext())
            {
                ctx.FillRectangle(Brushes.White, new Rect(0, 0, W, H));
                if (main != null) ctx.DrawImage(main, new Rect(0, 0, main.PixelSize.Width, main.PixelSize.Height), new Rect(0, 0, main.PixelSize.Width / S, main.PixelSize.Height / S));
                // An open menu (its popup), under its button (headless popups can be drawn in the window itself: then only its place is noted).
                if (_menuPopup != null && TopLevel.GetTopLevel(_menuPopup) == _w)
                {
                    Control box = _menuPopup.GetVisualAncestors().OfType<MenuFlyoutPresenter>().FirstOrDefault() as Control ?? _menuPopup;
                    var tl = box.TranslatePoint(new Avalonia.Point(0, 0), _w);
                    if (tl != null) _menuRect = new Rect(tl.Value.X, tl.Value.Y, box.Bounds.Width, box.Bounds.Height);
                }
                if (_menuPopup != null && _menuButton != null && TopLevel.GetTopLevel(_menuPopup) is TopLevel popup && popup != _w)
                {
                    ScaleUp(popup);
                    popup.InvalidateVisual(); Settle(1);
                    using var image = popup.CaptureRenderedFrame();
                    var at = _menuButton.TranslatePoint(new Avalonia.Point(0, _menuButton.Bounds.Height + 2), _w) ?? new Avalonia.Point(0, 0);
                    if (image != null)
                    {
                        double pw = image.PixelSize.Width / popup.RenderScaling, ph = image.PixelSize.Height / popup.RenderScaling;
                        double x = Math.Min(at.X, W - pw - 8);
                        var r = new Rect(x, at.Y, pw, ph);
                        _menuRect = r;
                        ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(50, 0, 0, 0)), r.Translate(new Vector(3, 4)));
                        ctx.DrawImage(image, new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height), r);
                    }
                }
                // Open dialogs, dimming what is behind them, each centred as the owner's child.
                var open = _w.OwnedWindows.Where(o => o.IsVisible).ToList();
                if (open.Count > 0) ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(70, 20, 24, 32)), new Rect(0, 0, W, H));
                foreach (var d in open)
                {
                    ScaleUp(d);
                    d.InvalidateVisual(); Settle(1);
                    // (A window's own last frame can keep stale parts after its contents scroll: draw it afresh instead.)
                    using Bitmap? image = Environment.GetEnvironmentVariable("SHOWCASE_RTB") == "0" ? d.CaptureRenderedFrame() : Fresh(d);
                    if (image == null) continue;
                    var (ox, oy, scale) = Placement(d);
                    var r = new Rect(ox, oy, image.PixelSize.Width / d.RenderScaling * scale, image.PixelSize.Height / d.RenderScaling * scale);
                    _dialogRect = r.Inflate(new Thickness(0, 26, 0, 0));
                    ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), r.Inflate(6).Translate(new Vector(0, 5)));
                    ctx.FillRectangle(new SolidColorBrush(Color.FromRgb(236, 237, 240)), new Rect(r.X, r.Y - 26, r.Width, 26));
                    var title = new FormattedText(d.Title ?? "", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 12.5, new SolidColorBrush(Color.FromRgb(60, 64, 72)));
                    ctx.DrawText(title, new Avalonia.Point(r.X + (r.Width - title.Width) / 2, r.Y - 20));
                    foreach (var (dx, color) in new[] { (12, Color.FromRgb(237, 106, 94)), (30, Color.FromRgb(245, 191, 79)), (48, Color.FromRgb(98, 197, 84)) })
                        ctx.DrawEllipse(new SolidColorBrush(color), null, new Avalonia.Point(r.X + dx, r.Y - 13), 5.5, 5.5);
                    ctx.DrawImage(image, new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height), r);
                }
            }
            target.Save(path);
        }
        var line = new Dictionary<string, object?> { ["png"] = name, ["dur"] = Math.Round(seconds, 4), ["cap"] = caption, ["click"] = click };
        if (pointer is { } p) { line["x"] = Math.Round(p.X, 1); line["y"] = Math.Round(p.Y, 1); }
        static double[] R(Rect r) => [Math.Round(r.X, 1), Math.Round(r.Y, 1), Math.Round(r.Width, 1), Math.Round(r.Height, 1)];
        if (_zoom is { } z) line["zoom"] = R(z);
        if (_dialogRect is { } dr) line["dlg"] = R(dr);
        if (_menuRect is { } mr) line["menu"] = R(mr);
        if (_chapter is { } ch) line["chapter"] = ch;
        Tag101(line);
        _shots!.WriteLine(JsonSerializer.Serialize(line));
    }

    /// <summary>Opens <paramref name="button"/>'s menu, pictures it, then closes it (or clicks <paramref name="pick"/>'s entry: the
    /// caller then runs the command itself).</summary>
    private static void MenuShot(Button button, double seconds, string caption, string? pick = null)
    {
        Point(button);
        if (button.Flyout is not MenuFlyout flyout) { Shot(seconds, caption, click: true); return; }
        flyout.ShowAt(button); Settle(8);
        _menuButton = button;
        _menuPopup = flyout.Items.OfType<MenuItem>().FirstOrDefault();
        Shot(seconds, caption, click: true);
        if (pick != null && flyout.Items.OfType<MenuItem>().FirstOrDefault(i => (i.Header as string) == pick) is { } item && item.IsEffectivelyVisible)
        {
            Point(item, null);
            if (TopLevel.GetTopLevel(item) is TopLevel top && top != _w)
            {
                var at = item.TranslatePoint(new Avalonia.Point(item.Bounds.Width / 2, item.Bounds.Height / 2), top);
                var origin = button.TranslatePoint(new Avalonia.Point(0, button.Bounds.Height + 2), _w);
                if (at != null && origin != null) _pointer = (origin.Value.X + at.Value.X, origin.Value.Y + at.Value.Y);
            }
            Shot(0.9, caption, click: true);
        }
        flyout.Hide(); Settle(3);
        _menuPopup = null; _menuButton = null;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Waiting.

    private static Window WaitWindow(Func<Window, bool> which, int seconds, Task? orDone = null)
    {
        Window? found = null;
        WaitFor(() => (found = _w.OwnedWindows.FirstOrDefault(w => w.IsVisible && which(w))) != null || orDone?.IsCompleted == true, seconds);
        return found!;
    }

    private static void WaitPreview(Window dialog, string prefix)
    {
        Settle(4);
        WaitFor(() =>
        {
            string s = dialog.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == prefix + "Summary")?.Text ?? "";
            return s.Length > 0 && !s.StartsWith("Making", StringComparison.Ordinal) && !s.StartsWith("Measuring", StringComparison.Ordinal) && !s.StartsWith("Reading", StringComparison.Ordinal);
        }, 900);
        Settle(10);
    }

    /// <summary>Waits for <paramref name="task"/>, picturing the window every half minute (a time-lapse) and handing each new
    /// dialog to <paramref name="handle"/> (true: handled). An unexpected dialog is pictured and its first button pressed.</summary>
    private static void WaitBusy(Task task, int seconds, string caption, Func<Window, bool> handle)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        var lastShot = DateTime.UtcNow;
        var seen = new HashSet<Window>();
        while (!task.IsCompleted)
        {
            Pump(); Thread.Sleep(20);
            if (DateTime.UtcNow > until) throw new TimeoutException(caption);
            foreach (var w in _w.OwnedWindows.Where(o => o.IsVisible).ToList())
            {
                if (seen.Contains(w)) continue;
                Settle(2);
                if (handle(w)) { seen.Add(w); continue; }
                string n = w.Name ?? w.Title ?? "";
                if (n.Contains("Progress", StringComparison.Ordinal) || n.Contains("progress", StringComparison.Ordinal) || w.GetLogicalDescendants().OfType<ProgressBar>().Any()) { seen.Add(w); continue; }
                // Another question: answer its first choice (as the labs do).
                Settle(4);
                Say("dialog " + n + ": " + string.Join(" | ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).Take(6)));
                var first = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyEnabled && b.IsEffectivelyVisible);
                seen.Add(w);
                if (first != null) first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); else w.Close();
            }
            if ((DateTime.UtcNow - lastShot).TotalSeconds > 30) { lastShot = DateTime.UtcNow; ShotRaw(0.7, caption, null, false); }
        }
        Pump();
        if (task.IsFaulted) throw task.Exception!;
    }

    private static void WaitTask(Task task, int seconds) { WaitFor(() => task.IsCompleted, seconds); if (task.IsFaulted) throw task.Exception!; }

    private static void WaitIdle()
    {
        var quiet = Stopwatch.StartNew(); var total = Stopwatch.StartNew();
        while (total.Elapsed < TimeSpan.FromSeconds(300))
        {
            Pump(); Thread.Sleep(10);
            bool busy = Get<bool>(_w, "_loadingLevel") || Get<bool>(_w, "_handlingLevelSelection") || Get<int>(_w, "_levelSelectionAsyncInFlight") > 0;
            if (busy) quiet.Restart(); else if (quiet.Elapsed > TimeSpan.FromSeconds(1.5)) return;
        }
    }

    private static T Get<T>(object target, string name) => Spyro2TabLabCases.Get<T>(target, name);
    private static object? Invoke(object target, string name, params object?[] args) => Spyro2TabLabCases.Invoke(target, name, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().First(c => c.Name == name);
    private static void Pump() => Dispatcher.UIThread.RunJobs();
    private static void Settle(int frames) { for (int i = 0; i < frames; i++) { Pump(); Thread.Sleep(25); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); } Pump(); }
    private static void WaitFor(Func<bool> predicate, int seconds) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(10); } Pump(); }
}
