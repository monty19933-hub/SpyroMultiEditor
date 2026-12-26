using System.Diagnostics;

/// <summary>How long a test waits for the window: its seconds by the clock, and longer while a busy machine gives this process
/// little processor time (it may use as many seconds of that), but never past the longest (five minutes). What is waited for
/// is still required: a wait that runs out fails the test.</summary>
internal sealed class WaitLimit(double seconds, double longest = WaitLimit.Longest)
{
    internal const double Longest = 300;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly TimeSpan _start = Used();

    internal bool Over => IsOver(seconds, longest, _clock.Elapsed.TotalSeconds, (Used() - _start).TotalSeconds);

    internal static bool IsOver(double seconds, double longest, double clock, double processor) =>
        clock > longest || clock > seconds && processor > seconds;

    private static TimeSpan Used() { using var self = Process.GetCurrentProcess(); return self.TotalProcessorTime; }

    public override string ToString() => $"{_clock.Elapsed.TotalSeconds:0} s waited, {(Used() - _start).TotalSeconds:0} s of processor time";
}
