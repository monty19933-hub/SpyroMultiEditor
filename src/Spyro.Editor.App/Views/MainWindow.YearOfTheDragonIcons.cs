using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Pictures of the Year of the Dragon tab's objects, drawn from the game itself
/// (<see cref="YearOfTheDragonModelPictures"/>: each kind's own model with its own pictures from the user's disc, as the
/// Spyro 2 tab draws Spyro 2's), in the view, the Objects list and the Selected box. A kind its area has no model for is
/// drawn from the first area of the game that has one; a kind with no model anywhere (the levels' unseen helpers) gets
/// the Spyro 2 tab's symbol.
/// <para>They are made in the background after an area opens and kept in the project's editor-cache
/// (<c>editor-cache/yotd-icons/v&lt;version&gt;/&lt;level&gt;.&lt;area&gt;-&lt;the level entry's SHA-256&gt;/&lt;class&gt;-p&lt;part&gt;[-&lt;gem light&gt;].png</c>,
/// <c>.none</c> for a kind with no model anywhere), so an area opened again shows them at once. Until a picture is ready
/// the coloured marker shows.</para></summary>
public partial class MainWindow
{
    /// <summary>Pictures by key ("LL.A:class-part[-light]"); null = not made (no disc to make it from).</summary>
    private readonly Dictionary<string, Bitmap?> _yotdIcons = new(StringComparer.Ordinal);
    private readonly HashSet<string> _yotdIconsPending = new(StringComparer.Ordinal);
    private Dictionary<Moby, string> _yotdMarkerIconKeys = new(ReferenceEqualityComparer.Instance);
    private Image? _yotdSelectedPicture;
    private Moby? _yotdSelectedMarker;

    internal int YotdIconsReadyForTesting => _yotdIcons.Count(p => p.Value != null);
    internal int YotdIconsPendingForTesting { get { lock (_yotdIconsPending) return _yotdIconsPending.Count; } }
    internal Bitmap? YotdIconForTesting(Moby marker) => YotdIcon(marker);

    private string YotdIconsRoot => Path.Combine(_workspace.RootPath, "editor-cache", "yotd-icons", $"v{YearOfTheDragonModelPictures.Version}");

    private static string YotdIconFolder(string root, int level, int area) =>
        Path.Combine(root, $"{level:00}.{area}-{YearOfTheDragonLevels.All[level].EntrySha256[..16]}");

    private Bitmap? YotdIcon(Moby marker) =>
        _yotdMarkerIconKeys.TryGetValue(marker, out string? key) && _yotdIcons.TryGetValue(key, out Bitmap? picture) ? picture : null;

    /// <summary>The key of an object's picture: its area, class, part and a gem's light.</summary>
    private static string YotdIconKey(YotdAreaRow area, YotdObjectRow row)
    {
        if (row.ForeignKind is { } foreign) return YotdForeignIconKey(foreign);
        bool gem = row.Kind == "gem";
        var key = gem && Spyro2ModelPictures.GemLight(row.Gems) is { } light ? (row.Class, Spyro2ModelPictures.GemPart(row.Gems), light)
            : (row.Class, row.Part, ((byte R, byte G, byte B)?)null);
        return $"{area.Level:00}.{area.Area}:{YearOfTheDragonModelPictures.FileName(key)}";
    }

    /// <summary>After an area opens: each marker's picture key, and the pictures not made yet made in the background.</summary>
    private void RefreshYotdIcons()
    {
        _yotdViewport.MobyIconSource ??= YotdIcon;
        if (_yotdArea is not { } area || _yotdShown is null) return;
        var keys = new Dictionary<Moby, string>(ReferenceEqualityComparer.Instance);
        // The markers follow the rows (placed objects with their changes, copies, Spyro's start drawn as the start object).
        for (int i = 0; i < _yotdRows.Count && i < _yotdMarkers.Count; i++)
            keys[_yotdMarkers[i]] = YotdIconKey(area, _yotdRows[i].Class < 0 ? _yotdRows[i] with { Class = YearOfTheDragonAreaData.StartClass } : _yotdRows[i]);
        _yotdMarkerIconKeys = keys;
        if (_yotdSource is not { } source) return;
        List<string> wanted;
        lock (_yotdIconsPending)
        {
            wanted = [.. keys.Values.Distinct().Where(k => !_yotdIcons.ContainsKey(k) && !_yotdIconsPending.Contains(k))];
            foreach (string key in wanted) _yotdIconsPending.Add(key);
        }
        if (wanted.Count == 0) return;
        string root = YotdIconsRoot;
        Task.Run(() => MakeYotdIcons(source, area, wanted, root)).Forget("making the Year of the Dragon object pictures");
    }

