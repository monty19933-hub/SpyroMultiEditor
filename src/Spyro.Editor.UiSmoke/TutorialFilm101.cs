using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Spyro2;

/// <summary>Lab only (never in the gate): the 1.0.1 tutorial video's steps for <c>--showcase-film</c> (helper tutorial101).
/// Unlike the 1.0 film, the window is driven with real headless input where it can be: the pointer is moved onto a control
/// (its hover look shows), pressed (its pressed look shows) and let go (the control's own click runs), text is typed a
/// letter at a time, menus and lists are opened by clicking them, and the view is turned by dragging. Each shot also
/// records its narration beat (<c>beat</c>): the composer times the beat's shots to the spoken line.</summary>
internal static partial class ShowcaseFilm
{
    private static string? _beat;
    private static bool _press;
    private static Window? _hostWin;
    private static Avalonia.Point _hostAt;

    private static void Tag101(Dictionary<string, object?> line)
    {
        if (_beat != null) line["beat"] = _beat;
        if (_press) line["press"] = true;
        if (_speedTag != null) line["speed"] = _speedTag;
        if (_blur is { } b) line["blur"] = new[] { b.X, b.Y, b.Width, b.Height };
    }

    private static string? _speedTag;
    /// <summary>A rectangle (window units) the composer blurs: a folder path on screen.</summary>
    private static Rect? _blur;
    private static void Beat(string id) { _beat = id; Say("BEAT " + id); }

    // ---------------------------------------------------------------------------------------------------------------
    // Real input.

    /// <summary>The window holding <paramref name="c"/>, the point at (fx, fy) of it in that window, and where that is in the
    /// film's picture (dialogs are drawn centred over the main window; a menu's own popup is drawn under its button).</summary>
    private static (TopLevel Host, Avalonia.Point At, (double X, double Y) Film)? Where(Control c, double fx = 0.5, double fy = 0.5)
    {
        var top = TopLevel.GetTopLevel(c);
        if (top == null) return null;
        var p = c.TranslatePoint(new Avalonia.Point(c.Bounds.Width * fx, c.Bounds.Height * fy), top);
        if (p == null) return null;
        if (top == _w) return (top, p.Value, (p.Value.X, p.Value.Y));
        if (top is Window d) { var (ox, oy, scale) = Placement(d); return (top, p.Value, (ox + p.Value.X * scale, oy + p.Value.Y * scale)); }
        // A popup of its own (a menu): drawn under its button.
        var origin = _menuButton?.TranslatePoint(new Avalonia.Point(0, _menuButton.Bounds.Height + 2), _w) ?? new Avalonia.Point(0, 0);
        double pw = top.Bounds.Width;
        double x = Math.Min(origin.X, W - pw - 8);
        return (top, p.Value, (x + p.Value.X, origin.Y + p.Value.Y));
    }

    /// <summary>The hand moves onto <paramref name="c"/> (a real pointer move, so its hover look shows) and a picture is taken.</summary>
    private static void Hover(Control c, double hold = 0.45, double fx = 0.5, double fy = 0.5)
    {
        Reveal(c);
        var where = Where(c, fx, fy);
        if (where == null) { Settle(10); c.BringIntoView(); Settle(10); where = Where(c, fx, fy); }
        var w = where ?? throw new InvalidOperationException("Not on screen: " + (c.Name ?? c.GetType().Name));
        w.Host.MouseMove(w.At, RawInputModifiers.None); Settle(4);
        _hostWin = w.Host as Window; _hostTop = w.Host; _hostAt = w.At; _pointer = w.Film;
        if (hold > 0) ShotRaw(hold, null, _pointer, false);
    }
    private static TopLevel? _hostTop;

    /// <summary>A real click: the hand goes to <paramref name="c"/>, rests a moment, presses (the pressed look is pictured) and
    /// lets go (the control's own click runs).</summary>
    private static void Tap(Control c, double after = 0.6, double fx = 0.5, double fy = 0.5, int settle = 8)
    {
        Hover(c, 0.3, fx, fy);
        var (h, p) = (_hostTop!, _hostAt);
        h.MouseDown(p, MouseButton.Left, RawInputModifiers.None); Settle(2);
        _press = true; ShotRaw(0.14, null, _pointer, true); _press = false;
        h.MouseUp(p, MouseButton.Left, RawInputModifiers.None); Settle(settle);
        if (after > 0) ShotRaw(after, null, _pointer, false);
    }

    /// <summary>The pressed look only: the hand presses <paramref name="c"/>, then slides off before letting go, so the click
    /// itself does not run (the film then runs the command itself, to wait for its task). The hand comes back onto it.</summary>
    private static void PressOnly(Control c, double fx = 0.5, double fy = 0.5)
    {
        Hover(c, 0.3, fx, fy);
        var (h, p) = (_hostTop!, _hostAt);
        h.MouseDown(p, MouseButton.Left, RawInputModifiers.None); Settle(2);
        _press = true; ShotRaw(0.14, null, _pointer, true); _press = false;
        h.MouseMove(new Avalonia.Point(-40, -40), RawInputModifiers.LeftMouseButton); Settle(1);
        h.MouseUp(new Avalonia.Point(-40, -40), MouseButton.Left, RawInputModifiers.None); Settle(1);
        h.MouseMove(p, RawInputModifiers.None); Settle(3);
    }

    /// <summary>Clicks into <paramref name="box"/> and types <paramref name="text"/> a letter at a time (replacing what was there).</summary>
    private static void TypeInto(TextBox box, string text, bool replace = true)
    {
        Tap(box, 0.25);
        if (!box.IsFocused) { box.Focus(); Settle(2); }
        if (replace && !string.IsNullOrEmpty(box.Text)) { box.SelectAll(); Settle(2); ShotRaw(0.25, null, _pointer, false); }
        var rng = new Random(text.Length * 31 + text[0]);
        foreach (char ch in text)
        {
            _hostTop!.KeyTextInput(ch.ToString()); Settle(1);
            ShotRaw(0.065 + rng.NextDouble() * 0.085 + (ch == ' ' ? 0.07 : 0), null, _pointer, false);
        }
        ShotRaw(0.35, null, _pointer, false);
    }

    /// <summary>Opens <paramref name="box"/>'s list with a click and clicks the entry <paramref name="index"/> (or sets it, when
    /// the list doesn't open headless).</summary>
    private static void Choose(ComboBox box, int index, double after = 0.5)
    {
        if (index < 0) return;
        Tap(box, 0.0);
        Settle(6);
        if (box.IsDropDownOpen)
        {
            ShotRaw(0.55, null, _pointer, false);
            box.ScrollIntoView(index); Settle(4);
            if (box.ContainerFromIndex(index) is Control item && Where(item) != null)
            {
                Tap(item, after);
                if (box.SelectedIndex != index) { box.SelectedIndex = index; Settle(4); }
                if (box.IsDropDownOpen) { box.IsDropDownOpen = false; Settle(4); }
                return;
            }
            box.IsDropDownOpen = false;
        }
        Say($"combo {box.Name}: list did not open, set {index}");
        box.SelectedIndex = index; Settle(6);
        ShotRaw(after, null, _pointer, false);
    }

    private static int IndexOf(ComboBox box, string word) => Enumerable.Range(0, box.ItemCount).FirstOrDefault(i =>
        ((box.Items[i] as ComboBoxItem)?.Content?.ToString() ?? box.Items[i]?.ToString() ?? "").Contains(word, StringComparison.OrdinalIgnoreCase), -1);

    /// <summary>Ticks (or unticks) a check box with a real click, if it isn't already so.</summary>
    private static void TickBox(CheckBox box, bool on = true, double after = 0.5)
    {
        if (box.IsChecked == on) { Hover(box, after); return; }
        Tap(box, after);
        if (box.IsChecked != on) { box.IsChecked = on; Settle(3); }
    }

    /// <summary>The scroll wheel over <paramref name="c"/>: <paramref name="steps"/> notches.</summary>
    private static void Wheel(Control c, double dy, int steps, double fx = 0.5, double fy = 0.5)
    {
        Hover(c, 0.2, fx, fy);
        for (int i = 0; i < steps; i++)
        {
            _hostTop!.MouseWheel(_hostAt, new Vector(0, dy), RawInputModifiers.None); Settle(2);
            ShotRaw(1.0 / 10, null, _pointer, false);
        }
    }

    /// <summary>Holds the right button down in the view and drags: the Game Camera turns.</summary>
    private static void LookDrag(EditorViewport view, double dx, double dy, double seconds)
    {
        var w = Where(view, 0.5, 0.55)!.Value;
        var host = w.Host; var a = w.At;
        Hover(view, 0.3, 0.5, 0.55);
        host.MouseDown(a, MouseButton.Right, RawInputModifiers.None); Settle(1);
        int n = (int)(seconds * 15);
        for (int i = 1; i <= n; i++)
        {
            double t = Ease(i / (double)n);
            var p = new Avalonia.Point(a.X + dx * t, a.Y + dy * t);
            host.MouseMove(p, RawInputModifiers.RightMouseButton); Settle(1);
            _pointer = (w.Film.X + dx * t, w.Film.Y + dy * t);
            ShotRaw(1.0 / 15, null, _pointer, false);
        }
        var end = new Avalonia.Point(a.X + dx, a.Y + dy);
        host.MouseUp(end, MouseButton.Right, RawInputModifiers.None); Settle(2);
        _hostAt = end;
    }

    /// <summary>Drags with the left button from one point of the main window to another (moving the object under it).</summary>
    private static void LeftDrag((double X, double Y) from, (double X, double Y) to, double seconds)
    {
        var a = new Avalonia.Point(from.X, from.Y);
        _w.MouseMove(a, RawInputModifiers.None); Settle(3);
        _pointer = from; _hostTop = _w; _hostAt = a;
        ShotRaw(0.35, null, _pointer, false);
        _w.MouseDown(a, MouseButton.Left, RawInputModifiers.None); Settle(2);
        _press = true; ShotRaw(0.12, null, _pointer, true); _press = false;
        int n = (int)(seconds * 15);
        for (int i = 1; i <= n; i++)
        {
            double t = Ease(i / (double)n);
            var p = new Avalonia.Point(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
            _w.MouseMove(p, RawInputModifiers.LeftMouseButton); Settle(1);
            _pointer = (p.X, p.Y);
            ShotRaw(1.0 / 15, null, _pointer, false);
        }
        var e = new Avalonia.Point(to.X, to.Y);
        _w.MouseUp(e, MouseButton.Left, RawInputModifiers.None); Settle(6);
        _hostAt = e;
        ShotRaw(0.4, null, _pointer, false);
    }

    private static double Ease(double t) => t * t * (3 - 2 * t);

    /// <summary>Holds the picture (no pointer move).</summary>
    private static void Hold(double seconds) => ShotRaw(seconds, null, _pointer, false);

    /// <summary>Opens a menu button's menu with a real click; the menu's place is recorded for the picture.</summary>
    private static MenuFlyout? OpenMenu(Button button, double hold = 1.0)
    {
        Tap(button, 0.0);
        Settle(6);
        if (button.Flyout is not MenuFlyout flyout) return null;
        if (!flyout.IsOpen) { flyout.ShowAt(button); Settle(6); }
        _menuButton = button;
        _menuPopup = flyout.Items.OfType<MenuItem>().FirstOrDefault();
        Hold(hold);
        return flyout;
    }

    private static void CloseMenu(MenuFlyout? flyout)
    {
        flyout?.Hide(); Settle(4);
        _menuPopup = null; _menuButton = null;
    }

    /// <summary>Points at each of a menu's entries in turn (hover looks), a little slower on the ones named.</summary>
    private static void BrowseMenu(MenuFlyout flyout, double each = 0.5, params string[] dwell)
    {
        foreach (var item in flyout.Items.OfType<MenuItem>().Where(i => i.IsEffectivelyVisible && i.Header is string))
        {
            if (Where(item) == null) continue;
            Hover(item, dwell.Contains(item.Header as string) ? each * 2.2 : each);
        }
    }

    /// <summary>Opens a menu with a click, points down it to the entry and clicks that.</summary>
    private static void MenuPick(Button menuButton, string header, double after = 0.8)
    {
        var flyout = OpenMenu(menuButton, 0.5) ?? throw new InvalidOperationException("no menu");
        var item = MenuEntry(flyout, header) ?? throw new InvalidOperationException("no menu entry " + header);
        Tap(item, after);
        if (flyout.IsOpen) flyout.Hide();
        Settle(4);
        _menuPopup = null; _menuButton = null;
    }

    private static MenuItem? MenuEntry(MenuFlyout flyout, string header) =>
        flyout.Items.OfType<MenuItem>().FirstOrDefault(i => (i.Header as string) == header);

    /// <summary>Waits for <paramref name="task"/> picturing the window now and then (a time-lapse, marked sped up).</summary>
    private static void Busy(Task task, int seconds, string speedTag, Func<Window, bool> handle, double every = 6)
    {
        _speedTag = "x" + Math.Round(every / 0.5).ToString(CultureInfo.InvariantCulture);
        try { WaitBusyEvery(task, seconds, handle, every); }
        finally { _speedTag = null; }
    }

    private static void WaitBusyEvery(Task task, int seconds, Func<Window, bool> handle, double every)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        var lastShot = DateTime.UtcNow.AddSeconds(-every);
        var seen = new HashSet<Window>();
        while (!task.IsCompleted)
        {
            Pump(); Thread.Sleep(20);
            if (DateTime.UtcNow > until) throw new TimeoutException("busy");
            foreach (var w in _w.OwnedWindows.Where(o => o.IsVisible).ToList())
            {
                if (seen.Contains(w)) continue;
                Settle(2);
                string? tag = _speedTag; _speedTag = null;
                bool handled;
                try { handled = handle(w); } finally { _speedTag = tag; }
                if (handled) { seen.Add(w); continue; }
                string n = w.Name ?? w.Title ?? "";
                if (n.Contains("Progress", StringComparison.OrdinalIgnoreCase) || w.GetLogicalDescendants().OfType<ProgressBar>().Any()) { seen.Add(w); continue; }
                Settle(4);
                Say("dialog " + n + ": " + string.Join(" | ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).Take(8)));
                var first = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyEnabled && b.IsEffectivelyVisible);
                seen.Add(w);
                if (first != null) first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); else w.Close();
            }
            if ((DateTime.UtcNow - lastShot).TotalSeconds > every) { lastShot = DateTime.UtcNow; ShotRaw(0.5, null, _pointer, false); }
        }
        Pump();
        if (task.IsFaulted) throw task.Exception!;
    }

    private static bool Tutorial101(string step)
    {
        switch (step)
        {
            case "c1": C1(); return true;
            case "c2": C2(); return true;
            case "c3": C3(); return true;
            case "c4": C4(); return true;
            case "c5": C5(); return true;
            case "c6": C6(); return true;
            case "c8": C8(); return true;
            case "c9": C9(); return true;
            case "c10": C10(); return true;
            case "c11": C11(); return true;
            case "c12s2": C12S2(); return true;
            case "c12y3": C12Y3(); return true;
            case "c12s1": C12S1(); return true;
            case "y3bin101": Y3Bin101(Env("SHOWCASE_BIN_TAG", "allnew")); return true;
            case "extras": Extras(); return true;
            case "hoverbin": HoverBin(); return true;
            case "tabs23": Tabs23(); return true;
            case "y3hands": Y3Hands(); return true;
            case "s1rgbin": S1RgBin(); return true;
            case "c9world": C9World(); return true;
            case "c13": C13(); return true;
            case "c14": C14(); return true;
            case "c15": C15(); return true;
            case "s2bin101": S2Bin101(Env("SHOWCASE_BIN_TAG", "glimmer")); return true;
            case "probe1": Probe1(); return true;
            case "nlprobe": NewLevelProbe(); return true;
            case "binonly": ToGame(EditorGame.Spyro1); Bin1(Env("SHOWCASE_BIN_TAG", "binonly"), Env("SHOWCASE_BIN_START", "*"), null, "binonly.made"); return true;
            case "skyprobe": SkyProbe(); return true;
            case "probe2": Probe2(); return true;
            case "fitprobe": FitProbe(); return true;
            case "names101": Names(); return true;
            default: return false;
        }
    }

    // ===============================================================================================================
    // Chapter 1: getting started.

