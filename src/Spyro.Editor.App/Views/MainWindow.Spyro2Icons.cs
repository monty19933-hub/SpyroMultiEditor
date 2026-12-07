using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>Pictures of the Spyro 2 tab's objects, drawn from the games (<see cref="Spyro2ModelPictures"/>: each kind's own
/// model with its own pictures, from the user's discs), in the view, the Objects list, the Selected box and the Add Object
/// window, as Spyro the Dragon's tab shows its icons.
/// <para>A kind is drawn from its own level's model; a kind its level registers no model for, from the first level that
/// does (<see cref="Spyro2ModelPictures.ModelLevels"/>); the gem holder whose model is shared, as the gem it holds; Spyro the
/// Dragon's objects from their Spyro the Dragon models (with your Spyro the Dragon disc open), its gems as the Spyro 2 gems
/// they become. A kind with no model anywhere on the disc (the levels' controllers and triggers) gets a small symbol.</para>
/// <para>They are made in the background after a level opens (or the Add Object window lists another level's kinds) and
/// kept in the project's editor-cache (<c>editor-cache/spyro2-icons/v&lt;version&gt;/&lt;level&gt;-&lt;its data's
/// SHA-256&gt;/&lt;class&gt;-p&lt;part&gt;[-&lt;gem light&gt;].png</c>, <c>.none</c> for a kind with no model anywhere;
/// <c>spyro1/&lt;level&gt;-&lt;class&gt;.png</c> for Spyro the Dragon's), so a level opened again shows them at once. Until a
/// picture is ready the coloured marker shows. Nothing of the games is in the editor itself.</para></summary>
public partial class MainWindow
{
    /// <summary>Pictures by key ("LL:class-part[-light]", "S1:level:class"); null = not made (no disc to make it from).</summary>
    private readonly Dictionary<string, Bitmap?> _spyro2Icons = new(StringComparer.Ordinal);
    private readonly HashSet<string> _spyro2IconsPending = new(StringComparer.Ordinal);
    private Dictionary<Moby, string> _spyro2MarkerIconKeys = new(ReferenceEqualityComparer.Instance);
    private Image? _spyro2SelectedPicture;
    private string? _spyro2SelectedPictureKey;
    /// <summary>The Add Object window's list while it is open (its rows get their pictures as they are made).</summary>
    private ListBox? _spyro2AddObjectList;
    private static Dictionary<int, int>? _spyro2ModelLevels;
    private static readonly object Spyro2ModelLevelsGate = new();
    private static readonly Dictionary<string, Bitmap> Spyro2Symbols = new(StringComparer.Ordinal);

    /// <summary>Tests: pictures made or found so far, and those still being made.</summary>
    internal int Spyro2IconsReadyForTesting => _spyro2Icons.Count(p => p.Value != null);
    internal int Spyro2IconsPendingForTesting { get { lock (_spyro2IconsPending) return _spyro2IconsPending.Count; } }
    internal Bitmap? Spyro2IconForTesting(Moby marker) => Spyro2Icon(marker);

    private string Spyro2IconsRoot => Path.Combine(_workspace.RootPath, "editor-cache", "spyro2-icons", $"v{Spyro2ModelPictures.Version}");
    private string Spyro2IconFolder(Spyro2Level level) => Path.Combine(Spyro2IconsRoot, $"{level.Index:00}-{level.DataSha256[..16]}");

    /// <summary>The key of a Spyro 2 kind's picture in a level.</summary>
    private static string Spyro2KindIconKey(int level, int cls, int gems, int part, bool gem) =>
        $"{level:00}:{Spyro2ModelPictures.FileName(Spyro2ModelPictures.KeyFor(cls, gems, part, gem))}";

    /// <summary>The key of a Spyro the Dragon kind's picture (its source level's key, or "" for a shared model).</summary>
    private static string Spyro1KindIconKey(string sourceLevel, int cls) => $"S1:{(sourceLevel.Length == 0 ? "-" : sourceLevel)}:{cls:X3}";

    /// <summary>The key of a row's picture (null: Spyro's start).</summary>
    private string? Spyro2IconKey(Spyro2ObjectRow row)
    {
        if (row.Class < 0 || _spyro2Level is not { } row0) return null;
        // (An extra homeworld's place shows its template's pictures: the same models.)
        var open = Spyro2LevelOf(row0.Index) is { } here ? row0 with { Index = here.TemplateIndex } : row0;
        if (row.Spyro1Id is int id)
        {
            // Spyro the Dragon's gems become Spyro 2 gems of their value; its other kinds keep its look.
            if (row.Kind == "gem" && Spyro2ModelPictures.GemLight(row.Gems) != null) return Spyro2KindIconKey(open.Index, 1, row.Gems, 0, gem: true);
            var placed = CurrentSpyro2Edits()?.FromSpyro1?.Objects.FirstOrDefault(o => o.Id == id);
            return placed == null ? null : Spyro1KindIconKey(placed.SourceLevel, row.Class);
        }
        int level = row.ImportId != null ? row.SourceLevel : open.Index;
        if (level < 0 || level >= Spyro2Levels.Count) return null;
        return Spyro2KindIconKey(level, row.Class, row.Gems, row.Part, row.Kind == "gem");
    }

