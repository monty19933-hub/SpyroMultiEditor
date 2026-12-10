using Avalonia.Controls;
using Avalonia.Interactivity;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Scene;

/// <summary>Lab steps of helper fixedit (2026-12-10), film lab only: where Return to Entry puts the Game Camera in every
/// level of the three tabs (entrysurvey).</summary>
internal static partial class ShowcaseFilm
{
    private static bool FixEdit(string step)
    {
        switch (step)
        {
            case "entrysurvey": EntrySurvey(); return true;
            case "skysurvey": SkySurvey(); return true;
            case "artisansfit": ArtisansFit(); return true;
            case "artisanscrate": ArtisansCrate(); return true;
            default: return false;
        }
    }

    /// <summary>Every level of the tabs named in SHOWCASE_GAMES (1,2,3): open it, Game Camera, Return to Entry; one line each
    /// with the entry pose, how far the camera stepped back and where it looks. "FAULT" marks a camera on the start itself.</summary>
    private static void EntrySurvey()
    {
        string games = Env("SHOWCASE_GAMES", "1,2,3");
        string only = Env("SHOWCASE_LEVELS", "");
        bool Wanted(string name) => only.Length == 0 || only.Split(',').Contains(name, StringComparer.OrdinalIgnoreCase);
        void Line(string game, string name, EditorViewport view)
        {
            if (Env("SHOWCASE_SHOTS", "") == "1") ShotRaw(0.04, $"{game} {name}: Return to Entry");
            var s = view.CaptureGameCameraEntrySnapshotForTesting();
            var cam = typeof(EditorViewport).GetField("_flyCamera", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(view)!;
            double Prop(string n) => (double)cam.GetType().GetProperty(n)!.GetValue(cam)!;
            double back = Math.Sqrt(Math.Pow(s.CameraX - s.FocusX, 2) + Math.Pow(s.CameraY - s.FocusY, 2));
            bool fault = s.PoseAvailable && back < 1;
            Say($"ENTRY {game} | {name} | pose {s.PoseAvailable} {s.Source} | focus ({s.FocusX:0},{s.FocusY:0},{s.FocusZ:0}) yaw {s.YawByte} | " +
                $"back {s.AppliedBehind:0.0}/{s.DesiredBehind:0.0} group {s.CollisionGroup} | camera yaw {Prop("Yaw"):0.000} pitch {Prop("Pitch"):0.000}" +
                (fault ? " | FAULT" : s.PoseAvailable && s.AppliedBehind + 0.5 < s.DesiredBehind ? " | SHORT" : ""));
            if (s.PoseAvailable && view.Geometry?.NativeTerrainOcclusion is { } occ && s.DesiredBehind > 0)
            {
                var d = FlyInLandingEditorControl.HeadingByteToWorldDirection(s.YawByte);
                double rise = s.DesiredBehind * Math.Tan(EditorViewport.NativeEntryCameraElevationRaw * Math.Tau / 4096.0);
                int steps = (int)Math.Ceiling(s.DesiredBehind / 16.0), lastGroup = -2; double lastFloor = double.NaN;
                for (int k = 0; k <= steps; k++)
                {
                    double b = s.DesiredBehind * k / steps;
                    bool ok = occ.TryResolveGroup(s.FocusX - d.X * b, s.FocusY - d.Y * b, s.FocusZ + rise * k / steps, out int g, out _, out double fz);
                    if (!ok) { Say($"    ray {b:0}: no floor"); break; }
                    if (g != lastGroup && lastGroup != -2) Say($"    ray {b:0}: group {lastGroup} -> {g}, floor {lastFloor:0.0} -> {fz:0.0} (jump {fz - lastFloor:0.0})");
                    lastGroup = g; lastFloor = fz;
                }
            }
        }
        if (games.Contains('1'))
        {
            foreach (var level in Get<LevelCatalog>(_w, "_retailCatalog").Levels.Where(l => Wanted(l.DisplayName)).ToList())
            {
                Try("s1 " + level.DisplayName, () =>
                {
                    OpenSpyro1(level.Key);
                    var view = Get<EditorViewport>(_w, "_viewport");
                    view.SetViewMode(ViewportViewMode.Fly3D); Settle(4);
                    Invoke(_w, "RunContextualViewportAction"); Settle(6);
                    Line("S1", level.DisplayName, view);
                });
            }
        }
        if (games.Contains('2'))
        {
            ToGame(EditorGame.Spyro2);
            if (Get<ISpyro2Source?>(_w, "_spyro2Source")?.Disc == null) { var c = (Task)Invoke(_w, "ChooseSpyro2DiscAsync")!; WaitFor(() => c.IsCompleted, 600); }
            foreach (var level in Get<ISpyro2Source>(_w, "_spyro2Source").Levels.Where(l => Wanted(l.Name)).ToList())
            {
                Try("s2 " + level.Name, () =>
                {
                    OpenSpyro2(level.Name);
                    var view = Get<EditorViewport>(_w, "_spyro2Viewport");
                    view.SetViewMode(ViewportViewMode.Fly3D); Settle(4);
                    Find<Button>(_w, "Spyro2FitAll").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(6);
                    Line("S2", level.Name, view);
                });
            }
        }
        if (games.Contains('3'))
        {
            ToGame(EditorGame.YearOfTheDragon);
            MainWindow.YotdNoticeAnswerForTesting ??= (_, _, _) => 0;
            if (Get<IYotdSource?>(_w, "_yotdSource") == null || !Get<IYotdSource>(_w, "_yotdSource").Areas.Any()) { var c = (Task)Invoke(_w, "ChooseYotdDiscAsync")!; WaitFor(() => c.IsCompleted, 600); }
            foreach (var area in Get<IYotdSource>(_w, "_yotdSource").Areas.Where(a => a.Main && Wanted(a.Name)).ToList())
            {
                Try("y3 " + area.Name, () =>
                {
                    OpenYotd(area.Name);
                    var view = Get<EditorViewport>(_w, "_yotdViewport");
                    view.SetViewMode(ViewportViewMode.Fly3D); Settle(4);
                    Find<Button>(_w, "YotdFitAll").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(6);
                    Line("Y3", area.Name, view);
                });
            }
        }
    }

    /// <summary>Look › Sky on every tab: each other sky tried on the levels in SHOWCASE_SKY_S1 / _S2 / _Y3 (names), one "SKY" line
    /// per refusal with the words the user sees (a sky that goes in is put back).</summary>
    private static void SkySurvey()
    {
        static IEnumerable<string> Names(string env, string fallback) => Env(env, fallback).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var name in Names("SHOWCASE_SKY_S1", "Town Square,Artisans,Sunny Flight"))
        {
            var level = Get<LevelCatalog>(_w, "_retailCatalog").Levels.First(l => l.DisplayName == name);
            OpenSpyro1(level.Key);
            var mode = Get<ComboBox>(_w, "_skyboxModeBox");
            var donor = Get<ComboBox>(_w, "_skyboxDonorBox");
            var apply = Get<Button>(_w, "_skyboxSaveButton");
            var reset = Get<Button>(_w, "_skyboxResetButton");
            int ok = 0;
            for (int i = 0; i < donor.ItemCount; i++)
            {
                mode.SelectedIndex = IndexOf(mode, "another level"); Settle(4);
                donor.SelectedIndex = i; Settle(6);
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(6); WaitIdle();
                string st = Status1();
                if (st.StartsWith("Sky saved", StringComparison.Ordinal) || st.StartsWith("Saved", StringComparison.Ordinal)) { ok++; if (reset.IsEnabled) { reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(6); WaitIdle(); } }
                else Say($"SKY S1 | {name} <- {donor.Items[i]} | {st}");
            }
            Say($"SKY S1 | {name} | {ok} of {donor.ItemCount} went in");
        }
        foreach (var name in Names("SHOWCASE_SKY_S2", ""))
        {
            OpenSpyro2(name);
            var level = Spyro.Editor.Core.Spyro2.Spyro2Levels.All.First(l => l.Name == name);
            var rows = _w.Spyro2SkyChoices(level);
            var status = Find<TextBlock>(_w, "Spyro2Status");
            int ok = 0;
            foreach (var row in rows.Where(r => r.Spyro2Level != null || r.YotdLevel != null || r.Spyro1Level != null))
            {
                var t = _w.ChooseSpyro2SkyAsync(level, row); WaitFor(() => t.IsCompleted, 300); Settle(2);
                string st = status.Text ?? "";
                if (st.Contains(" keeps its sky", StringComparison.Ordinal) || st.Contains("can't come in", StringComparison.Ordinal)) Say($"SKY S2 | {name} <- {row.Text} | {st}");
                else ok++;
            }
            Say($"SKY S2 | {name} | {ok} went in");
        }
        foreach (var name in Names("SHOWCASE_SKY_Y3", ""))
        {
            OpenYotd(name);
            var level = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevels.All.First(l => l.Name == name);
            var rows = _w.YotdSkyChoices(level);
            var status = Find<TextBlock>(_w, "YotdStatus");
            int ok = 0;
            foreach (var row in rows.Where(r => r.Game != null))
            {
                var t = _w.ChooseYotdSkyAsync(level, row); WaitFor(() => t.IsCompleted, 300); Settle(2);
                string st = status.Text ?? "";
                if (st.Contains(" keeps its sky", StringComparison.Ordinal) || st.Contains("can't come in", StringComparison.Ordinal) || st.Contains("could not be read", StringComparison.Ordinal)) Say($"SKY Y3 | {name} <- {row.Text} | {st}");
                else ok++;
            }
            Say($"SKY Y3 | {name} | {ok} went in");
        }
    }