    private static void C1()
    {
        _chapter = "1";
        ToGame(EditorGame.Spyro1); Settle(10);
        Wide();
        Beat("c1.welcome");
        var card = Find<Control>(_w, "WelcomeOverlay");
        var open = Find<Button>(_w, "WelcomeOpenGame");
        _pointer = (W * 0.62, H * 0.78);
        Hold(2.0);
        Zoom(card, null, 60);
        Hold(3.0);
        Beat("c1.open");
        PressOnly(open);
        var reading = (Task)Invoke(_w, "ChooseSourceDiscImageAsync")!;
        Hold(0.6);
        Beat("c1.reading");
        Wide();
        Busy(reading, 1800, "sped up", _ => false, every: 5);
        WaitIdle(); Settle(20);
        Say("after open: " + Status1());
        Hold(1.5);
        Try("offer", () =>
        {
            var offer = Find<Control>(_w, "CopyProjectInOffer");
            if (!offer.IsVisible) { Say("no copy-in offer"); return; }
            Beat("c1.copyin");
            Zoom(offer, null, 40);
            Hover(Find<Button>(_w, "CopyProjectInOfferCopy"), 1.4);
            Tap(Find<Button>(_w, "CopyProjectInOfferNotNow"), 1.0);
        });
        Beat("c1.yourgame");
        var nav = Find<Control>(_w, "GameNavigatorRows");
        Zoom(nav, null, 30);
        Hold(1.2);
        Wheel(nav, -1, 4, 0.5, 0.5);
        Wheel(nav, 1, 4, 0.5, 0.5);
        if (Row(nav, "Stone Hill") is { } row)
        {
            Tap(row, 0.4);
            WaitIdle(); Settle(10);
        }
        if (_w.CaptureEditorShellSessionSnapshotForTesting().CurrentLevel?.Key != "stonehill") OpenSpyro1("stonehill");
        var view = Get<EditorViewport>(_w, "_viewport");
        Wide();
        Hold(1.5);
        Beat("c1.view");
        LookDrag(view, 260, -30, 2.2);
        Hold(0.6);
        LookDrag(view, -180, 40, 1.8);
        Wheel(view, 1, 2, 0.5, 0.55);
        Hold(0.8);
        Beat("c1.map");
        var map = Find<Button>(_w, "EditMapViewButton");
        Tap(map, 1.6, settle: 20);
        Hold(1.6);
        var cam = Find<Button>(_w, "GameCameraViewButton");
        Tap(cam, 1.2, settle: 20);
        Beat("c1.tabs");
        ZoomPanel();
        foreach (var field in new[] { "_modernTerrainWorkspaceTab", "_modernObjectWorkspaceTab", "_modernLevelWorkspaceTab", "_modernLinksWorkspaceTab", "_modernGameWorkspaceTab" })
        {
            var tab = Get<TabItem>(_w, field);
            Tap(tab, 1.1, settle: 8);
            if (!tab.IsSelected) { tab.IsSelected = true; Settle(6); Hold(0.4); }
        }
        Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 0.6);
        Beat("c1.create");
        Wide();
        var create = Find<Button>(_w, "EditorCreateMenu");
        var cm = OpenMenu(create, 0.8);
        if (cm != null) BrowseMenu(cm, 0.42, ShellMenuWords.RandomLevel, ShellMenuWords.RandomGame);
        CloseMenu(cm);
        Hold(0.4);
        Beat("c1.menu");
        var more = Find<Button>(_w, "EditorFileMenu");
        var mm = OpenMenu(more, 0.8);
        if (mm != null) BrowseMenu(mm, 0.36, ShellMenuWords.CheckExport, ShellMenuWords.Help);
        CloseMenu(mm);
        Hold(0.4);
        Beat("c1.find");
        Try("search", () =>
        {
            var box = Find<TextBox>(_w, "CommandSearchBox");
            ZoomRect(0, 0, 1100, 620);
            TypeInto(box, "sky");
            var popup = _w.GetLogicalDescendants().OfType<Popup>().FirstOrDefault(p => p.PlacementTarget == box);
            Say("search popup open: " + popup?.IsOpen);
            if (popup is { IsOpen: false }) { popup.IsOpen = true; Settle(8); }
            Hold(2.6);
            if (popup != null) popup.IsOpen = false;
            box.Text = ""; Settle(4);
            _w.Focus(); Settle(2);
        });
        Beat("c1.save");
        var save = Find<Button>(_w, "SaveLevelButton");
        ZoomRect(900, 0, 700, 394);
        Hover(save, 1.8);
        Hold(1.0);
        // Spyro 2.
        Beat("c1.s2");
        Wide();
        var tab2 = Find<Button>(_w, "GameTabSpyro2");
        Tap(tab2, 0.8, settle: 12);
        ToGame(EditorGame.Spyro2); Settle(6);
        var open2 = Find<Button>(_w, "Spyro2OpenDiscButton");
        PressOnly(open2);
        var c2 = (Task)Invoke(_w, "ChooseSpyro2DiscAsync")!;
        Busy(c2, 900, "sped up", _ => false, every: 4);
        WaitFor(() => Get<ISpyro2Source?>(_w, "_spyro2Source")?.Disc != null, 600); Settle(10);
        Hold(1.0);
        Beat("c1.s2list");
        var nav2 = Find<Control>(_w, "Spyro2NavigatorRows");
        if (Row(nav2, "Summer Forest") is { } r2)
        {
            Tap(r2, 0.3);
        }
        OpenSpyro2("Summer Forest");
        Hold(1.0);
        LookDrag(Find<EditorViewport>(_w, "Spyro2Viewport"), 300, 0, 2.6);
        Hold(0.8);
        // Year of the Dragon.
        Beat("c1.y3");
        var tab3 = Find<Button>(_w, "GameTabYotd");
        Tap(tab3, 0.8, settle: 12);
        ToGame(EditorGame.YearOfTheDragon); Settle(6);
        var open3 = Find<Button>(_w, "YotdOpenDiscButton");
        MainWindow.YotdNoticeAnswerForTesting ??= (_, _, _) => 0;
        PressOnly(open3);
        var c3 = (Task)Invoke(_w, "ChooseYotdDiscAsync")!;
        Busy(c3, 900, "sped up", _ => false, every: 4);
        Settle(10);
        var nav3 = Find<Control>(_w, "YotdNavigatorRows");
        if (Row(nav3, "Sunny Villa") is { } r3) Tap(r3, 0.3);
        OpenYotd("Sunny Villa");
        Beat("c1.y3areas");
        Zoom(nav3, null, 30);
        Hold(2.4);
        Wide();
        LookDrag(Find<EditorViewport>(_w, "YotdViewport"), -280, 20, 2.4);
        Beat("c1.same");
        Hold(2.0);
        Tap(Find<Button>(_w, "GameTabSpyro1"), 1.0, settle: 12);
        ToGame(EditorGame.Spyro1); Settle(6);
        Hold(1.0);
        _chapter = null; _beat = null; Auto();
    }

    // ===============================================================================================================
    // Shared: Spyro the Dragon's Create BIN (the scope window's start choice, the grounding check, Fix It For Me).

    private static string? Bin1(string tag, string startWord, string? beatStart, string beatMade, bool showCheck = false, string? beatGround = null, string? beatFix = null)
    {
        if (beatStart != null) Beat(beatStart);
        var button = Get<Button>(_w, "_toolbarCreateBinButton");
        ZoomRect(900, 0, 700, 394);
        PressOnly(button);
        Hold(0.4);
        Auto();
        MainWindow.GroundingWindowEvenHeadlessForTesting = true;
        try
        {
            var made = (Task)Invoke(_w, "CreateObjectTestBinAsync")!;
            Busy(made, 2400, "x10", w =>
            {
                if (w.Name == "ProjectExportScope")
                {
                    Settle(6); Hold(1.2);
                    var start = Find<ComboBox>(w, "ExportStartLevel");
                    Say("start choices: " + string.Join(" | ", Enumerable.Range(0, start.ItemCount).Select(j => start.Items[j]?.ToString())));
                    int i = Enumerable.Range(0, start.ItemCount).FirstOrDefault(j => start.Items[j]?.ToString()?.Contains(startWord, StringComparison.Ordinal) == true, -1);
                    if (i < 0) i = 0;
                    if (start.SelectedIndex != i) Choose(start, i, 0.8); else Hover(start, 1.0);
                    Hold(0.8);
                    Tap(Find<Button>(w, "ExportCreate"), 0.3);
                    return true;
                }
                if (w.Name == "GroundingNotice")
                {
                    if (beatGround != null) Beat(beatGround);
                    Settle(6);
                    Say("grounding: " + string.Join(" ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
                    Hold(2.5);
                    Tap(Find<Button>(w, "GroundingButton0"), 0.4);
                    return true;
                }
                if (w.Name == "LeftOutWindow")
                {
                    Settle(6); Hold(3.0);
                    var ok = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string) is "OK" or "Close" or "Done");
                    if (ok != null) Tap(ok, 0.3); else w.Close();
                    return true;
                }
                return false;
            }, every: 5);
        }
        finally { MainWindow.GroundingWindowEvenHeadlessForTesting = false; }
        Settle(8);
        Say("status: " + Status1());
        if (_w.FixItVisibleForTesting)
        {
            Say("Create BIN stopped: " + Status1());
            if (beatFix != null) { Beat(beatFix); Hold(3.0); }
            var repair = _w.ApplyPendingRepairForTestingAsync();
            Busy(repair, 3000, "x10", w =>
            {
                if (w.Name != "LeftOutWindow") return false;
                Settle(6); Hold(3.0);
                Say("left out: " + string.Join(" | ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).Take(6)));
                var close = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string) is "Close" or "OK" or "Done");
                if (close != null) Tap(close, 0.3); else w.Close();
                return true;
            }, every: 5);
            Settle(6);
            Say("after Fix It For Me: " + Status1());
        }
        string? cue = (string?)Get<object?>(_w, "_createdGameCue") ?? (string?)Get<object?>(_w, "_lastExportedCuePath");
        Say("cue: " + cue);
        Beat(beatMade);
        Wide();
        Hold(2.5);
        if (cue != null && File.Exists(cue)) { Keep(cue, tag); return Path.Combine(_out, "built", "keep", tag, tag + ".cue"); }
        Say("NO GAME MADE for " + tag);
        return null;
    }

    /// <summary>Where the viewport draws <paramref name="moby"/>'s marker (the point a click picks it by), in window
    /// coordinates; null when it is not on screen.</summary>
    private static (double X, double Y)? Marker(EditorViewport view, Spyro.Editor.Core.Scene.Moby moby)
    {
        int index = -1; for (int k = 0; k < view.Mobys.Count; k++) if (ReferenceEquals(view.Mobys[k], moby)) { index = k; break; }
        var list = (System.Collections.IEnumerable)typeof(EditorViewport).GetField("_screenMobys", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(view)!;
        foreach (var sm in list)
        {
            var t = sm.GetType();
            if ((int)t.GetProperty("Index")!.GetValue(sm)! != index) continue;
            var c = (Avalonia.Point)t.GetProperty("Center")!.GetValue(sm)!;
            if (c.X < 40 || c.Y < 40 || c.X > view.Bounds.Width - 40 || c.Y > view.Bounds.Height - 40) return null;
            var q = view.TranslatePoint(c, _w);
            return q is { } w ? (w.X, w.Y) : null;
        }
        return null;
    }

    private static (double X, double Y)? OnView(EditorViewport view, double x, double y, double z)
    {
        var p = Project(view, x, y, z);
        var r = RectOf(view);
        if (r is not { } vr) return null;
        return vr.Inflate(-30).Contains(new Avalonia.Point(p.X, p.Y)) ? p : null;
    }

    // ===============================================================================================================
    // Chapter 2: editing a level (Artisans): select, Frame Selection, drag, the Edit window, copy and paste, remove and
    // undo, Save, Create BIN. A trail of gems ahead of the start, the last one gold, for the play part.

    private static void C2()
    {
        _chapter = "2";
        ToGame(EditorGame.Spyro1); Settle(4);
        Wide();
        Beat("c2.intro");
        OpenLevel1("Artisans", "artisans");
        var view = Get<EditorViewport>(_w, "_viewport");
        view.SetViewMode(ViewportViewMode.Fly3D); view.RefreshFlyCameraForLoadedLevel(); Settle(12);
        Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 1.0);
        var entry = Entry(view) ?? throw new InvalidOperationException("no entry");
        Say("entry: " + entry);
        double a = entry.Yaw / 256.0 * 2 * Math.PI;
        // The gem to edit: one near the start, on the start's floor, on screen, not straight ahead.
        double D(Spyro.Editor.Core.Scene.Moby m) => Math.Sqrt(Math.Pow(m.Position.X - entry.X, 2) + Math.Pow(m.Position.Y - entry.Y, 2));
        double Ang(Spyro.Editor.Core.Scene.Moby m) { double g = Math.Atan2(m.Position.Y - entry.Y, m.Position.X - entry.X) - a; return Math.Atan2(Math.Sin(g), Math.Cos(g)) * 180 / Math.PI; }
        Settle(6);
        foreach (var m in view.Mobys.Where(m => !m.IsRemoved).OrderBy(D).Take(16))
            Say($"  near: {m.Label} d={D(m):0} ang={Ang(m):0} dz={m.Position.Z - entry.Z:0} gem={m.IsGemLike} value={m.TreasureValue} marker={Marker(view, m)}");
        var gems = view.Mobys.Where(m => m.IsGemLike && !m.IsRemoved && m.Label.StartsWith("Red", StringComparison.Ordinal)).OrderBy(D).ToList();
        var gem = gems.FirstOrDefault(m => Math.Abs(Ang(m)) > 14 && D(m) < 1400 && Marker(view, m) != null) ?? gems.FirstOrDefault(m => Marker(view, m) != null);
        Say("red gems: " + string.Join("; ", gems.Take(8).Select(m => $"d={D(m):0} ang={Ang(m):0} dz={m.Position.Z - entry.Z:0} marker={Marker(view, m)}")));
        gem ??= gems.First();
        double gz = gem.Position.Z;
        Say($"gem to edit: {gem.Label} at {gem.Position}");
        Hold(0.8);
        // Select it with a click.
        Beat("c2.select");
        var at = Marker(view, gem) ?? Project(view, gem.Position.X, gem.Position.Y, gem.Position.Z);
        _w.MouseMove(new Avalonia.Point(at.X, at.Y), RawInputModifiers.None); Settle(3);
        _pointer = at; _hostTop = _w; _hostAt = new Avalonia.Point(at.X, at.Y);
        Hold(0.5);
        _w.MouseDown(_hostAt, MouseButton.Left, RawInputModifiers.None); Settle(2);
        _press = true; ShotRaw(0.14, null, _pointer, true); _press = false;
        _w.MouseUp(_hostAt, MouseButton.Left, RawInputModifiers.None); Settle(10);
        if (Sel() != gem) { Say("click did not select the gem: selecting it"); view.SelectMoby(gem, false); Settle(8); }
        Hold(1.0);
        ZoomPanel();
        Hold(2.2);
        Wide();
        // Drag it onto the path ahead of the start.
        Beat("c2.drag");
        var (tx, ty) = Ahead(entry, 215, 0);
        Settle(4);
        var from = Marker(view, gem) ?? Project(view, gem.Position.X, gem.Position.Y, gem.Position.Z);
        var to = Project(view, tx, ty, gz);
        Say($"drag {from} -> {to}");
        Thread.Sleep(700);
        LeftDrag(from, to, 1.5);
        Say($"after drag: {Sel()?.Position}");
        if (Sel() is { } g1 && Math.Abs(tx - g1.Position.X) + Math.Abs(ty - g1.Position.Y) > 150) { Say("drag fell short: nudged"); Invoke(_w, "NudgeSelectedMoby", (float)(tx - g1.Position.X), (float)(ty - g1.Position.Y), 0f); Settle(6); }
        if (Sel() is { } g2) { _pointer = Project(view, g2.Position.X, g2.Position.Y, g2.Position.Z); }
        Hold(1.2);
        // Frame Selection.
        Beat("c2.frame");
        Tap(Find<Button>(_w, "ViewportActionButton"), 1.6, settle: 16);
        if (Sel() is { } g3) _pointer = Project(view, g3.Position.X, g3.Position.Y, g3.Position.Z);
        Hold(1.0);
        // The Edit window: a double-click; the gem made gold.
        Beat("c2.edit");
        Try("edit window", () =>
        {
            var g = Sel() ?? throw new InvalidOperationException("nothing selected");
            var p = Marker(view, g) ?? Project(view, g.Position.X, g.Position.Y, g.Position.Z);
            var pt = new Avalonia.Point(p.X, p.Y);
            _w.MouseMove(pt, RawInputModifiers.None); Settle(2);
            _pointer = p; Hold(0.4);
            for (int k = 0; k < 2; k++)
            {
                _w.MouseDown(pt, MouseButton.Left, RawInputModifiers.None); Settle(1);
                if (k == 0) { _press = true; ShotRaw(0.1, null, _pointer, true); _press = false; }
                _w.MouseUp(pt, MouseButton.Left, RawInputModifiers.None); Settle(1);
            }
            Settle(10);
            Func<Window, bool> isEdit = w => w.GetLogicalDescendants().OfType<ComboBox>().Any(c => c.Name == "MobyGemValueBox");
            Window? edit = null; try { edit = WaitWindow(isEdit, 6); } catch (TimeoutException) { }
            if (edit == null)
            {
                Say("double-click opened no Edit window: pressing Edit");
                Tap(Get<Button>(_w, "_objectEditButton"), 0.2);
                edit = WaitWindow(isEdit, 20) ?? throw new InvalidOperationException("no Edit window");
            }
            Settle(8);
            Say("edit window: " + edit.Title);
            Hold(1.6);
            var gemBox = Find<ComboBox>(edit, "MobyGemValueBox");
            int gold = IndexOf(gemBox, "(10)");
            Say("gem values: " + string.Join(" | ", Enumerable.Range(0, gemBox.ItemCount).Select(i => gemBox.Items[i]?.ToString())));
            Choose(gemBox, gold, 0.9);
            var apply = edit.GetLogicalDescendants().OfType<Button>().First(b => (b.Content as string)?.StartsWith("Apply", StringComparison.Ordinal) == true);
            Tap(apply, 0.4);
            if (edit.IsVisible) { edit.Close(); Settle(6); }
            Hold(1.0);
            Say("after edit: " + Sel()?.Label + " " + Status1());
        });
        // Copy and paste: a trail of three more ahead of the start.
        Beat("c2.copy");
        view.RefreshFlyCameraForLoadedLevel(); Settle(12);
        Hold(0.6);
        var copy = Get<Button>(_w, "_objectCopyButton");
        var paste = Get<Button>(_w, "_objectPasteButton");
        if (Sel() is { } src) { view.SelectMoby(src, false); Settle(4); }
        Tap(copy, 0.5);
        var trail = new List<(double X, double Y, double Z)>();
        foreach (double d in new[] { 80.0, 125.0, 170.0 })
        {
            var (px, py) = Ahead(entry, d, 0);
            var sp = Project(view, px, py, gz);
            var spt = new Avalonia.Point(sp.X, sp.Y);
            _w.MouseMove(spt, RawInputModifiers.None); Settle(3);
            _pointer = sp; _hostTop = _w; _hostAt = spt;
            Hold(0.45);
            Tap(paste, 0.2, settle: 4);
            WaitFor(() => !Get<bool>(_w, "_loadingLevel"), 60); Settle(10);
            if (Sel() is { } pg) { Say($"pasted at {pg.Position}"); if (Math.Abs(px - pg.Position.X) + Math.Abs(py - pg.Position.Y) > 30) { Invoke(_w, "NudgeSelectedMoby", (float)(px - pg.Position.X), (float)(py - pg.Position.Y), 0f); Settle(4); } }
            trail.Add((px, py, gz));
            Hold(0.5);
        }
        Say("trail: " + string.Join("; ", trail));
        // Remove, then Undo.
        Beat("c2.remove");
        var remove = Get<Button>(_w, "_objectRemoveButton");
        Tap(remove, 1.2);
        MenuPick(Find<Button>(_w, "EditorFileMenu"), "Undo Last Change", 1.4);
        Say("after undo: " + Status1());
        Beat("c2.save");
        var save = Find<Button>(_w, "SaveLevelButton");
        ZoomRect(900, 0, 700, 394);
        Tap(save, 0.4);
        WaitIdle(); Settle(6);
        Say("after save: " + Status1());
        Hold(1.0);
        Wide();
        var objects = view.Mobys.Where(m => !m.IsRemoved).Select(m => new { cls = m.Type, label = m.Label, x = m.Position.X, y = m.Position.Y, z = m.Position.Z }).ToList();
        File.WriteAllText(Path.Combine(_out, "c2-artisans.json"), JsonSerializer.Serialize(new { entry = new[] { entry.X, entry.Y, entry.Z, entry.Yaw }, trail = trail.Select(t => new[] { t.X, t.Y, t.Z }).Append(new[] { tx, ty, gz }), objects }));
        Bin1("c2-artisans", "Artisans", "c2.bin", "c2.made");
        _chapter = null; _beat = null; Auto();
    }

    // ===============================================================================================================
    // More helpers.

    /// <summary>Scrolls the panel holding <paramref name="c"/> with the wheel until it is in sight (a hand scrolling).</summary>
    private static void Reveal(Control c)
    {
        var sv = c.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
        if (sv == null || TopLevel.GetTopLevel(c) is not Window host) return;
        bool moved = false;
        for (int k = 0; k < 40; k++)
        {
            if (TopLevel.GetTopLevel(c) != host) return;
            var p = c.TranslatePoint(new Avalonia.Point(0, 0), sv);
            if (p == null) break;
            double top = p.Value.Y, bottom = top + Math.Min(c.Bounds.Height, sv.Viewport.Height - 20);
            if (top >= 6 && bottom <= sv.Viewport.Height - 6) { if (moved) ShotRaw(0.3, null, _pointer, false); return; }
            if (!moved)
            {
                var at = QuietSpot(sv, host);
                host.MouseMove(at, RawInputModifiers.None); Settle(2);
                if (host == _w) _pointer = (at.X, at.Y);
                else { var (ox, oy, scale) = Placement(host); _pointer = (ox + at.X * scale, oy + at.Y * scale); }
                _hostTop = host; _hostAt = at;
                ShotRaw(0.3, null, _pointer, false);
                moved = true;
            }
            host.MouseWheel(_hostAt, new Vector(0, bottom > sv.Viewport.Height - 6 ? -1 : 1), RawInputModifiers.None); Settle(2);
            ShotRaw(0.07, null, _pointer, false);
        }
        c.BringIntoView(); Settle(4);
    }

    /// <summary>Opens a level of the Spyro the Dragon tab by clicking its row in Your game.</summary>
    private static void OpenLevel1(string name, string key)
    {
        ToGame(EditorGame.Spyro1); Settle(3);
        if (_w.CaptureEditorShellSessionSnapshotForTesting().CurrentLevel?.Key == key) return;
        Control? row = null;
        for (int k = 0; k < 6 && row == null; k++)
        {
            var nav = _w.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "GameNavigatorRows" && c.IsEffectivelyVisible);
            var named = nav?.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "GameNavigatorLevel_" + key && c.IsEffectivelyVisible);
            row = named ?? (nav != null ? Row(nav, name) : null);
            if (row != null && Where(row) == null) row = null;
            if (row == null) Settle(12);
        }
        if (row != null)
        {
            Reveal(row); Settle(6);
            if (TopLevel.GetTopLevel(row) != _w || Where(row) == null)
                row = _w.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "GameNavigatorLevel_" + key && c.IsEffectivelyVisible);
            Say($"row {name}: {(row == null ? "gone" : Where(row)?.Film.ToString())}");
        }
        if (row != null) Try("open " + name, () => { Tap(row, 0.3); WaitIdle(); Settle(10); });
        else Say("no visible row for " + name);
        if (_w.CaptureEditorShellSessionSnapshotForTesting().CurrentLevel?.Key != key) OpenSpyro1(key);
        Settle(10);
    }

    private static EditorViewport View1(bool fly = true)
    {
        var view = Get<EditorViewport>(_w, "_viewport");
        if (fly) { view.SetViewMode(ViewportViewMode.Fly3D); view.RefreshFlyCameraForLoadedLevel(); Settle(12); }
        return view;
    }

    /// <summary>Clicks an object where the view draws it (selecting it).</summary>
    private static bool ClickObject(EditorViewport view, Spyro.Editor.Core.Scene.Moby m, double after = 0.6)
    {
        Settle(4);
        var at = Marker(view, m) ?? Project(view, m.Position.X, m.Position.Y, m.Position.Z);
        var pt = new Avalonia.Point(at.X, at.Y);
        _w.MouseMove(pt, RawInputModifiers.None); Settle(3);
        _pointer = at; _hostTop = _w; _hostAt = pt;
        ShotRaw(0.4, null, _pointer, false);
        _w.MouseDown(pt, MouseButton.Left, RawInputModifiers.None); Settle(2);
        _press = true; ShotRaw(0.14, null, _pointer, true); _press = false;
        _w.MouseUp(pt, MouseButton.Left, RawInputModifiers.None); Settle(10);
        if (Sel() != m) { Say("click did not select " + m.Label + ": selecting it"); view.SelectMoby(m, false); Settle(8); }
        if (after > 0) ShotRaw(after, null, _pointer, false);
        return true;
    }

    /// <summary>Drags the selected object toward (x, y) on the floor of the view; a short nudge if it lands far off.</summary>
    private static void DragSelected(EditorViewport view, double x, double y, double seconds = 1.4, double tolerance = 60)
    {
        var m = Sel(); if (m == null) return;
        Settle(4);
        var from = Marker(view, m) ?? Project(view, m.Position.X, m.Position.Y, m.Position.Z);
        var to = Project(view, x, y, m.Position.Z);
        LeftDrag(from, to, seconds);
        if (Sel() is { } g && Math.Abs(x - g.Position.X) + Math.Abs(y - g.Position.Y) > tolerance)
        {
            Say($"drag of {g.Label} landed at {g.Position}: nudged to ({x:0}, {y:0})");
            Invoke(_w, "NudgeSelectedMoby", (float)(x - g.Position.X), (float)(y - g.Position.Y), 0f); Settle(6);
        }
        Say($"placed {Sel()?.Label} at {Sel()?.Position}");
    }

    /// <summary>The floor under (x, y), searched from a little above <paramref name="fromZ"/> (NaN if none).</summary>
    private static float FloorUnder(double x, double y, double fromZ)
    {
        var geometry = Get<Spyro.Editor.Core.Scene.GeometryCandidate>(_w, "_currentGeometry");
        return Spyro.Editor.Core.Scene.EggThiefRun.FloorAt(geometry.Polygons, new Spyro.Editor.Core.Primitives.Vector3f((float)x, (float)y, (float)fromZ + 60));
    }

    /// <summary>Prints the floor round the level's start (heights against Spyro's own), to choose where things go.</summary>
    private static void Probe1()
    {
        string level = Env("SHOWCASE_PROBE", "Artisans");
        OpenLevel1(level, level.Replace(" ", "").ToLowerInvariant());
        var view = View1();
        var e = Entry(view) ?? throw new InvalidOperationException("no entry");
        Say($"entry {e}");
        Say("side:   " + string.Join("", Enumerable.Range(-6, 13).Select(k => $"{k * 50,6}")));
        for (int a = 9; a >= -3; a--)
        {
            var row = new System.Text.StringBuilder($"ahead {a * 50,4}:");
            for (int k = -6; k <= 6; k++)
            {
                var (x, y) = Ahead(e, a * 50, k * 50);
                float f = FloorUnder(x, y, e.Z);
                row.Append(float.IsFinite(f) ? $"{f - e.Z,6:0}" : "     -");
            }
            Say(row.ToString());
        }
        foreach (var m in view.Mobys.Where(m => !m.IsRemoved).OrderBy(m => Math.Pow(m.Position.X - e.X, 2) + Math.Pow(m.Position.Y - e.Y, 2)).Take(24))
        {
            double dx = m.Position.X - e.X, dy = m.Position.Y - e.Y, a = e.Yaw / 256.0 * 2 * Math.PI;
            Say($"  obj {m.Label}: ahead {dx * Math.Cos(a) + dy * Math.Sin(a):0} side {-dx * Math.Sin(a) + dy * Math.Cos(a):0} dz {m.Position.Z - e.Z:0}");
        }
    }

    /// <summary>Place in level: the window closes, and a click on the ground in the view puts the object there.</summary>
    private static bool PlaceIn(Window lib, EditorViewport view, double x, double y, double fromZ, Func<Window, bool>? then = null)
    {
        var place = Find<Button>(lib, "UniversalMobyPlace");
        if (!place.IsEnabled) { Say("Place in level is off"); return false; }
        var before = Sel();
        Tap(place, 0.3, settle: 10);
        try
        {
            WaitFor(() => view.ObjectPlacementMode || _w.OwnedWindows.Any(w => w.IsVisible && w.Name == "PowerSettingsDialog"), 120);
        }
        catch (TimeoutException) { Say("no placement mode: " + Status1()); return false; }
        if (_w.OwnedWindows.FirstOrDefault(w => w.IsVisible && w.Name == "PowerSettingsDialog") is { } power && then != null)
        {
            then(power);
            try { WaitFor(() => view.ObjectPlacementMode, 60); } catch (TimeoutException) { Say("no placement mode after power"); return false; }
        }
        Settle(8);
        ShotRaw(0.6, null, _pointer, false);
        float floor = FloorUnder(x, y, fromZ);
        if (!float.IsFinite(floor)) floor = (float)fromZ;
        var at = Project(view, x, y, floor);
        var pt = new Avalonia.Point(at.X, at.Y);
        _w.MouseMove(pt, RawInputModifiers.None); Settle(3);
        _pointer = at; _hostTop = _w; _hostAt = pt;
        ShotRaw(0.5, null, _pointer, false);
        _w.MouseDown(pt, MouseButton.Left, RawInputModifiers.None); Settle(2);
        _press = true; ShotRaw(0.14, null, _pointer, true); _press = false;
        _w.MouseUp(pt, MouseButton.Left, RawInputModifiers.None); Settle(10);
        try { WaitFor(() => !view.ObjectPlacementMode && Sel() != before, 120); } catch (TimeoutException) { }
        WaitIdle(); Settle(8);
        var m = Sel();
        Say($"placed {m?.Label} at {m?.Position} (asked {x:0},{y:0},{floor:0}) {Status1()}");
        if (m != null && m != before && Math.Abs(m.Position.X - x) + Math.Abs(m.Position.Y - y) > 80)
        {
            Say("  landed far off: nudged");
            Invoke(_w, "NudgeSelectedMoby", (float)(x - m.Position.X), (float)(y - m.Position.Y), 0f); Settle(6);
        }
        ShotRaw(0.6, null, _pointer, false);
        return m != null && m != before;
    }

    /// <summary>Which of the named objects fit in each named level (one at a time; nothing is added).</summary>
    private static void FitProbe()
    {
        foreach (var level in Env("SHOWCASE_FIT_LEVELS", "Town Square,Stone Hill").Split(','))
        {
            string key = level.Replace(" ", "").ToLowerInvariant();
            OpenLevel1(level, key);
            Say($"level {level}: {_w.CaptureEditorShellSessionSnapshotForTesting().CurrentLevel?.Key}");
            View1();
            Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 0.2);
            var lib = OpenLibrary(Find<Button>(_w, "UniversalMobyLibraryButton"));
            foreach (var what in Env("SHOWCASE_FIT_WHAT", "Crash crate,Orb,Sign").Split(','))
            {
                var search = Find<TextBox>(lib, "UniversalMobySearch");
                search.Text = what.Split(' ')[^1].ToLowerInvariant(); Settle(10);
                PickEntry(lib, what, 0.1);
            }
            CloseLibrary(lib);
        }
    }

    /// <summary>Return to Entry: the view goes to where Spyro starts (the button says so while nothing is selected).</summary>
    private static void ToEntry()
    {
        var action = Find<Button>(_w, "ViewportActionButton");
        Say("action: " + action.Content);
        ZoomRect(0, 0, 800, 450);
        Tap(action, 0.8, settle: 12);
        Auto();
        Settle(10);
    }

    /// <summary>Where the Game Camera is after Return to Entry, and where points ahead of the start land on screen.</summary>
    private static void Probe2()
    {
        foreach (var level in Env("SHOWCASE_PROBE", "Artisans,Stone Hill").Split(','))
        {
            OpenLevel1(level, level.Replace(" ", "").ToLowerInvariant());
            var view = View1();
            var e = Entry(view) ?? throw new InvalidOperationException("no entry");
            ToEntry();
            var cam = typeof(EditorViewport).GetField("_flyCamera", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(view);
            Say($"{level}: entry {e} camera {cam} bounds {view.Bounds}");
            var m = typeof(EditorViewport).GetMethod("TryProjectFly", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, [typeof(Rect), typeof(double), typeof(double), typeof(double), typeof(Spyro.Editor.App.Views.EditorViewport).GetNestedTypes(System.Reflection.BindingFlags.NonPublic).First(t => t.Name == "ProjectedPoint").MakeByRefType()])!;
            foreach (var (a, sd) in new[] { (0, 0), (100, 0), (210, 0), (400, 0), (-200, 0), (0, 200), (0, -200) })
            {
                var (x, y) = Ahead(e, a, sd);
                float f = FloorUnder(x, y, e.Z);
                object?[] args = [new Rect(view.Bounds.Size), x, y, (double)(float.IsFinite(f) ? f : e.Z), null];
                bool ok = m.Invoke(view, args) is true;
                Say($"  ahead {a} side {sd}: world ({x:0},{y:0},{f:0}) -> {ok} {args[4]}");
            }
        }
    }

    /// <summary>Opens the folded section (Expander) holding <paramref name="c"/> with a click on its heading.</summary>
    private static void OpenSection(Control c)
    {
        var ex = c.GetLogicalAncestors().OfType<Expander>().FirstOrDefault();
        if (ex == null || ex.IsExpanded) return;
        Reveal(ex);
        Tap(ex, 0.5, 0.3, Math.Min(0.5, 18 / Math.Max(1, ex.Bounds.Height)), settle: 10);
        if (!ex.IsExpanded) { Say("section did not open by click"); ex.IsExpanded = true; }
        Settle(10);
        ShotRaw(0.4, null, _pointer, false);
    }

    /// <summary>A point of the scroll viewer where the wheel scrolls the panel and nothing else (not a picker, list, number
    /// box or text box, which the wheel would change).</summary>
    private static Avalonia.Point QuietSpot(ScrollViewer sv, Window? host = null)
    {
        Window _w = host ?? ShowcaseFilm._w;
        foreach (double fy in new[] { 0.45, 0.3, 0.6, 0.2, 0.75 })
            foreach (double fx in new[] { 0.5, 0.04, 0.96, 0.25, 0.75 })
            {
                var at = sv.TranslatePoint(new Avalonia.Point(sv.Bounds.Width * fx, sv.Bounds.Height * fy), _w)!.Value;
                var hit = _w.InputHitTest(at) as Visual;
                if (hit == null) continue;
                var chain = hit.GetSelfAndVisualAncestors().TakeWhile(v => v != sv).ToList();
                if (chain.Any(v => v is ComboBox or NumericUpDown or Slider or TextBox or ListBox or ScrollViewer)) continue;
                return at;
            }
        return sv.TranslatePoint(new Avalonia.Point(4, sv.Bounds.Height * 0.45), _w)!.Value;
    }

    /// <summary>Which other levels' skies fit this level (Look › Sky › Use another level's sky, applied one by one).</summary>
    private static void SkyProbe()
    {
        var level = Env("SHOWCASE_PROBE", "Town Square");
        OpenLevel1(level, level.Replace(" ", "").ToLowerInvariant());
        var mode = Get<ComboBox>(_w, "_skyboxModeBox");
        mode.SelectedIndex = IndexOf(mode, "another level"); Settle(8);
        var donor = Get<ComboBox>(_w, "_skyboxDonorBox");
        var apply = Get<Button>(_w, "_skyboxSaveButton");
        var reset = Get<Button>(_w, "_skyboxResetButton");
        for (int i = 0; i < donor.ItemCount; i++)
        {
            mode.SelectedIndex = IndexOf(mode, "another level"); Settle(4);
            donor.SelectedIndex = i; Settle(8);
            apply.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Settle(6); WaitIdle();
            string st = Status1();
            Say($"sky {donor.Items[i]}: {(st.StartsWith("Could not") ? "NO " + st[Math.Max(0, st.IndexOf("needs")) ..Math.Min(st.Length, st.IndexOf("needs") + 60)] : "OK " + st[..Math.Min(90, st.Length)])}");
            if (!st.StartsWith("Could not") && reset.IsEnabled) { reset.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Settle(6); WaitIdle(); }
        }
    }

    /// <summary>New Level, then Create BIN (nothing filmed): does a new level go into this project's game?</summary>
    private static void NewLevelProbe()
    {
        OpenLevel1("Artisans", "artisans");
        var t = (Task)typeof(MainWindow).GetMethod("NewMainLevelAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(_w, null)!;
        try
        {
            WaitFor(() =>
            {
                if (_w.OwnedWindows.FirstOrDefault(w => w.IsVisible && w.Name == "NewLevelReplaceDialog") is { } ask)
                    Find<Button>(ask, "ConfirmationConfirm").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                return t.IsCompleted && _w.FreshSceneForTesting != null;
            }, 300);
        }
        catch (TimeoutException) { Say("new level timed out"); }
        WaitIdle(); Settle(10);
        Say("new level: " + _w.FreshSceneForTesting?.Name);
        Bin1("probe-newlevel", _w.FreshSceneForTesting?.Name ?? "*", null, "probe.made");
    }

    private static string NameOf(object? e) => e switch
    {
        ContentControl { Content: string text } => text,
        ContentControl { Content: Control inner } => string.Join(" ", inner.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrEmpty(t))),
        ContentControl { Content: { } other } => NameOf(other),
        _ => e?.GetType().GetProperty("Name")?.GetValue(e) as string ?? e?.ToString() ?? ""
    };

    /// <summary>The Add object window (opened by a click on <paramref name="opener"/>).</summary>
    private static Window OpenLibrary(Button opener)
    {
        Reveal(opener);
        Tap(opener, 0.2, settle: 12);
        var lib = WaitWindow(w => w.Title?.StartsWith("Add object", StringComparison.Ordinal) == true, 300);
        var list = Find<ListBox>(lib, "UniversalMobyList");
        try { WaitFor(() => list.ItemCount > 0, 300); } catch (TimeoutException) { }
        Settle(10);
        ShotRaw(1.0, null, _pointer, false);
        return lib;
    }

    /// <summary>Picks the entry of the Add object list whose name has <paramref name="word"/>; waits for the fit answer.</summary>
    private static bool PickEntry(Window lib, string word, double hold = 1.6)
    {
        var list = Find<ListBox>(lib, "UniversalMobyList");
        var items = list.Items.Cast<object?>().ToList();
        Say("list: " + string.Join(" | ", items.Take(40).Select(NameOf)));
        var item = items.FirstOrDefault(i => NameOf(i).Equals(word, StringComparison.OrdinalIgnoreCase))
            ?? items.FirstOrDefault(i => NameOf(i).Contains(word, StringComparison.OrdinalIgnoreCase));
        if (item == null) { Say("no entry " + word); return false; }
        list.ScrollIntoView(item); Settle(4);
        if (list.ContainerFromItem(item) is Control row) Tap(row, 0.3); else { list.SelectedItem = item; Settle(6); }
        if (list.SelectedItem != item) { list.SelectedItem = item; Settle(6); }
        var fit = Find<TextBlock>(lib, "UniversalMobyFitText");
        Hover(fit, 0.6);
        try { WaitFor(() => fit.Text is { Length: > 0 } t && !t.StartsWith("Checking", StringComparison.Ordinal), 300); } catch (TimeoutException) { }
        Settle(6);
        Say($"fit {NameOf(item)}: {fit.Text}");
        Hover(fit, hold);
        return Find<Button>(lib, "UniversalMobyAddHere").IsEnabled;
    }

    private static bool AddHere(Window lib, Func<Window, bool>? then = null)
    {
        var add = Find<Button>(lib, "UniversalMobyAddHere");
        if (!add.IsEnabled) { Say("Add near selection is off"); return false; }
        var before = Sel();
        Tap(add, 0.3, settle: 10);
        // A power-up asks how it works first.
        try
        {
            WaitFor(() => !lib.IsVisible || _w.OwnedWindows.Any(w => w.IsVisible && w.Name == "PowerSettingsDialog"), 120);
        }
        catch (TimeoutException) { }
        if (_w.OwnedWindows.FirstOrDefault(w => w.IsVisible && w.Name == "PowerSettingsDialog") is { } power && then != null) then(power);
        try { WaitFor(() => !lib.IsVisible, 120); } catch (TimeoutException) { }
        WaitIdle(); Settle(10);
        Say($"added: {Sel()?.Label} at {Sel()?.Position} ({Status1()})");
        return Sel() != null && Sel() != before;
    }

    private static void CloseLibrary(Window lib)
    {
        if (!lib.IsVisible) return;
        Tap(Find<Button>(lib, "UniversalMobyClose"), 0.3);
        if (lib.IsVisible) { lib.Close(); Settle(6); }
    }

    // ===============================================================================================================
    // Chapter 3: Add Object (Artisans): Spyro 2's orb, a superflame power-up, a Japanese dragonfly egg and sign, a Crash box.

    private static void C3()
    {
        _chapter = "3";
        OpenLevel1("Artisans", "artisans");
        var view = View1();
        Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 0.4);
        var entry = Entry(view) ?? throw new InvalidOperationException("no entry");
        double z0 = entry.Z;
        // Where things go: Nestor's round platform at the end of the start path (measured: floor 32-48 under the start).
        var orbAt = Ahead(entry, Num("SHOWCASE_C3_ORB_A", 275), Num("SHOWCASE_C3_ORB_S", -105));
        var signAt = Ahead(entry, Num("SHOWCASE_C3_SIGN_A", 280), Num("SHOWCASE_C3_SIGN_S", 110));
        var crateAt = Ahead(entry, Num("SHOWCASE_C3_BOX_A", 360), Num("SHOWCASE_C3_BOX_S", 118));
        Wide();
        Beat("c3.intro");
        var libButton = Find<Button>(_w, "UniversalMobyLibraryButton");
        ZoomPanel();
        var lib = OpenLibrary(libButton);
        Auto();
        Beat("c3.window");
        var cats = Find<ListBox>(lib, "UniversalMobyCategories");
        foreach (double fy in new[] { 0.08, 0.22, 0.38, 0.55 }) Hover(cats, 0.7, 0.5, fy);
        Hover(Find<ListBox>(lib, "UniversalMobyList"), 1.0, 0.5, 0.3);
        Beat("c3.search");
        TypeInto(Find<TextBox>(lib, "UniversalMobySearch"), "orb");
        Settle(10); ShotRaw(0.8, null, _pointer, false);
        Beat("c3.fits");
        bool ok = PickEntry(lib, "Orb", 2.0);
        Beat("c3.orb");
        Hover(Find<Button>(lib, "UniversalMobyAddHere"), 0.8);
        if (ok && PlaceIn(lib, view, orbAt.X, orbAt.Y, z0))
        {
            Beat("c3.placed");
            Hold(1.4);
            Wide(); Hold(1.6);
        }
        else { Say("ORB NOT ADDED"); CloseLibrary(lib); }
        // Dragonfly eggs and signs: the Japanese disc, chosen once.
        Beat("c3.jp");
        var eggButton = Find<Button>(_w, "UniversalAddEggButton");
        var signButton = Find<Button>(_w, "UniversalAddSignButton");
        ZoomPanel();
        Reveal(eggButton);
        Hover(eggButton, 0.9); Hover(signButton, 0.9);
        lib = OpenLibrary(signButton);
        Auto();
        if (lib.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "UniversalMobyJapaneseDisc" && b.IsEffectivelyVisible) is { } jp)
        {
            Hover(Find<Border>(lib, "UniversalMobyJapaneseBanner"), 1.6, 0.3, 0.5);
            PressOnly(jp);
            Spyro.Editor.Core.Universal.UniversalJapaneseDiscLocator.Configure(Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(_w, "_workspace"), _jpDisc);
            Hold(0.6);
            CloseLibrary(lib);
            lib = OpenLibrary(signButton);
        }
        else Say("Japanese disc already chosen");
        Beat("c3.sign");
        ok = PickEntry(lib, "Sign", 1.0);
        if (ok && PlaceIn(lib, view, signAt.X, signAt.Y, z0))
        {
            Try("sign text", () =>
            {
                ZoomPanel();
                var editButton = Get<Button>(_w, "_objectEditButton");
                Reveal(editButton);
                Tap(editButton, 0.2, settle: 10);
                var edit = WaitWindow(w => w.GetLogicalDescendants().OfType<TextBox>().Any(t => t.Name == "UniversalSignTextBox"), 30);
                Settle(8); Auto(); Hold(0.8);
                var text = Find<TextBox>(edit, "UniversalSignTextBox");
                Tap(text, 0.2);
                text.SelectAll(); Settle(2);
                TypeInto(text, "WELCOME TO");
                _hostTop!.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r"); _hostTop.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r"); Settle(2);
                if (!(text.Text ?? "").Contains('\n')) { text.Text += "\n"; text.CaretIndex = text.Text.Length; Settle(2); }
                ShotRaw(0.2, null, _pointer, false);
                foreach (char ch in "MY ARTISANS!") { _hostTop.KeyTextInput(ch.ToString()); Settle(1); ShotRaw(0.09, null, _pointer, false); }
                Hold(1.0);
                Say("sign text: " + text.Text?.Replace("\n", " / "));
                Tap(edit.GetLogicalDescendants().OfType<Button>().First(b => (b.Content as string)?.StartsWith("Apply", StringComparison.Ordinal) == true), 0.4);
                if (edit.IsVisible) { edit.Close(); Settle(6); }
                Say("after sign: " + Status1());
            });
        }
        else { Say("SIGN NOT ADDED"); CloseLibrary(lib); }
        Wide(); Hold(1.0);
        // Crash's boxes: the Crash Bandicoot: Warped disc, chosen once.
        Beat("c3.crash");
        ZoomPanel();
        lib = OpenLibrary(libButton);
        Auto();
        if (lib.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "UniversalMobyCrashDisc" && b.IsEffectivelyVisible) is { } cr)
        {
            Hover(Find<Border>(lib, "UniversalMobyCrashBanner"), 1.6, 0.3, 0.5);
            PressOnly(cr);
            Spyro.Editor.Core.Crash.CrashWarpedDiscLocator.Configure(Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(_w, "_workspace"), _crashDisc);
            Hold(0.6);
            CloseLibrary(lib);
            lib = OpenLibrary(libButton);
        }
        else Say("Crash disc already chosen");
        TypeInto(Find<TextBox>(lib, "UniversalMobySearch"), "crate");
        Settle(8);
        ok = PickEntry(lib, "Crash crate", 1.4);
        Beat("c3.full");
        var fitText = Find<TextBlock>(lib, "UniversalMobyFitText");
        Hover(fitText, 2.2);
        Hover(Find<Button>(lib, "UniversalMobyFindRoom"), 1.6);
        if (ok)
        {
            // It still fits here (the level had room after all): it goes in Artisans, and Stone Hill gets one too.
            Say("crate fits in Artisans");
            PlaceIn(lib, view, crateAt.X, crateAt.Y, z0);
        }
        else CloseLibrary(lib);
        DumpObjects(view, entry, "c3-artisans");
        Tap(Find<Button>(_w, "SaveLevelButton"), 0.4);
        WaitIdle(); Settle(6);
        Say("artisans saved: " + Status1());
        Beat("c3.box");
        OpenLevel1("Town Square", "townsquare");
        var hill = View1();
        Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 0.4);
        var hillEntry = Entry(hill) ?? throw new InvalidOperationException("no Town Square entry");
        Wide(); Hold(1.6);
        ZoomPanel();
        lib = OpenLibrary(Find<Button>(_w, "UniversalMobyLibraryButton"));
        Auto();
        TypeInto(Find<TextBox>(lib, "UniversalMobySearch"), "crate");
        Settle(8);
        ok = PickEntry(lib, "Crash crate", 1.2);
        var boxAt = Ahead(hillEntry, Num("SHOWCASE_C3_HILLBOX_A", 210), Num("SHOWCASE_C3_HILLBOX_S", 0));
        if (!(ok && PlaceIn(lib, hill, boxAt.X, boxAt.Y, hillEntry.Z))) { Say("CRATE NOT ADDED"); CloseLibrary(lib); }
        Wide(); Hold(1.4);
        DumpObjects(hill, hillEntry, "c3-townsquare");
        Beat("c3.save");
        ZoomRect(900, 0, 700, 394);
        Tap(Find<Button>(_w, "SaveLevelButton"), 0.4);
        WaitIdle(); Settle(6);
        Say("after save: " + Status1());
        Bin1("c3-artisans", "Artisans", null, "c3.made");
        _chapter = null; _beat = null; Auto();
    }

    private static double Num(string name, double fallback) => double.TryParse(Env(name, ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : fallback;

    private static string _jpDisc => Env("SHOWCASE_JP", "");
    private static string _crashDisc => Env("SHOWCASE_CRASH", "");

    private static void DumpObjects(EditorViewport view, (double X, double Y, double Z, int Yaw) entry, string name)
    {
        var objects = view.Mobys.Where(m => !m.IsRemoved).Select(m => new { cls = m.Type, label = m.Label, x = m.Position.X, y = m.Position.Y, z = m.Position.Z, edited = m.HasAnyEdit }).ToList();
        File.WriteAllText(Path.Combine(_out, name + ".json"), JsonSerializer.Serialize(new { entry = new[] { entry.X, entry.Y, entry.Z, entry.Yaw }, objects }));
    }

    // ===============================================================================================================
    // Chapter 4: how a level looks and sounds (Stone Hill): name, music, sky, creature colours; Spyro's colours and look.

    private static void C4()
    {
        _chapter = "4";
        Wide();
        Beat("c4.intro");
        OpenLevel1("Town Square", "townsquare");
        var view = View1();
        var entry = Entry(view);
        Hold(0.4);
        ToEntry();
        Tap(Get<TabItem>(_w, "_modernLevelWorkspaceTab"), 0.8);
        Beat("c4.name");
        ZoomPanel();
        var target = Get<ComboBox>(_w, "_levelTextTargetBox");
        Say("name targets: " + string.Join(" | ", Enumerable.Range(0, Math.Min(12, target.ItemCount)).Select(i => target.Items[i]?.ToString())));
        Reveal(target);
        Hover(target, 0.6);
        var name = Get<TextBox>(_w, "_levelTextReplacementBox");
        Reveal(name);
        TypeInto(name, Env("SHOWCASE_C4_NAME", "Sunset Square"));
        Tap(Get<Button>(_w, "_levelTextSaveButton"), 0.8, settle: 12);
        WaitIdle(); Say("after name: " + Status1());
        Beat("c4.music");
        var music = Get<ComboBox>(_w, "_levelMusicTrackBox");
        OpenSection(music);
        Reveal(music);
        int glimmer = IndexOf(music, "Glimmer");
        Say($"music entries {music.ItemCount}; Glimmer at {glimmer}: {(glimmer >= 0 ? music.Items[glimmer] : null)}");
        Choose(music, glimmer, 0.8);
        Hover(Get<TextBlock>(_w, "_levelMusicDetails"), 1.0);
        Tap(Find<Button>(_w, "LevelMusicSaveButton"), 0.8, settle: 12);
        WaitIdle(); Say("after music: " + Status1());
        Beat("c4.sky");
        var mode = Get<ComboBox>(_w, "_skyboxModeBox");
        OpenSection(mode);
        Reveal(mode);
        Choose(mode, IndexOf(mode, "another level"), 0.6);
        Settle(8);
        var donor = Get<ComboBox>(_w, "_skyboxDonorBox");
        Reveal(donor);
        Say("donors: " + string.Join(" | ", Enumerable.Range(0, donor.ItemCount).Select(i => donor.Items[i]?.ToString())));
        Choose(donor, IndexOf(donor, Env("SHOWCASE_C4_SKY", "Gnorc Cove")), 0.8);
        Settle(10);
        Auto(); Hold(1.6); ZoomPanel();
        var applySky = Get<Button>(_w, "_skyboxSaveButton");
        Reveal(applySky);
        Tap(applySky, 0.8, settle: 12);
        WaitIdle(); Say("after sky: " + Status1());
        Wide(); Hold(0.6);
        var skyView = Get<EditorViewport>(_w, "_viewport");
        LookDrag(skyView, 0, Num("SHOWCASE_C4_LOOKUP", -200), 1.4);
        Hold(2.0);
        LookDrag(skyView, 0, -Num("SHOWCASE_C4_LOOKUP", -200), 1.2);
        Hold(0.6); ZoomPanel();
        Beat("c4.colours");
        Try("colours", () =>
        {
            var rnd = Find<Button>(_w, "CreatureColourRandomize");
            OpenSection(rnd);
            Reveal(rnd);
            Hover(Find<Control>(_w, "CreatureColourPanel"), 1.0, 0.5, 0.3);
            Tap(rnd, 0.8, settle: 12);
            WaitIdle(); Say("after colours: " + Status1());
            Wide(); Hold(1.6); ZoomPanel();
        });
        Beat("c4.spyro");
        Tap(Get<TabItem>(_w, "_modernGameWorkspaceTab"), 0.6);
        Try("spyro colours", () =>
        {
            var section = Find<Control>(_w, "SpyroColourSection");
            Reveal(section);
            var emerald = Find<Button>(_w, "SpyroColourPreset" + Env("SHOWCASE_C4_SPYRO", "Emerald"));
            Reveal(emerald);
            Hover(Find<Control>(_w, "SpyroColourPresets"), 0.6, 0.2, 0.5);
            Tap(emerald, 1.2, settle: 12);
            WaitIdle(); Say("after Spyro colours: " + Status1());
        });
        Beat("c4.look");
        Try("spyro look", () =>
        {
            var s2 = Find<RadioButton>(_w, "SpyroLookSpyro2");
            OpenSection(s2);
            Reveal(s2);
            Tap(s2, 1.2, settle: 12);
            WaitIdle(); Say("after look: " + Status1() + " / " + Find<TextBlock>(_w, "SpyroLookSummary").Text);
            Hover(Find<TextBlock>(_w, "SpyroLookSummary"), 1.4);
        });
        Wide();
        Tap(Find<Button>(_w, "SaveLevelButton"), 0.4);
        WaitIdle(); Settle(6);
        if (entry is { } e) DumpObjects(view, e, "c4-townsquare");
        Bin1("c4-townsquare", "Town Square", "c4.bin", "c4.made");
        _chapter = null; _beat = null; Auto();
    }

    // ===============================================================================================================
    // Chapter 5: shaping the ground (a New Level meadow): paint, raise a hill, Tile Type, Choose Texture.

    private static Spyro.Editor.Core.Scene.TerrainPolygon? Tile5(int i, int j)
    {
        var geometry = Get<Spyro.Editor.Core.Scene.GeometryCandidate>(_w, "_currentGeometry");
        float o = Spyro.Editor.Core.Editing.StarterLevel.Origin, t = Spyro.Editor.Core.Editing.StarterLevel.Tile;
        return geometry.Polygons.FirstOrDefault(p => p.Points.Count == 4 &&
            Math.Abs(p.Points.Average(v => v.X) - (o + (i + 0.5f) * t)) < 1 && Math.Abs(p.Points.Average(v => v.Y) - (o + (j + 0.5f) * t)) < 1);
    }

    private static (double X, double Y) TilePoint(EditorViewport view, int i, int j)
    {
        var p = Tile5(i, j) ?? throw new InvalidOperationException($"no tile {i},{j}");
        return Project(view, p.Points.Average(v => v.X), p.Points.Average(v => v.Y), p.ZValues.Average());
    }

    /// <summary>A real click on tile (i, j) of the new level, only where the view shows it (never past the view's edge,
    /// where a click would land on the panels round it).</summary>
    private static void ClickTile(EditorViewport view, int i, int j, double after = 0.4)
    {
        for (int k = 0; k < 6; k++)
        {
            WaitIdle(); Settle(6);
            if (Tile5(i, j) == null) { Settle(20); continue; }
            var p = TilePoint(view, i, j);
            if (RectOf(view) is { } r && r.Inflate(-30).Contains(new Avalonia.Point(p.X, p.Y))) { ClickAt(p, after); return; }
            Say($"tile {i},{j} off the view at {p.X:0},{p.Y:0}: camera back to the start");
            view.RefreshFlyCameraForLoadedLevel(); Settle(12);
        }
        Say($"tile {i},{j}: not clicked");
    }

    private static void ClickAt((double X, double Y) at, double after = 0.4)
    {
        var pt = new Avalonia.Point(at.X, at.Y);
        _w.MouseMove(pt, RawInputModifiers.None); Settle(3);
        _pointer = at; _hostTop = _w; _hostAt = pt;
        ShotRaw(0.3, null, _pointer, false);
        _w.MouseDown(pt, MouseButton.Left, RawInputModifiers.None); Settle(2);
        _press = true; ShotRaw(0.12, null, _pointer, true); _press = false;
        _w.MouseUp(pt, MouseButton.Left, RawInputModifiers.None); Settle(10);
        if (after > 0) ShotRaw(after, null, _pointer, false);
    }

    // ===============================================================================================================
    // Chapter 6: a brand-new random level (Create › Random Level… in Stone Hill's place), random objects, Create BIN.
    // Chapters 7 (swimming) and 11 (supercharge) are played in the same game.

    private static void TickOn(CheckBox box, double after = 0.5)
    {
        Reveal(box);
        if (box.IsChecked == true) { Hover(box, after); return; }
        for (int k = 0; k < 3 && box.IsChecked != true; k++) Tap(box, after * 0.6);
        if (box.IsChecked != true) { box.IsChecked = true; Settle(3); }
        Hold(after * 0.4);
    }

    private static void C6()
    {
        _chapter = "6";
        OpenLevel1("Stone Hill", "stonehill");
        View1();
        Wide();
        Beat("c6.intro");
        Hold(0.8);
        var create = Find<Button>(_w, "EditorCreateMenu");
        var flyout = OpenMenu(create, 0.8)!;
        var item = MenuEntry(flyout, ShellMenuWords.RandomLevel)!;
        Hover(item, 0.6);
        Tap(item, 0.3, settle: 12);
        if (flyout.IsOpen) flyout.Hide();
        _menuPopup = null; _menuButton = null;
        var dialog = WaitWindow(w => w.Name == "RandomLevelDialog", 300);
        WaitPreview(dialog, "RandomLevel");
        Settle(10);
        Hold(1.6);
        Beat("c6.kind");
        var kind = Find<ComboBox>(dialog, "RandomLevelKind");
        Choose(kind, IndexOf(kind, Env("SHOWCASE_S1_KIND", "Clearings")), 1.0);
        Beat("c6.style");
        var look = Find<ComboBox>(dialog, "RandomLevelLook");
        Say("looks: " + string.Join(" | ", Enumerable.Range(0, Math.Min(8, look.ItemCount)).Select(i => NameOf(look.Items[i]))));
        Choose(look, IndexOf(look, Env("SHOWCASE_S1_STYLE", "all three")), 1.0);
        Beat("c6.has");
        foreach (var name in new[] { "RandomLevelSwim", "RandomLevelSupercharge", "RandomLevelBridges", "RandomLevelHouses" })
            TickOn(Find<CheckBox>(dialog, name), 0.8);
        Beat("c6.seed");
        var seed = Find<TextBox>(dialog, "RandomLevelSeed");
        Reveal(seed);
        TypeInto(seed, Env("SHOWCASE_S1_SEED", "20261206"));
        var rebuild = Find<Button>(dialog, "RandomLevelRebuild");
        Tap(rebuild, 0.4, settle: 10);
        WaitPreview(dialog, "RandomLevel");
        Settle(10);
        Beat("c6.plan");
        Say("preview: " + Find<TextBlock>(dialog, "RandomLevelSummary").Text);
        var map = dialog.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "RandomLevelMap");
        if (map != null) { Reveal(map); Hover(map, 3.0, 0.5, 0.5); } else Hold(3.0);
        if (Env("SHOWCASE_S1_NAME", "") is { Length: > 0 } levelName) { Find<TextBox>(dialog, "RandomLevelName").Text = levelName; Settle(2); }
        Beat("c6.place");
        var place = Find<ComboBox>(dialog, "RandomLevelPlace");
        Reveal(place);
        Choose(place, IndexOf(place, "Stone Hill"), 1.0);
        var make = Find<Button>(dialog, "RandomLevelMake");
        Reveal(make);
        Hover(make, 0.8);
        Tap(make, 0.3, settle: 6);
        Beat("c6.making");
        // The menu's own task carries on: the wait ends when its Ready window has been answered.
        var ready = new TaskCompletionSource();
        Busy(ready.Task, 900, "x12", w =>
        {
            if (w.Name != "RandomLevelReadyDialog") return false;
            Settle(6);
            Beat("c6.ready");
            Say("ready: " + (w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "RandomLevelReadySummary")?.Text ?? ""));
            Hold(3.2);
            Tap(Find<Button>(w, "RandomLevelReadyOk"), 0.4);
            ready.TrySetResult();
            return true;
        }, every: 6);
        try { WaitFor(() => !Get<bool>(_w, "_loadingLevel") && _w.FreshSceneForTesting != null, 300); } catch (TimeoutException) { Say("level not loaded"); }
        Settle(20); WaitIdle();
        Say("status: " + Status1());
        var view = View1();
        Beat("c6.fly");
        var scene0 = _w.FreshSceneForTesting!;
        {
            var vs = scene0.Surfaces.SelectMany(f => f.Vertices).ToList();
            var xs = vs.Select(v => (double)v.X).Order().ToList(); var ys = vs.Select(v => (double)v.Y).Order().ToList(); var zs = vs.Select(v => (double)v.Z).Order().ToList();
            _orbitBox = (xs[xs.Count / 2], ys[ys.Count / 2], zs[zs.Count / 2], Math.Max(xs[(int)(xs.Count * 0.95)] - xs[(int)(xs.Count * 0.05)], ys[(int)(ys.Count * 0.95)] - ys[(int)(ys.Count * 0.05)]));
            Wide();
            Orbit(view, null!, 7.0);
            _orbitBox = null;
            view.RefreshFlyCameraForLoadedLevel(); Settle(10);
            Hold(0.8);
        }
        Beat("c6.objects");
        Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 0.5);
        var card = Find<Control>(_w, "RandomObjectsCard");
        ZoomPanel();
        Reveal(card);
        foreach (var (field, value) in new[] { ("_randomObjectsOrbs", 1m), ("_randomObjectsYotdEggs", 1m) })
        {
            var box = Get<NumericUpDown>(_w, field);
            Reveal(box); Hover(box, 0.4);
            box.Value = value; Settle(3);
            ShotRaw(0.5, null, _pointer, false);
        }
        var randomize = Find<Button>(_w, "RandomObjectsRandomize");
        Reveal(randomize);
        Hover(randomize, 0.6);
        PressOnly(randomize);
        var choice = Invoke(_w, "ReadRandomObjectsChoice");
        var placing = (Task)Invoke(_w, "RandomizeObjectsAsync", choice)!;
        Auto(); Wide();
        Busy(placing, 600, "x12", _ => false, every: 6);
        Settle(10);
        Say("random objects: " + Status1());
        Say("placed: " + string.Join(", ", _w.LastRandomObjects.Select(q => $"{q.Value} {q.Key}")));
        view.RefreshFlyCameraForLoadedLevel(); Settle(8);
        Hold(2.0);
        LookDrag(view, 220, 0, 2.2);
        Hold(1.0);
        Beat("c6.bin");
        Tap(Find<Button>(_w, "SaveLevelButton"), 0.4);
        WaitIdle(); Settle(6);
        var scene = _w.FreshSceneForTesting!;
        File.WriteAllText(Path.Combine(_out, "c6-scene.json"), JsonSerializer.Serialize(scene));
        var design = scene.Design ?? [];
        var tops = design.Where(d => d.Kind == Spyro.Editor.Core.Generation.SuperchargeRules.TrackSpot).ToList();
        var tracks = tops.Select(t => (t, c: design.FirstOrDefault(c => c.Kind == Spyro.Editor.Core.Generation.SuperchargeRules.ChestSpot && c.Room == t.Room)))
            .Where(x => x.c != null).Select(x => new { top = new[] { x.t.At.X, x.t.At.Y, x.t.At.Z }, chest = new[] { x.c!.At.X, x.c.At.Y, x.c.At.Z }, room = x.t.Room }).ToList();
        var water = scene.Surfaces.Where(f => f.Kind is { } k && (k == Spyro.Editor.Core.Editing.AuthoredSurfaceKind.Water || k == Spyro.Editor.Core.Editing.AuthoredSurfaceKind.SwimWater))
            .Select(f => new[] { f.Vertices.Average(v => (double)v.X), f.Vertices.Average(v => (double)v.Y), f.Vertices.Average(v => (double)v.Z) }).ToList();
        File.WriteAllText(Path.Combine(_out, "c6-level.json"), JsonSerializer.Serialize(new { name = scene.Name, spawn = new[] { scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z }, heading = scene.Heading, tracks, water }));
        Say($"scene {scene.Name}: {tracks.Count} supercharge tracks, {water.Count} water faces");
        DumpObjects(view, Entry(view) ?? (scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z, scene.Heading), "c6-objects");
        Bin1("c6-random", scene.Name ?? "*", null, "c6.made");
        _chapter = null; _beat = null; Auto();
    }

    // ===============================================================================================================
    // Shared: menus, answers, tabs, the other games' levels.

    /// <summary>Opens a menu button's menu, points at an entry and clicks it (the entry's own action runs).</summary>
    private static void MenuGo(string button, string header, double hold = 0.6)
    {
        var b = Find<Button>(_w, button);
        var flyout = OpenMenu(b, 0.6) ?? throw new InvalidOperationException("no menu " + button);
        var item = MenuEntry(flyout, header) ?? throw new InvalidOperationException("no entry " + header);
        Hover(item, hold);
        Tap(item, 0.3, settle: 10);
        if (flyout.IsOpen) flyout.Hide();
        _menuPopup = null; _menuButton = null;
        Settle(6);
    }

    /// <summary>Waits (pictured now and then, marked sped up) until <paramref name="done"/>.</summary>
    private static void BusyUntil(Func<bool> done, int seconds, double every = 4)
    {
        _speedTag = "x" + Math.Round(every / 0.5).ToString(CultureInfo.InvariantCulture);
        try
        {
            var until = DateTime.UtcNow.AddSeconds(seconds); var last = DateTime.UtcNow;
            while (!done())
            {
                Pump(); Thread.Sleep(20);
                if (DateTime.UtcNow > until) { Say("busy-until: timed out"); break; }
                if ((DateTime.UtcNow - last).TotalSeconds > every) { last = DateTime.UtcNow; ShotRaw(0.5, null, _pointer, false); }
            }
        }
        finally { _speedTag = null; }
    }

    /// <summary>Points at a menu entry and closes the menu again (shown, not run).</summary>
    private static void MenuShow(string button, string header, double hold = 1.6)
    {
        var flyout = OpenMenu(Find<Button>(_w, button), 0.6) ?? throw new InvalidOperationException("no menu " + button);
        if (MenuEntry(flyout, header) is { } item) Hover(item, hold);
        CloseMenu(flyout);
        Settle(4);
    }

    /// <summary>The button of <paramref name="w"/> that says <paramref name="text"/> (or whose name is it).</summary>
    private static Button ButtonOf(Window w, string text) =>
        w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name == text || (b.Content as string) == text)
        ?? throw new InvalidOperationException($"no button {text} in {w.Name ?? w.Title}");

    private static string TextOf(Window w, int n = 8) => string.Join(" | ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).Take(n));

    /// <summary>Clicks a game's tab at the top of the window.</summary>
    private static void TabGame(EditorGame game)
    {
        string name = game switch { EditorGame.Spyro2 => "GameTabSpyro2", EditorGame.YearOfTheDragon => "GameTabYotd", _ => "GameTabSpyro1" };
        if (_w.CaptureEditorShellSessionSnapshotForTesting() is { } snap && GetEditorGame() == game) return;
        Tap(Find<Button>(_w, name), 0.6, settle: 12);
        ToGame(game); Settle(6);
    }

    private static EditorGame GetEditorGame() => Get<EditorGame>(_w, "_editorGame");

    /// <summary>Opens a Spyro 2 level by clicking its row in Your game.</summary>
    private static void OpenLevel2(string name)
    {
        TabGame(EditorGame.Spyro2);
        if (_w.Spyro2LevelForTesting?.Name == name) return;
        var nav = Find<Control>(_w, "Spyro2NavigatorRows");
        if (Row(nav, name) is { } row) { Reveal(row); Try("row " + name, () => Tap(row, 0.3, settle: 10)); }
        OpenSpyro2(name);
        Settle(10);
    }

    /// <summary>Opens a Year of the Dragon area by clicking its row in Your game.</summary>
    private static void OpenArea3(string name)
    {
        TabGame(EditorGame.YearOfTheDragon);
        if (_w.YotdAreaForTesting?.Name == name) return;
        var nav = Find<Control>(_w, "YotdNavigatorRows");
        if (Row(nav, name) is { } row) { Reveal(row); Try("row " + name, () => Tap(row, 0.3, settle: 10)); }
        OpenYotd(name);
        Settle(10);
    }

    // ===============================================================================================================
    // Chapter 8: the level tools: Start Blank, Fill In (Spyro the Dragon's Dark Hollow), Random Objects (Spyro 2's
    // window, in Glimmer), Restore Before Clear (Dark Hollow back), Left Out of the Game.

    private static void C8()
    {
        _chapter = "8";
        Wide();
        OpenLevel1("Dark Hollow", "darkhollow");
        var view = View1();
        Beat("c8.intro");
        Hold(1.2);
        LookDrag(view, 180, 0, 2.0);
        Hold(0.6);
        Beat("c8.blank");
        MenuGo("EditorFileMenu", ShellMenuWords.StartBlank, 1.0);
        var ask = WaitWindow(w => w.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "StartBlankConfirm"), 60);
        Say("start blank: " + TextOf(ask));
        Settle(6); Hold(2.2);
        Tap(ButtonOf(ask, "StartBlankConfirm"), 0.4, settle: 10);
        try { WaitFor(() => _w.FreshSceneForTesting != null && !Get<bool>(_w, "_loadingLevel") && !Get<bool>(_w, "_startBlankBusy"), 300); } catch (TimeoutException) { Say("start blank: timed out"); }
        WaitIdle(); Settle(20);
        Say("after start blank: " + Status1());
        view = View1();
        Hold(1.6);
        LookDrag(view, 160, 0, 1.8);
        Beat("c8.fill");
        MenuGo("EditorFileMenu", ShellMenuWords.FillIn, 1.0);
        var fill = WaitWindow(w => w.Name == "LevelFillDialog", 180);
        Settle(8);
        Say("fill: " + TextOf(fill, 12));
        Hover(Find<NumericUpDown>(fill, "LevelFillGemTotal"), 1.2);
        foreach (var cb in fill.GetLogicalDescendants().OfType<CheckBox>().Take(4)) Hover(cb, 0.5);
        int before = view.Mobys.Count(m => !m.IsRemoved);
        Tap(Find<Button>(fill, "LevelFillConfirm"), 0.4, settle: 10);
        BusyUntil(() => !Status1().StartsWith("Reading", StringComparison.Ordinal) && view.Mobys.Count(m => !m.IsRemoved) > before && !Get<bool>(_w, "_startBlankBusy"), 300);
        Say("after fill: " + Status1());
        WaitIdle(); Settle(10);
        view.RefreshFlyCameraForLoadedLevel(); Settle(8);
        Say($"objects {before} -> {view.Mobys.Count(m => !m.IsRemoved)}");
        Hold(1.6);
        LookDrag(view, 200, 0, 2.2);
        Tap(Find<Button>(_w, "SaveLevelButton"), 0.4); WaitIdle();
        Beat("c8.random");
        OpenLevel2("Glimmer");
        var view2 = Find<EditorViewport>(_w, "Spyro2Viewport");
        Hold(1.0);
        MenuGo("Spyro2CreateMenu", ShellMenuWords.RandomObjects, 1.0);
        var scatter = WaitWindow(w => w.Name == "Spyro2ScatterDialog", 120);
        Settle(8);
        Say("scatter: " + TextOf(scatter, 6));
        TypeInto(Find<TextBox>(scatter, "Spyro2ScatterSeed"), Env("SHOWCASE_S2_SCATTER", "1209"));
        foreach (var n in new[] { "Spyro2ScatterKeep", "Spyro2ScatterEnemies", "Spyro2ScatterFodder", "Spyro2ScatterDragons", "Spyro2ScatterEggs" })
            Hover(Find<ComboBox>(scatter, n), 0.45);
        string s2before = Status2();
        Tap(ButtonOf(scatter, "Randomize"), 0.4, settle: 10);
        try { WaitFor(() => Status2() != s2before && !Status2().StartsWith("Placing", StringComparison.Ordinal), 300); } catch (TimeoutException) { Say("scatter: timed out"); }
        WaitIdle(); Settle(20);
        Say("after random objects: " + Status2());
        Hold(1.6);
        LookDrag(view2, 220, 0, 2.4);
        Hold(0.8);
        Tap(Find<Button>(_w, "Spyro2SaveButton"), 0.4); Settle(10);
        Beat("c8.restore");
        TabGame(EditorGame.Spyro1);
        OpenLevel1("Dark Hollow", "darkhollow");
        view = View1();
        MenuGo("EditorFileMenu", ShellMenuWords.RestoreBeforeClear, 1.0);
        var back = WaitWindow(w => w.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "StartBlankConfirm"), 60);
        Say("restore: " + TextOf(back));
        Settle(6); Hold(1.8);
        Tap(ButtonOf(back, "StartBlankConfirm"), 0.4, settle: 10);
        try { WaitFor(() => !Get<bool>(_w, "_startBlankBusy") && !Get<bool>(_w, "_loadingLevel"), 300); } catch (TimeoutException) { Say("restore: timed out"); }
        WaitIdle(); Settle(20);
        Say("after restore: " + Status1());
        view = View1();
        Hold(2.0);
        Beat("c8.leftout");
        MenuGo("EditorFileMenu", ShellMenuWords.LeftOut, 1.0);
        var left = WaitWindow(w => w.Name == "LeftOutWindow", 60);
        Settle(8);
        Say("left out: " + TextOf(left, 10));
        Hold(2.0);
        if (left.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LeftOutPutBack") is { } putBack) Hover(putBack, 1.2);
        Tap(Find<Button>(left, "LeftOutClose"), 0.6, settle: 8);
        Hold(0.8);
        _chapter = null; _beat = null; Auto();
    }

    // ===============================================================================================================
    // Chapter 9: New Level from Spyro 2 (Glimmer in Toasty's place), the other Create entries for levels and worlds,
    // the Links tab's doorways, Spyro 2's New World. Create BIN (not narrated) for the play part.

    private static void OrbitScene(EditorViewport view, double seconds)
    {
        var scene0 = _w.FreshSceneForTesting;
        if (scene0 == null) { Hold(seconds); return; }
        var vs = scene0.Surfaces.SelectMany(f => f.Vertices).ToList();
        var xs = vs.Select(v => (double)v.X).Order().ToList(); var ys = vs.Select(v => (double)v.Y).Order().ToList(); var zs = vs.Select(v => (double)v.Z).Order().ToList();
        _orbitBox = (xs[xs.Count / 2], ys[ys.Count / 2], zs[zs.Count / 2], Math.Max(xs[(int)(xs.Count * 0.95)] - xs[(int)(xs.Count * 0.05)], ys[(int)(ys.Count * 0.95)] - ys[(int)(ys.Count * 0.05)]));
        Wide();
        Orbit(view, null!, seconds);
        _orbitBox = null;
        view.RefreshFlyCameraForLoadedLevel(); Settle(10);
    }

    private static void C9()
    {
        _chapter = "9";
        Wide();
        OpenLevel1("Toasty", "toasty");
        var view = View1();
        Beat("c9.intro");
        Hold(1.0);
        MenuGo("EditorCreateMenu", ShellMenuWords.FromSpyro2, 1.0);
        var dlg = WaitWindow(w => w.Name == "Spyro2LevelDialog", 120);
        Settle(8);
        Beat("c9.pick");
        var pick = Find<ComboBox>(dlg, "Spyro2LevelChoice");
        Choose(pick, IndexOf(pick, Env("SHOWCASE_C9_LEVEL", "Glimmer")), 1.0);
        Say("c9 note: " + Find<TextBlock>(dlg, "Spyro2LevelNote").Text);
        Hover(Find<CheckBox>(dlg, "Spyro2DrainWater"), 1.4);
        Hover(Find<CheckBox>(dlg, "Spyro2FillIn"), 0.8);
        Tap(Find<Button>(dlg, "Spyro2LevelConfirm"), 0.4, settle: 10);
        Beat("c9.making");
        string want = Env("SHOWCASE_C9_LEVEL", "Glimmer");
        var ready = new TaskCompletionSource();
        Busy(ready.Task, 540, "x12", w =>
        {
            if (w.Name != "OtherGameLevelReadyDialog") return false;
            Settle(8);
            Beat("c9.made");
            Say("ready: " + TextOf(w, 4));
            Hold(4.0);
            Tap(Find<Button>(w, "OtherGameLevelReadyOk"), 0.4);
            ready.TrySetResult();
            return true;
        }, every: 6);
        try { WaitFor(() => _w.FreshSceneForTesting?.Name?.Contains(want, StringComparison.OrdinalIgnoreCase) == true && !Get<bool>(_w, "_loadingLevel"), 300); } catch (TimeoutException) { Say("import: scene not seen"); }
        WaitIdle(); Settle(20);
        Say("after import: " + Status1());
        view = View1();
        OrbitScene(view, 7.0);
        Hold(0.6);
        Tap(Find<Button>(_w, "SaveLevelButton"), 0.4); WaitIdle();
        var scene = _w.FreshSceneForTesting;
        if (scene != null)
        {
            File.WriteAllText(Path.Combine(_out, "c9-scene.json"), JsonSerializer.Serialize(scene));
            DumpObjects(view, Entry(view) ?? (scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z, scene.Heading), "c9-objects");
        }
        Beat("c9.yotd");
        MenuShow("EditorCreateMenu", ShellMenuWords.FromYotd, 2.6);
        Beat("c9.world");
        MenuGo("EditorCreateMenu", ShellMenuWords.NewWorld, 1.0);
        var nw = WaitWindow(w => w.Name is "NewWorldDialog" or "NewWorldReplaceDialog", 60);
        Settle(8);
        if (nw.Name == "NewWorldDialog")
        {
            TypeInto(Find<TextBox>(nw, "NewWorldName"), Env("SHOWCASE_C9_WORLD", "Crystal Peaks"));
            foreach (var n in new[] { "NewWorldEntry", "NewWorldLevels" })
                if (nw.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == n) is { } c) Hover(c, 1.0);
            Hover(Find<Button>(nw, "NewWorldMake"), 0.8);
            Tap(Find<Button>(nw, "NewWorldCancel"), 0.4, settle: 8);
        }
        else nw.Close();
        Settle(6);
        Beat("c9.home");
        MenuShow("EditorCreateMenu", ShellMenuWords.RandomHomeworld, 2.6);
        Beat("c9.links");
        OpenLevel1("Artisans", "artisans");
        view = View1();
        Tap(Get<TabItem>(_w, "_modernLinksWorkspaceTab"), 0.6);
        ZoomPanel();
        WaitIdle(); Settle(20); Hold(1.0);
        var linksButton = Find<Button>(_w, "LinksOpenLevelLinks");
        Reveal(linksButton);
        Hover(linksButton, 0.8);
        Tap(linksButton, 0.3, settle: 10);
        var links = WaitWindow(w => w.Name == "LevelLinksDialog", 120);
        Settle(10);
        Auto();
        Say("level links: " + TextOf(links, 10));
        Hold(2.4);
        if (links.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "LevelLinksDoorway") is { } row1) Hover(row1, 1.4);
        Tap(ButtonOf(links, "LevelLinksClose"), 0.4, settle: 8);
        ZoomPanel();
        var dest = Find<ComboBox>(_w, "PortalDestination");
        Reveal(dest);
        Hover(dest, 1.6);
        Auto();
        Settle(6);
        Beat("c9.s2world");
        TabGame(EditorGame.Spyro2);
        Hold(0.6);
        MenuShow("Spyro2CreateMenu", ShellMenuWords.NewWorld, 2.8);
        TabGame(EditorGame.Spyro1);
        Beat("c9.bin");
        OpenLevel1("Toasty", "toasty");
        Bin1("c9-glimmer", want.ToUpperInvariant(), null, "c9.binmade");
        _chapter = null; _beat = null; Auto();
    }

    // ===============================================================================================================
    // Chapter 10: collectibles from every game (Spyro 2's Glimmer: a Spyro the Dragon dragon and a Year of the Dragon egg;
    // Year of the Dragon's Objectives list) and the end goal (Spyro the Dragon's Game tab).
    // Chapter 11: supercharge (the random level's track), Spyro 2's fly-in (Look tab), a power-up gate and the shrines.

    /// <summary>Clicks the tab header <paramref name="index"/> of a tab control.</summary>
    private static void TabAt(string tabsName, int index, double after = 0.6)
    {
        var tabs = Find<TabControl>(_w, tabsName);
        if (tabs.SelectedIndex == index) return;
        if (tabs.ContainerFromIndex(index) is Control header) Tap(header, after, settle: 8);
        if (tabs.SelectedIndex != index) { Say("tab by click failed: " + tabsName); tabs.SelectedIndex = index; Settle(6); }
    }

    private static Control? ListRow(ListBox list, int i)
    {
        if (list.ContainerFromIndex(i) is not Control row) { list.ScrollIntoView(i); Settle(4); }
        return list.ContainerFromIndex(i) as Control;
    }

    private static string ListText(ListBox list) => string.Join(" | ", Enumerable.Range(0, list.ItemCount).Select(i => NameOf(list.Items[i])));

    /// <summary>Spyro 2's Add Object window, opened by its button, the source list set to the entry with <paramref name="word"/>.</summary>
    private static (Window Dialog, ListBox List, Task Shown) Spyro2AddFrom(string word)
    {
        TabAt("Spyro2WorkspaceTabs", 1);
        var add = Find<Button>(_w, "Spyro2AddObject");
        Reveal(add);
        Hover(add, 0.5);
        PressOnly(add);
        var shown = _w.ShowSpyro2AddObjectAsync();
        var dialog = WaitWindow(w => w.Name == "Spyro2AddObjectDialog", 120);
        Settle(8);
        var source = Find<ComboBox>(dialog, "Spyro2AddObjectLevel");
        var list = Find<ListBox>(dialog, "Spyro2AddObjectList");
        Choose(source, IndexOf(source, word), 0.6);
        try { WaitFor(() => list.ItemCount > 0, 300); } catch (TimeoutException) { Say("add object: list empty"); }
        WaitFor(() => _w.Spyro2IconsPendingForTesting == 0, 120);
        Settle(10);
        Say("list: " + ListText(list) + " / note: " + Find<TextBlock>(dialog, "Spyro2AddObjectNote").Text);
        return (dialog, list, shown);
    }

    private static bool Spyro2AddRow(Window dialog, ListBox list, Task shown, Func<string, bool> pick, double hold = 1.2)
    {
        int at = Enumerable.Range(0, list.ItemCount).FirstOrDefault(i => pick(NameOf(list.Items[i])) && !NameOf(list.Items[i]).Contains("can't", StringComparison.Ordinal), -1);
        if (at < 0) { Say("no row to add"); Tap(ButtonOf(dialog, "Cancel"), 0.4); WaitTask(shown, 60); return false; }
        if (ListRow(list, at) is { } row) Tap(row, hold, settle: 8); else list.SelectedIndex = at;
        Say("note: " + Find<TextBlock>(dialog, "Spyro2AddObjectNote").Text);
        var add = Find<Button>(dialog, "Spyro2AddObjectConfirm");
        Hover(add, 0.4);
        Tap(add, 0.3, settle: 8);
        return true;
    }

    private static void C10()
    {
        _chapter = "10";
        Wide();
        MainWindow.Spyro2NoticeAnswerForTesting = (h, t, b) => { Say("  notice " + h + ": " + t); return 0; };
        try
        {
            OpenLevel2("Glimmer");
            var view2 = Find<EditorViewport>(_w, "Spyro2Viewport");
            Beat("c10.intro");
            Hold(1.0);
            LookDrag(view2, 200, 0, 2.6);
            Hold(1.0);
            Beat("c10.s2");
            // The start selected: the dragon goes beside it (then the egg beside the dragon).
            foreach (var (word, kind) in new[] { ("Spyro the Dragon dragon", Spyro2ObjectiveKind.Dragon), ("Year of the Dragon egg", Spyro2ObjectiveKind.YotdEgg) })
            {
                var (dialog, list, shown) = Spyro2AddFrom("Collectibles › Objectives");
                string before = Status2();
                bool dragon = kind == Spyro2ObjectiveKind.Dragon;
                if (!Spyro2AddRow(dialog, list, shown, n => dragon ? n.Contains("ragon", StringComparison.Ordinal) && !n.Contains("Year", StringComparison.Ordinal) : n.Contains("egg", StringComparison.OrdinalIgnoreCase))) continue;
                WaitTask(shown, 300);
                try { WaitFor(() => Status2() != before, 300); } catch (TimeoutException) { Say("objective: no status change"); }
                Settle(12);
                Say("added: " + Status2());
                Hold(1.6);
            }
            Beat("c10.guide");
            Wide();
            Hold(1.0);
            LookDrag(view2, -160, 0, 2.0);
            Hold(1.2);
            Tap(Find<Button>(_w, "Spyro2SaveButton"), 0.4); Settle(10);
            Beat("c10.y3");
            OpenArea3(Env("SHOWCASE_C10_Y3", "Sunny Villa"));
            TabAt("YotdWorkspaceTabs", 1);
            var yadd = Find<Button>(_w, "YotdAddObjectButton");
            Reveal(yadd); Hover(yadd, 0.5);
            PressOnly(yadd);
            var yshown = _w.ShowYotdAddObjectAsync();
            var ydlg = WaitWindow(w => w.Name == "YotdAddObjectDialog", 120);
            Settle(8);
            var area = Find<ComboBox>(ydlg, "YotdAddObjectArea");
            var ylist = Find<ListBox>(ydlg, "YotdAddObjectList");
            Choose(area, IndexOf(area, "Collectibles"), 0.6);
            try { WaitFor(() => ylist.ItemCount > 0, 300); } catch (TimeoutException) { Say("y3 objectives: empty"); }
            Settle(10);
            Say("y3 objectives: " + ListText(ylist));
            for (int i = 0; i < Math.Min(3, ylist.ItemCount); i++) if (ListRow(ylist, i) is { } r) Tap(r, 1.0, settle: 6);
            Hold(0.8);
            Tap(ButtonOf(ydlg, "Cancel"), 0.4, settle: 8);
            WaitTask(yshown, 60);
            Beat("c10.goal");
            TabGame(EditorGame.Spyro1);
            View1();
            Tap(Get<TabItem>(_w, "_modernGameWorkspaceTab"), 0.6);
            ZoomPanel();
            var section = Find<Control>(_w, "EndGoalSection");
            OpenSection(Find<Control>(_w, "EndGoalPanel"));
            Reveal(section);
            Hold(0.8);
            foreach (var n in new[] { "EndGoalEverything", "EndGoalTotal", "EndGoalPercent" })
                if (_w.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == n) is { } c) { Reveal(c); Hover(c, 1.3, 0.2, 0.5); }
            if (_w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(c => c.Name == "EndGoalSummary") is { } sum) Say("end goal: " + sum.Text);
            Hold(1.0);
            Auto();
        }
        finally { MainWindow.Spyro2NoticeAnswerForTesting = null; }
        _chapter = null; _beat = null; Auto();
    }

    private static void C11()
    {
        _chapter = "11";
        Wide();
        MainWindow.Spyro2NoticeAnswerForTesting = (h, t, b) => { Say("  notice " + h + ": " + t); return 0; };
        try
        {
            // The random level's track (Spyro the Dragon tab): the metal chest at its foot.
            OpenLevel1(Env("SHOWCASE_C11_S1", "MYSTIC PEAKS"), "stonehill");
            var view = View1();
            Beat("c11.intro");
            Hold(1.0);
            var chest = view.Mobys.FirstOrDefault(m => !m.IsRemoved && m.Label.Contains("metal", StringComparison.OrdinalIgnoreCase));
            Say("metal chest: " + (chest?.Label ?? "none"));
            if (chest != null) { view.FocusMobys([chest]); Settle(10); ClickObject(view, chest, 1.0); }
            Hold(1.4);
            Beat("c11.charge");
            LookDrag(view, 160, 0, 2.4);
            Hold(1.0);
            Beat("c11.flyin");
            OpenLevel2("Glimmer");
            TabAt("Spyro2WorkspaceTabs", 2);
            ZoomPanel();
            var fly = Find<CheckBox>(_w, "Spyro2FlyIn");
            var flyEx = fly.GetLogicalAncestors().OfType<Expander>().FirstOrDefault();
            if (flyEx != null && !flyEx.IsExpanded) { Reveal(flyEx); OpenSection(fly); }
            Reveal(fly);
            Hover(fly, 1.0, 0.1, 0.5);
            Say("fly-in note: " + Find<TextBlock>(_w, "Spyro2FlyInNote").Text + " / enabled " + fly.IsEnabled);
            if (fly.IsChecked != true) Tap(fly, 1.2, 0.05, 0.5);
            if (fly.IsChecked != true) { Say("fly-in click missed"); fly.IsChecked = true; Settle(6); }
            Say("after fly-in: " + Status2());
            Hold(1.4);
            Auto();
            Beat("c11.power");
            var (dialog, list, shown) = Spyro2AddFrom("Power-ups and power shrines");
            for (int i = 0; i < Math.Min(6, list.ItemCount); i++) if (ListRow(list, i) is { } r) Hover(r, 0.35);
            string word = Env("SHOWCASE_C11_POWER", "flame");
            string before = Status2();
            if (Spyro2AddRow(dialog, list, shown, n => n.Contains(word, StringComparison.OrdinalIgnoreCase) && !n.Contains("shrine", StringComparison.OrdinalIgnoreCase) && !n.Contains("chest", StringComparison.OrdinalIgnoreCase)))
            {
                var settings = WaitWindow(w => w.Name == "PowerSettingsDialog", 120);
                Settle(8);
                Say("power settings: " + TextOf(settings, 8));
                if (settings.GetLogicalDescendants().OfType<NumericUpDown>().FirstOrDefault(n => n.Name == "PowerSeconds") is { } secs) Hover(secs, 0.9);
                var enemies = Find<NumericUpDown>(settings, "PowerEnemies");
                Hover(enemies, 0.8);
                var box = enemies.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
                string want = Env("SHOWCASE_C11_ENEMIES", "0");
                if (box != null) TypeInto(box, want); else { enemies.Value = decimal.Parse(want, CultureInfo.InvariantCulture); Settle(4); }
                Settle(4);
                Say("enemies: " + enemies.Value);
                Hover(Find<Button>(settings, "PowerSettingsAdd"), 0.5);
                Tap(Find<Button>(settings, "PowerSettingsAdd"), 0.3, settle: 8);
                WaitTask(shown, 300);
                try { WaitFor(() => Status2() != before, 300); } catch (TimeoutException) { Say("power: no status change"); }
                Settle(12);
                Say("power added: " + Status2());
                Wide();
                Hold(2.0);
            }
            Beat("c11.shrine");
            var (d2, l2, s2) = Spyro2AddFrom("Power-ups and power shrines");
            int shrine = Enumerable.Range(0, l2.ItemCount).FirstOrDefault(i => NameOf(l2.Items[i]).Contains("shrine", StringComparison.OrdinalIgnoreCase), -1);
            if (shrine >= 0 && ListRow(l2, shrine) is { } srow) { Tap(srow, 2.2, settle: 8); Say("shrine note: " + Find<TextBlock>(d2, "Spyro2AddObjectNote").Text); }
            Hold(1.0);
            Tap(ButtonOf(d2, "Cancel"), 0.4, settle: 8);
            WaitTask(s2, 60);
            Tap(Find<Button>(_w, "Spyro2SaveButton"), 0.4); Settle(10);
            Hold(0.8);
        }
        finally { MainWindow.Spyro2NoticeAnswerForTesting = null; }
        _chapter = null; _beat = null; Auto();
    }

    /// <summary>Spyro 2's Create BIN for the play parts (not in the video): the check, then the game, kept as s2-&lt;tag&gt;.</summary>
    private static void S2Bin101(string tag)
    {
        TabGame(EditorGame.Spyro2);
        if (_w.Spyro2LevelForTesting == null) OpenLevel2("Summer Forest");
        MainWindow.Spyro2NoticeAnswerForTesting = (h, t, b) => { Say("  notice " + h + ": " + t); return 0; };
        MainWindow.Spyro2ProblemsForTesting = p => Say("  Spyro 2 Create BIN stopped: " + string.Join(" | ", p));
        MainWindow.GroundingAnswerForTesting = (text, _) => { Say("  grounding: " + text); return 0; };
        try
        {
            var c = _w.CheckSpyro2Async(false); WaitTask(c, 900); Settle(4);
            Say("check: " + Find<Button>(_w, "Spyro2CheckBadge").Content);
            var made = (Task)Invoke(_w, "CreateSpyro2BinAsync")!;
            WaitTask(made, 590);
            Settle(6);
            Say("status: " + Status2());
            if (_w.Spyro2LastCueForTesting is { } cue && File.Exists(cue)) { Keep(cue, "s2-" + tag); Say("kept s2-" + tag); }
            else Say("no game made");
        }
        finally { MainWindow.Spyro2NoticeAnswerForTesting = null; MainWindow.Spyro2ProblemsForTesting = null; MainWindow.GroundingAnswerForTesting = null; }
    }

    // ===============================================================================================================
    // Chapter 12: a whole Random Game on each tab (each step held under 10 minutes): c12s2 (Spyro 2, everything new),
    // c12y3 (Year of the Dragon, everything new), c12s1 (Spyro the Dragon, three places); y3bin for the play parts.

    private static T? Named<T>(Window w, string name) where T : Control => w.GetLogicalDescendants().OfType<T>().FirstOrDefault(c => c.Name == name);

    private static void TickIf(Window w, string name, double after = 0.7)
    {
        if (Named<CheckBox>(w, name) is not { } box || !box.IsEnabled) { Say("no " + name); return; }
        Reveal(box);
        TickOn(box, after);
    }

    private static void TypeIf(Window w, string name, string text)
    {
        if (Named<TextBox>(w, name) is not { } box || !box.IsEnabled) { Say("no " + name); return; }
        Reveal(box);
        TypeInto(box, text);
    }

    private static void FlyOver(EditorViewport view, double seconds)
    {
        Wide();
        view.RefreshFlyCameraForLoadedLevel(); Settle(10);
        Hold(0.8);
        LookDrag(view, 260, 0, seconds * 0.6);
        Hold(seconds * 0.3);
    }

    private static void C12S2()
    {
        _chapter = "12";
        Wide();
        MainWindow.Spyro2NoticeAnswerForTesting = null;
        OpenLevel2("Summer Forest");
        Beat("c12.intro");
        Hold(1.0);
        MenuGo("Spyro2CreateMenu", ShellMenuWords.RandomGame, 1.0);
        var dialog = WaitWindow(w => w.Name == "Spyro2RandomGameDialog", 120);
        Settle(10);
        Auto();
        Hold(2.0);
        Beat("c12.s2opts");
        foreach (var n in new[] { "Spyro2RandomGameEverything", "Spyro2RandomGameHomeworlds", "Spyro2RandomGameExtraHomeworld", "Spyro2RandomGamePowers", "Spyro2RandomGameFlyIn" })
            TickIf(dialog, n, 0.8);
        TypeIf(dialog, "Spyro2RandomGameDragons", Env("SHOWCASE_S2_DRAGONS", "4"));
        TypeIf(dialog, "Spyro2RandomGameEggs", Env("SHOWCASE_S2_EGGS", "4"));
        Beat("c12.s2make");
        TypeIf(dialog, "Spyro2RandomGameSeed", Env("SHOWCASE_S2_SEED", "4242"));
        var make = Find<Button>(dialog, "Spyro2RandomGameMake");
        Reveal(make); Hover(make, 0.8);
        Tap(make, 0.3, settle: 6);
        var done = new TaskCompletionSource();
        Busy(done.Task, 520, "x24", w =>
        {
            if (w.Name != "Spyro2Notice") return false;
            Settle(8);
            Beat("c12.s2check");
            Say("notice: " + TextOf(w, 12));
            Hold(6.0);
            Tap(Find<Button>(w, "Spyro2NoticeButton0"), 0.4);
            done.TrySetResult();
            return true;
        }, every: 12);
        Settle(10);
        Say("status: " + Status2());
        Beat("c12.s2fly");
        OpenSpyro2("Summer Forest");
        FlyOver(Find<EditorViewport>(_w, "Spyro2Viewport"), 6.0);
        _chapter = null; _beat = null; Auto();
    }

    private static void C12Y3()
    {
        _chapter = "12";
        Wide();
        MainWindow.YotdNoticeAnswerForTesting = null;
        OpenArea3("Sunny Villa");
        Beat("c12.y3opts");
        Hold(0.6);
        MenuGo("YotdCreateMenu", ShellMenuWords.RandomGame, 1.0);
        var dialog = WaitWindow(w => w.Name == "YotdRandomGameDialog", 120);
        Settle(10);
        Auto();
        Hold(1.2);
        if (Named<ComboBox>(dialog, "YotdRandomGameGrounds") is { } grounds) { Reveal(grounds); Choose(grounds, 0, 0.8); }
        foreach (var n in new[] { "YotdRandomGameHomeworlds", "YotdRandomGameFlyIn", "YotdRandomGamePowers" })
            TickIf(dialog, n, 0.7);
        TypeIf(dialog, "YotdRandomGameSeed", Env("SHOWCASE_Y3_SEED", "2611"));
        var make = Find<Button>(dialog, "YotdRandomGameMake");
        Reveal(make); Hover(make, 0.6);
        Tap(make, 0.3, settle: 6);
        var done = new TaskCompletionSource();
        Busy(done.Task, 520, "x12", w =>
        {
            if (w.Name is not ("YotdRandomGameMadeDialog" or "YotdNotice")) return false;
            Settle(8);
            Beat("c12.y3check");
            Say("made: " + TextOf(w, 14));
            Hold(6.0);
            var ok = w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name is "YotdRandomGameMadeOk" or "YotdNoticeButton0") ?? w.GetLogicalDescendants().OfType<Button>().Last();
            Tap(ok, 0.4);
            done.TrySetResult();
            return true;
        }, every: 6);
        WaitFor(() => !_w.YotdBuildingForTesting, 300);
        Settle(10);
        Say("status: " + Status3());
        OpenYotd(Env("SHOWCASE_Y3_SHOW", "Sunrise Spring Home"));
        FlyOver(Find<EditorViewport>(_w, "YotdViewport"), 5.0);
        _chapter = null; _beat = null; Auto();
    }

    private static void C12S1()
    {
        _chapter = "12";
        Wide();
        TabGame(EditorGame.Spyro1);
        OpenLevel1("Artisans", "artisans");
        View1();
        Beat("c12.s1opts");
        Hold(0.6);
        MenuGo("EditorCreateMenu", ShellMenuWords.RandomGame, 1.0);
        var dialog = WaitWindow(w => w.Name == "RandomGameDialog", 120);
        Settle(10);
        Auto();
        Hold(1.0);
        var keep = Env("SHOWCASE_S1G_LEVELS", "21,22,12").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
        var boxes = dialog.GetLogicalDescendants().OfType<CheckBox>().Where(b => b.Name?.StartsWith("RandomGameLevel", StringComparison.Ordinal) == true && b.Name.Length > "RandomGameLevel".Length && char.IsDigit(b.Name["RandomGameLevel".Length])).ToList();
        _speedTag = "x3";
        try
        {
            foreach (var box in boxes)
            {
                int id = int.Parse(box.Name!["RandomGameLevel".Length..]);
                bool want = keep.Contains(id);
                if (!box.IsEnabled || (box.IsChecked == true) == want) continue;
                Reveal(box);
                Tap(box, 0.12, 0.08, 0.5, settle: 3);
                if ((box.IsChecked == true) != want) { box.IsChecked = want; Settle(2); }
            }
        }
        finally { _speedTag = null; }
        Say("picked: " + string.Join(", ", boxes.Where(b => b.IsChecked == true).Select(b => NameOf(b.Content))));
        if (boxes.FirstOrDefault(b => b.IsChecked == true) is { } first) { Reveal(first); Hover(first, 1.2, 0.1, 0.5); }
        TypeIf(dialog, "RandomGameSeed", Env("SHOWCASE_S1G_SEED", "1129"));
        var make = Find<Button>(dialog, "RandomGameMake");
        Reveal(make); Hover(make, 0.6);
        Tap(make, 0.3, settle: 6);
        var done = new TaskCompletionSource();
        Busy(done.Task, 500, "x24", w =>
        {
            if (w.Name != "RandomGameMadeDialog") return false;
            Settle(8);
            Beat("c12.s1check");
            Say("made: " + TextOf(w, 14));
            Hold(6.0);
            Tap(Find<Button>(w, "RandomGameMadeOk"), 0.4);
            done.TrySetResult();
            return true;
        }, every: 12);
        Settle(10);
        Say("status: " + Status1());
        _chapter = null; _beat = null; Auto();
    }

    private static void Y3Bin101(string tag)
    {
        TabGame(EditorGame.YearOfTheDragon);
        if (_w.YotdAreaForTesting == null) OpenArea3("Sunny Villa");
        MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { Say("  notice " + h + ": " + t); return 0; };
        MainWindow.GroundingAnswerForTesting = (text, _) => { Say("  grounding: " + text); return 0; };
        try
        {
            var c = _w.CheckYotdAsync(false); WaitTask(c, 900); Settle(4);
            var made = _w.CreateYotdBinAsync();
            WaitTask(made, 590);
            WaitFor(() => !_w.YotdBuildingForTesting, 300);
            Settle(6);
            Say("status: " + Status3());
            if (_w.YotdLastCueForTesting is { } cue && File.Exists(cue)) { Keep(cue, "y3-" + tag); Say("kept y3-" + tag); }
            else Say("no game made");
        }
        finally { MainWindow.YotdNoticeAnswerForTesting = null; MainWindow.GroundingAnswerForTesting = null; }
    }

    // ===============================================================================================================
    // Chapter 13: the export check, a gem lifted off the floor, Create BIN's start, the grounding notice and Fix It, the
    // memory setting, Show Game File. Chapter 14: the ☰ menu's project entries, Clear Entire Project (cancelled), Help.
    // Chapter 15: the end.

    /// <summary>Lab only (not filmed): the hover game made for the 2 MB lab emulator (Game › Memory › PlayStation, 2 MB),
    /// New Game in Artisans, so its play (hover, rainbow gem) runs on the 2 MB copy.</summary>
    private static void HoverBin()
    {
        _chapter = "x";
        Wide();
        TabGame(EditorGame.Spyro1);
        OpenLevel1("Artisans", "artisans");
        Tap(Get<TabItem>(_w, "_modernGameWorkspaceTab"), 0.6);
        var mem = Find<Control>(_w, "MemoryModePanel");
        OpenSection(mem);
        Reveal(mem);
        var ps = Find<RadioButton>(_w, "MemoryModePlayStation");
        Reveal(ps); Tap(ps, 0.4); Settle(10);
        if (_w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(c => c.Name == "MemoryModeSummary") is { } msum) Say("memory: " + msum.Text);
        Bin1("hover-artisans", "Artisans", null, "hb.made");
        _chapter = null; _beat = null; Auto();
    }

    /// <summary>Chapter 2's last part: the Spyro 2 tab's Selected box (what it gives, Add a Copy, Remove), hovered only.</summary>
    private static void Tabs23()
    {
        _chapter = "2";
        Wide();
        OpenLevel2("Glimmer");
        var view2 = Find<EditorViewport>(_w, "Spyro2Viewport");
        Beat("c2.tabs");
        Hold(0.8);
        var marks = Get<List<Spyro.Editor.Core.Scene.Moby>>(_w, "_spyro2Markers");
        var start = marks.FirstOrDefault(m => m.Index == -100);
        var near = start?.Position ?? new Spyro.Editor.Core.Primitives.Vector3f(0, 0, 0);
        var pick = marks.Where(m => m.Index >= 0 && (m.Label.Contains("ase", StringComparison.Ordinal) || m.Label.Contains("asket", StringComparison.Ordinal) || m.Label.Contains("ot", StringComparison.Ordinal)))
                        .OrderBy(m => Math.Abs(m.Position.X - near.X) + Math.Abs(m.Position.Y - near.Y)).FirstOrDefault()
                   ?? marks.Where(m => m.Index >= 0).OrderBy(m => Math.Abs(m.Position.X - near.X) + Math.Abs(m.Position.Y - near.Y)).FirstOrDefault();
        if (pick != null)
        {
            Say($"s2 pick: {pick.Label} #{pick.Index} at {pick.Position}");
            view2.FocusMobys([pick]); Settle(12);
            ClickObject(view2, pick, 0.8);
            Settle(8);
            ZoomPanel();
            foreach (var n in new[] { "Spyro2GemValue", "Spyro2AddCopy", "Spyro2Remove" })
                if (_w.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == n && c.IsVisible) is { } c) { Reveal(c); Hover(c, 1.3, 0.5, 0.5); }
                else Say("not shown: " + n);
            Hold(1.0);
            Wide();
            Hold(1.0);
        }
        else Say("no Spyro 2 object to pick");
        _chapter = null; _beat = null; Auto();
    }

    /// <summary>Chapter 2's Year of the Dragon part: Sunny Villa, a gem near the start made worth 25, dragged ahead of the
    /// start and copied into a little trail (Add a Copy, each copy dragged on), Look › Music: Spyro the Dragon's Stone Hill,
    /// Create BIN (kept as y3-hands). The trail is printed for the player (editor units).</summary>
    private static void Y3Hands()
    {
        _chapter = "2";
        Wide();
        OpenArea3("Sunny Villa");
        var view3 = Find<EditorViewport>(_w, "YotdViewport");
        Beat("c2.y3");
        Hold(1.0);
        var rows = Get<List<YotdObjectRow>>(_w, "_yotdRows");
        var marks = Get<List<Spyro.Editor.Core.Scene.Moby>>(_w, "_yotdMarkers");
        var startRow = rows.First(r => r.Index == -100);
        var s0 = startRow.Position;
        var polys = view3.Geometry!.Polygons;
        float Floor(double x, double y) => Spyro.Editor.Core.Scene.TerrainSnapper.TryFindZAt(polys, (float)x, (float)y, s0.Z + 40, out float z) ? z : float.NaN;
        float f0 = Floor(s0.X, s0.Y);
        double h = startRow.Heading / 256.0 * 2 * Math.PI;
        var others = rows.Where(r => r.Index != -100 && !r.Removed).Select(r => r.Position).ToList();
        (double X, double Y)[]? trail = null;
        foreach (int k in new[] { 0, 1, -1, 2, -2, 3, -3, 4 })
        {
            double a = h + k * Math.PI / 4;
            var pts = new[] { 150.0, 250, 350, 450 }.Select(d => (X: s0.X + d * Math.Cos(a), Y: s0.Y + d * Math.Sin(a))).ToArray();
            bool ok = pts.All(p => Math.Abs(Floor(p.X, p.Y) - f0) < 30) && Enumerable.Range(0, 60).All(j => Math.Abs(Floor(s0.X + j * 8 * Math.Cos(a), s0.Y + j * 8 * Math.Sin(a)) - f0) < 40)
                      && pts.All(p => others.All(o => Math.Abs(o.X - p.X) + Math.Abs(o.Y - p.Y) > 110));
            Say($"trail dir {k}: {(ok ? "ok" : "no")}");
            if (ok) { trail = pts; break; }
        }
        if (trail == null) { Say("no clear trail ahead of the start"); _chapter = null; _beat = null; Auto(); return; }
        Say("TRAIL " + string.Join(" ", trail.Select(p => $"{p.X:0},{p.Y:0}")) + $" start {s0.X:0},{s0.Y:0},{s0.Z:0} heading {startRow.Heading}");
        var gemRow = rows.Where(r => r.Kind == "gem" && !r.Removed && r.AddedId == null && r.ForeignId == null)
                         .OrderBy(r => Math.Abs(r.Position.X - s0.X) + Math.Abs(r.Position.Y - s0.Y)).First();
        var gem = marks.First(m => m.Index == gemRow.Index);
        Say($"gem {gemRow.Name} #{gemRow.Index} worth {gemRow.Gems} at {gemRow.Position}");
        var startMark = marks.First(m => m.Index == -100);
        view3.FocusMobys([startMark, gem]); Settle(14);
        Hold(0.6);
        ClickObject(view3, gem, 0.8);
        if (view3.SelectedMoby != gem) { view3.SelectMoby(gem, false); Settle(8); }
        ZoomPanel();
        var worth = _w.GetLogicalDescendants().OfType<ComboBox>().FirstOrDefault(c => c.Name == "YotdGemValue" && c.IsVisible);
        if (worth != null) { Reveal(worth); Hover(worth, 1.6); }
        else Say("no YotdGemValue");
        Hold(0.6);
        Auto();
        void DragTo(Spyro.Editor.Core.Scene.Moby m, double x, double y)
        {
            Settle(4);
            var from = Marker(view3, m) ?? Project(view3, m.Position.X, m.Position.Y, m.Position.Z);
            var to = Project(view3, x, y, m.Position.Z);
            LeftDrag(from, to, 1.3);
            var cur = view3.SelectedMoby ?? m;
            if (Math.Abs(x - cur.Position.X) + Math.Abs(y - cur.Position.Y) > 40)
            {
                Say($"drag of {cur.Label} landed at {cur.Position}: moved to ({x:0}, {y:0})");
                _w.MoveYotdObject(cur, (float)(x - cur.Position.X), (float)(y - cur.Position.Y), 0f); Settle(6);
            }
            Say($"placed {cur.Label} at {cur.Position}");
            Hold(0.5);
        }
        DragTo(gem, trail[0].X, trail[0].Y);
        Beat("c2.y3copy");
        for (int k = 1; k < trail.Length; k++)
        {
            ZoomPanel();
            var copy = _w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "YotdAddCopy" && b.IsVisible);
            if (copy == null) { Say("no YotdAddCopy"); break; }
            Reveal(copy); Tap(copy, 0.6, settle: 14);
            Say("status: " + Status3());
            Auto();
            var made = view3.SelectedMoby;
            if (made == null) { Say("no copy selected"); break; }
            DragTo(made, trail[k].X, trail[k].Y);
        }
        Wide();
        view3.FocusMobys(Get<List<Spyro.Editor.Core.Scene.Moby>>(_w, "_yotdMarkers").Where(m => m.Index == -100 || m.Index == gemRow.Index || m.Index >= 100000).ToList()); Settle(14);
        Hold(1.6);
        // Year of the Dragon counts a level finished only with all of its gems: they must add up as the game had them.
        // The check says so; three other gems of the same worth, far from the start, are taken out to even it up.
        Beat("c2.y3sum");
        var badge0 = Find<Button>(_w, "YotdCheckBadge");
        var c0 = _w.CheckYotdAsync(false); WaitTask(c0, 900); Settle(6);
        ZoomRect(900, 0, 700, 394);
        Hover(badge0, 1.6);
        Say("check: " + (badge0.Content?.ToString() ?? "") + " / " + Status3());
        Auto();
        var rowsNow = Get<List<YotdObjectRow>>(_w, "_yotdRows");
        var far = rowsNow.Where(r => r.Kind == "gem" && !r.Removed && r.AddedId == null && r.ForeignId == null && r.Index != gemRow.Index && r.Gems == gemRow.Gems)
                         .OrderByDescending(r => Math.Abs(r.Position.X - s0.X) + Math.Abs(r.Position.Y - s0.Y)).Take(trail.Length - 1).ToList();
        Say("taking out: " + string.Join(", ", far.Select(r => $"#{r.Index} {r.Name} at {r.Position}")));
        foreach (var r in far)
        {
            var m = Get<List<Spyro.Editor.Core.Scene.Moby>>(_w, "_yotdMarkers").First(x => x.Index == r.Index);
            view3.FocusMobys([m]); Settle(14);
            ClickObject(view3, m, 0.5);
            if (view3.SelectedMoby != m) { view3.SelectMoby(m, false); Settle(8); }
            ZoomPanel();
            var rem = _w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "YotdRemove" && b.IsVisible);
            if (rem == null) { Say("no YotdRemove"); Auto(); continue; }
            Reveal(rem); Tap(rem, 0.6, settle: 12);
            Say("status: " + Status3());
            Auto();
        }
        var c1 = _w.CheckYotdAsync(false); WaitTask(c1, 900); Settle(6);
        ZoomRect(900, 0, 700, 394);
        Hover(badge0, 1.4);
        Say("check after: " + (badge0.Content?.ToString() ?? "") + " / " + Status3());
        Auto();
        Beat("c2.y3music");
        TabTo("YotdWorkspaceTabs", 2);
        var song = Find<ComboBox>(_w, "YotdSong");
        Reveal(song);
        int si = Enumerable.Range(0, song.ItemCount).FirstOrDefault(i => (song.Items[i] as ComboBoxItem)?.Content?.ToString()?.Contains("Stone Hill", StringComparison.Ordinal) == true, -1);
        Say("song index " + si + " of " + song.ItemCount);
        ZoomPanel();
        if (si >= 0) Choose(song, si, 1.2); else Say("no Stone Hill song row");
        Say("status: " + Status3());
        Hold(1.6);
        Beat("c2.y3bin");
        var badge = Find<Button>(_w, "YotdCheckBadge");
        MainWindow.YotdNoticeAnswerForTesting = (hd, t, b) => { Say("  notice " + hd + ": " + t); return 0; };
        MainWindow.GroundingAnswerForTesting = (text, _) => { Say("  grounding: " + text); return 0; };
        try
        {
            ZoomRect(900, 0, 700, 394);
            var c = _w.CheckYotdAsync(false); WaitTask(c, 900); Settle(4);
            Hover(badge, 0.8);
            var button = Find<Button>(_w, "YotdCreateBinButton");
            PressOnly(button);
            Hold(0.4);
            Auto();
            var made = _w.CreateYotdBinAsync();
            Busy(made, 900, "x12", _ => false, every: 6);
            WaitFor(() => !_w.YotdBuildingForTesting, 300);
            Settle(6);
            Say("status: " + Status3());
            Beat("c2.y3made");
            Wide();
            Hold(2.6);
            if (_w.YotdLastCueForTesting is { } cue && File.Exists(cue)) Keep(cue, "y3-hands");
            else Say("NO GAME MADE for y3-hands");
        }
        finally { MainWindow.YotdNoticeAnswerForTesting = null; MainWindow.GroundingAnswerForTesting = null; }
        _chapter = null; _beat = null; Auto();
    }

    /// <summary>Lab only: Create BIN of chapter 12's Spyro the Dragon Random Game (Dark Hollow and Dry Canyon made anew), for
    /// the 2 MB lab emulator (Game › Memory › PlayStation), New Game in the new Dark Hollow.</summary>
    private static void S1RgBin()
    {
        _chapter = "x";
        Wide();
        TabGame(EditorGame.Spyro1);
        OpenLevel1("Artisans", "artisans");
        Tap(Get<TabItem>(_w, "_modernGameWorkspaceTab"), 0.6);
        var mem = Find<Control>(_w, "MemoryModePanel");
        OpenSection(mem); Reveal(mem);
        var ps = Find<RadioButton>(_w, "MemoryModePlayStation");
        Reveal(ps); Tap(ps, 0.4); Settle(10);
        if (_w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(c => c.Name == "MemoryModeSummary") is { } msum) Say("memory: " + msum.Text);
        Bin1("s1rg", Env("SHOWCASE_S1RG_START", "Dark Hollow"), null, "rg.made");
        _chapter = null; _beat = null; Auto();
    }

    /// <summary>Chapter 9, hands-on: Create › New World (one level) and its homeworld opens; Return to Entry, then Links ›
    /// Add Doorway… stands a doorway to the world's first level in front of the camera, ahead of where Spyro arrives;
    /// Create BIN with New Game in the new world (2 MB memory set first, off the film: the part starts at c9.w1).</summary>
    private static void C9World()
    {
        _chapter = "9";
        Wide();
        TabGame(EditorGame.Spyro1);
        OpenLevel1("Artisans", "artisans");
        Tap(Get<TabItem>(_w, "_modernGameWorkspaceTab"), 0.4);
        var mem = Find<Control>(_w, "MemoryModePanel");
        OpenSection(mem); Reveal(mem);
        var ps = Find<RadioButton>(_w, "MemoryModePlayStation");
        Reveal(ps); Tap(ps, 0.4); Settle(10);
        if (_w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(c => c.Name == "MemoryModeSummary") is { } msum) Say("memory: " + msum.Text);
        Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 0.4);
        Settle(10);
        string name = Env("SHOWCASE_C9_WORLD", "CRYSTAL PEAKS");
        Beat("c9.w1");
        Hold(0.8);
        MenuGo("EditorCreateMenu", ShellMenuWords.NewWorld, 1.0);
        var nw = WaitWindow(w => w.Name is "NewWorldDialog" or "NewWorldReplaceDialog", 60);
        Settle(8);
        if (nw.Name == "NewWorldReplaceDialog")
        {
            Say("a world was there already: replaced");
            Tap(Find<Button>(nw, "ConfirmationConfirm"), 0.4, settle: 8);
            nw = WaitWindow(w => w.Name == "NewWorldDialog", 60);
            Settle(8);
        }
        Beat("c9.w2");
        TypeInto(Find<TextBox>(nw, "NewWorldName"), name);
        Hold(1.2);
        Hover(Find<ComboBox>(nw, "NewWorldEntry"), 2.6);
        Choose(Find<ComboBox>(nw, "NewWorldLevels"), 0, 2.2);
        Hover(Find<Button>(nw, "NewWorldMake"), 1.0);
        Tap(Find<Button>(nw, "NewWorldMake"), 0.4, settle: 10);
        try { WaitFor(() => _w.FreshSceneForTesting?.WorldLevelId == 70 && !Get<bool>(_w, "_loadingLevel"), 300); }
        catch (TimeoutException) { Say("world: homeworld not seen"); }
        WaitIdle(); Settle(20);
        Say("world: " + Status1());
        Beat("c9.w3");
        var view = View1();
        if (view.ViewMode != ViewportViewMode.Fly3D) { Tap(Find<ToggleButton>(_w, "GameCameraViewButton"), 0.6, settle: 12); WaitIdle(); }
        Hold(1.0);
        OrbitScene(view, 8.0);
        Auto();
        Beat("c9.w4");
        var e = Entry(view);
        // OrbitScene ends with the camera back at the start. A click on a path tile ahead of the start selects it (the
        // Ground tab, where clicks pick tiles); the doorway stands on its middle, and four nudges west centre it.
        Tap(Get<TabItem>(_w, "_modernTerrainWorkspaceTab"), 0.6);
        WaitIdle(); Settle(10);
        int ti = int.Parse(Env("SHOWCASE_C9_TILE_I", "6")), tj = int.Parse(Env("SHOWCASE_C9_TILE_J", "4"));
        ClickTile(view, ti, tj, 2.8);
        Say("tile picked: " + (Get<object?>(_w, "_selectedTerrain") is Spyro.Editor.Core.Scene.TerrainPolygon tp
            ? $"{tp.Points.Average(v => v.X):0},{tp.Points.Average(v => v.Y):0}" : "none"));
        Tap(Get<TabItem>(_w, "_modernLinksWorkspaceTab"), 1.6);
        WaitIdle(); Settle(14);
        ZoomPanel();
        var add = Find<Button>(_w, "DoorwayAdd");
        Reveal(add);
        Say("doorways note: " + Find<TextBlock>(_w, "DoorwaysNote").Text);
        Hover(add, 0.8);
        Tap(add, 0.3, settle: 10);
        Window dd;
        try { dd = WaitWindow(w => w.Name == "DoorwayDialog", 8); }
        catch (TimeoutException)
        {
            Say($"Add Doorway: no window after the click (enabled {add.IsEnabled}, visible {add.IsVisible}, busy {Get<bool>(_w, "_doorwayBusy")}, status {Status1()}); asked again");
            _ = _w.AddDoorwayForTestingAsync();
            dd = WaitWindow(w => w.Name == "DoorwayDialog", 60);
        }
        Settle(10);
        Auto();
        Beat("c9.w5");
        var destBox = Find<ComboBox>(dd, "DoorwayDestinationBox");
        Say("doorway destinations: " + string.Join(" | ", Enumerable.Range(0, destBox.ItemCount).Select(j => destBox.Items[j]?.ToString())));
        Hover(destBox, 1.4);
        var shape = Find<Control>(dd, "DoorwayShape-" + Env("SHOWCASE_C9_SHAPE", "pointed-arch"));
        Hover(Find<Control>(dd, "DoorwayShape-stone-arch"), 0.5);
        Tap(shape, 1.0);
        Hover(Find<ComboBox>(dd, "DoorwaySize"), 1.0);
        Hover(Find<Control>(dd, "DoorwayTexture"), 0.8);
        if (dd.GetLogicalDescendants().OfType<RadioButton>().FirstOrDefault(r => r.Name == "DoorwayAtTile") is { } atTile)
        {
            if (atTile.IsChecked != true && atTile.IsEnabled) Tap(atTile, 0.6); else Hover(atTile, 1.0);
        }
        Tap(Find<Button>(dd, "DoorwayConfirm"), 0.4, settle: 10);
        try { WaitFor(() => (_w.FreshSceneForTesting?.Portals?.Count ?? 0) > 0 && !dd.IsVisible, 120); }
        catch (TimeoutException) { Say("doorway: none added"); }
        WaitIdle(); Settle(16);
        Say("doorway: " + Status1());
        if (_w.FreshSceneForTesting?.Portals is { Count: > 0 } portals)
        {
            var p = portals[0];
            Say($"DOORWAY at {p.Position.X:0},{p.Position.Y:0},{p.Position.Z:0} heading {p.Heading} to {p.DestinationLevelId}; entry {e}; " +
                $"ahead {(e is { } en ? Math.Sqrt(Math.Pow(p.Position.X - en.X, 2) + Math.Pow(p.Position.Y - en.Y, 2)) : -1):0}");
        }
        Beat("c9.w6");
        Wide();
        Hold(2.2);
        ZoomPanel();
        if (_w.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "DoorwayTools" && c.IsVisible) == null &&
            _w.GetLogicalDescendants().OfType<ListBox>().FirstOrDefault(c => c.Name == "DoorwayList") is { ItemCount: > 0 } list)
        {
            Say("doorway not selected: picking it in the list");
            list.SelectedIndex = 0; Settle(10);
        }
        string dir = Env("SHOWCASE_C9_NUDGE", "West");
        int nudges = int.Parse(Env("SHOWCASE_C9_NUDGES", "4"));
        if (_w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "DoorwayMove" + dir && b.IsVisible) is { } nudge)
        {
            Reveal(nudge);
            Hover(nudge, 0.8);
            for (int k = 0; k < nudges; k++) { Tap(nudge, 0.5, settle: 10); WaitIdle(); }
        }
        else Say("no " + dir + " nudge button");
        Settle(10);
        if (_w.FreshSceneForTesting?.Portals is { Count: > 0 } moved)
            Say($"DOORWAY NOW at {moved[0].Position.X:0},{moved[0].Position.Y:0},{moved[0].Position.Z:0} heading {moved[0].Heading}");
        Wide();
        Hold(4.0);
        Tap(Find<Button>(_w, "SaveLevelButton"), 0.4); WaitIdle();
        Bin1("c9-world", name, "c9.wbin", "c9.wmade");
        _chapter = null; _beat = null; Auto();
    }

    private static void C13()
    {
        _chapter = "13";
        Wide();
        TabGame(EditorGame.Spyro1);
        OpenLevel1("Artisans", "artisans");
        var view = View1();
        Beat("c13.intro");
        Hold(1.8);
        Beat("c13.check");
        var badge = Find<Button>(_w, "ExportCheckBadge");
        ZoomRect(900, 0, 700, 394);
        Hover(badge, 0.8);
        Tap(badge, 0.3, settle: 6);
        Auto();
        var chk = WaitWindow(w => w.Title is "Export Check" or "Build Safety", 300);
        Settle(10);
        Say("export check: " + TextOf(chk, 12));
        Hold(4.0);
        var close = chk.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string) is "Close" or "Return to Editor");
        if (close != null) { Hover(close, 0.5); Tap(close, 0.4, settle: 8); } else chk.Close();
        Settle(6);
        Beat("c13.lift");
        var entry = Entry(view) ?? (0, 0, 0, 0);
        var gem = view.Mobys.Where(m => !m.IsRemoved && m.Label.Contains("gem", StringComparison.OrdinalIgnoreCase) && !m.Label.Contains("Spyro 2", StringComparison.Ordinal))
            .OrderBy(m => Math.Pow(m.Position.X - entry.X, 2) + Math.Pow(m.Position.Y - entry.Y, 2)).FirstOrDefault();
        if (gem != null)
        {
            Say($"gem: {gem.Label} at {gem.Position.X:0},{gem.Position.Y:0},{gem.Position.Z:0}");
            view.FocusMobys([gem]); Settle(12);
            ClickObject(view, gem, 0.8);
            ZoomPanel();
            var edit = Get<Button>(_w, "_objectEditButton");
            Reveal(edit); Hover(edit, 0.5);
            Tap(edit, 0.3, settle: 10);
            Auto();
            var dlg = WaitWindow(w => w.Title?.StartsWith("Edit ", StringComparison.Ordinal) == true, 60);
            Settle(8);
            var z = Find<TextBox>(dlg, "MobyPositionZBox");
            Reveal(z);
            // TypeInto clicks into the box, selects all, then types. (Select all and then TypeInto's own click put the caret
            // back in the old height, so the digits went into it and the gem did not move: the lab's typing, not the app.)
            TypeInto(z, (gem.Position.Z + Num("SHOWCASE_C13_LIFT", 220)).ToString("0", CultureInfo.InvariantCulture));
            Hold(0.6);
            Tap(dlg.GetLogicalDescendants().OfType<Button>().First(b => (b.Content as string)?.StartsWith("Apply", StringComparison.Ordinal) == true), 0.4);
            if (dlg.IsVisible) { Say("edit window still open"); dlg.Close(); Settle(6); }
            Settle(10);
            Say("lifted: " + Status1() + $" z now {gem.Position.Z:0}");
            view.FocusMobys([gem]); Settle(12);
            Wide();
            Hold(2.0);
            Tap(Find<Button>(_w, "SaveLevelButton"), 0.4); WaitIdle(); Settle(6);
        }
        else Say("no gem near the entry");
        Bin1("c13-artisans", "Artisans", "c13.scope", "c13.made", beatGround: "c13.ground", beatFix: "c13.fixit");
        Beat("c13.memory");
        Tap(Get<TabItem>(_w, "_modernGameWorkspaceTab"), 0.6);
        ZoomPanel();
        var mem = Find<Control>(_w, "MemoryModePanel");
        OpenSection(mem);
        Reveal(mem);
        foreach (var n in new[] { "MemoryModeEmulator8MB", "MemoryModePlayStation" })
            if (_w.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == n) is { } c) { Reveal(c); Hover(c, 1.6, 0.2, 0.5); }
        if (_w.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(c => c.Name == "MemoryModeSummary") is { } msum) Say("memory: " + msum.Text);
        Hold(1.0);
        Auto();
        Beat("c13.show");
        MenuShow("EditorFileMenu", ShellMenuWords.ShowGameFile, 2.8);
        Hold(0.6);
        _chapter = null; _beat = null; Auto();
    }

    private static void C14()
    {
        _chapter = "14";
        Wide();
        TabGame(EditorGame.Spyro1);
        View1();
        Beat("c14.updates");
        MenuShow("EditorFileMenu", ShellMenuWords.CheckUpdates, 3.0);
        Beat("c14.copyin");
        MenuShow("EditorFileMenu", ShellMenuWords.CopyProjectIn, 3.0);
        Beat("c14.data");
        MenuShow("EditorFileMenu", ShellMenuWords.ProjectData, 2.4);
        Beat("c14.clear");
        MenuGo("EditorFileMenu", ShellMenuWords.ClearProject, 1.0);
        var clear = WaitWindow(w => w.Name == "ClearProjectDialog", 60);
        Settle(8);
        if (Named<TextBlock>(clear, "ClearProjectKept") is { } kept && RectOf(kept, clear) is { } kr) _blur = kr.Inflate(4);
        Say("clear: " + TextOf(clear, 3));
        Hold(3.0);
        Hover(Find<Button>(clear, "ClearProjectConfirm"), 1.0);
        Tap(Find<Button>(clear, "ClearProjectCancel"), 0.4, settle: 8);
        _blur = null;
        Settle(6);
        Beat("c14.help");
        MenuGo("EditorFileMenu", ShellMenuWords.Help, 1.0);
        var help = WaitWindow(w => w.Title == "Help", 60);
        Settle(10);
        Say("help: " + TextOf(help, 4));
        Hold(2.0);
        if (help.GetLogicalDescendants().OfType<ScrollViewer>().FirstOrDefault() is { } hsv)
        {
            var at = QuietSpot(hsv, help);
            var (ox, oy, scale) = Placement(help);
            _hostTop = help; _hostAt = at; _pointer = (ox + at.X * scale, oy + at.Y * scale);
            help.MouseMove(at, RawInputModifiers.None); Settle(2); Hold(0.4);
            for (int i = 0; i < 10; i++) { help.MouseWheel(at, new Vector(0, -1), RawInputModifiers.None); Settle(2); ShotRaw(0.15, null, _pointer, false); }
            Hold(1.6);
        }
        help.Close(); Settle(8);
        _chapter = null; _beat = null; Auto();
    }

    private static void C15()
    {
        _chapter = "15";
        TabGame(EditorGame.Spyro1);
        OpenLevel1("Artisans", "artisans");
        var view = View1();
        Wide();
        Beat("c15.end");
        Hold(1.0);
        LookDrag(view, 300, 0, 6.0);
        Hold(3.0);
        _chapter = null; _beat = null; Auto();
    }

    // ===============================================================================================================
    // Extras (filmed after chapter 12, each beat used in its own chapter): Replace… and Height and ground (2), the rainbow
    // gem (3, placed in Artisans and played), the egg thieves' colour (4), New Level from Spyro the Dragon on the other tabs
    // (9), Hover (ticked: played in Artisans), Fly Anywhere and Play as Crash (11), the ☰ menu's other tools (14).

    private static void Extras()
    {
        _chapter = "x";
        Wide();
        TabGame(EditorGame.Spyro1);
        OpenLevel1("Artisans", "artisans");
        var view = View1();
        Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 0.4);
        var entry = Entry(view) ?? throw new InvalidOperationException("no entry");
        Beat("c2.replace");
        Try("replace", () =>
        {
            var gem = view.Mobys.Where(m => !m.IsRemoved && m.Label.StartsWith("Red gem", StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => Math.Pow(m.Position.X - entry.X, 2) + Math.Pow(m.Position.Y - entry.Y, 2)).FirstOrDefault()
                ?? throw new InvalidOperationException("no red gem");
            view.FocusMobys([gem]); Settle(12);
            ClickObject(view, gem, 0.8);
            ZoomPanel();
            var replace = _w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string)?.StartsWith("Replace", StringComparison.Ordinal) == true && b.IsEffectivelyVisible);
            if (replace != null) { Reveal(replace); Hover(replace, 1.6); }
            var slider = Find<Control>(_w, "SelectedMobyZSlider");
            OpenSection(slider);
            Reveal(slider);
            Hover(slider, 1.8, 0.5, 0.5);
            if (_w.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "SelectedMobySnapZBox" && c.IsEffectivelyVisible) is { } snap) Hover(snap, 1.2);
            Hold(0.6);
            Auto();
        });
        Wide();
        Beat("c3.gems");
        Try("rainbow gem", () =>
        {
            var libButton = Find<Button>(_w, "UniversalMobyLibraryButton");
            ZoomPanel();
            var lib = OpenLibrary(libButton);
            Auto();
            TypeInto(Find<TextBox>(lib, "UniversalMobySearch"), "gem");
            Settle(10); ShotRaw(0.6, null, _pointer, false);
            if (PickEntry(lib, "Teal gem", 1.2)) { }
            bool ok = PickEntry(lib, "Rainbow gem", 1.6);
            var at = Ahead(entry, Num("SHOWCASE_X_GEM_A", 230), Num("SHOWCASE_X_GEM_S", -60));
            if (ok && PlaceIn(lib, view, at.X, at.Y, entry.Z)) { Say("rainbow gem placed: " + Sel()?.Label + " " + Sel()?.Position); Hold(1.6); }
            else { Say("RAINBOW GEM NOT ADDED"); CloseLibrary(lib); }
            Wide(); Hold(1.0);
            Tap(Find<Button>(_w, "SaveLevelButton"), 0.4); WaitIdle(); Settle(6);
            Say("after rainbow gem: " + Status1());
        });
        Beat("c4.thief");
        Tap(Get<TabItem>(_w, "_modernGameWorkspaceTab"), 0.6);
        ZoomPanel();
        Try("egg thieves", () =>
        {
            var use = Find<Control>(_w, "EggThiefColourUse");
            OpenSection(use);
            Reveal(Find<Control>(_w, "EggThiefColourSection"));
            Hover(use, 2.0);
        });
        Beat("c11.moves");
        Try("hover", () =>
        {
            var hover = Find<CheckBox>(_w, "HoverEnabled");
            OpenSection(hover);
            Reveal(hover);
            Hover(hover, 1.0, 0.1, 0.5);
            if (hover.IsChecked != true) Tap(hover, 1.2, 0.05, 0.5);
            if (hover.IsChecked != true) { Say("hover click missed"); hover.IsChecked = true; Settle(6); }
            Say("after hover: " + Status1());
            Hold(1.4);
        });
        Beat("c11.crash");
        Try("fly anywhere / crash", () =>
        {
            var fly = Find<CheckBox>(_w, "FreeFlightEnabled");
            OpenSection(fly);
            Reveal(fly);
            Hover(fly, 1.8, 0.1, 0.5);
            var crash = Find<Control>(_w, "CrashPlayerPanel");
            OpenSection(crash);
            Reveal(crash);
            Hover(crash, 2.2, 0.5, 0.1);
        });
        Auto(); Wide();
        Beat("c9.from1");
        TabGame(EditorGame.Spyro2);
        Hold(0.6);
        MenuShow("Spyro2CreateMenu", ShellMenuWords.FromSpyro1, 2.2);
        TabGame(EditorGame.YearOfTheDragon);
        Hold(0.6);
        MenuShow("YotdCreateMenu", ShellMenuWords.FromSpyro1, 2.2);
        TabGame(EditorGame.Spyro1);
        Beat("c14.more");
        MenuShow("EditorFileMenu", ShellMenuWords.OpenCreatedLevel, 1.8);
        MenuShow("EditorFileMenu", ShellMenuWords.FreeSaveRows, 1.8);
        Try("hatchling", () =>
        {
            MenuGo("EditorFileMenu", ShellMenuWords.CrossoverHatchling, 1.0);
            var hatch = WaitWindow(w => w.Name == "CrossoverHatchlingDialog", 60);
            Settle(8);
            if (Named<ComboBox>(hatch, "CrossoverHatchlingChoice") is { } choice) { Hover(choice, 1.4); }
            Hold(1.6);
            var cancel = hatch.GetLogicalDescendants().OfType<Button>().First(b => (b.Content as string) == "Cancel");
            Tap(cancel, 0.4, settle: 8);
            if (hatch.IsVisible) { hatch.Close(); Settle(6); }
        });
        Wide(); Hold(1.0);
        _chapter = null; _beat = null; Auto();
    }

    private static void C5()
    {
        _chapter = "5";
        OpenLevel1("Artisans", "artisans");
        Wide();
        Beat("c5.intro");
        var create = Find<Button>(_w, "EditorCreateMenu");
        var flyout = OpenMenu(create, 0.6)!;
        var entryItem = MenuEntry(flyout, ShellMenuWords.NewLevel)!;
        Tap(entryItem, 0.3, settle: 12);
        if (flyout.IsOpen) flyout.Hide();
        _menuPopup = null; _menuButton = null;
        try
        {
            WaitFor(() =>
            {
                if (_w.OwnedWindows.FirstOrDefault(w => w.IsVisible && w.Name == "NewLevelReplaceDialog") is { } ask)
                { Settle(6); Hold(1.2); Tap(Find<Button>(ask, "ConfirmationConfirm"), 0.3); }
                return _w.FreshSceneForTesting != null && !Get<bool>(_w, "_loadingLevel");
            }, 300);
        }
        catch (TimeoutException) { Say("new level: timed out"); }
        WaitIdle(); Settle(20);
        var scene = _w.FreshSceneForTesting!;
        Say($"new level: {scene.Name} spawn ({scene.Spawn.X:0},{scene.Spawn.Y:0},{scene.Spawn.Z:0}) heading {scene.Heading}");
        var view = View1();
        Beat("c5.made");
        Wide(); Hold(1.0);
        LookDrag(view, 160, 30, 1.6);
        Hold(0.6);
        view.RefreshFlyCameraForLoadedLevel(); Settle(12);
        Hold(0.6);
        Beat("c5.paint");
        Tap(Get<TabItem>(_w, "_modernTerrainWorkspaceTab"), 0.4);
        var swatches = Find<WrapPanel>(_w, "GroundSwatches");
        ZoomPanel();
        Reveal(swatches);
        foreach (var name in new[] { "GroundStone", "GroundSand", "GroundSnow" }) Hover(Find<Button>(_w, name), 0.45);
        Tap(Find<Button>(_w, "GroundLava"), 0.6);
        Auto(); Wide();
        foreach (var (i, j) in new[] { (2, 7), (3, 7), (2, 8) }) Try($"paint {i},{j}", () => ClickTile(view, i, j, 0.35));
        Hold(0.6);
        _hostTop!.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); _hostTop.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Settle(6);
        if (_w.ActiveGroundForTesting != null) Invoke(_w, "StopGroundPainting", true);
        Settle(6); Hold(0.8);
        Beat("c5.tiles");
        var raise = Get<Button>(_w, "_releaseTerrainRaiseFaceButton");
        Try("raise", () =>
        {
            ClickTile(view, 3, 4, 0.5);
            Say("selected tile: " + Get<object?>(_w, "_selectedTerrain"));
            ZoomPanel();
            Reveal(raise);
            for (int k = 0; k < 3; k++) Tap(raise, 0.45, settle: 10);
            Auto(); Wide(); Hold(1.0);
            ClickTile(view, 3, 5, 0.5);
            ZoomPanel(); Reveal(raise);
            for (int k = 0; k < 2; k++) Tap(raise, 0.45, settle: 10);
            Auto(); Wide(); Hold(1.4);
        });
        Beat("c5.type");
        Try("tile type", () =>
        {
            ClickTile(view, 5, 3, 0.4);
            var tt = Find<Button>(_w, "TerrainTileType");
            ZoomPanel(); Reveal(tt);
            Tap(tt, 0.2, settle: 12);
            var dlg = WaitWindow(w => w.Name == "TileTypeDialog", 60);
            Settle(8); Auto(); Hold(1.0);
            var list = Find<ListBox>(dlg, "TileTypeList");
            Say("tile types: " + string.Join(" | ", list.Items.Cast<object?>().Select(NameOf)));
            for (int k = 0; k < Math.Min(5, list.ItemCount); k++)
                if (list.ContainerFromIndex(k) is Control c) Hover(c, 0.55);
            var cancel = dlg.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string) == "Cancel");
            if (cancel != null) Tap(cancel, 0.3); else dlg.Close();
            Settle(6);
        });
        Beat("c5.texture");
        Try("texture", () =>
        {
            var choose = Get<Button>(_w, "_terrainTaskPaintFaceButton");
            var before = _w.OwnedWindows.Where(w => w.IsVisible).ToList();
            ZoomPanel(); Reveal(choose);
            Tap(choose, 0.2, settle: 12);
            var chooser = WaitWindow(w => !before.Contains(w), 60);
            Settle(12); Auto(); Hold(1.2);
            Say($"chooser: {chooser.Title} / {chooser.Name} / " + string.Join(",", chooser.GetLogicalDescendants().OfType<Control>().Select(c => c.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(30)));
            var grid = chooser.GetLogicalDescendants().OfType<WrapPanel>().FirstOrDefault(c => c.Name == "BuiltTextureGrid");
            if (grid != null)
            {
                try { WaitFor(() => grid.Children.Count > 0, 120); } catch (TimeoutException) { Say("texture grid empty"); }
                Settle(12);
                Say("texture grid: " + grid.Children.Count + " / " + Find<TextBlock>(chooser, "BuiltTextureNote").Text);
                int want = (int)Num("SHOWCASE_C5_TEXTURE", 65);
                var pickButton = grid.Children.OfType<Button>().FirstOrDefault(b => b.Name == "BuiltTexture" + want) ?? grid.Children.OfType<Button>().Last();
                foreach (int k in new[] { 6, 26, 33 })
                    if (grid.Children.OfType<Button>().FirstOrDefault(b => b.Name == "BuiltTexture" + k) is { } look) Hover(look, 0.5);
                Hover(pickButton, 0.9);
                Tap(pickButton, 0.4, settle: 12);
                try { WaitFor(() => !chooser.IsVisible, 30); } catch (TimeoutException) { }
                try { WaitFor(() => _w.ActiveBuiltTextureForTesting != null, 60); } catch (TimeoutException) { Say("no built texture brush"); }
                WaitIdle(); Settle(8);
            }
            var g = chooser.GetLogicalDescendants().OfType<ListBox>().FirstOrDefault(c => c.Name == "TerrainTextureGallery");
            if (g != null)
            {
                try { WaitFor(() => g.ItemCount > 0, 60); } catch (TimeoutException) { }
                Settle(10);
                int pick = Math.Min(g.ItemCount - 1, (int)Num("SHOWCASE_C5_TEXTURE", 7));
                for (int k = 0; k < Math.Min(4, g.ItemCount); k++) if (g.ContainerFromIndex(k) is Control t0) Hover(t0, 0.35);
                if (g.ContainerFromIndex(pick) is Control tile)
                {
                    Hover(tile, 0.6);
                    var (h, pt) = (_hostTop!, _hostAt);
                    h.MouseDown(pt, MouseButton.Left, RawInputModifiers.None); Settle(1); h.MouseUp(pt, MouseButton.Left, RawInputModifiers.None); Settle(1);
                    _press = true; ShotRaw(0.1, null, _pointer, true); _press = false;
                    h.MouseDown(pt, MouseButton.Left, RawInputModifiers.None); Settle(1); h.MouseUp(pt, MouseButton.Left, RawInputModifiers.None); Settle(12);
                }
            }
            if (chooser.IsVisible) { Say("chooser still open: closing"); chooser.Close(); Settle(6); }
            Say("paint brush: " + Status1());
            Wide();
            foreach (var (i, j) in new[] { (3, 3), (3, 4), (3, 5), (3, 6) }) Try($"paint {i},{j}", () => ClickTile(view, i, j, 0.45));
            WaitIdle(); Settle(6);
            _hostTop!.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); _hostTop.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Settle(6);
            Say("after paint: " + Status1());
            Hold(1.0);
        });
        Beat("c5.bin");
        foreach (var d in _w.OwnedWindows.ToList()) { Say("left open: " + d.Title); d.Close(); }
        Wide();
        Tap(Find<Button>(_w, "SaveLevelButton"), 0.4);
        WaitIdle(); Settle(6);
        Say("after save: " + Status1());
        File.WriteAllText(Path.Combine(_out, "c5-meadow.json"), JsonSerializer.Serialize(new { name = scene.Name, spawn = new[] { scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z }, heading = scene.Heading,
            origin = Spyro.Editor.Core.Editing.StarterLevel.Origin, tile = Spyro.Editor.Core.Editing.StarterLevel.Tile, floor = Spyro.Editor.Core.Editing.StarterLevel.Floor }));
        Bin1("c5-meadow", scene.Name ?? "*", null, "c5.made");
        _chapter = null; _beat = null; Auto();
    }
}
