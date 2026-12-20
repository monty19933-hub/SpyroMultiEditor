using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Spyro.Editor.App.Views;

public sealed partial class MainWindow
{
    // All three generators run their per-level passes before their campaign checks.
    // Estimate the former from this run. Checks and retries can take quite different times.
    internal sealed class CampaignProgress : IDisposable
    {
        private readonly int total;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly TextBlock title = new() { FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        private readonly ProgressBar bar = new() { Height = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly TextBlock timing = new() { TextWrapping = TextWrapping.Wrap };
        private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly Button action;
        private readonly Func<string?>? detail;
        private Window? dialog;
        private bool stopping, checking;
        private TimeSpan? expected;
        internal TextBlock Text { get; }

        internal CampaignProgress(MainWindow owner, string prefix, string game, int count, string hint,
            bool show, Action? stop = null, Func<string?>? status = null)
        {
            total = Math.Max(1, count);
            detail = status;
            title.Text = $"Preparing {game}";
            string name = prefix + "RandomGame";
            title.Name = name + "ProgressHeading";
            timing.Name = name + "ProgressTime";
            bar.Name = name + "ProgressBar";
            bar.Maximum = total;
            Text = new TextBlock { Name = name + "ProgressText", Text = "Choosing level types, terrain and music…",
                TextWrapping = TextWrapping.Wrap, MaxLines = 4, TextTrimming = TextTrimming.CharacterEllipsis };
            action = NewButton(stop == null ? "Hide progress" : "Stop After This Level");
            action.Name = name + (stop == null ? "Hide" : "Stop");
            if (!show) return;
            var note = new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap, FontSize = 13, Opacity = .85 };
            action.HorizontalAlignment = HorizontalAlignment.Right;
            action.Click += (_, _) =>
            {
                if (stop == null) { Dispose(); return; }
                if (stopping || checking) return;
                stopping = true;
                action.IsEnabled = false;
                action.Content = "Stopping after this level…";
                expected = null;
                stop();
                Update();
            };
            var content = new StackPanel { Margin = new Thickness(22), Spacing = 12,
                Children = { title, bar, timing, Text, note, action } };
            dialog = new Window { Name = name + "Progress", Title = game + " · Random Game", Width = 490,
                SizeToContent = SizeToContent.Height, CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
            dialog.Closed += (_, _) => { timer.Stop(); dialog = null; };
            Update();
            timer.Tick += (_, _) => Update();
            dialog.Show(owner);
            timer.Start();
        }

        internal void Begin(int number, string level)
        {
            int finished = Math.Clamp(number - 1, 0, total - 1);
            bar.Value = finished;
            title.Text = $"{number} of {total}  ·  {level}";
            expected = Estimate(clock.Elapsed, finished, total);
            Update();
        }

        internal static TimeSpan? Estimate(TimeSpan elapsed, int finished, int count) =>
            finished >= 2 && finished < count ? elapsed * ((double)count / finished) : null;

        internal void CheckCampaign()
        {
            if (stopping) return;
            checking = true;
            expected = null;
            title.Text = "Checking the campaign";
            bar.Value = total;
            bar.IsIndeterminate = dialog != null;
            if (detail == null) action.IsVisible = false;
            Update();
        }

        private void Update()
        {
            var elapsed = clock.Elapsed;
            string time = $"Elapsed   {(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}";
            if (expected is { } end && end > elapsed)
            {
                double left = (end - elapsed).TotalMinutes;
                time += left < 1 ? "    ·    Under a minute of level generation left" :
                    $"    ·    About {Math.Ceiling(left):0} min of level generation left";
            }
            timing.Text = time;
            if (detail?.Invoke() is { Length: > 0 } text) Text.Text = text;
        }

        public void Dispose()
        {
            timer.Stop();
            bar.IsIndeterminate = false;
            dialog?.Close();
            dialog = null;
        }
    }
}
