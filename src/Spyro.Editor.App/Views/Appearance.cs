using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Spyro.Editor.Core.Persistence;

namespace Spyro.Editor.App.Views;

/// <summary>The editor light or dark (☰ › Dark Mode, remembered). Every window is written in light colours; in dark mode each
/// brush set on a control is replaced by its dark counterpart as it is set, and put back when the editor turns light again, so
/// a card needs no thought for it. What a colour becomes follows from what it is for: a light surface turns dark, dark text
/// turns light, a line turns to a dark line; strong colours (Create BIN's blue, a badge) stay. A colour that IS what is shown
/// (Spyro's skin, a tile's tint) is set with <see cref="Real(Color)"/> and never changed.</summary>
internal static class Appearance
{
    /// <summary>The brushes of colours that are shown for themselves (samples): the same in both modes.</summary>
    private static readonly ConditionalWeakTable<IBrush, object?> Reals = new();
    /// <summary>The brushes of dark mode, each with the one it stands for.</summary>
    private static readonly ConditionalWeakTable<IBrush, IBrush> Darks = new();
    private static IBrush? Own(object? brush) => brush is IBrush b ? Darks.TryGetValue(b, out var own) ? own : b : null;
    /// <summary>Whether a brush stands for another in dark mode.</summary>
    internal static bool IsDark(object? brush) => brush is IBrush b && Darks.TryGetValue(b, out _);
    private static SolidColorBrush DarkFor(Color color, IBrush own) { var brush = new SolidColorBrush(color, own.Opacity); Darks.Add(brush, own); return brush; }

    private enum Use { Surface, Text, Line }

    /// <summary>The colours with a use; a control shares them with its base types (one property for Panel, Border, Button…).</summary>
    private static readonly (StyledProperty<IBrush?> Property, Use Use)[] Painted =
    [
        (Border.BackgroundProperty, Use.Surface), (TextElement.ForegroundProperty, Use.Text), (Border.BorderBrushProperty, Use.Line),
        (Shape.FillProperty, Use.Surface), (Shape.StrokeProperty, Use.Line),
    ];

    private const string FileName = "appearance.json";
    private static readonly ConditionalWeakTable<TopLevel, object?> Open = new();
    private static bool _installed;

    /// <summary>Tests: the folder the choice is kept in.</summary>
    internal static string? FolderForTesting { get; set; }
    private static string Folder => FolderForTesting ?? ReleaseProjectBootstrap.Current?.UserData.SettingsPath ?? EditorUserDataLayout.CreateDefault().SettingsPath;

    public static bool Dark { get; private set; }

    /// <summary>What lies under everything in dark mode.</summary>
    internal static readonly Color DarkPage = Color.FromRgb(23, 27, 33);

    /// <summary>A brush for a colour that is shown for itself.</summary>
    public static IBrush Real(Color color) { var brush = new SolidColorBrush(color); Reals.Add(brush, null); return brush; }

    public static FluentTheme Theme() => new()
    {
        Palettes =
        {
            [ThemeVariant.Dark] = new ColorPaletteResources
            {
                Accent = Color.FromRgb(58, 132, 216), RegionColor = DarkPage,
                AltHigh = Color.FromRgb(20, 24, 29), AltMedium = Color.FromArgb(153, 20, 24, 29), AltMediumHigh = Color.FromArgb(204, 20, 24, 29), AltMediumLow = Color.FromArgb(102, 20, 24, 29), AltLow = Color.FromArgb(51, 20, 24, 29),
                // (What the theme greys out is darker than what can be pressed; frames of boxes are quiet.)
                BaseLow = Color.FromArgb(26, 255, 255, 255), BaseMediumLow = Color.FromArgb(84, 255, 255, 255), BaseMedium = Color.FromArgb(140, 255, 255, 255),
                ChromeLow = Color.FromRgb(29, 34, 41), ChromeMediumLow = Color.FromRgb(38, 44, 53), ChromeMedium = Color.FromRgb(42, 49, 58), ChromeHigh = Color.FromRgb(96, 107, 121),
            },
        },
    };

    /// <summary>Called once by the app before its first window: the choice of last time, and the watch over brushes.</summary>
    public static void Install()
    {
        Dark = Read();
        if (Application.Current is { } app) app.RequestedThemeVariant = Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        if (_installed) return;
        _installed = true;
        foreach (var (property, use) in Painted)
            property.Changed.AddClassHandler<StyledElement>((element, e) =>
            {
                if (e.Priority == BindingPriority.LocalValue && (Dark || IsDark(e.NewValue))) Paint(element, property, use);
            });
        // Text is set before it stands anywhere: once it does, what lies under it decides. (And what was put away while the mode changed.)
        Control.LoadedEvent.AddClassHandler<Control>((control, _) =>
        {
            if (control is TopLevel top) Open.AddOrUpdate(top, null);
            Repaint(control);
            if (control is TextBlock { Inlines.Count: > 0 } text) foreach (var run in text.Inlines) Repaint(run);
        }, RoutingStrategies.Direct, handledEventsToo: true);
    }

