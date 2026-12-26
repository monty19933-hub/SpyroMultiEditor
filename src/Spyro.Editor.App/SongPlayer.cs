using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Spyro.Editor.App;

/// <summary>Plays a WAV file for the user to listen to in the editor.</summary>
internal interface ISongPlayer : IDisposable
{
    /// <summary>Starts a WAV file (one playing before stops). Null, or in words why this computer can't play it.</summary>
    string? Play(string wavePath);
    void Stop();
    bool Playing { get; }
    /// <summary>A file played to its end (raised on any thread; not for <see cref="Stop"/>).</summary>
    event Action? Ended;
}

/// <summary>The players each system has of its own, so the editor needs no sound library: macOS's afplay, Windows's own
/// PlaySound, and on other systems paplay or aplay where one of them is installed.</summary>
internal static class SongPlayers
{
    /// <summary>Tests: a player that makes no sound (null: the system's own).</summary>
    internal static Func<ISongPlayer>? ForTesting;

    internal static ISongPlayer New()
    {
        if (ForTesting != null) return ForTesting();
        if (OperatingSystem.IsWindows()) return new WindowsSongPlayer();
        if (OperatingSystem.IsMacOS()) return new ProgramSongPlayer("/usr/bin/afplay");
        foreach (string program in new[] { "paplay", "aplay" })
            foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                if (File.Exists(Path.Combine(folder, program))) return new ProgramSongPlayer(Path.Combine(folder, program));
        return new ProgramSongPlayer("");
    }

    internal const string CannotPlay = "The song can't be played here on this computer. Save it as a WAV file and play that instead.";
}

/// <summary>Plays with a small program of the system's; stopping ends only the one this player started.</summary>
internal sealed class ProgramSongPlayer(string program) : ISongPlayer
{
    private readonly Lock _gate = new();
    private Process? _process;

    public event Action? Ended;
    public bool Playing { get { lock (_gate) return _process != null; } }

    public string? Play(string wavePath)
    {
        Stop();
        if (program.Length == 0) return SongPlayers.CannotPlay;
        var start = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(wavePath);
        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.Exited += (_, _) =>
        {
            lock (_gate)
            {
                if (_process != process) return;
                _process = null;
            }
            process.Dispose();
            Ended?.Invoke();
        };
        lock (_gate)
        {
            try { process.Start(); _process = process; return null; }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException) { process.Dispose(); return SongPlayers.CannotPlay; }
        }
    }

    public void Stop()
    {
        Process? process;
        lock (_gate) (process, _process) = (_process, null);
        if (process == null) return;
        try { process.Kill(); process.WaitForExit(2000); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }   // it had just ended
        process.Dispose();
    }

    public void Dispose() => Stop();
}

/// <summary>Plays with Windows's own PlaySound.</summary>
internal sealed class WindowsSongPlayer : ISongPlayer
{
    private const uint Async = 0x1, NoDefault = 0x2, FileName = 0x20000;
    private const int WaveHeader = 44, BytesPerSecond = Spyro.Editor.Core.Music.XaAudio.SampleRate * 4;
    private readonly Lock _gate = new();
    private Timer? _end;

    public event Action? Ended;
    public bool Playing { get { lock (_gate) return _end != null; } }

    public string? Play(string wavePath)
    {
        Stop();
        // (PlaySound does not say when it is done: the file's length does.)
        double seconds = Math.Max(0, new FileInfo(wavePath).Length - WaveHeader) / (double)BytesPerSecond;
        if (!PlaySound(wavePath, 0, Async | NoDefault | FileName)) return SongPlayers.CannotPlay;
        lock (_gate)
        {
            Timer? mine = null;
            _end = mine = new Timer(_ =>
            {
                lock (_gate)
                {
                    if (_end != mine) return;
                    _end = null;
                }
                mine!.Dispose();
                Ended?.Invoke();
            }, null, TimeSpan.FromSeconds(seconds + 0.5), Timeout.InfiniteTimeSpan);
        }
        return null;
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_end == null) return;
            _end.Dispose();
            _end = null;
        }
        PlaySound(null, 0, 0);
    }

    public void Dispose() => Stop();

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string? sound, nint module, uint flags);
}
