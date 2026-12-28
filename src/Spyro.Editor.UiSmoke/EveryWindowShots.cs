using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;

/// <summary>Lab: with <c>SPYRO_UISMOKE_WINDOWS=&lt;folder&gt;</c> every window a UI case opens leaves a picture there (once it stood for a
/// moment, and once more when it closes), to look over all of them at once, as in dark mode.</summary>
internal static class EveryWindowShots
{
    private static int _count;

    internal static void Install()
    {
        if (Environment.GetEnvironmentVariable("SPYRO_UISMOKE_WINDOWS") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            int number = ++_count;
            DispatcherTimer.RunOnce(() => Take(window, folder, $"{number:000}-a"), TimeSpan.FromMilliseconds(350));
            window.Closing += (_, _) => Take(window, folder, $"{number:000}-b");
        }, RoutingStrategies.Direct, handledEventsToo: true);
    }

    private static void Take(Window window, string folder, string name)
    {
        try
        {
            if (!window.IsVisible) return;
            using var image = window.CaptureRenderedFrame();
            image?.Save(Path.Combine(folder, $"{name}-{string.Concat((window.Title ?? "").Where(c => char.IsLetterOrDigit(c) || c == ' ')).Trim()}.png"));
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or ArgumentException) { }
    }
}