    /// <summary>Artisans' texture room (the tutorial's Crash crate): the app's own source library and special objects, the exact
    /// dry run of Add Object for the crate alone and after Spyro 2's orb and the Japanese sign, and the level's texture-room
    /// numbers (free, protected, unknown nonzero bytes).</summary>
    private static void ArtisansFit()
    {
        string key = Env("SHOWCASE_FIT_LEVEL", "artisans");
        OpenSpyro1(key);
        var workspace = Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(_w, "_workspace");
        Spyro.Editor.Core.Universal.UniversalJapaneseDiscLocator.Configure(workspace, _jpDisc);
        Spyro.Editor.Core.Crash.CrashWarpedDiscLocator.Configure(workspace, _crashDisc);
        Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(workspace, _s2);
        var catalog = Get<LevelCatalog>(_w, "_retailCatalog");
        var level = catalog.FindByKey(key)!;
        var lib = (Spyro.Editor.Core.Universal.UniversalSourceLibrary)Invoke(_w, "NewSourceLibrary", _usa, catalog)!;
        var japanese = Invoke(_w, "ResolveUniversalJapaneseSource");
        var special = (Func<string, Spyro.Editor.Core.Universal.UniversalSpecialAsset?>?)Invoke(_w, "UniversalSpecials", japanese, lib);
        var entries = Spyro.Editor.Core.Universal.UniversalSpecialCatalog.Entries(true, true, false)
            .Concat((IEnumerable<Spyro.Editor.Core.Universal.UniversalMobyCatalogEntry>)Invoke(_w, "ObjectiveEntries", lib)!)
            .Concat((IEnumerable<Spyro.Editor.Core.Universal.UniversalMobyCatalogEntry>)Invoke(_w, "PowerEntries", lib)!).ToList();
        Say("specials: " + string.Join(" | ", entries.Select(e => e.Name)));
        Spyro.Editor.Core.Universal.UniversalMobyVariant V(string name) => entries.First(e => e.Name == name).Default;
        int slot = 0;
        Spyro.Editor.Core.Universal.UniversalMobyPlacement P(string name, int dx) => new(V(name).SourceLevelKey, V(name).SourceRow, (5312 + dx) * 16, 3100 * 16, 560 * 16,
            SpecialId: Spyro.Editor.Core.Universal.UniversalSpecialCatalog.SpecialIdForClass(V(name).ClassId) ?? (V(name).SourceLevelKey == Spyro.Editor.Core.Objectives.ObjectiveCollectibles.SourceKey ? Spyro.Editor.Core.Objectives.ObjectiveCollectibles.OrbId : null),
            Text: ["SIGN"], EditorId: Guid.NewGuid().ToString("N"), PersistentSlot: slot++);
        foreach (var combo in Env("SHOWCASE_FIT_COMBOS", "Crash crate;Orb (Spyro 2),Crash crate;Sign,Crash crate;Orb (Spyro 2),Sign;Orb (Spyro 2),Sign,Crash crate").Split(';'))
        {
            slot = 0;
            var placements = combo.Split(',').Select((n, i) => P(n, i * 40)).ToList();
            var (result, error) = Spyro.Editor.Core.Universal.UniversalMobyCatalogBuilder.DryRun(lib, level, placements, special);
            Say($"FIT {level.DisplayName} | {combo} | {(error == null ? "fits" : "REFUSED: " + error)}");
            if (result != null) Say($"    vram used {result.VramBytesUsed:N0}; classes {string.Join(", ", result.Classes.Select(c => c.ToString()[..Math.Min(120, c.ToString().Length)]))}");
        }
        var report = Spyro.Editor.Core.Analysis.NativeTexturePageOwnershipScanner.Scan(_usa, level);
        var alloc = new Spyro.Editor.Core.Universal.UniversalVramAllocator(report.ProtectedRanges.Select(r => (r.Offset, r.Length)));
        Say($"VRAM {level.DisplayName}: free {alloc.FreeBytes:N0}, known owned {report.KnownOwnedByteCount:N0}, unknown nonzero {report.UnknownNonZeroByteCount:N0} in {report.UnknownNonZeroRegionCount} regions, protected {report.ProtectedByteCount:N0}, closure {report.AllConsumerClosureComplete}");
        for (int prow = 0; prow < 2; prow++)
            for (int pcol = 0; pcol < 8; pcol++)
            {
                int free = 0;
                for (int y = prow * 256; y < prow * 256 + 256; y++)
                    for (int x = pcol * 128; x < pcol * 128 + 128; x++) if (alloc.IsFree(y * 1024 + x, 1)) free++;
                Say($"    page col {pcol} half {prow}: free {free:N0}");
            }
        foreach (var (w, h) in new[] { (16, 16), (16, 32), (32, 32), (64, 32), (32, 64), (8, 8) })
        {
            var c = alloc.Clone(); int n = 0; List<string> at = [];
            while (c.Rectangle(w, h) is { } r) { n++; if (at.Count < 12) at.Add($"({r.X},{r.Y})"); }
            Say($"    slots {w}x{h} bytes: {n} at {string.Join(" ", at)}");
        }
        foreach (var scope in report.Scopes) Say("    scope " + scope);
        foreach (var sample in report.UnknownNonZeroRangeSamples.Take(40)) Say("    unknown " + sample);
    }

