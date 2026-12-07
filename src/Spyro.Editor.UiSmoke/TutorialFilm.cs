using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Cache;
using Spyro.Editor.Core.Spyro2;

/// <summary>Lab only (never in the gate): the 1.0 tutorial video's steps for <c>--showcase-film</c> (ShowcaseFilm.cs). The
/// window is drawn at twice its size (SHOWCASE_SCALE, default 2) so the video can zoom onto the part in use and stay sharp;
/// each shot also records what to frame: <c>zoom</c> (set by the step), the open dialog (<c>dlg</c>) or menu (<c>menu</c>).
/// Steps: t1 (opening the discs on a fresh project), t2s1 / t2s2 / t2y3 (editing on each tab), t2bin (Create BIN with the
/// grounding check), t3 (Random Level, then Create BIN), t4s2 / t4y3 / t4s1 (Random Game) and the Create BINs the video
/// plays (s2edit, y3edit, s2gamebin, y3gamebin). The games made are kept in &lt;out&gt;/built/keep/&lt;name&gt;.</summary>
internal static partial class ShowcaseFilm
{
    private static readonly double S = double.Parse(Environment.GetEnvironmentVariable("SHOWCASE_SCALE") ?? "2", CultureInfo.InvariantCulture);
    private static Rect? _zoom, _menuRect, _dialogRect;
    private static string? _chapter;
    private static string _usa = "", _s2 = "", _yotd = "", _project = "";

