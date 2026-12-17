using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Objects of Spyro the Dragon and Spyro 2 on the Year of the Dragon tab: Add Object's "From Spyro the Dragon" and
/// "From Spyro 2" lists (each kind with its picture, the level's kind whose job it does, or why it can't come in), their
/// rows and markers, and their pictures. The work is <see cref="YearOfTheDragonForeignWriter"/>'s; the discs are the other
/// tabs' (Spyro the Dragon's disc, the Spyro 2 tab's disc).</summary>
public partial class MainWindow
{
    /// <summary>Markers of objects of other games are numbered from here.</summary>
    private const int YotdForeignMarkerBase = 200000;
    /// <summary>Tests: the kind Add Object adds (a <see cref="YotdForeignKind.Key"/>), checked before
    /// <see cref="YotdAddObjectChoiceForTesting"/>; null leaves it to the window or that hook.</summary>
    internal static Func<string?>? YotdForeignChoiceForTesting;
    /// <summary>The lists Add Object puts above the game's own areas.</summary>
    private static readonly (YotdForeignGame Game, string Label)[] YotdForeignLists =
        [(YotdForeignGame.SpyroTheDragon, "From Spyro the Dragon"), (YotdForeignGame.Spyro2, "From Spyro 2: Ripto's Rage!")];

    private readonly object _yotdForeignGate = new();
    private string? _yotdSpyro2DiscPath;
    private Spyro2Disc? _yotdSpyro2Disc;

    /// <summary>Notes the other games' discs as their tabs have them (UI thread).</summary>
    private void NoteYotdForeignDiscs()
    {
        NoteSpyro2Spyro1Disc();
        string path = Spyro2DiscLocator.Find(_workspace);
        lock (_yotdForeignGate)
            if (path != _yotdSpyro2DiscPath) { _yotdSpyro2DiscPath = path; _yotdSpyro2Disc = null; }
    }