    /// <summary>The tutorial's Artisans as a person does it: Spyro 2's orb and the Japanese sign placed from Add Object, then the
    /// Crash crate picked; its fit words logged ("CRATE ...") and filmed.</summary>
    private static void ArtisansCrate()
    {
        _chapter = "fix7";
        OpenLevel1("Artisans", "artisans");
        var view = View1();
        Tap(Get<TabItem>(_w, "_modernObjectWorkspaceTab"), 0.4);
        var entry = Entry(view) ?? throw new InvalidOperationException("no entry");
        var workspace = Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(_w, "_workspace");
        Spyro.Editor.Core.Universal.UniversalJapaneseDiscLocator.Configure(workspace, _jpDisc);
        Spyro.Editor.Core.Crash.CrashWarpedDiscLocator.Configure(workspace, _crashDisc);
        var orbAt = Ahead(entry, 275, -105);
        var signAt = Ahead(entry, 280, 110);
        var libButton = Find<Button>(_w, "UniversalMobyLibraryButton");
        var lib = OpenLibrary(libButton);
        TypeInto(Find<TextBox>(lib, "UniversalMobySearch"), "orb"); Settle(10);
        if (!(PickEntry(lib, "Orb", 0.5) && PlaceIn(lib, view, orbAt.X, orbAt.Y, entry.Z))) { Say("ORB NOT ADDED"); CloseLibrary(lib); }
        lib = OpenLibrary(Find<Button>(_w, "UniversalAddSignButton"));
        if (!(PickEntry(lib, "Sign", 0.5) && PlaceIn(lib, view, signAt.X, signAt.Y, entry.Z))) { Say("SIGN NOT ADDED"); CloseLibrary(lib); }
        lib = OpenLibrary(libButton);
        TypeInto(Find<TextBox>(lib, "UniversalMobySearch"), "crate"); Settle(8);
        bool ok = PickEntry(lib, "Crash crate", 3.0);
        Say("CRATE " + (ok ? "fits" : "refused") + ": " + Find<TextBlock>(lib, "UniversalMobyFitText").Text?.Replace("\n", " / "));
        CloseLibrary(lib);
    }
}
