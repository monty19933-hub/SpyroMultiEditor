using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Cache;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Universal;

/// <summary>The fixes for what filming the 1.0.1 tutorial found (helper fixedit, 2026-12-10), without a disc:
/// 4. the Edit dialog's Z box lifts the object when typed into as a person does (click, select all, type, Tab, Apply);
/// 5. Return to Entry stands the Game Camera behind Spyro across a collision-group boundary the floor runs straight over
/// (Stone Hill), with no floor under the start (Crystal Flight), stops at a step or a wall, and looks Spyro's way when
/// there is no room behind him; the Spyro 2 tab's camera starts at Spyro's start;
/// 6. Look › Sky refusals in plain words (a flying level's sky, a sky too big for the homeworld's doorway copy, with
/// smaller skies that fit), the technical reason kept for Details;
/// 7. Add Object's words when the texture space is used up: what to do.</summary>
internal static class FixEditUiCases
{
    internal static void Run()
    {
        int checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }

        // 5. Return to Entry, on a made-up floor: two collision groups meet 8 units behind Spyro's start.
        const int heading = 64;
        var d = FlyInLandingEditorControl.HeadingByteToWorldDirection(heading);
        (double X, double Y) start = (1000, 1000);
        (double X, double Y) At(double back, double side) => (start.X - d.X * back - d.Y * side, start.Y - d.Y * back + d.X * side);
        List<NativeTerrainOcclusionTriangle> triangles = [];
        void Quad(int group, double back0, double back1, double z0, double z1)
        {
            var a = At(back0, -400); var b = At(back0, 400); var c = At(back1, 400); var e = At(back1, -400);
            SpyroCollisionPoint P((double X, double Y) p, double z) => new((int)Math.Round(p.X), (int)Math.Round(p.Y), (int)Math.Round(z));
            triangles.Add(new(triangles.Count, group, P(a, z0), P(b, z0), P(c, z1)));
            triangles.Add(new(triangles.Count, group, P(a, z0), P(c, z1), P(e, z1)));
        }
        void Wall(double back)
        {
            var a = At(back, -400); var b = At(back, 400);
            SpyroCollisionPoint P((double X, double Y) p, double z) => new((int)Math.Round(p.X), (int)Math.Round(p.Y), (int)Math.Round(z));
            triangles.Add(new(triangles.Count, 1, P(a, 0), P(b, 0), P(b, 400)));
            triangles.Add(new(triangles.Count, 1, P(a, 0), P(b, 400), P(a, 400)));
        }
        GameCameraEntrySnapshot Entry(double startZ, out double yaw, out double pitch)
        {
            var view = new EditorViewport();
            var geometry = new GeometryCandidate { NativeTerrainOcclusion = new NativeTerrainOcclusionData([[], [], []], triangles) };
            view.Geometry = geometry;
            view.SetLevelEntryPose(new PortableLevelEntryPose("fixedit", "Made-up floor", -1, -1, 0,
                (int)(start.X * 16), (int)(start.Y * 16), (int)(startZ * 16), heading, 0));
            view.SetMapYFlipped(true);
            view.SetViewMode(ViewportViewMode.Fly3D);
            view.RefreshFlyCameraForLoadedLevel();
            object camera = typeof(EditorViewport).GetField("_flyCamera", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
            yaw = (double)camera.GetType().GetProperty("Yaw")!.GetValue(camera)!;
            pitch = (double)camera.GetType().GetProperty("Pitch")!.GetValue(camera)!;
            return view.CaptureGameCameraEntrySnapshotForTesting();
        }

        Quad(1, -400, 400, 100, 100);
        var oneFloor = Entry(122, out double oneYaw, out double onePitch);
        Check(oneFloor.PoseAvailable && Math.Abs(oneFloor.AppliedBehind - oneFloor.DesiredBehind) < 0.01 && oneFloor.DesiredBehind > 150,
            $"one floor: the camera stands the whole way behind Spyro ({oneFloor.AppliedBehind:0.0}/{oneFloor.DesiredBehind:0.0})");
        Check(onePitch < -0.1, $"one floor: the camera looks down at Spyro (pitch {onePitch:0.000})");

        triangles.Clear(); Quad(1, -400, 8, 100, 100); Quad(2, 8, 400, 102, 102);
        var stoneHill = Entry(122, out double stoneYaw, out _);
        Check(Math.Abs(stoneHill.AppliedBehind - stoneHill.DesiredBehind) < 0.01 && stoneHill.CollisionGroup == 2,
            $"a group boundary the floor runs straight over (Stone Hill) does not stop the camera ({stoneHill.AppliedBehind:0.0}, group {stoneHill.CollisionGroup})");
        Check(Math.Abs(stoneYaw - oneYaw) < 0.001, $"Stone Hill: the camera looks Spyro's way ({stoneYaw:0.000} vs {oneYaw:0.000})");

        triangles.Clear(); Quad(1, -400, 8, 100, 100); Quad(2, 8, 400, 40, 40);
        var drop = Entry(122, out double dropYaw, out double dropPitch);
        Check(drop.AppliedBehind < 1, $"a drop at the group boundary still keeps the camera off it ({drop.AppliedBehind:0.0})");
        Check(Math.Abs(dropYaw - oneYaw) < 0.001 && dropPitch < -0.1,
            $"with no room behind Spyro the camera on his start still looks his way and down (yaw {dropYaw:0.000}, pitch {dropPitch:0.000}), not east and level");

        triangles.Clear(); Quad(1, -400, 8, 100, 100); Quad(2, 8, 400, 100, 100); Wall(60);
        var wall = Entry(122, out _, out _);
        Check(wall.AppliedBehind > 30 && wall.AppliedBehind < 60, $"past a group boundary a wall between the camera and Spyro stops it ({wall.AppliedBehind:0.0})");

        triangles.Clear(); Quad(1, 100, 400, 100, 100);
        var air = Entry(1122, out _, out _);
        Check(Math.Abs(air.AppliedBehind - air.DesiredBehind) < 0.01, $"no floor under the start (Crystal Flight): the camera stands behind Spyro ({air.AppliedBehind:0.0})");

        string root = Directory.CreateTempSubdirectory("spyro-fixedit-ui-").FullName, previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root; Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            window = new MainWindow(); Invoke(window, "ApplyFreshScene", SceneDocument.New("Fix Edit")); window.Show(); Pump();

            // 5. The Spyro 2 tab's Game Camera starts behind Spyro at his start, as the other two tabs' do.
            Set(window, "_spyro2Level", new Spyro2LevelRow(0, "Summer Forest", "Summer Forest", "homeworld"));
            Set(window, "_spyro2Shown", new Spyro2LevelShown(SceneDocument.New("Summer Forest"), [], null, "", new Vector3f(8136, 1121, 2360), 68));
            Invoke(window, "RebuildSpyro2Rows");
            var spyro2View = Get<EditorViewport>(window, "_spyro2Viewport");
            var pose = (PortableLevelEntryPose?)typeof(EditorViewport).GetField("_levelEntryPose", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(spyro2View);
            Check(pose is { RawX: 8136 * 16, RawY: 1121 * 16, RawZ: 2360 * 16, YawByte: 68 }, $"Spyro 2: Return to Entry goes to Spyro's start ({pose})");

            // 4. The Edit dialog's Z box, typed into as a person does.
            var mobys = Get<List<Moby>>(window, "_currentMobys");
            var gem = new Moby
            {
                Index = 0, TrueIndex = 0, Type = 0x53, OriginalType = 0x53, Label = "Yellow gem", OriginalLabel = "Yellow gem",
                Position = new(5312, 3027, 562.7778f), OriginalPosition = new(5312, 3027, 562.7778f), IsAdded = true,
                CrossLevelSourceLevelKey = "artisans", CrossLevelSourceTrueIndex = 10, CrossLevelTemplateId = "universal:artisans:10",
                CrossLevelRequiredExporterFeature = UniversalMobyExport.RequiredExporterFeature,
            };
            mobys.Add(gem);
            RawInputModifiers command = OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;
            float Lift(Action<Window, TextBox> type, bool enter = false)
            {
                gem.Position = new(5312, 3027, 562.7778f);
                var edit = (Task)Invoke(window, "EditMobyAsync", gem)!; Pump();
                var dialog = window.OwnedWindows.Single();
                var z = dialog.GetLogicalDescendants().OfType<TextBox>().Single(c => c.Name == "MobyPositionZBox");
                Check(z.Text == "562.778", $"the Z box shows the height to three places ({z.Text})");
                type(dialog, z);
                if (enter) Press(dialog, Avalonia.Input.Key.Enter);
                Press(dialog, Avalonia.Input.Key.Tab);
                Click(dialog, dialog.GetLogicalDescendants().OfType<Button>().First(b => b.Content is string s && s.StartsWith("Apply", StringComparison.Ordinal)));
                Complete(edit);
                return gem.Position.Z;
            }
            void Select(Window dialog, TextBox z)
            {
                Click(dialog, z);
                // Cmd+A on a Mac, Ctrl+A elsewhere (the other one when the test platform keeps the other convention).
                foreach (var modifiers in new[] { command, command ^ (RawInputModifiers.Meta | RawInputModifiers.Control) })
                {
                    if (z.SelectionStart == 0 && z.SelectionEnd == z.Text!.Length) break;
                    dialog.KeyPress(Avalonia.Input.Key.A, modifiers, PhysicalKey.A, "a"); Pump();
                    dialog.KeyRelease(Avalonia.Input.Key.A, modifiers, PhysicalKey.A, "a"); Pump();
                }
                Check(z.SelectionStart == 0 && z.SelectionEnd == z.Text!.Length, $"select all in the Z box ({z.SelectionStart}-{z.SelectionEnd} of {z.Text})");
            }
            float lifted = Lift((dialog, z) => { Select(dialog, z); TypeText(dialog, "783"); });
            Check(Math.Abs(lifted - 783) < 0.01, $"click, select all, type, Tab, Apply changes lifts the object to 783 (z {lifted})");
            lifted = Lift((dialog, z) => { Select(dialog, z); TypeText(dialog, "650"); }, enter: true);
            Check(Math.Abs(lifted - 650) < 0.01, $"typing, Enter, Tab, Apply changes lifts it too (z {lifted})");
            // The film lab's own typing: a second click into the box after select all puts the caret in the old number, so the
            // digits went into it ("562.778783") and the height moved by less than a thousandth: not an app fault.
            lifted = Lift((dialog, z) => { Click(dialog, z); z.SelectAll(); Pump(); Click(dialog, z); TypeText(dialog, "783"); });
            Check(Math.Abs(lifted - 562.7778f) < 0.01, $"the lab's typing (select all, then a click into the box) types into the old height (z {lifted})");

            // 6. Look › Sky, Spyro the Dragon's tab: refusals in plain words; the technical reason only in Details.
            static Spyro1LevelSkyBlockLayout Sky(string key, string name, int bytes, params Spyro1SkyBlockReference[] linked) =>
                new(key, name, 0, 0, 0, 0, [], 0, 1, 0,
                    [new Spyro1SkyBlockLayout(0, 0, bytes, bytes, "#000000", 0, 1, 1, 1, 1, 1, 0, "", "", [])], [], [], linked);
            var target = Sky("darkhollow", "Dark Hollow", 20000,
                new Spyro1SkyBlockReference("darkhollow", "Dark Hollow", 0, 0, 0, 20000, true),
                new Spyro1SkyBlockReference("artisans", "Artisans", 0, 1, 0, 20000, false));
            List<Spyro1LevelSkyBlockLayout> levels =
            [
                target, Sky("toasty", "Toasty", 39236), Sky("peacekeepers", "Peace Keepers", 19000), Sky("mistybog", "Misty Bog", 18000),
                Sky("beastmakers", "Beast Makers", 15000), Sky("townsquare", "Town Square", 21000), Sky("sunnyflight", "Sunny Flight", 9000),
            ];
            var risk = NativeSkyLinkedPortalSafety.FindUnprovenExpansions(target, 39236, "Toasty").Single();
            string? big = MainWindow.Spyro1SkyRefusalWords(new NativeSkyLinkedPortalCapacityException(risk), "Dark Hollow", "Toasty's sky", levels);
            Check(big == "Toasty's sky is too big for Dark Hollow: Artisans keeps a copy of Dark Hollow's sky to show through its doorway, " +
                "and a bigger one there could stop Artisans from loading. Choose a smaller sky, such as Peace Keepers', Misty Bog's or Beast Makers', " +
                "or recolor Dark Hollow's own sky instead (Recolor this sky).", $"a too-big sky in plain words, with smaller skies that fit: {big}");
            string? flight = MainWindow.Spyro1SkyRefusalWords(new NativeSkyFlightDonorException(new LevelDefinition { Key = "darkhollow", DisplayName = "Dark Hollow" }, levels[^1]),
                "Dark Hollow", "Sunny Flight's sky", levels);
            Check(flight == "Sunny Flight's sky is made for a flying level: in Dark Hollow parts of it could pop in and out. Choose the sky of a level " +
                "Spyro walks in, or recolor Dark Hollow's own sky instead (Recolor this sky).", $"a flying level's sky in plain words: {flight}");
            Check(MainWindow.Spyro1SkyRefusalWords(new InvalidDataException("No native sky block was found for X."), "Dark Hollow", "That sky", levels) == null,
                "other sky stops keep their own words");
            var status = Get<TextBlock>(window, "_statusText");
            Invoke(window, "ShowStatusWithTechnical", status, big, risk.ToString(), "Look › Sky refused");
            string details = (string)Invoke(window, "StatusDetailsText", status)!;
            Check(status.Text == big && details.StartsWith(big!, StringComparison.Ordinal) && details.Contains("Technical details: ", StringComparison.Ordinal) &&
                  details.Contains("39236", StringComparison.Ordinal), "Details keeps the technical reason under the plain words");
            status.Text = "Something else.";
            Check((string)Invoke(window, "StatusDetailsText", status)! == "Something else.", "a later status shows no stale technical reason");
            // Spyro 2 and Year of the Dragon: a sky the level has no memory for (the level writers' words, measured).
            const string s2Other = "Aquaria Towers has no memory for the sky of Stone Hill (Spyro the Dragon): it is 13,924 bytes larger than Aquaria " +
                "Towers' own and the level leaves only 6,296 free below the game's drawing buffers. Choose a smaller sky.";
            Check(MainWindow.OtherGameSkyRefusalWords("Aquaria Towers", "Stone Hill's sky", s2Other, "Spyro 2", MainWindow.Spyro2SmallestSkies) ==
                "Aquaria Towers keeps its own sky: Stone Hill's sky needs more memory than Aquaria Towers has left. Choose a smaller sky " +
                "(Spyro 2's smallest are Shady Oasis' and Mystic Marsh's).", "Spyro 2: a sky with no memory left in plain words");
            const string y3 = "Sunny Villa has no memory for the sky of Glimmer (Spyro 2): with it the level would leave 1,024 bytes free below " +
                "the game's drawing buffers and needs 8,192. Choose a smaller sky.";
            Check(MainWindow.OtherGameSkyRefusalWords("Sunny Villa", "Glimmer's sky (Spyro 2)", y3, "Year of the Dragon", null) ==
                "Sunny Villa keeps its own sky: Glimmer's sky (Spyro 2) needs more memory than Sunny Villa has left. Choose a smaller sky.",
                "Year of the Dragon: a sky with no memory left in plain words");
            Check(MainWindow.OtherGameSkyRefusalWords("Sunny Villa", "Glimmer's sky", "Sunny Villa has no memory for its new ground: the level would " +
                "leave 0 bytes free.", "Year of the Dragon", null) == null, "other Spyro 2 / Year of the Dragon refusals keep their own words");

            // 7. Add Object, no texture space left: what is short and what to do.
            const string composer = "Not enough free texture memory in the destination level for a 32x32 texture region (class 0x1D0 from japan).";
            string retail = MainWindow.UniversalFitFailureText(composer, "Artisans", canFindSpace: true);
            Check(retail.StartsWith("This won't fit in Artisans: there is not enough texture space left for its pictures.", StringComparison.Ordinal) &&
                  retail.Contains("press Find space for this object… to see what to remove", StringComparison.Ordinal) &&
                  retail.Contains("remove an object you added to Artisans", StringComparison.Ordinal) &&
                  retail.Contains("add this one to another level", StringComparison.Ordinal) && !retail.Contains("0x", StringComparison.Ordinal),
                $"texture space words for a game's own level: {retail}");
            string built = MainWindow.UniversalFitFailureText(composer, "My Level", canFindSpace: false);
            Check(!built.Contains("Find space", StringComparison.Ordinal) && built.Contains("add it to another level", StringComparison.Ordinal),
                $"a level you build has no Find space: {built}");
            Check(MainWindow.UniversalFitFailureText("Not enough RAM for the level (needs 12 KB).", "Artisans", canFindSpace: true) ==
                  "This won't fit in Artisans: there is not enough game memory.\nUse Find space for this object to compare versions and removal plans.",
                "game memory words are as before");

            // 8. A new object is put on the floor under it, however high the ground lies at the level's corner 0, 0 (a coast's
            // sea reaches it): Random Game's dragons and Return Home stood 472 units under the floor there.
            var corner = SceneDocument.New("Corner");
            AuthoredSurface Raised(float z) => corner.Surfaces[0] with
            {
                Id = Guid.NewGuid().ToString("N"), Vertices = z == 472 ? [new(0, 0, z), new(320, 0, z), new(0, 320, z)] : corner.Surfaces[0].Vertices,
            };
            Invoke(window, "ApplyFreshScene", corner with { Surfaces = [Raised(472), Raised(544), corner.Surfaces[1]] }); Pump();
            var lift = typeof(MainWindow).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(m => m.Name == "ApplyTerrainPlacementLift" && m.GetParameters().Length == 10);
            foreach (string kind in new[] { "Dragon", "Return Home platform", "Sheep" })
            {
                var put = (Vector3f)lift.Invoke(window, [new Vector3f(480, 480, 544), 0x20, 0x4B, 0, 0, 0, 0, kind, "", ""])!;
                Check(put == new Vector3f(480, 480, 544), $"a new {kind} stands on the floor where it is placed ({put})");
            }
            Console.WriteLine($"FIXEDIT_UI_OK checks={checks} evidence={root}");
        }
        finally
        {
            if (window != null) { Set(window, "_allowCloseWithUnsavedTerrain", true); window.Close(); }
            Pump(); Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
        }
    }