    /// <summary>The other games' discs (made once, on whichever thread first needs them).</summary>
    private YotdForeignSources YotdForeignSourcesNow()
    {
        UniversalSourceLibrary? spyro1 = null;
        try { spyro1 = Spyro2Spyro1Library(); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { EditorDiagnostics.RecordException("Year of the Dragon: Spyro the Dragon disc", e); }
        Spyro2Disc? spyro2;
        lock (_yotdForeignGate)
        {
            if (_yotdSpyro2Disc == null && !string.IsNullOrEmpty(_yotdSpyro2DiscPath) && Spyro2DiscLocator.IsUsable(_yotdSpyro2DiscPath))
            {
                try { _yotdSpyro2Disc = new Spyro2Disc(_yotdSpyro2DiscPath); }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { EditorDiagnostics.RecordException("Year of the Dragon: Spyro 2 disc", e); }
            }
            spyro2 = _yotdSpyro2Disc;
        }
        return new(spyro1, spyro2);
    }

    /// <summary>The open area's objects of other games, as rows.</summary>
    private static IEnumerable<YotdObjectRow> YotdForeignRows(YotdAreaEdits? edits)
    {
        foreach (var o in edits?.Foreign ?? [])
        {
            var kind = YearOfTheDragonForeign.Find(o.Kind);
            string name = kind is null ? $"Object of another game ({o.Kind})" : Spyro.Editor.Core.Powers.YotdPowers.IsPower(o.Kind) ? Spyro.Editor.Core.Powers.YotdPowers.Words(o) : $"{kind.Name} (from {kind.GameName})";
            yield return new YotdObjectRow(YotdForeignMarkerBase + o.Id, kind?.SourceClass ?? 0, name, kind?.KindWord ?? "other", o.Position, o.Heading,
                YearOfTheDragonForeign.Gems(o), ForeignId: o.Id, ForeignKind: o.Kind);
        }
    }

    /// <summary>Adds an object of another game beside the selected object (or Spyro's start), as Add Object does.</summary>
    internal void AddYotdForeign(string key, Vector3f? at = null, int heading = 0, int? gemValue = null, string? signText = null)
    {
        if (_yotdSource == null || _yotdArea is not { } here || _yotdShown == null) return;
        if (YearOfTheDragonForeign.Find(key) is not { } kind) { _yotdStatus.Text = "The editor does not know that kind."; return; }
        IReadOnlyList<YotdForeignChoice> choices;
        try { choices = _yotdSource.ForeignChoices(here); }
        catch (Exception e) when (e is IOException or InvalidDataException) { _ = ShowYotdNoticeAsync("That can't go in", e.Message); return; }
        if ((choices.FirstOrDefault(c => c.Kind.Key == key)?.Refusal ?? YotdObjectiveRefusal(key, here) ?? YotdMetalChestRefusal(key, here)) is { } why) { _ = ShowYotdNoticeAsync("That can't go in", why); return; }
        var near = YotdRow(_yotdViewport.SelectedMoby) ?? _yotdRows.FirstOrDefault(r => r.Index == YotdStartMarker) ?? _yotdRows.FirstOrDefault();
        var place = at ?? YotdBeside(near?.Position ?? _yotdShown.Start);
        RememberYotdUndo();
        var added = EditCurrentYotdArea().AddForeign(key, place, heading, gemValue);
        added.SignText = signText;
        GroundYotd(new YearOfTheDragonArea(YearOfTheDragonLevels.All[here.Level], here.Area), id => id == $"foreign:{added.Id}");
        RebuildYotdRows();
        if (!YotdChangeFits()) return;
        YotdChanged();
        RefreshYotdPanels();
        if (_yotdMarkers.FirstOrDefault(m => m.Index == YotdForeignMarkerBase + added.Id) is { } marker) { _yotdViewport.FocusMobys([marker]); ShowYotdSelection(marker); }
        _yotdStatus.Text = $"Added the {kind.Name} from {kind.GameName}: drag it where you want it." + (kind.Role == YotdForeignRole.Objective ? " " + YotdObjectiveTotalsWords() : "");
    }

    /// <summary>Add Object's list for another game: its kinds with pictures, each with the job it does here or why not.</summary>
    private void FillYotdForeignList(ListBox list, TextBlock note, YotdAreaRow here, YotdForeignGame game, Action<IReadOnlyList<YotdForeignChoice>> shown)
    {
        note.Text = "Reading what this level can take…";
        list.ItemsSource = null;
        var source = _yotdSource;
        if (source == null) return;
        string? snapshot = game == YotdForeignGame.SpyroTheDragon && _bonusDiscs != default ? _yotdEdits.ToJson() : null;
        Task.Run(() =>
        {
            IReadOnlyList<YotdForeignChoice> all;
            try
            {
                all = source.ForeignChoices(here);
                if (snapshot != null && source.Disc is { } disc && all.Any(c => CrossoverBonus.IsBonus(c.Kind)))
                {
                    var level = YearOfTheDragonLevels.All[here.Level];
                    var foreign = source.Foreign;
                    // Check on a private copy. Some levels have a donor but too little model memory.
                    YotdForeignChoice Fit(YotdForeignChoice c)
                    {
                        if (!c.CanAdd || !CrossoverBonus.IsBonus(c.Kind)) return c;
                        var trial = YotdEdits.FromJson(snapshot);
                        trial.For(new YearOfTheDragonArea(level, here.Area)).AddForeign(c.Kind.Key, new(4096, 4096, 64), 0);
                        return c with { Refusal = YearOfTheDragonExport.CampaignRefusal(disc, level, trial, foreign) };
                    }
                    all = [.. all.Select(Fit)];
                }
            }
            catch (Exception e) when (e is IOException or InvalidDataException) { Dispatcher.UIThread.Post(() => note.Text = e.Message); return; }
            var choices = all.Where(c => c.Kind.Game == game).OrderBy(c => c.Refusal != null).ThenBy(c => c.Kind.Role).ToList();
            Dispatcher.UIThread.Post(() =>
            {
                shown(choices);
                var pictures = new List<Image>();
                list.ItemsSource = choices.Select(c =>
                {
                    var image = new Image { Width = 32, Height = 32 };
                    pictures.Add(image);
                    string job = c.DonorClass == 0 ? "scenery" : $"does a {c.DonorName.ToLowerInvariant()}'s job";
                    return new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 8,
                        Children = { image, new TextBlock { Text = $"{c.Kind.Name}  ({c.Kind.KindWord}, {job}){(c.Refusal != null ? "  — can't come in" : "")}", VerticalAlignment = VerticalAlignment.Center } },
                    };
                }).ToList();
                var refused = YearOfTheDragonForeign.Refused.Where(r => r.Game == game).Select(r => $"{r.Name}: {r.Reason}");
                note.Text = $"These come in with {(game == YotdForeignGame.SpyroTheDragon ? "Spyro the Dragon's" : "Spyro 2's")} look and do the job of one of {here.LevelName}'s own kinds (its code does the work). Not offered — " + string.Join(" ", refused);
                string root = YotdIconsRoot;
                var sources = source.Foreign;
                Task.Run(() =>
                {
                    for (int i = 0; i < choices.Count; i++)
                    {
                        string? png = YotdForeignPicture(choices[i].Kind, sources, root);
                        if (png == null) continue;
                        int k = i;
                        Dispatcher.UIThread.Post(() => { try { pictures[k].Source = new Bitmap(png); } catch (Exception e) when (e is IOException or ArgumentException) { } });
                    }
                }).Forget("drawing the other games' object pictures");
            });
        }).Forget("listing the other games' objects for Year of the Dragon");
    }

    /// <summary>The picture of a kind of another game (drawn once into the editor's cache; null: no disc or no model).</summary>
    private static string? YotdForeignPicture(YotdForeignKind kind, YotdForeignSources? sources, string root)
    {
        string folder = Path.Combine(root, "foreign");
        string png = Path.Combine(folder, kind.Key.Replace(':', '-') + ".png"), none = Path.ChangeExtension(png, ".none");
        if (File.Exists(png)) return png;
        if (File.Exists(none) || sources == null) return null;
        try
        {
            Rgba32[]? pixels = null;
            if (kind.Game == YotdForeignGame.SpyroTheDragon && sources.Spyro1 is { } lib)
            {
                int cls = kind.SourceClass;
                string level = CrossoverBonus.IsBonus(kind) ? kind.SourceLevel : kind.Role == YotdForeignRole.Gem ? "" : Spyro2Spyro1Import.ModelLevel(lib, cls) ?? "";
                if (level.Length > 0 || Spyro2Spyro1Import.IsShared(lib, cls))
                {
                    var (package, vram) = Spyro2Spyro1Import.Model(lib, cls, level);
                    pixels = Spyro2ModelPictures.RenderSpyro1(package, vram);
                }
            }
            else if (kind.Game == YotdForeignGame.Spyro2 && sources.Spyro2 is { } disc)
                pixels = Spyro2ModelPictures.Render(Spyro2Models.Read(disc, Spyro2Levels.Find(kind.SourceLevel)), kind.SourceClass, kind.Part);
            else return null;
            Directory.CreateDirectory(folder);
            if (pixels == null) { File.WriteAllText(none, "no model"); return null; }
            TerrainTexturePngWriter.WriteRgbaAsync(png, Spyro2ModelPictures.Size, Spyro2ModelPictures.Size, pixels).GetAwaiter().GetResult();
            return png;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            EditorDiagnostics.RecordAction("Year of the Dragon: picture of another game's object not made", $"{kind.Key}: {e.Message}");
            return null;
        }
    }

    /// <summary>A marker's picture key for an object of another game.</summary>
    private static string YotdForeignIconKey(string kind) => "F:" + kind;

    /// <summary>A marker's picture of an object of another game (see <see cref="MakeYotdIcon"/>).</summary>
    private static (string Key, Bitmap? Picture, bool NoModel) MakeYotdForeignIcon(IYotdSource source, string key, string root)
    {
        var kind = YearOfTheDragonForeign.Find(key[2..]);
        string? png = kind == null ? null : YotdForeignPicture(kind, source.Foreign, root);
        return (key, png != null ? new Bitmap(png) : null, false);
    }

    /// <summary>The Selected box's line for an object of another game: what it is and does.</summary>
    private void AddYotdForeignLine(YotdObjectRow row)
    {
        if (_yotdSelectedLines == null || row.ForeignKind is not { } key || YearOfTheDragonForeign.Find(key) is not { } kind) return;
        if (row.ForeignId is int id && CrossoverBonus.IsBonus(kind) && kind.SourceClass == CrossoverBonus.Sign)
        {
            _yotdSelectedLines.Children.Add(SignEditor("Yotd", CurrentYotdEdits()?.ForeignObject(id).SignText, message =>
            {
                RememberYotdUndo();
                EditCurrentYotdArea().ForeignObject(id).SignText = message;
                YotdChanged();
                _yotdStatus.Text = message == null ? "Automatic hint restored." : "Sign hint updated.";
            }));
            return;
        }
        _yotdSelectedLines.Children.Add(Spyro2Line(kind.Description, true));
    }
}
