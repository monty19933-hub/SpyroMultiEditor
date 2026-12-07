using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Spyro2;

/// <summary>Lab only (never in the gate): the second showcase video's steps for <c>--showcase-film</c> (ShowcaseFilm.cs):
/// random levels with lakes, rivers, bridges and lava; power-ups on each tab; a Spyro the Dragon sky on the Spyro 2 tab; a
/// Spyro 2 random level with a supercharge track; Year of the Dragon's level from Spyro the Dragon (its deadly water); the
/// Random Games with every option; the Spyro 2 extra homeworld's Crystal Isles. Env SHOWCASE_* choose seeds and places.</summary>
internal static partial class ShowcaseFilm
{
    private static string Env(string name, string fallback) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : fallback;

    /// <summary>Random Level (Spyro the Dragon) in a place, with the features named, then (when asked) Random objects with
    /// Spyro 2 orbs; the scene and its supercharge tracks are written to &lt;out&gt;/&lt;tag&gt;-scene.json / -supercharge.json.</summary>
    private static void S1RandomLevel(string tag, string placeWord, string placeKey, string kindWord, (string Name, string Caption)[] features,
        string? liquidWord, long seed, int orbs, int eggs, string madeCaption, string orbitCaption)
    {
        ToGame(EditorGame.Spyro1);
        OpenSpyro1(placeKey);
        var create = Find<Button>(_w, "EditorCreateMenu");
        MenuShot(create, 1.6, "Create ▾ › Random Level…", pick: ShellMenuWords.RandomLevel);
        var task = (Task)Invoke(_w, "RandomLevelAsync")!;
        var dialog = WaitWindow(w => w.Name == "RandomLevelDialog", 300);
        WaitPreview(dialog, "RandomLevel");
        Shot(2.4, "Random Level: a whole new level, like Insomniac's own");
        var kind = Find<ComboBox>(dialog, "RandomLevelKind");
        int k = Enumerable.Range(0, kind.ItemCount).FirstOrDefault(i => (kind.Items[i] as ComboBoxItem)?.Content?.ToString()?.Contains(kindWord, StringComparison.OrdinalIgnoreCase) == true, -1);
        if (k >= 0) { Point(kind, dialog); kind.SelectedIndex = k; Settle(3); Shot(1.6, "Pick a kind of level", click: true); }
        foreach (var (name, caption) in features)
        {
            var box = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == name);
            if (box == null) { Say("no " + name); continue; }
            Point(box, dialog); box.IsChecked = true; Settle(2);
            Shot(1.4, caption, click: true);
        }
        if (liquidWord != null)
        {
            var liquid = Find<ComboBox>(dialog, "RandomLevelLiquid");
            int li = Enumerable.Range(0, liquid.ItemCount).FirstOrDefault(i => liquid.Items[i]?.ToString()?.Contains(liquidWord, StringComparison.OrdinalIgnoreCase) == true, -1);
            if (li >= 0) { Point(liquid, dialog); liquid.SelectedIndex = li; Settle(2); Shot(1.4, "Its liquid: " + liquidWord.ToLowerInvariant(), click: true); }
        }
        var mix = Find<ComboBox>(dialog, "RandomLevelTextureMix");
        Point(mix, dialog); Settle(1);
        Shot(1.8, "Textures by their job: ground on the ground, rock on the hills", click: true);
        var seedBox = Find<TextBox>(dialog, "RandomLevelSeed");
        Point(seedBox, dialog); seedBox.Text = seed.ToString(); Settle(2);
        Shot(1.0, "A seed: the same seed makes the same level", click: true);
        var rebuild = Find<Button>(dialog, "RandomLevelRebuild");
        Point(rebuild, dialog);
        rebuild.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Shot(0.6, "Making it…", click: true);
        WaitPreview(dialog, "RandomLevel");
        Say("preview: " + Find<TextBlock>(dialog, "RandomLevelSummary").Text);
        Shot(3.4, "The plan: rooms, paths, water, bridges");
        var place = Find<ComboBox>(dialog, "RandomLevelPlace");
        int p = Enumerable.Range(0, place.ItemCount).FirstOrDefault(i => place.Items[i]?.ToString()?.Contains(placeWord, StringComparison.Ordinal) == true, 0);
        place.SelectedIndex = p; Settle(2);
        var make = Find<Button>(dialog, "RandomLevelMake");
        Point(make, dialog);
        Shot(1.2, $"Make it, in {placeWord}'s place", click: true);
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 540, "Making the level…", w =>
        {
            if (w.Name != "RandomLevelReadyDialog") return false;
            Settle(4);
            Say("ready: " + (w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "RandomLevelReadySummary")?.Text ?? ""));
            Shot(3.0, madeCaption);
            var ok = Find<Button>(w, "RandomLevelReadyOk"); Point(ok, w); Shot(0.6, null, click: true);
            ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        });
        Settle(20); WaitIdle();
        Say("status: " + Status1());
        var made = _w.LastRandomLevelForTesting;
        if (made != null) Say("summary: " + made.Report.Summary);
        var view = Get<EditorViewport>(_w, "_viewport");
        view.SetViewMode(ViewportViewMode.Fly3D); view.RefreshFlyCameraForLoadedLevel(); Settle(10);
        if (orbs + eggs > 0)
        {
            Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(4);
            var card = Find<Control>(_w, "RandomObjectsCard");
            card.BringIntoView(); Settle(4);
            Get<NumericUpDown>(_w, "_randomObjectsTreasure").Value = 400;
            Get<NumericUpDown>(_w, "_randomObjectsOrbs").Value = orbs;
            Get<NumericUpDown>(_w, "_randomObjectsYotdEggs").Value = eggs;
            Settle(3);
            Point(Get<NumericUpDown>(_w, "_randomObjectsOrbs"));
            Shot(2.2, "Random objects, with Spyro 2's orbs too", click: true);
            var randomize = Find<Button>(_w, "RandomObjectsRandomize");
            Point(randomize);
            var choice = Invoke(_w, "ReadRandomObjectsChoice");
            var placing = (Task)Invoke(_w, "RandomizeObjectsAsync", choice)!;
            WaitBusy(placing, 500, "Placing objects…", _ => false);
            Settle(10);
            Say("random objects: " + Status1());
            Say("placed: " + string.Join(", ", _w.LastRandomObjects.Select(q => $"{q.Value} {q.Key}")));
            Shot(2.2, "Gems, chests, creatures and orbs: placed as Insomniac placed theirs", click: true);
        }
        var save = (Task<bool>)Invoke(_w, "SaveFreshSceneAsync")!;
        WaitTask(save, 300); Settle(4);
        var scene = _w.FreshSceneForTesting;
        if (scene == null) return;
        var vs = scene.Surfaces.SelectMany(f => f.Vertices).ToList();
        var xs = vs.Select(v => (double)v.X).Order().ToList(); var ys = vs.Select(v => (double)v.Y).Order().ToList(); var zs = vs.Select(v => (double)v.Z).Order().ToList();
        _orbitBox = (xs[xs.Count / 2], ys[ys.Count / 2], zs[zs.Count / 2], Math.Max(xs[(int)(xs.Count * 0.95)] - xs[(int)(xs.Count * 0.05)], ys[(int)(ys.Count * 0.95)] - ys[(int)(ys.Count * 0.05)]));
        Orbit(view, orbitCaption, 6.0);
        _orbitBox = null;
        view.RefreshFlyCameraForLoadedLevel(); Settle(6);
        File.WriteAllText(Path.Combine(_out, tag + "-scene.json"), JsonSerializer.Serialize(scene));
        var design = scene.Design ?? [];
        var tops = design.Where(d => d.Kind == Spyro.Editor.Core.Generation.SuperchargeRules.TrackSpot).ToList();
        var tracks = tops.Select(t => (t, c: design.FirstOrDefault(c => c.Kind == Spyro.Editor.Core.Generation.SuperchargeRules.ChestSpot && c.Room == t.Room)))
            .Where(x => x.c != null).Select(x => new { top = new[] { x.t.At.X, x.t.At.Y, x.t.At.Z }, chest = new[] { x.c!.At.X, x.c.At.Y, x.c.At.Z }, room = x.t.Room }).ToList();
        File.WriteAllText(Path.Combine(_out, tag + "-supercharge.json"), JsonSerializer.Serialize(new { name = scene.Name, spawn = new[] { scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z }, tracks }));
        Say($"scene {tag} {scene.Name}: {tracks.Count} supercharge tracks, {scene.Surfaces.Count(s => s.Group?.StartsWith("bridge", StringComparison.Ordinal) == true)} bridge faces");
    }

    private static void S1Lake() => S1RandomLevel("s1lake", "Stone Hill", "stonehill", Env("SHOWCASE_S1_KIND", "Clearings"),
        [("RandomLevelSwim", "Lakes to swim in"), ("RandomLevelRivers", "A river, with a bridge over it"), ("RandomLevelBridges", "The games' own bridges"),
         ("RandomLevelHouses", "The games' own houses and trees"), ("RandomLevelSupercharge", "A supercharge track down to a metal chest")],
        "Water", long.Parse(Env("SHOWCASE_S1_SEED", "20261130")), 2, 0, "Ready: a new Stone Hill", "Ground on the ground, rock on the hills: no windows or walls on the hills");

    private static void S1Lava() => S1RandomLevel("s1lava", Env("SHOWCASE_S1L_PLACE", "Dry Canyon"), Env("SHOWCASE_S1L_KEY", "drycanyon"), Env("SHOWCASE_S1L_KIND", "Islands in the water"),
        [("RandomLevelBridges", "Islands joined by the games' own bridges"), ("RandomLevelHazards", "Pools and marshes of the level's liquid")],
        "Lava", long.Parse(Env("SHOWCASE_S1L_SEED", "3")), 0, 0, "Ready: islands in a lake of lava", "Islands in moving lava, joined by real bridges");

    // ---- Step: power-ups on the Spyro the Dragon tab (Add Object › Power-ups): a superflame power-up and a metal chest.
    private static void S1Powers()
    {
        ToGame(EditorGame.Spyro1);
        // Takes out a level's objects of the classes given (SHOWCASE_S1P_CLEAN=level:class,class): an earlier try's.
        if (Env("SHOWCASE_S1P_CLEAN", "") is { Length: > 0 } clean)
        {
            var parts = clean.Split(':'); var classes = parts[1].Split(',').Select(int.Parse).ToHashSet();
            OpenSpyro1(parts[0]);
            var v0 = Get<EditorViewport>(_w, "_viewport");
            foreach (var m in v0.Mobys.Where(m => !m.IsRemoved && classes.Contains(m.Type)).ToList())
            {
                v0.SelectMoby(m, true); Settle(2); Invoke(_w, "RemoveSelectedMoby"); Settle(4);
                Say($"took out class {m.Type} at {m.Position.X},{m.Position.Y}");
            }
            var s0 = (Task<bool>)Invoke(_w, "SaveCurrentEditsAsync", new object?[] { null })!;
            WaitTask(s0, 120); Settle(4);
        }
        OpenSpyro1(Env("SHOWCASE_S1P_LEVEL", "townsquare"));
        var view = Get<EditorViewport>(_w, "_viewport");
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(2);
        var mobys = view.Mobys.Where(m => !m.IsRemoved).ToList();
        var sx = mobys.Average(o => o.Position.X); var sy = mobys.Average(o => o.Position.Y);
        var near = mobys.Where(m => m.TreasureValue > 0).OrderBy(m => Math.Abs(m.Position.X - sx) + Math.Abs(m.Position.Y - sy)).First();
        view.SelectMoby(near, true); Settle(6);
        _w.PowerSettingsForTesting = () => (20, 1, null);
        try
        {
            foreach (var (search, cls, caption, added) in new[] { ("Power", 0x059, "Add Object › Power-ups: Spyro 2's power-up gate", "Added: a superflame power-up, lit after one enemy or animal is defeated"), ("metal", 0x191, "A metal chest beside it: only superflame breaks it", "Added: the metal chest") })
            {
                var libraryButton = Find<Button>(_w, "UniversalMobyLibraryButton");
                Point(libraryButton);
                var shown = (Task)Invoke(_w, "ShowUniversalMobyLibraryAsync", _w, null, null)!;
                var library = WaitWindow(w => w.Title?.StartsWith("Add object", StringComparison.Ordinal) == true, 300);
                WaitFor(() => Find<ListBox>(library, "UniversalMobyList").ItemCount > 50, 300); Settle(6);
                var cats = Find<ListBox>(library, "UniversalMobyCategories");
                var list = Find<ListBox>(library, "UniversalMobyList");
                var cat = cats.Items.Cast<object?>().FirstOrDefault(c => c?.ToString()?.Contains(search, StringComparison.OrdinalIgnoreCase) == true);
                if (cat != null) { Point(cats.ContainerFromItem(cat) as Control ?? cats, library); cats.SelectedItem = cat; }
                else { var box = Find<TextBox>(library, "UniversalMobySearch"); Point(box, library); box.Text = search; }
                Settle(10);
                static int ClassOf(object? e) => e?.GetType().GetProperty("ClassId")?.GetValue(e) is int c ? c : -1;
                var entry = list.Items.Cast<object?>().FirstOrDefault(i => ClassOf(i) == cls);
                if (entry == null) { var box = Find<TextBox>(library, "UniversalMobySearch"); box.Text = search; Settle(10); entry = list.Items.Cast<object?>().FirstOrDefault(i => ClassOf(i) == cls); }
                Say("power entry: " + entry);
                if (entry == null) { library.Close(); WaitTask(shown, 60); continue; }
                Point(list.ContainerFromItem(entry) as Control ?? list, library);
                list.SelectedItem = entry; Settle(10);
                Shot(2.6, caption, click: true);
                var add = Find<Button>(library, "UniversalMobyAddHere");
                Point(add, library);
                add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                WaitTask(shown, 300); Settle(10);
                Say("status: " + Status1());
                if (Sel() is { } a) _pointer = Project(view, a.Position.X, a.Position.Y, a.Position.Z);
                Shot(2.2, added);
                if (search == "Power" && Sel() is not null) { Invoke(_w, "NudgeSelectedMoby", 0f, -160f, 0f); Settle(4); }
            }
        }
        finally { _w.PowerSettingsForTesting = null; }
        var saved = (Task<bool>)Invoke(_w, "SaveCurrentEditsAsync", new object?[] { null })!;
        WaitTask(saved, 120); Settle(4);
        Shot(1.2, "Saved");
        var positions = view.Mobys.Where(m => !m.IsRemoved).Select(m => new { cls = m.Type, x = m.Position.X, y = m.Position.Y, z = m.Position.Z }).ToList();
        File.WriteAllText(Path.Combine(_out, "s1powers-objects.json"), JsonSerializer.Serialize(positions));
    }

    // ---- Step: the Spyro 2 tab: other games' objects, power-ups, a Spyro the Dragon sky, Dark Hollow's deadly water as Glimmer.
    private static void S2Content2()
    {
        ToGame(EditorGame.Spyro2);
        OpenSpyro2("Summer Forest");
        var view = Find<EditorViewport>(_w, "Spyro2Viewport");
        TabTo("Spyro2WorkspaceTabs", 1);
        var addButton = Find<Button>(_w, "Spyro2AddObject");
        Point(addButton);
        MainWindow.Spyro2NoticeAnswerForTesting = (_, _, _) => 0;
        _w.Spyro2PowerSettingsForTesting = () => (20, 1, null);
        try
        {
            var shown = _w.ShowSpyro2AddObjectAsync();
            var dialog = WaitWindow(w => w.Name == "Spyro2AddObjectDialog", 120);
            Settle(6);
            Shot(1.6, "Spyro 2's Add Object", click: true);
            var source = Find<ComboBox>(dialog, "Spyro2AddObjectLevel");
            var list = Find<ListBox>(dialog, "Spyro2AddObjectList");
            int yotd = Enumerable.Range(0, source.ItemCount).First(i => source.Items[i]?.ToString()?.StartsWith("Spyro: Year of the Dragon", StringComparison.Ordinal) == true);
            foreach (var (index, caption) in new[] { (0, "Spyro the Dragon's objects in Spyro 2"), (yotd, "Year of the Dragon's objects in Spyro 2"), (source.ItemCount - 1, "Power-ups: superflame, superfly, invincibility, and power shrines") })
            {
                Point(source, dialog); source.SelectedIndex = index;
                WaitFor(() => list.ItemCount > 0, 300); Settle(8);
                Shot(2.2, caption, click: true);
            }
            dialog.Close(); WaitTask(shown, 120); Settle(4);
        }
        finally { _w.Spyro2PowerSettingsForTesting = null; }
        // A Spyro the Dragon sky (Look tab).
        TabTo("Spyro2WorkspaceTabs", 2);
        var sky = Find<ComboBox>(_w, "Spyro2Sky");
        Point(sky);
        var lvl = _w.Spyro2LevelForTesting!;
        string skyWord = Env("SHOWCASE_S2_SKY", "Lofty Castle");
        var options = _w.Spyro2SkyChoices(Spyro2Levels.All[lvl.Index]).Where(c => c.Unavailable == null && c.Spyro1Level != null).ToList();
        Say("spyro1 skies: " + string.Join(", ", options.Select(o => o.Text)));
        var choice = options.FirstOrDefault(c => c.Text.Contains(skyWord, StringComparison.Ordinal)) ?? options.FirstOrDefault();
        if (choice != null) { var t = (Task)Invoke(_w, "ChooseSpyro2SkyAsync", Spyro2Levels.All[lvl.Index], choice)!; WaitTask(t, 600); Settle(10); Say("sky: " + choice.Text); }
        Shot(2.6, "Look › Sky: a sky from Spyro the Dragon", click: true);
        Fly(view, "Summer Forest under Spyro the Dragon's " + (choice?.Text ?? "sky"), 4.0);
        // Dark Hollow (Spyro the Dragon) as a level's ground: its deadly water stays deadly, its sky comes too.
        string host = Env("SHOWCASE_S2D_LEVEL", "Idol Springs");
        OpenSpyro2(host);
        _w.Spyro2GroundChoiceForTesting = () => new(null, "darkhollow", Spyro2ObjectsOnNewGround.KeepStanding);
        var put = (Task)Invoke(_w, "NewSpyro2GroundAsync", false, null, false)!;
        WaitBusy(put, 500, $"Putting Dark Hollow in {host}'s place…", _ => false);
        _w.Spyro2GroundChoiceForTesting = null;
        Settle(12);
        Say("status: " + Status2());
        Shot(2.6, $"Spyro the Dragon's Dark Hollow as {host}'s ground: its bad water still drowns");
        Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), "Dark Hollow in Spyro 2, with its own sky", 3.5);
        MainWindow.Spyro2NoticeAnswerForTesting = null;
    }

    // ---- Step: Spyro 2 Random Level Here (a level's new ground) with a supercharge track, filled with random objects.
    private static void S2Random()
    {
        string name = Env("SHOWCASE_S2R_LEVEL", "Glimmer");
        OpenSpyro2(name);
        MainWindow.Spyro2NoticeAnswerForTesting = (h, t, _) => { Say("  notice " + h + ": " + t); return 0; };
        try
        {
            MenuShot(Find<Button>(_w, "Spyro2CreateMenu"), 1.6, "Create ▾ › Random Level Here…", pick: ShellMenuWords.RandomLevel);
            var task = (Task)Invoke(_w, "NewSpyro2GroundAsync", true, null, false)!;
            var dialog = WaitWindow(w => w.Name == "Spyro2GroundDialog", 300);
            WaitPreview(dialog, "Spyro2Ground");
            Shot(2.4, $"Spyro 2: Random Level Here, in {name}");
            foreach (var (box, caption) in new[] { ("Spyro2GroundSupercharge", "A supercharge track down to a metal box"), ("Spyro2GroundHouses", "The games' own houses and trees") })
            {
                var b = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(c => c.Name == box);
                if (b == null || !b.IsEnabled) { Say("no " + box + (b == null ? "" : " (off: " + ToolTip.GetTip(b) + ")")); continue; }
                Point(b, dialog); b.IsChecked = true; Settle(2); Shot(1.4, caption, click: true);
            }
            var kind = Find<ComboBox>(dialog, "Spyro2GroundKind");
            string kindWord = Env("SHOWCASE_S2R_KIND", "lagoon");
            int ki = Enumerable.Range(0, kind.ItemCount).FirstOrDefault(i => (kind.Items[i] as ComboBoxItem)?.Content?.ToString()?.Contains(kindWord, StringComparison.OrdinalIgnoreCase) == true, -1);
            if (ki >= 0) { Point(kind, dialog); kind.SelectedIndex = ki; Settle(3); Shot(1.4, "Pick a kind of level", click: true); }
            var seedBox = Find<TextBox>(dialog, "Spyro2GroundSeed");
            var rebuild = Find<Button>(dialog, "Spyro2GroundRebuild");
            long s0 = long.Parse(Env("SHOWCASE_S2R_SEED", "20261130"));
            for (int tries = 0; tries < 8; tries++)
            {
                seedBox.Text = (s0 + tries).ToString(); Settle(2);
                rebuild.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                WaitPreview(dialog, "Spyro2Ground");
                string sum = Find<TextBlock>(dialog, "Spyro2GroundSummary").Text ?? "";
                Say($"seed {s0 + tries}: {sum}");
                if (sum.Contains("supercharge", StringComparison.OrdinalIgnoreCase)) break;
            }
            Point(seedBox, dialog); Shot(1.0, "A seed", click: true);
            Say("preview: " + Find<TextBlock>(dialog, "Spyro2GroundSummary").Text);
            Shot(3.0, "The plan");
            if (dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(c => c.Name == "Spyro2GroundFillIn") is { } fill) { Point(fill, dialog); fill.IsChecked = true; Settle(2); Shot(1.4, "Filled with random objects, Spyro 2's way", click: true); }
            var make = Find<Button>(dialog, "Spyro2GroundMake");
            Point(make, dialog); Shot(1.0, "Make it", click: true);
            make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            WaitBusy(task, 540, "Making the new ground…", _ => false);
            Settle(12);
            Say("status: " + Status2());
            Say("metal chests: " + _w.LastMetalChestWordsForTesting);
            try
            {
                var lvl = Spyro2Levels.All.First(l => l.Name == name);
                var e = Get<Spyro2Edits>(_w, "_spyro2Edits").Find(lvl.Index);
                var runs = Spyro.Editor.Core.Spyro2.SuperchargeGround.Runs(Spyro2Supercharge.Tracks(e?.NewGround, null, name));
                float[] V(Spyro.Editor.Core.Primitives.Vector3f v) => [v.X, v.Y, v.Z];
                File.WriteAllText(Path.Combine(_out, "s2random-supercharge.json"), JsonSerializer.Serialize(new { level = lvl.Index, runs = runs.Select(r => new { top = V(r.Top), foot = V(r.Foot), chest = V(r.Chest), runin = V(r.RunIn()) }) }));
                Say($"s2random: {runs.Count} supercharge runs");
            }
            catch (Exception ex) { Say("s2random runs: " + ex.Message); }
            Shot(2.6, $"A new {name}: ground and rock textures, a track and a metal box");
            // A superflame power-up (Add Object › Power-ups) and a metal box beside it.
            _w.Spyro2PowerSettingsForTesting = () => (20, 1, null);
            try
            {
                var lvl2 = Spyro2Levels.All.First(l => l.Name == name);
                var choices = _w.Spyro2PowerChoices(lvl2).ToList();
                int gate = choices.FindIndex(c => !c.Shrine && !c.Box && c.Kind == Spyro.Editor.Core.Powers.PowerKind.Superflame);
                int box = choices.FindIndex(c => c.Box);
                foreach (var (i, cap) in new[] { (gate, "Add Object › Power-ups: a superflame power-up, lit after one enemy is defeated"), (box, "…and a metal box beside it: flame bounces off, superflame breaks it") })
                {
                    if (i < 0) continue;
                    var t = _w.AddSpyro2PowerAsync(i); WaitTask(t, 600); Settle(10);
                    Say("power: " + Status2());
                    Shot(2.2, cap);
                }
            }
            finally { _w.Spyro2PowerSettingsForTesting = null; }

            Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), $"{name}'s new ground", 4.5);
        }
        finally { MainWindow.Spyro2NoticeAnswerForTesting = null; }
    }

    // ---- Step: the extra homeworld's Crystal Isles, listed with the game's levels and opened.
    private static void S2Crystal()
    {
        ToGame(EditorGame.Spyro2);
        var row = new Spyro2LevelRow(Spyro2NewWorld.HomeIndex, Spyro2NewWorld.DefaultName, Spyro2NewWorld.DefaultName, "Homeworld");
        var open = _w.OpenSpyro2LevelAsync(row);
        WaitFor(() => open.IsCompleted, 600);
        WaitFor(() => _w.Spyro2IconsPendingForTesting == 0, 300);
        Find<Button>(_w, "Spyro2ViewFly").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle(20);
        Say("status: " + Status2() + " | open " + _w.Spyro2LevelForTesting?.Index);
        Shot(3.0, "The extra homeworld, Crystal Isles, with its two levels, in Your game");
        Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), "Crystal Isles: reached from Dragon Shores", 4.5);
    }

    // ---- Step: the Year of the Dragon tab: other games' objects, power-ups, a Spyro 2 orb; Spyro the Dragon's Artisans in Seashell.
    private static void Y3Content2()
    {
        ToGame(EditorGame.YearOfTheDragon);
        OpenYotd("Sunny Villa");
        TabTo("YotdWorkspaceTabs", 1);
        MainWindow.YotdNoticeAnswerForTesting = (h, t, _) => { Say("  notice " + h + ": " + t); return 0; };
        _w.PowerSettingsForTesting = () => (20, 1, null);
        try
        {
            var add = Find<Button>(_w, "YotdAddObjectButton");
            Point(add);
            var shown = _w.ShowYotdAddObjectAsync();
            var dialog = WaitWindow(w => w.Name == "YotdAddObjectDialog", 120);
            Settle(6);
            var area = Find<ComboBox>(dialog, "YotdAddObjectArea");
            var list = Find<ListBox>(dialog, "YotdAddObjectList");
            int powers = Enumerable.Range(0, area.ItemCount).First(i => area.Items[i]?.ToString() == MainWindow.YotdPowersListLabel);
            foreach (var (index, caption) in new[] { (0, "Spyro the Dragon's objects in Year of the Dragon"), (1, "Spyro 2's objects in Year of the Dragon"), (powers, "Power-ups in Year of the Dragon too") })
            {
                Point(area, dialog); area.SelectedIndex = index; Settle(8);
                Shot(2.2, caption, click: true);
            }
            var gate = list.Items.Cast<object?>().FirstOrDefault(i => i?.ToString()?.StartsWith("Invincibility power-up", StringComparison.Ordinal) == true) ?? list.Items.Cast<object?>().First();
            Point(list.ContainerFromItem(gate!) as Control ?? list, dialog); list.SelectedItem = gate; Settle(4);
            Shot(1.8, "An invincibility power-up: lit after one enemy is defeated", click: true);
            var confirm = Find<Button>(dialog, "YotdAddObjectConfirm");
            Point(confirm, dialog);
            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            WaitTask(shown, 600); Settle(20); WaitFor(() => !_w.YotdBuildingForTesting, 300); Settle(6);
            Say("status: " + Status3());
            Shot(2.0, "Added to Sunny Villa");
            if (Env("SHOWCASE_Y3_CHEST", "0") == "1" && _w.YotdAreaForTesting is { } here && _w.YotdPowerChoices(here).FirstOrDefault(c => c.Box && c.Refusal == null) is { } chest)
            {
                var t = _w.AddYotdPowerAsync(chest); WaitTask(t, 600); Settle(20); WaitFor(() => !_w.YotdBuildingForTesting, 300); Settle(6);
                Say("status: " + Status3());
                Shot(2.0, "…and a metal chest: only an invincible charge breaks it");
            }
        }
        catch (Exception e) { Say("y3 powers: " + e.Message); }
        finally { _w.PowerSettingsForTesting = null; }
        foreach (var (key, caption) in new[] { ("spyro2:orb", "A Spyro 2 orb: green and gold, bouncing, counted in the Atlas") })
        {
            MainWindow.YotdForeignChoiceForTesting = () => key;
            var add = Find<Button>(_w, "YotdAddObjectButton");
            Point(add);
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(20); WaitFor(() => !_w.YotdBuildingForTesting, 300); Settle(6);
            Say("status: " + Status3());
            Shot(2.4, caption, click: true);
        }
        MainWindow.YotdForeignChoiceForTesting = null;
        // Spyro the Dragon's Artisans in Seashell's place: its deadly water drowns Spyro as in Spyro the Dragon.
        string host = Env("SHOWCASE_Y3D_LEVEL", "Seashell Shore"), from = Env("SHOWCASE_Y3D_FROM", "artisans");
        OpenYotd(host);
        _w.YotdFromSpyro1ChoiceForTesting = () => from;
        try
        {
            MenuShot(Find<Button>(_w, "YotdCreateMenu"), 1.6, "Create ▾ › New Level from Spyro the Dragon…", pick: ShellMenuWords.FromSpyro1);
            var t = _w.YotdFromSpyro1Async();
            WaitBusy(t, 540, "Reading Spyro the Dragon's level…", _ => false);
            WaitFor(() => !_w.YotdBuildingForTesting, 300); Settle(12);
            Say("status: " + Status3());
            Shot(2.6, $"Spyro the Dragon's {from} as {host}: its bad water drowns, as in Spyro the Dragon");
            Fly(Find<EditorViewport>(_w, "YotdViewport"), $"Spyro the Dragon's level in Year of the Dragon", 3.5);
        }
        finally { _w.YotdFromSpyro1ChoiceForTesting = null; MainWindow.YotdNoticeAnswerForTesting = null; }
    }

    // ---- Step: Year of the Dragon Random Game, everything new, with fly-ins, power-ups and the extra homeworld.
    private static void Y3Game2()
    {
        ToGame(EditorGame.YearOfTheDragon);
        OpenYotd("Sunny Villa");
        MenuShot(Find<Button>(_w, "YotdCreateMenu"), 1.6, "Create ▾ › Random Game…", pick: "Random Game…");
        var task = _w.YotdRandomGameAsync();
        var dialog = WaitWindow(w => w.Name == "YotdRandomGameDialog", 120);
        Settle(6);
        Shot(2.4, "Year of the Dragon: Random Game");
        var grounds = Find<ComboBox>(dialog, "YotdRandomGameGrounds");
        Point(grounds, dialog); grounds.SelectedIndex = 0; Settle(4);
        Shot(1.8, "Everything new: every level and homeworld", click: true);
        foreach (var (name, caption) in new[] { ("YotdRandomGameFlyIn", "Fly-ins, like Spyro the Dragon's"), ("YotdRandomGamePowers", "Power-ups, and power shrines"), ("YotdRandomGameExtraHomeworld", "An extra homeworld") })
        {
            var box = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == name);
            if (box == null || !box.IsEnabled) { Say("no " + name); continue; }
            Point(box, dialog); box.IsChecked = true; Settle(3);
            Shot(1.5, caption, click: true);
        }
        var seed = Find<TextBox>(dialog, "YotdRandomGameSeed");
        Point(seed, dialog); seed.Text = Env("SHOWCASE_Y3_SEED", "3131"); Settle(2);
        Shot(1.0, "A seed", click: true);
        var make = Find<Button>(dialog, "YotdRandomGameMake");
        Point(make, dialog); Shot(0.8, "Make", click: true);
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 560, "Making every level new… (sped up)", w =>
        {
            if (w.Name != "YotdRandomGameMadeDialog" && w.Name != "YotdNotice") return false;
            Settle(6);
            Say("made: " + string.Join("\n", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
            Shot(6.0, "Checked: this game can be finished");
            var ok = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name is "YotdRandomGameMadeOk" or "YotdNoticeButton0")
                     ?? w.GetLogicalDescendants().OfType<Button>().Last();
            ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        });
        Settle(10);
        Say("status: " + Status3());
        OpenYotd(Env("SHOWCASE_Y3_SHOW", "Sunny Villa"));
        Fly(Find<EditorViewport>(_w, "YotdViewport"), "A new " + Env("SHOWCASE_Y3_SHOW", "Sunny Villa"), 4.5);
    }

    // ---- Step: Spyro the Dragon Random Game: "Everything That Can Be" shown; the video makes Artisans' world.
    private static void S1Game2()
    {
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("artisans");
        MenuShot(Find<Button>(_w, "EditorCreateMenu"), 1.6, "Create ▾ › Random Game…", pick: ShellMenuWords.RandomGame);
        var task = (Task)Invoke(_w, "RandomGameAsync")!;
        var dialog = WaitWindow(w => w.Name == "RandomGameDialog", 120);
        Settle(6);
        Shot(2.4, "Spyro the Dragon: Random Game");
        var everything = Find<Button>(dialog, "RandomGameEverything");
        Point(everything, dialog); everything.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(4);
        Shot(2.4, "Everything that can be new: 28 places (about an hour to make)", click: true);
        var keep = Env("SHOWCASE_S1G_LEVELS", "11,12,13").Split(',').Select(int.Parse).ToHashSet();
        foreach (var box in dialog.GetLogicalDescendants().OfType<CheckBox>().Where(b => b.Name?.StartsWith("RandomGameLevel", StringComparison.Ordinal) == true && b.Name.Length > "RandomGameLevel".Length && char.IsDigit(b.Name["RandomGameLevel".Length])))
            if (!keep.Contains(int.Parse(box.Name!["RandomGameLevel".Length..]))) box.IsChecked = false;
        Settle(6);
        var first = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == "RandomGameLevel11");
        if (first != null) Point(first, dialog);
        Shot(2.6, "For the video: Artisans' three levels", click: true);
        var seed = Find<TextBox>(dialog, "RandomGameSeed");
        Point(seed, dialog); seed.Text = Env("SHOWCASE_S1G_SEED", "1129"); Settle(2);
        Shot(1.0, "A seed", click: true);
        var make = Find<Button>(dialog, "RandomGameMake");
        Point(make, dialog); Shot(0.8, "Make", click: true);
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 560, "Making the levels new… (sped up)", w =>
        {
            if (w.Name != "RandomGameMadeDialog") return false;
            Settle(6);
            Say("made: " + string.Join("\n", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
            Shot(6.0, "Checked: this game can be finished");
            Find<Button>(w, "RandomGameMadeOk").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        });
        Settle(10);
        Say("status: " + Status1());
        OpenSpyro1("darkhollow");
        Orbit(Get<EditorViewport>(_w, "_viewport"), "A new Dark Hollow", 4.5);
    }
}