    /// <summary>A window drawn afresh at the film's scale (its whole visual tree, nothing kept from an earlier frame).</summary>
    private static Bitmap? Fresh(Window d)
    {
        ScaleUp(d);
        var rtb = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(d.Bounds.Width * S), (int)Math.Ceiling(d.Bounds.Height * S)), new Avalonia.Vector(96 * S, 96 * S));
        rtb.Render(d);
        return rtb;
    }

    private static bool _dialogOnly => Environment.GetEnvironmentVariable("SHOWCASE_DIALOG_ONLY") == "1";

    /// <summary>For a dialog-only take: pictures the Make press, then closes the window with Cancel (nothing made).</summary>
    private static bool CancelInstead(Window dialog, Task task)
    {
        if (!_dialogOnly) return false;
        var cancel = dialog.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string) == "Cancel");
        if (cancel != null) cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); else dialog.Close();
        WaitFor(() => task.IsCompleted, 120); Settle(6);
        return true;
    }

    private static void ScaleUp(TopLevel t)
    {
        if (S <= 1 || Math.Abs(t.RenderScaling - S) < 0.01) return;
        try { t.SetRenderScaling(S); Settle(3); } catch (Exception e) when (e is InvalidCastException or NotSupportedException or InvalidOperationException) { }
    }

    /// <summary>The rectangle <paramref name="c"/> covers in the picture (logical units of the 1600 x 900 window).</summary>
    private static Rect? RectOf(Control c, Window? dialog = null)
    {
        Settle(1);
        var host = dialog ?? (TopLevel.GetTopLevel(c) as Window) ?? _w;
        var p = c.TranslatePoint(new Avalonia.Point(0, 0), host);
        if (p == null) return null;
        var r = new Rect(p.Value.X, p.Value.Y, c.Bounds.Width, c.Bounds.Height);
        if (host == _w) return r;
        var (ox, oy, scale) = Placement(host);
        return new Rect(ox + r.X * scale, oy + r.Y * scale, r.Width * scale, r.Height * scale);
    }

    private static void Zoom(Control c, Window? dialog = null, double pad = 28) { if (RectOf(c, dialog) is { } r) _zoom = r.Inflate(pad); }
    private static void ZoomOn(params Control[] cs)
    {
        Rect? all = null;
        foreach (var c in cs) if (RectOf(c) is { } r) all = all is { } a ? a.Union(r) : r;
        _zoom = all?.Inflate(28);
    }
    private static void ZoomRect(double x, double y, double w, double h) => _zoom = new Rect(x, y, w, h);
    private static void Wide() => _zoom = new Rect(0, 0, W, H);
    private static void Auto() => _zoom = null;
    /// <summary>The right-hand side (the Selected box and the five tabs).</summary>
    private static void ZoomPanel() => ZoomRect(1205, 130, 395, 770);

    /// <summary>The row of a level list (or any panel) showing <paramref name="text"/>.</summary>
    private static Control? Row(Control rows, string text)
    {
        var t = rows.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(b => b.Text == text);
        if (t == null) return null;
        return t.GetLogicalAncestors().OfType<Button>().FirstOrDefault() as Control ?? t;
    }

    private static void Expand(string field)
    {
        if (Get<Control?>(_w, field) is Expander e) { e.IsExpanded = true; Settle(6); e.BringIntoView(); Settle(4); }
    }

    private static void Try(string what, Action a)
    {
        try { a(); }
        catch (Exception e) { Say($"PART {what} FAILED: {e.GetType().Name}: {e.Message}"); try { foreach (var d in _w.OwnedWindows.ToList()) d.Close(); Settle(4); } catch { } }
    }

    private static (double X, double Y, double Z, int Yaw)? Entry(EditorViewport view)
    {
        var pose = Get<PortableLevelEntryPose?>(view, "_levelEntryPose");
        return pose == null ? null : (pose.X, pose.Y, pose.Z, pose.YawByte);
    }

    private static (double X, double Y) Ahead((double X, double Y, double Z, int Yaw) e, double d, double side)
    {
        double a = e.Yaw / 256.0 * 2 * Math.PI;
        return (e.X + d * Math.Cos(a) - side * Math.Sin(a), e.Y + d * Math.Sin(a) + side * Math.Cos(a));
    }

    private static void Saved1()
    {
        var saved = (Task<bool>)Invoke(_w, "SaveCurrentEditsAsync", new object?[] { null })!;
        WaitTask(saved, 120); Settle(4);
    }

    private static bool Tutorial(string step)
    {
        switch (step)
        {
            case "t1": T1(); return true;
            case "t2s1": T2S1(); return true;
            case "t2bin": T2Bin(); return true;
            case "t2lib": T2Lib(); return true;
            case "t2noegg": T2NoEgg(); return true;
            case "t2obj": T2Obj(Env("SHOWCASE_OBJ", "Orb"), Env("SHOWCASE_OBJ_LEVEL", "artisans")); return true;
            case "t2fit": T2Fit(Env("SHOWCASE_OBJ_LEVEL", "artisans")); return true;
            case "t3": T3(); return true;
            case "t3bin": T3Bin(); return true;
            case "t2s2": T2S2(); return true;
            case "s2edit": _chapter = "2"; S2Bin("edit"); return true;
            case "t2y3": T2Y3(); return true;
            case "y3edit": _chapter = "2"; Environment.SetEnvironmentVariable("SHOWCASE_Y3_TAG", "y3-edit"); Y3Bin(); return true;
            case "t4s2": T4S2(); return true;
            case "s2gamebin": _chapter = "4"; S2Bin("allnew"); return true;
            case "t4y3": T4Y3(); return true;
            case "y3gamebin": _chapter = "4"; Environment.SetEnvironmentVariable("SHOWCASE_Y3_TAG", "y3-allnew"); Y3Bin(); return true;
            case "t4s1": T4S1(); return true;
            case "rglogic": RandomGameLogicOnly(); return true;
            case "y3show": Y3Show(); return true;
            case "t2music": T2Music(); return true;
            case "t3dlg": Environment.SetEnvironmentVariable("SHOWCASE_DIALOG_ONLY", "1"); try { T3(); } finally { Environment.SetEnvironmentVariable("SHOWCASE_DIALOG_ONLY", null); } return true;
            case "t4s2dlg": Environment.SetEnvironmentVariable("SHOWCASE_DIALOG_ONLY", "1"); try { T4S2(); } finally { Environment.SetEnvironmentVariable("SHOWCASE_DIALOG_ONLY", null); } return true;
            case "t4y3dlg": Environment.SetEnvironmentVariable("SHOWCASE_DIALOG_ONLY", "1"); try { T4Y3(); } finally { Environment.SetEnvironmentVariable("SHOWCASE_DIALOG_ONLY", null); } return true;
            case "t4s1dlg": Environment.SetEnvironmentVariable("SHOWCASE_DIALOG_ONLY", "1"); try { T4S1(); } finally { Environment.SetEnvironmentVariable("SHOWCASE_DIALOG_ONLY", null); } return true;
            case "names": Names(); return true;
            default: return false;
        }
    }

    /// <summary>Lists the named controls of every open window (to find a dialog's parts).</summary>
    private static void Names()
    {
        foreach (var d in _w.OwnedWindows)
            Say("window " + d.Name + ": " + string.Join(", ", d.GetLogicalDescendants().OfType<Control>().Where(c => !string.IsNullOrEmpty(c.Name)).Select(c => c.GetType().Name + ":" + c.Name)));
    }

    // ---- Chapter 1: open your discs on the three tabs; the project, Save, the level list.
    private static void T1()
    {
        _chapter = "1";
        ToGame(EditorGame.Spyro1); Settle(10);
        Wide();
        Shot(3.0, "Spyro Multi-Editor 1.0: one editor for all three Spyro games");
        var open = Find<Button>(_w, "WelcomeOpenGame");
        var card = Find<Control>(_w, "WelcomeOverlay");
        Zoom(card, null, 40);
        Shot(3.4, "It works on your own game discs, and never changes them");
        Point(open);
        Shot(2.6, "Click Open Game… and choose your Spyro the Dragon disc (.cue or .bin)", click: true);
        var reading = (Task)Invoke(_w, "ChooseSourceDiscImageAsync")!;
        Wide();
        WaitBusy(reading, 1800, "The editor reads every level from the disc (once)", _ => false);
        WaitIdle(); Settle(20);
        Say("after open: " + Status1());
        Wide();
        Shot(2.4, "Ready: Artisans, the first homeworld");
        // The project bar: copy a Spyro Editor project in, or not now.
        Try("offer", () =>
        {
            var offer = Find<Control>(_w, "CopyProjectInOffer");
            if (!offer.IsVisible) return;
            var later = Find<Button>(_w, "CopyProjectInOfferNotNow");
            Zoom(offer, null, 10);
            Point(Find<Button>(_w, "CopyProjectInOfferCopy"));
            Shot(3.2, "Your work is kept in a project: you can copy a Spyro Editor project in", click: false);
            Point(later);
            later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(8);
            Shot(1.4, "…or start fresh: Not Now", click: true);
        });
        var nav = Find<Control>(_w, "GameNavigatorRows");
        Zoom(nav, null, 24);
        Shot(3.0, "Your game: every homeworld and level, in the game's order");
        if (Row(nav, "Stone Hill") is { } row) { Point(row); Shot(1.6, "Click a level to open it", click: true); }
        OpenSpyro1("stonehill");
        var view = Get<EditorViewport>(_w, "_viewport");
        Wide();
        Orbit(view, "The level opens in the middle: drag to look round, scroll to zoom", 4.0);
        view.RefreshFlyCameraForLoadedLevel(); Settle(8);
        foreach (var (name, caption) in new[] { ("EditMapViewButton", "Edit Map: the whole level from above"), ("GameCameraViewButton", "Game Camera: fly through it with W A S D") })
        {
            var b = Find<Button>(_w, name);
            Point(b); b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(20);
            if (name == "GameCameraViewButton") { Orbit(view, caption, 0.2); }
            Wide();
            Shot(2.6, caption, click: true);
        }
        // The right side: the Selected box and the five tabs.
        foreach (var field in new[] { "_modernTerrainWorkspaceTab", "_modernObjectWorkspaceTab", "_modernLevelWorkspaceTab", "_modernLinksWorkspaceTab", "_modernGameWorkspaceTab" })
        {
            var tab = Get<TabItem>(_w, field);
            Point(tab); tab.IsSelected = true; Settle(6);
            ZoomPanel();
            Shot(1.5, "Five tabs: Ground · Objects · Look · Links · Game", click: true);
        }
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(4);
        Auto();
        MenuShot(Find<Button>(_w, "EditorFileMenu"), 3.4, "☰: Open Game, Undo, Project Data, Help and more");
        var save = Find<Button>(_w, "SaveLevelButton");
        Point(save); ZoomRect(980, 20, 620, 200);
        Shot(2.4, "Save keeps your changes in your project (⌘S)", click: true);
        // Spyro 2.
        var tab2 = Find<Button>(_w, "GameTabSpyro2");
        Point(tab2); ZoomRect(0, 0, 760, 428);
        Shot(1.6, "Spyro 2: Ripto's Rage! has a tab of its own", click: true);
        ToGame(EditorGame.Spyro2); Settle(10);
        var open2 = Find<Button>(_w, "Spyro2OpenDiscButton");
        Point(open2); ZoomRect(0, 100, 560, 315);
        Shot(2.4, "Click Open Spyro 2 Disc… (once)", click: true);
        var c2 = (Task)Invoke(_w, "ChooseSpyro2DiscAsync")!;
        WaitBusy(c2, 900, "Reading Spyro 2…", _ => false);
        WaitFor(() => Get<ISpyro2Source?>(_w, "_spyro2Source")?.Disc != null, 600); Settle(10);
        var nav2 = Find<Control>(_w, "Spyro2NavigatorRows");
        if (Row(nav2, "Summer Forest") is { } r2) Point(r2);
        Zoom(nav2, null, 24);
        Shot(2.4, "Its homeworlds and levels", click: true);
        OpenSpyro2("Summer Forest");
        Wide();
        Orbit(Find<EditorViewport>(_w, "Spyro2Viewport"), "The same layout on every tab", 3.4);
        // Year of the Dragon.
        var tab3 = Find<Button>(_w, "GameTabYotd");
        Point(tab3); ZoomRect(0, 0, 760, 428);
        Shot(1.6, "And Spyro: Year of the Dragon", click: true);
        ToGame(EditorGame.YearOfTheDragon); Settle(10);
        var open3 = Find<Button>(_w, "YotdOpenDiscButton");
        Point(open3); ZoomRect(0, 100, 560, 315);
        Shot(2.0, "Open Year of the Dragon Disc…", click: true);
        MainWindow.YotdNoticeAnswerForTesting ??= (_, _, _) => 0;
        var c3 = (Task)Invoke(_w, "ChooseYotdDiscAsync")!;
        WaitBusy(c3, 900, "Reading Year of the Dragon…", _ => false);
        Settle(10);
        OpenYotd("Sunny Villa");
        var nav3 = Find<Control>(_w, "YotdNavigatorRows");
        Zoom(nav3, null, 24);
        Shot(2.6, "Each level with its sub-areas");
        Wide();
        Orbit(Find<EditorViewport>(_w, "YotdViewport"), "Sunny Villa", 3.0);
        // Find any command.
        Try("search", () =>
        {
            var box = Find<TextBox>(_w, "YotdSearchBox");
            Point(box);
            box.Focus(); box.Text = "random"; Settle(12);
            var popup = _w.GetLogicalDescendants().OfType<Popup>().FirstOrDefault(p => p.PlacementTarget == box);
            if (popup != null) { popup.IsOpen = true; Settle(10); _menuButton = box; _menuPopup = popup.Child; }
            Auto();
            Shot(3.6, "Find any command (⌘K): type what you want to do", click: true);
            if (popup != null) popup.IsOpen = false;
            _menuButton = null; _menuPopup = null; box.Text = ""; Settle(4);
        });
        ToGame(EditorGame.Spyro1); Settle(6);
        _chapter = null; Auto();
    }

    // ---- Chapter 2 (Spyro the Dragon): select, move, copy, remove, Undo; Add Object with other games' objects and
    // collectibles (a Spyro 2 orb and a Year of the Dragon egg ahead of Artisans' start); Look › Music.
    private static void T2S1()
    {
        _chapter = "2";
        OpenSpyro1("artisans");
        var view = Get<EditorViewport>(_w, "_viewport");
        view.SetViewMode(ViewportViewMode.Fly3D); view.RefreshFlyCameraForLoadedLevel(); Settle(10);
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(2);
        var entry = Entry(view);
        Say("entry: " + entry);
        Wide();
        Shot(2.4, "Artisans: Spyro the Dragon's first homeworld");
        // Select a gem near the start.
        var gems = view.Mobys.Where(m => m.TreasureValue > 0 && !m.IsRemoved).ToList();
        var gem = entry is { } e0
            ? gems.OrderBy(m => Math.Abs(Math.Sqrt(Math.Pow(m.Position.X - e0.X, 2) + Math.Pow(m.Position.Y - e0.Y, 2)) - 220)).First()
            : gems.First();
        view.SelectMoby(gem, true); Settle(8);
        var at = Project(view, gem.Position.X, gem.Position.Y, gem.Position.Z);
        Shot(2.0, "Click an object to select it", at, click: true);
        ZoomPanel();
        Shot(2.6, "The Selected box says what it is and what it gives");
        Wide();
        Click(Find<Button>(_w, "ViewportActionButton"), 1.6, "Frame Selection brings it into view");
        at = Project(view, gem.Position.X, gem.Position.Y, gem.Position.Z);
        Shot(1.2, "Frame Selection brings it into view", at);
        for (int i = 0; i < 16; i++)
        {
            Invoke(_w, "NudgeSelectedMoby", 3f, 2f, 0f); Settle(1);
            var g = Sel();
            ShotRaw(1.0 / 12, "Drag it to move it", g == null ? null : Project(view, g.Position.X, g.Position.Y, g.Position.Z), false);
        }
        Shot(1.0, "Drag it to move it");
        var copy = Get<Button>(_w, "_objectCopyButton");
        var paste = Get<Button>(_w, "_objectPasteButton");
        var remove = Get<Button>(_w, "_objectRemoveButton");
        var undo = Get<Button>(_w, "_objectUndoRemoveButton");
        ZoomOn(copy, paste, remove);
        Point(copy); Invoke(_w, "CopySelectedMoby"); Settle(4);
        Shot(1.4, "Copy…", click: true);
        Point(paste);
        var pasted = (Task)Invoke(_w, "PasteMobyClipboardAtViewportAsync", new Avalonia.Point(view.Bounds.Width * 0.55, view.Bounds.Height * 0.6))!;
        WaitTask(pasted, 120); Settle(6);
        Shot(1.4, "…and Paste: a second one", click: true);
        Wide();
        if (Sel() is { } p2) Shot(1.6, "…and Paste: a second one", Project(view, p2.Position.X, p2.Position.Y, p2.Position.Z));
        ZoomOn(copy, paste, remove);
        Point(remove);
        Invoke(_w, "RemoveSelectedMoby"); Settle(6);
        Shot(1.6, "Remove takes it out…", click: true);
        Try("undo", () =>
        {
            ZoomOn(undo);
            _zoom = _zoom is { } z ? z.Inflate(new Thickness(160, 90)) : null;
            Point(undo);
            Invoke(_w, "UndoLastRemovedMoby"); Settle(6);
            Shot(1.8, "…and Undo brings it back", click: true);
        });
        // Add Object: every game's objects.
        Try("add object", () =>
        {
            var libraryButton = Find<Button>(_w, "UniversalMobyLibraryButton");
            ZoomPanel(); Point(libraryButton);
            Shot(1.6, "Add Object…", click: true);
            Auto();
            var shown = (Task)Invoke(_w, "ShowUniversalMobyLibraryAsync", _w, null, null)!;
            var library = WaitWindow(w => w.Title?.StartsWith("Add object", StringComparison.Ordinal) == true, 300);
            WaitFor(() => Find<ListBox>(library, "UniversalMobyList").ItemCount > 150, 300); Settle(8);
            Shot(2.4, "Add Object: every object of all three games");
            var cats = Find<ListBox>(library, "UniversalMobyCategories");
            object? Cat(string word) => cats.Items.Cast<object?>().FirstOrDefault(c => c?.ToString()?.Contains(word, StringComparison.Ordinal) == true);
            Say("categories: " + string.Join(" | ", cats.Items.Cast<object?>().Select(c => c?.ToString())));
            foreach (var (word, caption) in new[] { ("Spyro 2", "Spyro 2's objects, in Spyro the Dragon"), ("Year of the Dragon", "Year of the Dragon's too") })
            {
                if (Cat(word) is { } c) { Point(cats.ContainerFromItem(c) as Control ?? cats, library); cats.SelectedItem = c; Settle(10); Shot(2.4, caption, click: true); }
                else
                {
                    var box = Find<TextBox>(library, "UniversalMobySearch");
                    Point(box, library); box.Text = word; Settle(12);
                    Say($"search {word}: {Find<ListBox>(library, "UniversalMobyList").ItemCount}");
                    Shot(2.6, caption, click: true);
                }
            }
            library.Close(); WaitTask(shown, 60); Settle(4);
        });
        // Collectibles: a Spyro 2 orb and a Year of the Dragon egg, ahead of the start.
        foreach (var (word, caption, addedCaption, dist, side) in new[]
                 {
                     ("Orb", "Collectibles › Objectives: Spyro 2's orb", "A Spyro 2 orb in Spyro the Dragon", 150.0, -40.0),
                     ("Egg", "…and a Year of the Dragon egg", "A Year of the Dragon egg, to hatch", 260.0, 50.0),
                 })
        {
            Try("objective " + word, () =>
            {
                if (Sel() == null) { view.SelectMoby(gem, false); Settle(4); }
                var libraryButton = Find<Button>(_w, "UniversalMobyLibraryButton");
                Point(libraryButton);
                var shown = (Task)Invoke(_w, "ShowUniversalMobyLibraryAsync", _w, "Collectibles", "Objectives")!;
                var library = WaitWindow(w => w.Title?.StartsWith("Add object", StringComparison.Ordinal) == true, 300);
                var list = Find<ListBox>(library, "UniversalMobyList");
                WaitFor(() => list.ItemCount > 0, 300); Settle(8);
                Say("objectives: " + string.Join(" | ", list.Items.Cast<object?>().Select(i => i?.ToString())));
                // (By the entry's name: its whole record text matched "Orb" in the egg's "BehaviorBytes", so the first take
                // checked the egg twice and called the orb refused.)
                static string EntryName(object? e) => e?.GetType().GetProperty("Name")?.GetValue(e) as string ?? "";
                var entry1 = list.Items.Cast<object?>().FirstOrDefault(i => EntryName(i).Contains(word, StringComparison.OrdinalIgnoreCase)) ?? list.Items.Cast<object?>().First();
                Point(list.ContainerFromItem(entry1!) as Control ?? list, library);
                list.SelectedItem = entry1; Settle(10);
                Shot(2.6, caption, click: true);
                var add = Find<Button>(library, "UniversalMobyAddHere");
                // (1.0: Add is off while the level is checked, and stays off for what the level has no room for.)
                var fit = Find<TextBlock>(library, "UniversalMobyFitText");
                WaitFor(() => fit.Text?.StartsWith("Checking", StringComparison.Ordinal) != true, 300); Settle(4);
                if (!add.IsEnabled)
                {
                    Say($"not added ({word}): {fit.Text}");
                    library.Close(); WaitTask(shown, 60); Settle(4);
                    return;
                }
                Point(add, library);
                Shot(0.9, caption, click: true);
                add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                WaitTask(shown, 300); Settle(10);
                if (Sel() is { } a && entry is { } en)
                {
                    var (tx, ty) = Ahead(en, dist, side);
                    Invoke(_w, "NudgeSelectedMoby", (float)(tx - a.Position.X), (float)(ty - a.Position.Y), (float)(en.Z - a.Position.Z)); Settle(6);
                    Say($"placed {word} at {Sel()?.Position}");
                }
                Click(Find<Button>(_w, "ViewportActionButton"), 0.1, null);
                Wide();
                if (Sel() is { } b) Shot(2.4, addedCaption, Project(view, b.Position.X, b.Position.Y, b.Position.Z));
            });
        }
        Saved1();
        // Look › Music: a song from Spyro 2.
        Try("music", () =>
        {
            var look = Get<TabItem>(_w, "_modernLevelWorkspaceTab");
            ZoomPanel(); Point(look); look.IsSelected = true; Settle(6);
            Shot(1.2, "Look: this level's name, music and sky", click: true);
            Expand("_retailMusicDisclosure");
            var songs = Get<ComboBox>(_w, "_levelMusicTrackBox");
            int si = Enumerable.Range(0, songs.ItemCount).FirstOrDefault(i => songs.Items[i]?.ToString()?.Contains(Env("SHOWCASE_S1_SONG", "Glimmer"), StringComparison.Ordinal) == true, -1);
            Say("songs: " + songs.ItemCount + " pick " + si);
            Point(songs);
            if (si >= 0) { songs.SelectedIndex = si; Settle(6); }
            Shot(2.6, "Music: any song from all three games", click: true);
            var apply = Get<Button>(_w, "_levelMusicSaveButton");
            Point(apply);
            var t = (Task)Invoke(_w, "SaveLevelMusicPlanAsync")!; WaitTask(t, 120); Settle(6);
            Say("music: " + Status1());
            Shot(1.8, "Apply Music: Artisans plays Spyro 2's Glimmer", click: true);
        });
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(4);
        var save = Find<Button>(_w, "SaveLevelButton");
        Point(save); ZoomRect(980, 20, 620, 200);
        Saved1();
        Shot(1.6, "Save", click: true);
        var positions = view.Mobys.Where(m => !m.IsRemoved).Select(m => new { cls = m.Type, x = m.Position.X, y = m.Position.Y, z = m.Position.Z }).ToList();
        File.WriteAllText(Path.Combine(_out, "t2s1-objects.json"), JsonSerializer.Serialize(new { entry = entry is { } q ? new[] { q.X, q.Y, q.Z, q.Yaw } : null, positions }));
        Auto();
    }

    /// <summary>Create BIN for Spyro the Dragon with the export check and the grounding check's Fix It; New Game starts in
    /// <paramref name="startWord"/>; the game is kept as <paramref name="tag"/>.</summary>
    private static void S1BinAs(string tag, string startWord, string startCaption)
    {
        var badge = Find<Button>(_w, "ExportCheckBadge");
        Point(badge);
        var check = (Task)Invoke(_w, "ShowBuildSafetyInspectorAsync")!;
        var inspector = WaitWindow(w => w.Title == "Export Check", 300, check);
        if (inspector != null)
        {
            Settle(10);
            Shot(3.0, "The export check: is the game ready to make?", click: true);
            inspector.Close(); Settle(2);
        }
        WaitTask(check, 300);
        MainWindow.GroundingWindowEvenHeadlessForTesting = true;
        try
        {
            var button = Get<Button>(_w, "_toolbarCreateBinButton");
            Point(button); ZoomRect(980, 20, 620, 200);
            Shot(1.4, "Create BIN makes a game you can play", click: true);
            Auto();
            var made = (Task)Invoke(_w, "CreateObjectTestBinAsync")!;
            WaitBusy(made, 2400, "Making the game…", w =>
            {
                if (w.Name == "ProjectExportScope")
                {
                    Settle(4);
                    var start = Find<ComboBox>(w, "ExportStartLevel");
                    Say("start choices: " + string.Join(" | ", Enumerable.Range(0, start.ItemCount).Select(j => start.Items[j]?.ToString())));
                    int i = Enumerable.Range(0, start.ItemCount).FirstOrDefault(j => start.Items[j]?.ToString()?.Contains(startWord, StringComparison.Ordinal) == true, -1);
                    if (i < 0) i = startWord == "*new*" ? Enumerable.Range(0, start.ItemCount).FirstOrDefault(j => start.Items[j]?.ToString() != "Artisans", 0) : 0;
                    Point(start, w);
                    start.SelectedIndex = i; Settle(2);
                    Shot(2.8, startCaption, click: true);
                    var go = Find<Button>(w, "ExportCreate"); Point(go, w); Shot(0.8, startCaption, click: true);
                    go.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return true;
                }
                if (w.Title == "Export Check")
                {
                    Settle(8);
                    Shot(3.4, "The export check lists anything worth a look");
                    var anyway = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(x => (x.Content as string) == "Create BIN Anyway");
                    if (anyway == null) return false;
                    Point(anyway, w); Shot(1.2, "Create BIN Anyway", click: true);
                    anyway.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return true;
                }
                if (w.Name == "GroundingNotice")
                {
                    Settle(4);
                    Say("grounding: " + string.Join(" ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
                    Shot(4.0, "The grounding check: things not standing on the floor");
                    var fix = Find<Button>(w, "GroundingButton0"); Point(fix, w); Shot(1.2, "Fix It stands them on the floor", click: true);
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
            Shot(4.0, "If Create BIN stops, it says why, and Fix It For Me puts it right");
            Shot(0.8, "Fix It For Me", click: true);
            var repair = _w.ApplyPendingRepairForTestingAsync();
            WaitBusy(repair, 3600, "Fix It For Me: making the game…", w =>
            {
                if (w.Name != "LeftOutWindow") return false;
                Settle(6);
                Shot(5.0, "Made: anything left out is listed");
                var ok = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string) is "OK" or "Close" or "Done");
                if (ok != null) ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); else w.Close();
                return true;
            });
            Settle(6);
        }
        string? cue = (string?)Get<object?>(_w, "_createdGameCue") ?? (string?)Get<object?>(_w, "_lastExportedCuePath");
        Say("status: " + Status1());
        Say("cue: " + cue);
        if (cue != null && File.Exists(cue)) Keep(cue, tag);
        Wide();
        Shot(3.0, "Made: a .bin and .cue to play in any PlayStation emulator");
    }

    /// <summary>Add Object's window showing the other games' objects (found by typing), closed without adding.</summary>
    private static void T2Lib()
    {
        _chapter = "2";
        OpenSpyro1("artisans");
        var libraryButton = Find<Button>(_w, "UniversalMobyLibraryButton");
        ZoomPanel(); Point(libraryButton);
        Shot(1.4, "Add Object…", click: true);
        Auto();
        var shown = (Task)Invoke(_w, "ShowUniversalMobyLibraryAsync", _w, null, null)!;
        var library = WaitWindow(w => w.Title?.StartsWith("Add object", StringComparison.Ordinal) == true, 300);
        WaitFor(() => Find<ListBox>(library, "UniversalMobyList").ItemCount > 150, 300); Settle(8);
        Shot(2.6, "Add Object: every object of all three games");
        var box = Find<TextBox>(library, "UniversalMobySearch");
        foreach (var (word, caption) in new[] { ("Spyro 2", "Type to find one: Spyro 2's objects…"), ("Year of the Dragon", "…or Year of the Dragon's") })
        {
            Point(box, library); box.Text = word; Settle(12);
            var list = Find<ListBox>(library, "UniversalMobyList");
            Say($"search {word}: {list.ItemCount}");
            if (list.ItemCount > 2) { list.SelectedIndex = 1; Settle(10); }
            Shot(3.0, caption, click: true);
        }
        library.Close(); WaitTask(shown, 60); Settle(4);
    }

    /// <summary>Off camera: takes Artisans' Year of the Dragon egg out again (Create BIN found no texture room for it there).</summary>
    private static void T2NoEgg()
    {
        OpenSpyro1(Env("SHOWCASE_NOEGG_LEVEL", "artisans"));
        var view = Get<EditorViewport>(_w, "_viewport");
        foreach (var m in view.Mobys.Where(m => Math.Abs(m.Position.X - 5262) < 400 && Math.Abs(m.Position.Y - 3204) < 400))
            Say($"near: type {m.Type} {m.Label} removed {m.IsRemoved} at {m.Position}");
        foreach (var m in view.Mobys.Where(m => !m.IsRemoved && (m.Label.Contains("egg", StringComparison.OrdinalIgnoreCase) && m.Label.Contains("Year of the Dragon", StringComparison.Ordinal))).ToList())
        {
            view.SelectMoby(m, true); Settle(2); Invoke(_w, "RemoveSelectedMoby"); Settle(4);
            Say($"took out the egg at {m.Position}");
        }
        Saved1();
        Say("status: " + Status1());
    }

    /// <summary>Add Object › Collectibles › Objectives: the entry named <paramref name="word"/> (Spyro 2's orb or Year of the
    /// Dragon's egg), added near a gem and moved ahead of the level's start.</summary>
    private static void T2Obj(string word, string levelKey)
    {
        _chapter = "2";
        OpenSpyro1(levelKey);
        var view = Get<EditorViewport>(_w, "_viewport");
        view.SetViewMode(ViewportViewMode.Fly3D); view.RefreshFlyCameraForLoadedLevel(); Settle(10);
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(2);
        var entry = Entry(view);
        var gems = view.Mobys.Where(m => m.TreasureValue > 0 && !m.IsRemoved).ToList();
        var gem = entry is { } e0 ? gems.OrderBy(m => Math.Pow(m.Position.X - e0.X, 2) + Math.Pow(m.Position.Y - e0.Y, 2)).First() : gems.First();
        view.SelectMoby(gem, false); Settle(4);
        var libraryButton = Find<Button>(_w, "UniversalMobyLibraryButton");
        ZoomPanel(); Point(libraryButton);
        Shot(1.4, "Add Object…", click: true);
        Auto();
        var shown = (Task)Invoke(_w, "ShowUniversalMobyLibraryAsync", _w, "Collectibles", "Objectives")!;
        var library = WaitWindow(w => w.Title?.StartsWith("Add object", StringComparison.Ordinal) == true, 300);
        var list = Find<ListBox>(library, "UniversalMobyList");
        WaitFor(() => list.ItemCount > 0, 300); Settle(8);
        static string NameOf(object? e) => e?.GetType().GetProperty("Name")?.GetValue(e) as string ?? "";
        Say("objectives: " + string.Join(" | ", list.Items.Cast<object?>().Select(NameOf)));
        var item = list.Items.Cast<object?>().First(i => NameOf(i).Contains(word, StringComparison.OrdinalIgnoreCase));
        Point(list.ContainerFromItem(item!) as Control ?? list, library);
        list.SelectedItem = item; Settle(10);
        bool orb = word.Equals("Orb", StringComparison.OrdinalIgnoreCase);
        Shot(3.0, orb ? "Collectibles › Objectives: Spyro 2's orb" : "Collectibles › Objectives: a Year of the Dragon egg", click: true);
        var add = Find<Button>(library, "UniversalMobyAddHere");
        var fitText = Find<TextBlock>(library, "UniversalMobyFitText");
        WaitFor(() => fitText.Text?.StartsWith("Checking", StringComparison.Ordinal) != true, 300); Settle(4);
        Say($"fit: {fitText.Text} (Add near selection enabled: {add.IsEnabled})");
        Point(add, library);
        Shot(1.0, "Add near selection", click: true);
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitTask(shown, 300); Settle(10);
        Say("status: " + Status1());
        if (Sel() is { } a && entry is { } en)
        {
            var (tx, ty) = Ahead(en, orb ? 150 : 260, orb ? -40 : 50);
            Invoke(_w, "NudgeSelectedMoby", (float)(tx - a.Position.X), (float)(ty - a.Position.Y), (float)(en.Z - a.Position.Z)); Settle(6);
            Say($"placed {word}: {Sel()?.Label} at {Sel()?.Position}");
        }
        Click(Find<Button>(_w, "ViewportActionButton"), 0.1, null);
        Wide();
        if (Sel() is { } b) Shot(2.6, orb ? "A Spyro 2 orb in Spyro the Dragon" : "A Year of the Dragon egg, to hatch", Project(view, b.Position.X, b.Position.Y, b.Position.Z));
        Saved1();
        Auto();
    }

    /// <summary>1.0.1 check (not filmed): Add Object's fit answer for each of Collectibles › Objectives in a level, without
    /// adding anything, so it can be asked before and after a Create BIN.</summary>
    private static void T2Fit(string levelKey)
    {
        OpenSpyro1(levelKey);
        static string NameOf(object? e) => e?.GetType().GetProperty("Name")?.GetValue(e) as string ?? "";
        var shown = (Task)Invoke(_w, "ShowUniversalMobyLibraryAsync", _w, "Collectibles", "Objectives")!;
        var library = WaitWindow(w => w.Title?.StartsWith("Add object", StringComparison.Ordinal) == true, 300);
        var list = Find<ListBox>(library, "UniversalMobyList");
        WaitFor(() => list.ItemCount > 0, 300); Settle(8);
        foreach (var item in list.Items.Cast<object?>().ToList())
        {
            list.SelectedItem = item; Settle(10);
            var add = Find<Button>(library, "UniversalMobyAddHere");
            var fitText = Find<TextBlock>(library, "UniversalMobyFitText");
            WaitFor(() => fitText.Text?.StartsWith("Checking", StringComparison.Ordinal) != true, 300); Settle(4);
            Say($"fit {NameOf(item)}: {fitText.Text} (Add enabled: {add.IsEnabled})");
        }
        library.Close(); WaitTask(shown, 60); Settle(4);
    }

    private static void T2Bin()
    {
        _chapter = "2";
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("artisans");
        S1BinAs("s1-edit", "Artisans", "New Game starts in Artisans");
    }

    // ---- Chapter 3: a brand-new random level (Spyro the Dragon, in Stone Hill's place).
    private static void T3()
    {
        _chapter = "3";
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("stonehill");
        var create = Find<Button>(_w, "EditorCreateMenu");
        MenuShot(create, 2.0, "Open Create ▾ › Random Level…", pick: ShellMenuWords.RandomLevel);
        var task = (Task)Invoke(_w, "RandomLevelAsync")!;
        var dialog = WaitWindow(w => w.Name == "RandomLevelDialog", 300);
        WaitPreview(dialog, "RandomLevel");
        Say("random level window: " + string.Join(", ", dialog.GetLogicalDescendants().OfType<Control>().Where(c => !string.IsNullOrEmpty(c.Name)).Select(c => c.GetType().Name + ":" + c.Name)));
        Shot(2.6, "Random Level: a whole new level, laid out like Insomniac's own");
        void Pick(string name, string word, string caption)
        {
            var box = dialog.GetLogicalDescendants().OfType<ComboBox>().FirstOrDefault(b => b.Name == name);
            if (box == null) { Say("no " + name); return; }
            Say(name + ": " + string.Join(" | ", Enumerable.Range(0, box.ItemCount).Select(i => (box.Items[i] as ComboBoxItem)?.Content?.ToString() ?? box.Items[i]?.ToString())));
            int k = Enumerable.Range(0, box.ItemCount).FirstOrDefault(i => ((box.Items[i] as ComboBoxItem)?.Content?.ToString() ?? box.Items[i]?.ToString() ?? "").Contains(word, StringComparison.OrdinalIgnoreCase), -1);
            Point(box, dialog);
            if (k >= 0) { box.SelectedIndex = k; Settle(3); }
            Shot(2.0, caption, click: true);
        }
        void Tick(string name, string caption)
        {
            var box = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == name);
            if (box == null) { Say("no " + name); return; }
            Point(box, dialog); box.IsChecked = true; Settle(2);
            Shot(1.7, caption, click: true);
        }
        Pick("RandomLevelKind", Env("SHOWCASE_S1_KIND", "Clearings"), "Pick a kind of level");
        Pick("RandomLevelLook", Env("SHOWCASE_S1_STYLE", "all three"), "In the style of: any of the three games");
        Tick("RandomLevelSwim", "Tick Lakes to swim in");
        Tick("RandomLevelSupercharge", "Tick Supercharge track: a run down to a metal chest");
        Tick("RandomLevelBridges", "The games' own bridges");
        Tick("RandomLevelHouses", "The games' own houses and trees");
        Pick("RandomLevelPaths", "usual", "Paths: as the real levels have them");
        var seedBox = Find<TextBox>(dialog, "RandomLevelSeed");
        Point(seedBox, dialog); seedBox.Text = Env("SHOWCASE_S1_SEED", "20261206"); Settle(2);
        Shot(1.6, "A seed: the same seed makes the same level", click: true);
        var rebuild = Find<Button>(dialog, "RandomLevelRebuild");
        Point(rebuild, dialog);
        rebuild.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Shot(0.8, "Making the plan…", click: true);
        WaitPreview(dialog, "RandomLevel");
        Say("preview: " + Find<TextBlock>(dialog, "RandomLevelSummary").Text);
        Shot(4.0, "The plan: rooms, paths, the lake, the track");
        // (A re-take can keep the name an earlier take made: the same seed makes the same level, its made-up name aside.)
        if (Env("SHOWCASE_S1_NAME", "") is { Length: > 0 } levelName) { Find<TextBox>(dialog, "RandomLevelName").Text = levelName; Settle(2); }
        var place = Find<ComboBox>(dialog, "RandomLevelPlace");
        int p = Enumerable.Range(0, place.ItemCount).FirstOrDefault(i => place.Items[i]?.ToString()?.Contains("Stone Hill", StringComparison.Ordinal) == true, 0);
        Point(place, dialog);
        place.SelectedIndex = p; Settle(2);
        Shot(1.6, "In Stone Hill's place", click: true);
        var make = Find<Button>(dialog, "RandomLevelMake");
        Point(make, dialog);
        Shot(1.2, "Press Make", click: true);
        if (CancelInstead(dialog, task)) return;
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 900, "Making the level…", w =>
        {
            if (w.Name != "RandomLevelReadyDialog") return false;
            Settle(4);
            Say("ready: " + (w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "RandomLevelReadySummary")?.Text ?? ""));
            Shot(3.6, "Ready: a brand-new level");
            var ok = Find<Button>(w, "RandomLevelReadyOk"); Point(ok, w); Shot(0.6, "Ready: a brand-new level", click: true);
            ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        });
        Settle(20); WaitIdle();
        Say("status: " + Status1());
        var view = Get<EditorViewport>(_w, "_viewport");
        view.SetViewMode(ViewportViewMode.Fly3D); view.RefreshFlyCameraForLoadedLevel(); Settle(10);
        var scene0 = _w.FreshSceneForTesting;
        if (scene0 != null)
        {
            var vs = scene0.Surfaces.SelectMany(f => f.Vertices).ToList();
            var xs = vs.Select(v => (double)v.X).Order().ToList(); var ys = vs.Select(v => (double)v.Y).Order().ToList(); var zs = vs.Select(v => (double)v.Z).Order().ToList();
            _orbitBox = (xs[xs.Count / 2], ys[ys.Count / 2], zs[zs.Count / 2], Math.Max(xs[(int)(xs.Count * 0.95)] - xs[(int)(xs.Count * 0.05)], ys[(int)(ys.Count * 0.95)] - ys[(int)(ys.Count * 0.05)]));
            Wide();
            Orbit(view, "Its ground, hills, lake and buildings: all new", 6.0);
            _orbitBox = null;
        }
        // Random objects: gems, chests, creatures, a Spyro 2 orb and a Year of the Dragon egg.
        Try("random objects", () =>
        {
            Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(4);
            var card = Find<Control>(_w, "RandomObjectsCard");
            card.BringIntoView(); Settle(4);
            Get<NumericUpDown>(_w, "_randomObjectsTreasure").Value = 400;
            Get<NumericUpDown>(_w, "_randomObjectsOrbs").Value = 1;
            Get<NumericUpDown>(_w, "_randomObjectsYotdEggs").Value = 1;
            Settle(3);
            Zoom(card, null, 20);
            Point(Get<NumericUpDown>(_w, "_randomObjectsOrbs"));
            Shot(2.6, "Random objects: gems, chests, creatures, and other games' collectibles", click: true);
            var randomize = Find<Button>(_w, "RandomObjectsRandomize");
            Point(randomize);
            Shot(0.8, "Random objects: gems, chests, creatures, and other games' collectibles", click: true);
            var choice = Invoke(_w, "ReadRandomObjectsChoice");
            var placing = (Task)Invoke(_w, "RandomizeObjectsAsync", choice)!;
            Wide();
            WaitBusy(placing, 600, "Placing objects…", _ => false);
            Settle(10);
            Say("random objects: " + Status1());
            Say("placed: " + string.Join(", ", _w.LastRandomObjects.Select(q => $"{q.Value} {q.Key}")));
            view.RefreshFlyCameraForLoadedLevel(); Settle(8);
            Shot(2.6, "Placed the way Insomniac placed theirs");
        });
        // A gem under the water: the lake's deepest middle.
        Try("lake gem", () =>
        {
            var scene = _w.FreshSceneForTesting;
            var water = scene?.Surfaces.Where(s => s.Kind is { } k && (k == Spyro.Editor.Core.Editing.AuthoredSurfaceKind.Water || k == Spyro.Editor.Core.Editing.AuthoredSurfaceKind.SwimWater)).ToList() ?? [];
            Say($"water faces: {water.Count}");
            if (water.Count == 0) return;
            // The water face farthest from any non-water face's edge: approximate with the face nearest the water's centre.
            double wx = water.Average(f => f.Vertices.Average(v => (double)v.X)), wy = water.Average(f => f.Vertices.Average(v => (double)v.Y));
            var mid = water.OrderBy(f => Math.Pow(f.Vertices.Average(v => (double)v.X) - wx, 2) + Math.Pow(f.Vertices.Average(v => (double)v.Y) - wy, 2)).First();
            double gx = mid.Vertices.Average(v => (double)v.X), gy = mid.Vertices.Average(v => (double)v.Y), gz = mid.Vertices.Average(v => (double)v.Z);
            var gem = view.Mobys.Where(m => !m.IsRemoved && m.TreasureValue >= 5).OrderBy(m => Math.Pow(m.Position.X - gx, 2) + Math.Pow(m.Position.Y - gy, 2)).First();
            view.SelectMoby(gem, true); Settle(8);
            Wide();
            Shot(1.6, "Put a gem under the water: select one…", Project(view, gem.Position.X, gem.Position.Y, gem.Position.Z), click: true);
            for (int i = 1; i <= 12; i++)
            {
                var g = Sel()!;
                Invoke(_w, "NudgeSelectedMoby", (float)((gx - g.Position.X) / (13 - i)), (float)((gy - g.Position.Y) / (13 - i)), (float)((gz - 90 - g.Position.Z) / (13 - i))); Settle(1);
                g = Sel()!;
                ShotRaw(1.0 / 10, "…and drag it into the lake", Project(view, g.Position.X, g.Position.Y, g.Position.Z), false);
            }
            Click(Find<Button>(_w, "ViewportActionButton"), 0.1, null);
            if (Sel() is { } s1) Shot(2.0, "…and drag it into the lake", Project(view, s1.Position.X, s1.Position.Y, s1.Position.Z));
            Say($"lake gem at {Sel()?.Position} (water {gx:0},{gy:0},{gz:0})");
            File.WriteAllText(Path.Combine(_out, "t3-lakegem.json"), JsonSerializer.Serialize(new { gem = new[] { Sel()!.Position.X, Sel()!.Position.Y, Sel()!.Position.Z }, water = new[] { gx, gy, gz } }));
        });
        var save = (Task<bool>)Invoke(_w, "SaveFreshSceneAsync")!;
        WaitTask(save, 300); Settle(4);
        var scene2 = _w.FreshSceneForTesting;
        if (scene2 == null) return;
        File.WriteAllText(Path.Combine(_out, "t3-scene.json"), JsonSerializer.Serialize(scene2));
        var design = scene2.Design ?? [];
        var tops = design.Where(d => d.Kind == Spyro.Editor.Core.Generation.SuperchargeRules.TrackSpot).ToList();
        var tracks = tops.Select(t => (t, c: design.FirstOrDefault(c => c.Kind == Spyro.Editor.Core.Generation.SuperchargeRules.ChestSpot && c.Room == t.Room)))
            .Where(x => x.c != null).Select(x => new { top = new[] { x.t.At.X, x.t.At.Y, x.t.At.Z }, chest = new[] { x.c!.At.X, x.c.At.Y, x.c.At.Z }, room = x.t.Room }).ToList();
        File.WriteAllText(Path.Combine(_out, "t3-supercharge.json"), JsonSerializer.Serialize(new { name = scene2.Name, spawn = new[] { scene2.Spawn.X, scene2.Spawn.Y, scene2.Spawn.Z }, tracks }));
        Say($"scene {scene2.Name}: {tracks.Count} supercharge tracks, {scene2.Surfaces.Count(s => s.Group?.StartsWith("bridge", StringComparison.Ordinal) == true)} bridge faces");
        var positions = view.Mobys.Where(m => !m.IsRemoved).Select(m => new { cls = m.Type, x = m.Position.X, y = m.Position.Y, z = m.Position.Z }).ToList();
        File.WriteAllText(Path.Combine(_out, "t3-objects.json"), JsonSerializer.Serialize(positions));
        Auto();
    }

    private static void T3Bin()
    {
        _chapter = "3";
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("stonehill");
        S1BinAs("s1-random", Env("SHOWCASE_S1_START", "*new*"), "New Game starts in the new level");
    }

    // ---- Chapter 2 (Spyro 2): other games' objects, a dragon and an egg, a Spyro the Dragon sky, Dark Hollow as a ground.
    private static void T2S2()
    {
        _chapter = "2";
        ToGame(EditorGame.Spyro2);
        OpenSpyro2("Summer Forest");
        var view = Find<EditorViewport>(_w, "Spyro2Viewport");
        Wide();
        Shot(2.0, "The same on the Spyro 2 tab: Summer Forest");
        TabTo("Spyro2WorkspaceTabs", 1);
        var addButton = Find<Button>(_w, "Spyro2AddObject");
        MainWindow.Spyro2NoticeAnswerForTesting = (_, _, _) => 0;
        Try("s2 add object", () =>
        {
            ZoomPanel(); Point(addButton);
            Shot(1.4, "Add Object…", click: true);
            Auto();
            var shown = _w.ShowSpyro2AddObjectAsync();
            var dialog = WaitWindow(w => w.Name == "Spyro2AddObjectDialog", 120);
            Settle(6);
            var source = Find<ComboBox>(dialog, "Spyro2AddObjectLevel");
            var list = Find<ListBox>(dialog, "Spyro2AddObjectList");
            int yotd = Enumerable.Range(0, source.ItemCount).FirstOrDefault(i => source.Items[i]?.ToString()?.StartsWith("Spyro: Year of the Dragon", StringComparison.Ordinal) == true, 30);
            foreach (var (index, caption) in new[] { (0, "Spyro the Dragon's objects in Spyro 2"), (yotd, "Year of the Dragon's objects in Spyro 2") })
            {
                Point(source, dialog); source.SelectedIndex = index;
                WaitFor(() => list.ItemCount > 0, 300); Settle(8);
                Shot(2.4, caption, click: true);
            }
            dialog.Close(); WaitTask(shown, 120); Settle(4);
        });
        foreach (var (kind, caption) in new[] { (Spyro2ObjectiveKind.Dragon, "Add a Spyro the Dragon dragon to free"), (Spyro2ObjectiveKind.YotdEgg, "…and a Year of the Dragon egg: the Guidebook counts both") })
        {
            Try("s2 objective " + kind, () =>
            {
                var t = _w.AddSpyro2ObjectiveAsync(kind); WaitTask(t, 600); Settle(10);
                Say("status: " + Status2());
                Wide();
                Shot(2.6, caption);
            });
        }
        // A Spyro the Dragon sky (Look tab).
        Try("s2 sky", () =>
        {
            TabTo("Spyro2WorkspaceTabs", 2);
            var sky = Find<ComboBox>(_w, "Spyro2Sky");
            ZoomPanel(); Point(sky);
            var lvl = _w.Spyro2LevelForTesting!;
            string skyWord = Env("SHOWCASE_S2_SKY", "Lofty Castle");
            var options = _w.Spyro2SkyChoices(Spyro2Levels.All[lvl.Index]).Where(c => c.Unavailable == null && c.Spyro1Level != null).ToList();
            Say("spyro1 skies: " + string.Join(", ", options.Select(o => o.Text)));
            var choice = options.FirstOrDefault(c => c.Text.Contains(skyWord, StringComparison.Ordinal)) ?? options.FirstOrDefault();
            if (choice != null) { var t = (Task)Invoke(_w, "ChooseSpyro2SkyAsync", Spyro2Levels.All[lvl.Index], choice)!; WaitTask(t, 600); Settle(10); Say("sky: " + choice.Text); }
            Shot(2.6, "Look › Sky: a sky from Spyro the Dragon", click: true);
            Wide();
            Fly(view, "Summer Forest under Spyro the Dragon's " + (choice?.Text ?? "sky"), 4.0);
        });
        // Dark Hollow (Spyro the Dragon) as a level's ground: its deadly water stays deadly.
        Try("s2 dark hollow", () =>
        {
            string host = Env("SHOWCASE_S2D_LEVEL", "Idol Springs");
            OpenSpyro2(host);
            MenuShot(Find<Button>(_w, "Spyro2CreateMenu"), 1.8, "Create ▾ › New Level from Spyro the Dragon…", pick: ShellMenuWords.FromSpyro1);
            _w.Spyro2GroundChoiceForTesting = () => new(null, "darkhollow", Spyro2ObjectsOnNewGround.KeepStanding);
            var put = (Task)Invoke(_w, "NewSpyro2GroundAsync", false, null, false)!;
            Wide();
            WaitBusy(put, 500, $"Putting Dark Hollow in {host}'s place…", _ => false);
            _w.Spyro2GroundChoiceForTesting = null;
            Settle(12);
            Say("status: " + Status2());
            Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), $"Spyro the Dragon's Dark Hollow as {host}: its bad water still drowns", 4.0);
        });
        MainWindow.Spyro2NoticeAnswerForTesting = null;
        OpenSpyro2("Summer Forest");
        Auto();
    }

    // ---- Chapter 2 (Year of the Dragon): a Spyro the Dragon dragon and a Spyro 2 orb in Sunny Villa; a Spyro 2 song.
    private static void T2Y3()
    {
        _chapter = "2";
        ToGame(EditorGame.YearOfTheDragon);
        OpenYotd("Sunny Villa");
        Wide();
        Shot(2.0, "And on the Year of the Dragon tab: Sunny Villa");
        TabTo("YotdWorkspaceTabs", 1);
        MainWindow.YotdNoticeAnswerForTesting = (_, _, _) => 0;
        var add = Find<Button>(_w, "YotdAddObjectButton");
        Try("y3 add object", () =>
        {
            ZoomPanel(); Point(add);
            Shot(1.2, "Add Object…", click: true);
            Auto();
            var shown = _w.ShowYotdAddObjectAsync();
            var dialog = WaitWindow(w => w.Name == "YotdAddObjectDialog", 120);
            Settle(6);
            var area = Find<ComboBox>(dialog, "YotdAddObjectArea");
            foreach (var (index, caption) in new[] { (0, "Spyro the Dragon's objects in Year of the Dragon"), (1, "Spyro 2's objects in Year of the Dragon") })
            {
                Point(area, dialog); area.SelectedIndex = index; Settle(8);
                Shot(2.2, caption, click: true);
            }
            dialog.Close(); WaitTask(shown, 60); Settle(2);
        });
        foreach (var (key, caption) in new[] { ("spyro1:dragon", "A Spyro the Dragon dragon to free, counted in the Atlas"), ("spyro2:orb", "A Spyro 2 orb, counted too") })
        {
            Try("y3 " + key, () =>
            {
                MainWindow.YotdForeignChoiceForTesting = () => key;
                ZoomPanel(); Point(add);
                add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Settle(20); WaitFor(() => !_w.YotdBuildingForTesting, 300); Settle(6);
                Say("status: " + Status3());
                Wide();
                Shot(2.4, caption, click: true);
            });
        }
        MainWindow.YotdForeignChoiceForTesting = null;
        Try("y3 song", () =>
        {
            TabTo("YotdWorkspaceTabs", 2);
            var song = Find<ComboBox>(_w, "YotdSong");
            int si = Enumerable.Range(0, song.ItemCount).FirstOrDefault(i => (song.Items[i] as ComboBoxItem)?.Content?.ToString()?.Contains(Env("SHOWCASE_Y3_SONG", "Stone Hill"), StringComparison.Ordinal) == true, -1);
            ZoomPanel(); Point(song);
            if (si >= 0) { song.SelectedIndex = si; Settle(6); }
            Shot(2.4, "Look › Music: Spyro the Dragon's Stone Hill", click: true);
        });
        MainWindow.YotdNoticeAnswerForTesting = null;
        Auto();
    }

    // ---- Chapter 4: Spyro 2 Random Game, everything new (homeworlds, the extra homeworld, power-ups, fly-ins, other games'
    // collectibles), the check, the rewards, Crystal Isles.
    private static void T4S2()
    {
        _chapter = "4";
        ToGame(EditorGame.Spyro2);
        OpenSpyro2("Summer Forest");
        MenuShot(Find<Button>(_w, "Spyro2CreateMenu"), 2.0, "Open Create ▾ › Random Game…", pick: "Random Game…");
        var task = _w.Spyro2RandomGameAsync();
        var dialog = WaitWindow(w => w.Name == "Spyro2RandomGameDialog", 120);
        Settle(6);
        Shot(3.0, "Random Game: a whole new Spyro 2 from one seed");
        void Tick(string name, string caption)
        {
            var box = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == name);
            if (box == null || !box.IsEnabled) { Say("no " + name); return; }
            Point(box, dialog); box.IsChecked = true; Settle(3);
            Shot(1.9, caption, click: true);
        }
        Tick("Spyro2RandomGameEverything", "Tick Everything new: every level gets a new ground");
        Tick("Spyro2RandomGameHomeworlds", "Homeworlds too: every doorway and boss door kept");
        Tick("Spyro2RandomGameExtraHomeworld", "An extra homeworld: Crystal Isles, with two levels");
        Tick("Spyro2RandomGamePowers", "Power-ups, and power shrines in the last homeworld");
        Tick("Spyro2RandomGameFlyIn", "Fly-ins, like Spyro the Dragon's");
        foreach (var (name, value, caption) in new[] { ("Spyro2RandomGameDragons", Env("SHOWCASE_S2_DRAGONS", "4"), "Spyro the Dragon's dragons to free"), ("Spyro2RandomGameEggs", Env("SHOWCASE_S2_EGGS", "4"), "…and Year of the Dragon's eggs") })
        {
            var box = dialog.GetLogicalDescendants().OfType<TextBox>().FirstOrDefault(b => b.Name == name);
            if (box == null || !box.IsEnabled) { Say("no " + name); continue; }
            Point(box, dialog); box.Text = value; Settle(3);
            Shot(1.6, caption, click: true);
        }
        var seed = Find<TextBox>(dialog, "Spyro2RandomGameSeed");
        Point(seed, dialog); seed.Text = Env("SHOWCASE_S2_SEED", "4242"); Settle(2);
        Shot(1.4, "A seed", click: true);
        var make = Find<Button>(dialog, "Spyro2RandomGameMake");
        Point(make, dialog); Shot(1.2, "Press Make", click: true);
        if (CancelInstead(dialog, task)) return;
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 4 * 3600, "Making every level new… (sped up)", w =>
        {
            if (w.Name == "Spyro2Notice")
            {
                Settle(6);
                string text = string.Join("\n", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text));
                Say("notice: " + text);
                Shot(7.5, "Checked: this game can be finished; every reward is listed");
                Find<Button>(w, "Spyro2NoticeButton0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return true;
            }
            return false;
        });
        Settle(10);
        Say("status: " + Status2());
        Wide();
        OpenSpyro2("Summer Forest");
        Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), "A new Summer Forest: every doorway kept", 5.0);
        Try("crystal", () =>
        {
            var nav = Find<Control>(_w, "Spyro2NavigatorRows");
            Zoom(nav, null, 24);
            Shot(2.6, "Crystal Isles, the extra homeworld, in Your game");
            var row = new Spyro2LevelRow(Spyro2NewWorld.HomeIndex, Spyro2NewWorld.DefaultName, Spyro2NewWorld.DefaultName, "Homeworld");
            var open = _w.OpenSpyro2LevelAsync(row);
            WaitFor(() => open.IsCompleted, 600);
            WaitFor(() => _w.Spyro2IconsPendingForTesting == 0, 300);
            Find<Button>(_w, "Spyro2ViewFly").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(20);
            Say("status: " + Status2() + " | open " + _w.Spyro2LevelForTesting?.Index);
            Wide();
            Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), "Crystal Isles: reached from Winter Tundra", 4.5);
        });
        Try("shrines", () =>
        {
            OpenSpyro2("Winter Tundra");
            Wide();
            Fly(Find<EditorViewport>(_w, "Spyro2Viewport"), "Winter Tundra's power shrines: powers for good", 3.5);
        });
        Auto();
    }

    // ---- Chapter 4: Year of the Dragon Random Game, everything new.
    private static void T4Y3()
    {
        _chapter = "4";
        ToGame(EditorGame.YearOfTheDragon);
        OpenYotd("Sunny Villa");
        MenuShot(Find<Button>(_w, "YotdCreateMenu"), 1.8, "The same on the Year of the Dragon tab", pick: "Random Game…");
        var task = _w.YotdRandomGameAsync();
        var dialog = WaitWindow(w => w.Name == "YotdRandomGameDialog", 120);
        Settle(6);
        Shot(2.4, "Year of the Dragon: Random Game");
        var grounds = Find<ComboBox>(dialog, "YotdRandomGameGrounds");
        Point(grounds, dialog); grounds.SelectedIndex = 0; Settle(4);
        Shot(1.8, "Everything new: all 23 places", click: true);
        foreach (var (name, caption) in new[] { ("YotdRandomGameHomeworlds", "Homeworlds too"), ("YotdRandomGameExtraHomeworld", "An extra homeworld"), ("YotdRandomGameFlyIn", "Fly-ins"), ("YotdRandomGamePowers", "Power-ups and shrines") })
        {
            var box = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == name);
            if (box == null || !box.IsEnabled) { Say("no " + name); continue; }
            if (name == "YotdRandomGameExtraHomeworld" && Env("SHOWCASE_Y3_EXTRA", "1") != "1") continue;
            Point(box, dialog); box.IsChecked = true; Settle(3);
            Shot(1.4, caption, click: true);
        }
        var seed = Find<TextBox>(dialog, "YotdRandomGameSeed");
        Point(seed, dialog); seed.Text = Env("SHOWCASE_Y3_SEED", "2611"); Settle(2);
        Shot(1.0, "A seed", click: true);
        var make = Find<Button>(dialog, "YotdRandomGameMake");
        Point(make, dialog); Shot(1.0, "Press Make", click: true);
        if (CancelInstead(dialog, task)) return;
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 3600, "Making every level new… (sped up)", w =>
        {
            if (w.Name != "YotdRandomGameMadeDialog" && w.Name != "YotdNotice") return false;
            Settle(6);
            Say("made: " + string.Join("\n", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
            Shot(6.5, "Checked: this game can be finished; eggs to pick up placed");
            var ok = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name is "YotdRandomGameMadeOk" or "YotdNoticeButton0")
                     ?? w.GetLogicalDescendants().OfType<Button>().Last();
            ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        });
        Settle(10);
        Say("status: " + Status3());
        OpenYotd(Env("SHOWCASE_Y3_SHOW", "Sunrise Spring"));
        Wide();
        Fly(Find<EditorViewport>(_w, "YotdViewport"), "A new " + Env("SHOWCASE_Y3_SHOW", "Sunrise Spring"), 4.5);
        Auto();
    }

    /// <summary>Look › Music on Artisans (a song from Spyro 2), with the orb selected (filmed again: the first take showed an
    /// object later taken out).</summary>
    private static void T2Music()
    {
        _chapter = "2";
        OpenSpyro1("artisans");
        var view = Get<EditorViewport>(_w, "_viewport");
        view.SetViewMode(ViewportViewMode.Fly3D); view.RefreshFlyCameraForLoadedLevel(); Settle(10);
        if (view.Mobys.FirstOrDefault(m => !m.IsRemoved && m.Label.StartsWith("Orb", StringComparison.Ordinal)) is { } orb) { view.SelectMoby(orb, true); Settle(8); }
        var look = Get<TabItem>(_w, "_modernLevelWorkspaceTab");
        ZoomPanel(); Point(look); look.IsSelected = true; Settle(6);
        Shot(1.4, "Look: this level's name, music and sky", click: true);
        Expand("_retailMusicDisclosure");
        var songs = Get<ComboBox>(_w, "_levelMusicTrackBox");
        int si = Enumerable.Range(0, songs.ItemCount).FirstOrDefault(i => songs.Items[i]?.ToString()?.Contains(Env("SHOWCASE_S1_SONG", "Glimmer"), StringComparison.Ordinal) == true, -1);
        Point(songs);
        if (si >= 0) { songs.SelectedIndex = si; Settle(6); }
        Shot(2.8, "Music: any song from all three games", click: true);
        var apply = Get<Button>(_w, "_levelMusicSaveButton");
        Point(apply);
        var t = (Task)Invoke(_w, "SaveLevelMusicPlanAsync")!; WaitTask(t, 120); Settle(6);
        Shot(2.0, "Apply Music: Artisans now plays Spyro 2's Glimmer", click: true);
        Get<TabItem>(_w, "_modernObjectWorkspaceTab").IsSelected = true; Settle(4);
        var save = Find<Button>(_w, "SaveLevelButton");
        Point(save); ZoomRect(980, 20, 620, 200);
        Saved1();
        Shot(1.6, "Save", click: true);
        Auto();
    }

    /// <summary>After the Year of the Dragon Random Game: its new homeworld and a level, and Your game with the extra world.</summary>
    private static void Y3Show()
    {
        _chapter = "4";
        ToGame(EditorGame.YearOfTheDragon);
        foreach (var (name, caption) in new[] { (Env("SHOWCASE_Y3_SHOW", "Sunrise Spring Home"), "A new Sunrise Spring: every doorway kept"), (Env("SHOWCASE_Y3_SHOW2", "Sunny Villa"), "A new Sunny Villa") })
        {
            Try("y3show " + name, () =>
            {
                OpenYotd(name);
                Wide();
                Fly(Find<EditorViewport>(_w, "YotdViewport"), caption, 4.0);
            });
        }
        Try("y3 nav", () =>
        {
            var nav = Find<Control>(_w, "YotdNavigatorRows");
            nav.BringIntoView(); Settle(4);
            Zoom(nav, null, 24);
            Shot(3.0, "Every level made new, and an extra homeworld in Your game");
        });
        Auto();
    }

    // ---- Chapter 4: Spyro the Dragon Random Game (the window; a few places made for the video).
    /// <summary>Lab (fix10): the game's logic as Make Game runs it after the levels (the dragons check, then the fixes), on a
    /// Random Game whose making was stopped before its logic ran (a run is held to 10 minutes).</summary>
    private static void RandomGameLogicOnly()
    {
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("artisans");
        string root = Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(_w, "_workspace").RootPath;
        var record = Spyro.Editor.Core.Generation.RandomGameRecord.Read(root) ?? throw new InvalidOperationException("No Random Game in the project.");
        var task = (Task)Invoke(_w, "RandomGameLogicAfterMakingAsync", record, (Action<string>)(s => Say("logic: " + s)), null)!;
        WaitTask(task, 3600);
        var outcome = task.GetType().GetProperty("Result")!.GetValue(task);
        Say("outcome: " + (outcome?.GetType().GetProperty("Words")?.GetValue(outcome) ?? "none"));
        foreach (var m in (Spyro.Editor.Core.Generation.RandomGameRecord.Read(root) ?? record).Made)
            Say($"place {m.Place}: {m.Name}, treasure {m.Treasure}/{m.TreasureWanted}, dragons {m.Dragons}/{m.DragonsWanted}, chest {m.LockedChest} · {string.Join(" ", m.Notes)}");
    }

    private static void T4S1()
    {
        _chapter = "4";
        ToGame(EditorGame.Spyro1);
        OpenSpyro1("artisans");
        MenuShot(Find<Button>(_w, "EditorCreateMenu"), 1.8, "And on the Spyro the Dragon tab", pick: ShellMenuWords.RandomGame);
        var task = (Task)Invoke(_w, "RandomGameAsync")!;
        var dialog = WaitWindow(w => w.Name == "RandomGameDialog", 120);
        Settle(6);
        Shot(2.4, "Spyro the Dragon: Random Game");
        var everything = Find<Button>(dialog, "RandomGameEverything");
        Point(everything, dialog); everything.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(4);
        Shot(2.4, "Everything That Can Be: all 28 places new", click: true);
        foreach (var (name, value, caption) in new[] { ("RandomGameOrbs", 8, "With Spyro 2's orbs…"), ("RandomGameYotdEggs", 8, "…and Year of the Dragon's eggs") })
        {
            if (dialog.GetLogicalDescendants().OfType<NumericUpDown>().FirstOrDefault(b => b.Name == name) is { } n) { Point(n, dialog); n.Value = value; Settle(3); Shot(1.4, caption, click: true); }
            else if (dialog.GetLogicalDescendants().OfType<TextBox>().FirstOrDefault(b => b.Name == name) is { } t) { Point(t, dialog); t.Text = value.ToString(); Settle(3); Shot(1.4, caption, click: true); }
            else Say("no " + name);
        }
        var keep = Env("SHOWCASE_S1G_LEVELS", "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
        if (keep.Count > 0)
        {
            foreach (var box in dialog.GetLogicalDescendants().OfType<CheckBox>().Where(b => b.Name?.StartsWith("RandomGameLevel", StringComparison.Ordinal) == true && b.Name.Length > "RandomGameLevel".Length && char.IsDigit(b.Name["RandomGameLevel".Length])))
                if (!keep.Contains(int.Parse(box.Name!["RandomGameLevel".Length..]))) box.IsChecked = false;
            Settle(6);
            var first = dialog.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault(b => b.Name == "RandomGameLevel" + keep.Min());
            if (first != null) Point(first, dialog);
            Shot(2.4, "Or only the places you pick", click: true);
        }
        var seed = Find<TextBox>(dialog, "RandomGameSeed");
        Point(seed, dialog); seed.Text = Env("SHOWCASE_S1G_SEED", "1129"); Settle(2);
        Shot(1.0, "A seed", click: true);
        var make = Find<Button>(dialog, "RandomGameMake");
        Point(make, dialog); Shot(1.0, "Press Make", click: true);
        if (CancelInstead(dialog, task)) return;
        make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitBusy(task, 4 * 3600, "Making the levels new… (sped up)", w =>
        {
            if (w.Name != "RandomGameMadeDialog") return false;
            Settle(6);
            Say("made: " + string.Join("\n", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
            Shot(6.5, "Checked: this game can be finished");
            Find<Button>(w, "RandomGameMadeOk").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        });
        Settle(10);
        Say("status: " + Status1());
        string show = Env("SHOWCASE_S1G_SHOW", "darkhollow");
        OpenSpyro1(show);
        Wide();
        Orbit(Get<EditorViewport>(_w, "_viewport"), "Every level of Spyro the Dragon, new", 4.5);
        Auto();
    }
}