    private Bitmap? Spyro2Icon(Moby marker) =>
        _spyro2MarkerIconKeys.TryGetValue(marker, out string? key) && _spyro2Icons.TryGetValue(key, out Bitmap? picture) ? picture : null;

    internal Bitmap? Spyro2Icon(Spyro2ObjectRow row) => Spyro2IconKey(row) is { } key ? Spyro2IconByKey(key) : null;

    private Bitmap? Spyro2IconByKey(string key) => _spyro2Icons.TryGetValue(key, out Bitmap? picture) ? picture : null;

    /// <summary>After the rows change: each marker's picture key, and the pictures not made yet made in the background.</summary>
    private void RefreshSpyro2Icons()
    {
        _spyro2Viewport.MobyIconSource ??= Spyro2Icon;
        var keys = new Dictionary<Moby, string>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < _spyro2Rows.Count && i < _spyro2Markers.Count; i++)
            if (Spyro2IconKey(_spyro2Rows[i]) is { } key) keys[_spyro2Markers[i]] = key;
        _spyro2MarkerIconKeys = keys;
        QueueSpyro2Icons(keys.Values);
    }

    /// <summary>Makes (in the background) the pictures of these keys not made or being made yet.</summary>
    private void QueueSpyro2Icons(IEnumerable<string> keys)
    {
        if (_spyro2Source == null) return;
        // Without the disc (a made-up game in tests) only pictures already in the cache are shown.
        Spyro2Disc? disc = _spyro2Source.Disc;
        List<string> wanted;
        lock (_spyro2IconsPending)
        {
            wanted = [.. keys.Distinct().Where(k => !_spyro2Icons.ContainsKey(k) && !_spyro2IconsPending.Contains(k))];
            foreach (string key in wanted) _spyro2IconsPending.Add(key);
        }
        if (wanted.Count == 0) return;
        string root = Spyro2IconsRoot;
        UniversalSourceLibrary? spyro1 = wanted.Any(k => k.StartsWith("S1:", StringComparison.Ordinal)) ? Spyro2Spyro1Library() : null;
        Task.Run(() => MakeSpyro2Icons(disc, spyro1, wanted, root)).Forget("making the Spyro 2 object pictures");
    }

    /// <summary>Finds or draws the pictures (off the window's thread), group by group, and shows each group's as it is ready.</summary>
    private async Task MakeSpyro2Icons(Spyro2Disc? disc, UniversalSourceLibrary? spyro1, List<string> wanted, string root)
    {
        var models = new Dictionary<int, Spyro2Models?>();
        Spyro2Models? ModelsOf(int level)
        {
            if (disc == null) return null;
            if (!models.TryGetValue(level, out var m))
            {
                try { m = Spyro2Models.Read(disc, Spyro2Levels.All[level]); }
                catch (Exception e) when (e is IOException or InvalidDataException) { m = null; }
                models[level] = m;
            }
            return m;
        }
        foreach (var group in wanted.GroupBy(k => k.StartsWith("S1:", StringComparison.Ordinal) ? "S1" : k[..2]))
        {
            var made = new List<(string Key, Bitmap? Picture, bool NoModel)>();
            foreach (string key in group)
            {
                try { made.Add(MakeSpyro2Icon(key, disc, spyro1, root, ModelsOf)); }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    // A picture that can't be made keeps its marker; nothing is left to fail unseen in the background.
                    EditorDiagnostics.RecordAction("Spyro 2 object picture not made", $"{key}: {e.Message}");
                    made.Add((key, null, false));
                }
            }
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                lock (_spyro2IconsPending)
                    foreach (var (key, picture, noModel) in made)
                    {
                        // A kind with no model anywhere gets a symbol instead of its dot.
                        _spyro2Icons[key] = picture ?? (noModel ? Spyro2Symbol(key) : null);
                        _spyro2IconsPending.Remove(key);
                    }
                _spyro2Viewport.InvalidateVisual();
                RefreshSpyro2ListPictures();
                if (_spyro2SelectedPicture != null && _spyro2SelectedPictureKey != null && _spyro2Icons.TryGetValue(_spyro2SelectedPictureKey, out var selected))
                { _spyro2SelectedPicture.Source = selected; _spyro2SelectedPicture.IsVisible = selected != null; }
            });
        }
    }

    /// <summary>One picture: from the cache, or drawn and kept there. NoModel: no model for it anywhere (a symbol then).</summary>
    private static (string Key, Bitmap? Picture, bool NoModel) MakeSpyro2Icon(string key, Spyro2Disc? disc, UniversalSourceLibrary? spyro1, string root, Func<int, Spyro2Models?> modelsOf)
    {
        string png, none;
        if (key.StartsWith("S1:", StringComparison.Ordinal))
        {
            // "S1:<source>:<class>" (a Year of the Dragon kind's source is "yotd:<kind>": the class follows the last colon).
            int last = key.LastIndexOf(':');
            string sourcePart = key[3..last], classPart = key[(last + 1)..];
            string source = sourcePart == "-" ? "" : sourcePart;
            int cls = Convert.ToInt32(classPart, 16);
            string folder = Path.Combine(root, "spyro1");
            png = Path.Combine(folder, $"{sourcePart.Replace(':', '-')}-{classPart}.png"); none = Path.ChangeExtension(png, ".none");
            if (!File.Exists(png) && !File.Exists(none) && spyro1 != null)
            {
                Directory.CreateDirectory(folder);
                var (package, vram) = Spyro2Spyro1Import.Model(spyro1, cls, source);
                if (Spyro2ModelPictures.RenderSpyro1(package, vram) is { } pixels) Write(png, pixels);
                else File.WriteAllText(none, "no model");
            }
            return (key, File.Exists(png) ? new Bitmap(png) : null, File.Exists(none));
        }
        int level = int.Parse(key[..2]);
        string name = key[3..];
        string levelFolder = Path.Combine(root, $"{level:00}-{Spyro2Levels.All[level].DataSha256[..16]}");
        png = Path.Combine(levelFolder, name + ".png"); none = Path.Combine(levelFolder, name + ".none");
        if (!File.Exists(png) && !File.Exists(none) && disc != null)
        {
            Directory.CreateDirectory(levelFolder);
            var (cls, part, light) = ParseSpyro2IconKey(name);
            if (Spyro2ModelPictures.Render(level, cls, part, light, modelsOf, ModelLevels(disc)) is { } pixels) Write(png, pixels);
            else File.WriteAllText(none, "no model");
        }
        return (key, File.Exists(png) ? new Bitmap(png) : null, File.Exists(none));

        static void Write(string path, Rgba32[] pixels) =>
            TerrainTexturePngWriter.WriteRgbaAsync(path, Spyro2ModelPictures.Size, Spyro2ModelPictures.Size, pixels).GetAwaiter().GetResult();
    }

    /// <summary>Where each class's model is in the game (read once a session, off the window's thread).</summary>
    private static Dictionary<int, int> ModelLevels(Spyro2Disc disc)
    {
        lock (Spyro2ModelLevelsGate) return _spyro2ModelLevels ??= Spyro2ModelPictures.ModelLevels(disc);
    }

    private static (int Class, int Part, (byte R, byte G, byte B)? Light) ParseSpyro2IconKey(string name)
    {
        string[] bits = name.Split('-');
        int cls = Convert.ToInt32(bits[0], 16), part = int.Parse(bits[1][1..]);
        (byte, byte, byte)? light = bits.Length > 2 ? (Convert.ToByte(bits[2][..2], 16), Convert.ToByte(bits[2][2..4], 16), Convert.ToByte(bits[2][4..6], 16)) : null;
        return (cls, part, light);
    }

    /// <summary>The symbol of a kind with no model anywhere: a gear for a level's controllers, a flag for markers, a
    /// dashed ring for the rest (triggers and other unseen helpers), on a dark badge like the editor's own markers.</summary>
    private static Bitmap? Spyro2Symbol(string key)
    {
        if (key.StartsWith("S1:", StringComparison.Ordinal)) return null;
        var (cls, _, _) = ParseSpyro2IconKey(key[3..]);
        string name = Spyro2Classes.Find(cls).Name.ToLowerInvariant();
        string kind = name.Contains("controller") ? "gear" : name.Contains("marker") ? "flag" : "trigger";
        lock (Spyro2Symbols)
        {
            if (Spyro2Symbols.TryGetValue(kind, out var known)) return known;
            var bitmap = new RenderTargetBitmap(new PixelSize(Spyro2ModelPictures.Size, Spyro2ModelPictures.Size));
            using (var context = bitmap.CreateDrawingContext()) DrawSpyro2Symbol(context, kind, Spyro2ModelPictures.Size);
            Spyro2Symbols[kind] = bitmap;
            return bitmap;
        }
    }

    private static void DrawSpyro2Symbol(DrawingContext context, string kind, double size)
    {
        var centre = new Point(size / 2, size / 2);
        double r = size * 0.25; // smaller than a model's picture: an unseen helper
        context.DrawEllipse(new SolidColorBrush(Color.FromArgb(235, 34, 42, 54)), new Pen(new SolidColorBrush(Color.FromArgb(235, 226, 232, 240)), size * 0.045), centre, r, r);
        var ink = new SolidColorBrush(Color.FromRgb(236, 240, 245));
        var pen = new Pen(ink, size * 0.06, lineCap: PenLineCap.Round);
        switch (kind)
        {
            case "gear":
            {
                double outer = r * 0.62, inner = r * 0.44;
                var gear = new StreamGeometry();
                using (var g = gear.Open())
                {
                    for (int k = 0; k < 16; k++)
                    {
                        double a = k * Math.PI / 8, rr = k % 2 == 0 ? outer : inner;
                        var p1 = new Point(centre.X + rr * Math.Cos(a - 0.17), centre.Y + rr * Math.Sin(a - 0.17));
                        var p2 = new Point(centre.X + rr * Math.Cos(a + 0.17), centre.Y + rr * Math.Sin(a + 0.17));
                        if (k == 0) g.BeginFigure(p1, true); else g.LineTo(p1);
                        g.LineTo(p2);
                    }
                    g.EndFigure(true);
                }
                context.DrawGeometry(ink, null, gear);
                context.DrawEllipse(new SolidColorBrush(Color.FromRgb(34, 42, 54)), null, centre, r * 0.2, r * 0.2);
                break;
            }
            case "flag":
            {
                var pole = new Point(centre.X - r * 0.35, centre.Y + r * 0.6);
                context.DrawLine(pen, pole, new Point(pole.X, centre.Y - r * 0.62));
                var flag = new StreamGeometry();
                using (var g = flag.Open())
                {
                    g.BeginFigure(new Point(pole.X, centre.Y - r * 0.6), true);
                    g.LineTo(new Point(centre.X + r * 0.55, centre.Y - r * 0.35));
                    g.LineTo(new Point(pole.X, centre.Y - r * 0.08));
                    g.EndFigure(true);
                }
                context.DrawGeometry(new SolidColorBrush(Color.FromRgb(255, 140, 0)), null, flag);
                break;
            }
            default:
            {
                var dashed = new Pen(ink, size * 0.05, new DashStyle([1.6, 1.4], 0), PenLineCap.Round);
                context.DrawEllipse(null, dashed, centre, r * 0.58, r * 0.58);
                context.DrawEllipse(ink, null, centre, r * 0.16, r * 0.16);
                break;
            }
        }
    }

    /// <summary>A small picture for the Objects list (its place kept while there is none, so the names line up) and the
    /// Selected box (hidden while there is none).</summary>
    private static Image Spyro2PictureImage(Bitmap? picture, double size, string? name = null, bool keepPlace = false) => new()
    {
        Name = name, Source = picture, Width = size, Height = size, IsVisible = keepPlace || picture != null,
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
    };

    /// <summary>The Objects list's and the Add Object window's rows already on screen get their pictures as they are made.</summary>
    private void RefreshSpyro2ListPictures()
    {
        foreach (var list in new[] { _spyro2ObjectList, _spyro2AddObjectList })
        {
            if (list == null) continue;
            foreach (var container in list.GetRealizedContainers())
                if (container is ListBoxItem listItem && listItem.GetLogicalDescendants().OfType<Image>().FirstOrDefault() is { } image)
                {
                    if (listItem.DataContext is Spyro2ObjectListItem item) image.Source = Spyro2Icon(item.Row);
                    else if (listItem.DataContext is Spyro2PictureListItem pictured && pictured.Key != null) image.Source = Spyro2IconByKey(pictured.Key);
                }
        }
    }

    /// <summary>A list row with a picture: its words and its picture's key (null: none).</summary>
    private Avalonia.Controls.Templates.FuncDataTemplate<Spyro2PictureListItem> Spyro2PictureRowTemplate(double size) =>
        new((item, _) => item == null ? new TextBlock() : new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6,
            Children =
            {
                Spyro2PictureImage(item.Key == null ? null : Spyro2IconByKey(item.Key), size, keepPlace: true),
                new TextBlock { Text = item.Text, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center },
            }
        });
}

/// <summary>A row of the Spyro 2 Objects list: its words, its object and its marker in the view.</summary>
internal sealed record Spyro2ObjectListItem(string Text, Spyro2ObjectRow Row, Moby Marker)
{
    public override string ToString() => Text;
}

/// <summary>A row of a list that shows a kind's picture (the Add Object window): its words and its picture's key.</summary>
internal sealed record Spyro2PictureListItem(string Text, string? Key)
{
    public override string ToString() => Text;
}