    /// <summary>Finds or draws the pictures (off the window's thread) and shows them when ready.</summary>
    private async Task MakeYotdIcons(IYotdSource source, YotdAreaRow area, List<string> wanted, string root)
    {
        var made = new List<(string Key, Bitmap? Picture, bool NoModel)>();
        foreach (string key in wanted)
        {
            try { made.Add(MakeYotdIcon(source, area, key, root)); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // A picture that can't be made keeps its marker; nothing is left to fail unseen in the background.
                EditorDiagnostics.RecordAction("Year of the Dragon object picture not made", $"{key}: {e.Message}");
                made.Add((key, null, false));
            }
            // Show them in batches so the first appear quickly.
            if (made.Count >= 24) { await Show([.. made]); made.Clear(); }
        }
        await Show(made);

        async Task Show(List<(string Key, Bitmap? Picture, bool NoModel)> batch) => await Dispatcher.UIThread.InvokeAsync(() =>
        {
            lock (_yotdIconsPending)
                foreach (var (key, picture, noModel) in batch)
                {
                    _yotdIcons[key] = picture ?? (noModel ? YotdSymbol(key) : null);
                    _yotdIconsPending.Remove(key);
                }
            _yotdViewport.InvalidateVisual();
            RefreshYotdListPictures();
            if (_yotdSelectedPicture != null && _yotdSelectedMarker != null && YotdIcon(_yotdSelectedMarker) is { } selected)
            { _yotdSelectedPicture.Source = selected; _yotdSelectedPicture.IsVisible = true; }
        });
    }

    /// <summary>One picture: from the cache, or drawn and kept there. NoModel: no model for it anywhere (a symbol then).</summary>
    private static (string Key, Bitmap? Picture, bool NoModel) MakeYotdIcon(IYotdSource source, YotdAreaRow area, string key, string root)
    {
        if (key.StartsWith("F:", StringComparison.Ordinal)) return MakeYotdForeignIcon(source, key, root);
        string name = key[(key.IndexOf(':') + 1)..];
        // Spyro's start is always shown with the start's flag.
        if (Convert.ToInt32(name.Split('-')[0], 16) == YearOfTheDragonAreaData.StartClass) return (key, null, true);
        string folder = YotdIconFolder(root, area.Level, area.Area);
        string png = Path.Combine(folder, name + ".png"), none = Path.Combine(folder, name + ".none");
        if (!File.Exists(png) && !File.Exists(none) && source.Disc != null)
        {
            Directory.CreateDirectory(folder);
            string[] bits = name.Split('-');
            int cls = Convert.ToInt32(bits[0], 16), part = int.Parse(bits[1][1..]);
            (byte, byte, byte)? light = bits.Length > 2 ? (Convert.ToByte(bits[2][..2], 16), Convert.ToByte(bits[2][2..4], 16), Convert.ToByte(bits[2][4..6], 16)) : null;
            if (source.Picture(area, cls, part, light) is { } pixels)
                TerrainTexturePngWriter.WriteRgbaAsync(png, YearOfTheDragonModelPictures.Size, YearOfTheDragonModelPictures.Size, pixels).GetAwaiter().GetResult();
            else File.WriteAllText(none, "no model");
        }
        return (key, File.Exists(png) ? new Bitmap(png) : null, File.Exists(none));
    }

    /// <summary>The symbol of a kind with no model anywhere (the Spyro 2 tab's): a flag for Spyro's start, a gear for the
    /// rest (the levels' controllers, triggers and cameras).</summary>
    private static Bitmap? YotdSymbol(string key)
    {
        string name = key[(key.IndexOf(':') + 1)..];
        int cls = Convert.ToInt32(name.Split('-')[0], 16);
        string kind = cls == YearOfTheDragonAreaData.StartClass ? "flag" : "gear";
        lock (Spyro2Symbols)
        {
            if (Spyro2Symbols.TryGetValue(kind, out var known)) return known;
            var bitmap = new RenderTargetBitmap(new Avalonia.PixelSize(Spyro2ModelPictures.Size, Spyro2ModelPictures.Size));
            using (var context = bitmap.CreateDrawingContext()) DrawSpyro2Symbol(context, kind, Spyro2ModelPictures.Size);
            Spyro2Symbols[kind] = bitmap;
            return bitmap;
        }
    }

    /// <summary>The Objects list's rows already on screen get their pictures as they are made.</summary>
    private void RefreshYotdListPictures()
    {
        if (_yotdObjectList == null) return;
        foreach (var container in _yotdObjectList.GetRealizedContainers())
            if (container is ListBoxItem listItem && listItem.DataContext is YotdObjectListItem item && listItem.GetLogicalDescendants().OfType<Image>().FirstOrDefault() is { } image)
                image.Source = YotdIcon(item.Marker);
    }
}