    /// <summary>Turns every open window light or dark, and remembers it.</summary>
    /// <returns>Why it could not be remembered (null: it is).</returns>
    public static string? Set(bool dark)
    {
        Dark = dark;
        if (Application.Current is { } app) app.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        foreach (var top in Open.Select(p => p.Key).ToList())
        {
            // (Backgrounds before what stands on them: a parent comes before its children.)
            HashSet<object> done = [];
            foreach (var element in top.GetSelfAndLogicalDescendants().OfType<StyledElement>().Concat(top.GetSelfAndVisualDescendants()))
                if (done.Add(element)) { Repaint(element); (element as Visual)?.InvalidateVisual(); }
        }
        try
        {
            Directory.CreateDirectory(Folder);
            string path = System.IO.Path.Combine(Folder, FileName);
            File.WriteAllText(path + ".tmp", dark ? "{\"dark\":true}" : "{\"dark\":false}");
            File.Move(path + ".tmp", path, overwrite: true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message; }
    }

    private static bool Read()
    {
        try
        {
            string path = System.IO.Path.Combine(Folder, FileName);
            if (!File.Exists(path)) return false;
            using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            return json.RootElement.TryGetProperty("dark", out var dark) && dark.ValueKind == System.Text.Json.JsonValueKind.True;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException) { return false; }
    }

    private static void Repaint(StyledElement element)
    {
        foreach (var (property, use) in Painted)
            if (element.IsSet(property) && element.GetDiagnostic(property).Priority == BindingPriority.LocalValue) Paint(element, property, use);
        if (element.Resources is ResourceDictionary { Count: > 0 } own) Repaint(own);
    }

    private static void Paint(StyledElement element, StyledProperty<IBrush?> property, Use use)
    {
        var now = element.GetValue(property);
        var own = Own(now);
        if (own is not ISolidColorBrush { Color: var color } || Reals.TryGetValue(own, out _)) return;
        var wanted = !Dark ? color : use switch
        {
            Use.Surface => Surface(color),
            Use.Line => Line(color),
            _ => TextOn(color, Under(element)),
        };
        if (wanted == color) { if (!ReferenceEquals(now, own)) element.SetValue(property, own); }
        else if (ReferenceEquals(now, own) || (now as ISolidColorBrush)?.Color != wanted) element.SetValue(property, DarkFor(wanted, own));
    }

    /// <summary>The colours a button has under the pointer, which it keeps as resources of its own.</summary>
    private static void Repaint(ResourceDictionary resources)
    {
        foreach (var (key, value) in resources.ToList())
        {
            if (key is not string name || value is not ISolidColorBrush brush) continue;
            var own = Own(value);
            if (own is not ISolidColorBrush { Color: var color } || Reals.TryGetValue(own, out _)) continue;
            var wanted = !Dark ? color : name.Contains("Foreground", StringComparison.Ordinal) ? TextOn(color, null) : name.Contains("Border", StringComparison.Ordinal) ? Line(color) : Surface(color);
            if (wanted != brush.Color) resources[key] = wanted == color ? own : DarkFor(wanted, own);
        }
    }

    /// <summary>What an element stands on, as dark mode shows it.</summary>
    internal static Color? Under(StyledElement element)
    {
        for (var at = element; at != null; at = at.Parent ?? (at as Visual)?.GetVisualParent() as StyledElement)
            if (at.IsSet(Border.BackgroundProperty) && at.GetValue(Border.BackgroundProperty) is ISolidColorBrush { Color.A: > 200, Opacity: > 0.8 } brush)
                return Darks.TryGetValue(brush, out _) || Reals.TryGetValue(brush, out _) ? brush.Color : Surface(brush.Color);
        return null;
    }

    /// <summary>For what a control draws itself: the brush of a colour as the editor is now.</summary>
    public static IBrush SurfaceNow(Color color) => new SolidColorBrush(Dark ? Surface(color) : color);
    public static IBrush LineNow(Color color) => new SolidColorBrush(Dark ? Line(color) : color);
    public static IBrush TextNow(Color color) => new SolidColorBrush(Dark ? TextOn(color, null) : color);

    // ---- What a colour becomes ----
    /// <summary>A light surface in the dark: white cards lie a little above the page, grey ones (buttons) stand out from them, tinted
    /// ones (a notice, what is chosen) keep a trace of their colour.</summary>
    internal static Color Surface(Color color)
    {
        var (h, s, l) = Hsl(color); if (l < 0.6 || color.A == 0) return color;
        double chroma = Chroma(color), below = 1 - l;
        if (chroma > 0.05) return Of(color.A, h, Math.Min(0.55, 0.28 + 1.2 * chroma), 0.17 + 0.18 * Math.Min(1, chroma + below));
        return Of(color.A, 214, 0.17, below <= 0.045 ? 0.155 - 1.1 * below : 0.215 + 0.55 * (below - 0.045));
    }

    internal static Color Line(Color color)
    {
        var (h, s, l) = Hsl(color); if (color.A == 0) return color;
        double chroma = Chroma(color);
        if (l < 0.5) return chroma > 0.15 ? Of(color.A, h, Math.Min(s, 0.6), 0.55) : Of(color.A, 214, 0.15, 0.45);
        return chroma > 0.1 ? Of(color.A, h, 0.4, 0.4) : Of(color.A, 214, 0.17, 0.22 + 0.35 * (1 - l));
    }

    /// <summary>Text: its own colour or that turned light, whichever reads better on what it stands on (null: the page).</summary>
    internal static Color TextOn(Color color, Color? under)
    {
        var (h, s, l) = Hsl(color); if (l >= 0.75 || color.A == 0) return color;
        var light = Of(color.A, h, Math.Min(s, 0.75), 0.97 - 0.68 * l); var on = under ?? DarkPage;
        return Contrast(color, on) >= Contrast(light, on) ? color : light;
    }

    internal static double Contrast(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
        static double Linear(byte v) => v / 255.0 is var x && x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
    }

    private static double Chroma(Color c) => (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B))) / 255.0;
    private static (double H, double S, double L) Hsl(Color color) { var c = color.ToHsl(); return (c.H, c.S, c.L); }
    private static Color Of(byte a, double h, double s, double l) => new HslColor(a / 255.0, h, s, l).ToRgb();
}