    private static void Click(Window dialog, Control control)
    {
        var at = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), dialog)
            ?? throw new InvalidOperationException("Not in the dialog: " + control.Name);
        dialog.MouseMove(at, RawInputModifiers.None); Pump();
        dialog.MouseDown(at, MouseButton.Left, RawInputModifiers.None); Pump();
        dialog.MouseUp(at, MouseButton.Left, RawInputModifiers.None); Pump();
    }

    private static void Press(Window dialog, Key key)
    {
        dialog.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null); Pump();
        dialog.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null); Pump();
    }

    private static void TypeText(Window dialog, string text)
    {
        foreach (char ch in text) { dialog.KeyTextInput(ch.ToString()); Pump(); }
    }

    private static T Get<T>(object o, string n) => (T)o.GetType().GetField(n, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
    private static void Set(object o, string n, object? v) => o.GetType().GetField(n, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(o, v);
    private static object? Invoke(object o, string n, params object?[] a) =>
        o.GetType().GetMethod(n, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(o, a);
    private static void Pump() => Dispatcher.UIThread.RunJobs();
    private static void Complete(Task task)
    {
        DateTime until = DateTime.UtcNow.AddSeconds(30);
        while (!task.IsCompleted) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); }
        task.GetAwaiter().GetResult(); Pump();
    }
}
