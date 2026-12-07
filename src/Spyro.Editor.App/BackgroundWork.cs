using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Diagnostics;

namespace Spyro.Editor.App;

/// <summary>Work the editor starts and does not wait for (object pictures, lists read off the window's thread, previews),
/// made safe: when it fails, the failure is written to the session log (<see cref="EditorDiagnostics"/>) and said in a
/// plain-words notice, and the editor keeps running. Before (test build 20), a fault in such work was either lost unseen
/// (a list that never filled) or, on the window's thread, closed the editor.
/// <para>A stack overflow can't be caught by any program on .NET: the walks that follow a game's own data (what a
/// creature's code makes, and what that makes) are bounded where they are written instead
/// (<see cref="Spyro.Editor.Core.Spyro2.Spyro2Spyro1Import"/>'s dependency walk, the cause of the owner's crash of
/// 2026-11-24).</para></summary>
internal static class BackgroundWork
{
    /// <summary>Tests: every problem said (heading: words), in order.</summary>
    internal static List<string> ProblemsForTesting { get; } = [];
    /// <summary>Tests: the window the notices belong to (else the app's main window); and true to list them only.</summary>
    internal static MainWindow? OwnerForTesting { get; set; }
    internal static bool QuietForTesting { get; set; }

    /// <summary>Lets <paramref name="task"/> run on unwatched: when it fails, the failure is logged and said (what: the work in a
    /// few words, "making the Spyro 2 object pictures"). A cancelled task says nothing.</summary>
    public static void Forget(this Task task, string what) =>
        task.ContinueWith(t => Report(what, t.Exception!), CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

    /// <summary>Runs <paramref name="work"/> off the window's thread, unwatched (see <see cref="Forget"/>).</summary>
    public static void Run(string what, Func<Task> work) => Task.Run(work).Forget(what);
    public static void Run(string what, Action work) => Task.Run(work).Forget(what);

    /// <summary>An event handler that runs <paramref name="work"/> and says a failure instead of letting it close the editor
    /// (for <c>+= async</c> handlers: an exception out of one reaches the window's thread).</summary>
    public static async Task Guard(string what, Func<Task> work)
    {
        try { await work(); }
        catch (Exception e) when (!IsFatal(e)) { Report(what, e); }
    }

    /// <summary>The failure logged and said. Safe from any thread.</summary>
    public static void Report(string what, Exception exception)
    {
        var e = exception is AggregateException a ? a.Flatten().InnerExceptions.FirstOrDefault() ?? exception : exception;
        if (e is OperationCanceledException) return;
        // Said once: a failure handled on the window's thread comes back later as an unobserved task's (the same exception).
        lock (Reported)
        {
            if (Reported.TryGetValue(e, out _)) return;
            Reported.Add(e, Said);
        }
        try { EditorDiagnostics.RecordException(what, e); } catch (Exception) { /* the notice still goes up */ }
        string heading = Capitalised(what) + " did not finish";
        string words = Words(e);
        lock (ProblemsForTesting) ProblemsForTesting.Add(heading + ": " + words);
        if (QuietForTesting) return;
        try { Dispatcher.UIThread.Post(() => Show(heading, words)); }
        catch (Exception) { /* no window thread (shutting down): logged above */ }
    }

    private static bool _registered;

    /// <summary>Installs the handlers (Program.cs at start; the tests): a failed task nobody waited for is logged and said; a
    /// step on the window's thread that fails (a button's or a list's async handler) is logged and said, and the editor keeps
    /// running; only an error nothing can carry on after still closes it, with its crash report.</summary>
    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Report("some background work", e.Exception);
            e.SetObserved();
        };
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            if (HandleWindowException(e.Exception)) { e.Handled = true; return; }
            EditorDiagnostics.RecordException("a user-interface operation", e.Exception, fatal: true);
        };
    }

    /// <summary>For the window thread's unhandled exceptions (Program.cs): logged and said, and kept from closing the editor,
    /// unless it is one no program can carry on after.</summary>
    public static bool HandleWindowException(Exception exception)
    {
        if (IsFatal(exception)) return false;
        Report("a step in the editor's window", exception);
        return true;
    }

    /// <summary>The exceptions after which nothing can be trusted (the editor then closes, as before, with its crash report).</summary>
    internal static bool IsFatal(Exception e) => e is OutOfMemoryException or InvalidProgramException or AccessViolationException or BadImageFormatException;

    /// <summary>The words of a notice: what went wrong, that the editor kept running, and where the details are.</summary>
    internal static string Words(Exception e)
    {
        string message = e is InvalidDataException or IOException or UnauthorizedAccessException ? e.Message : $"{e.Message} ({e.GetType().Name})";
        return $"{message.TrimEnd('.')}. The editor kept running and nothing you saved was changed: carry on, or try again. " +
            "The details are in the editor's session log.";
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Exception, object> Reported = new();
    private static readonly object Said = new();

    private static string Capitalised(string s) => s.Length == 0 ? "Something" : char.ToUpperInvariant(s[0]) + s[1..];

    private static Window? _open;
    private static StackPanel? _openLines;

    /// <summary>One small window at a time: a second problem while it is open is added to it.</summary>
    private static void Show(string heading, string words)
    {
        var owner = OwnerForTesting ?? (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner == null) return;
        if (_open != null && _openLines != null)
        {
            _openLines.Children.Add(Line(heading, words));
            return;
        }
        var lines = new StackPanel { Spacing = 10 };
        lines.Children.Add(Line(heading, words));
        var ok = new Button { Content = "OK", Name = "BackgroundProblemOk", HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 90 };
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 14, Children = { lines, ok } };
        var window = new Window
        {
            Name = "BackgroundProblem", Title = "Something did not finish", Width = 480, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            Content = new ScrollViewer { MaxHeight = 520, Content = content },
        };
        ok.Click += (_, _) => window.Close();
        window.Closed += (_, _) => { _open = null; _openLines = null; };
        _open = window; _openLines = lines;
        window.Show(owner);
    }

    private static Control Line(string heading, string words) => new StackPanel
    {
        Spacing = 4,
        Children =
        {
            new TextBlock { Text = heading, FontSize = 15, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = words, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(86, 96, 110)) },
        },
    };

    /// <summary>Tests: the notice window open now (null: none).</summary>
    internal static Window? OpenForTesting => _open;
}
