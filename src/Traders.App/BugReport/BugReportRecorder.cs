using Traders.App.Audio;
using Traders.App.Timing;

namespace Traders.App.BugReport;

/// <summary>A key of the game pressed or released: display frame, retrace, PIT clocks of the host, scancode.</summary>
public readonly record struct KeyChange(long Frame, long Retrace, long Clocks, byte Scancode, bool Down);

/// <summary>
/// What a bug report tells about the time before it (#486), kept in memory while the game runs: the pictures of the last ten seconds,
/// the keys of the last minutes, the sound log, the program's messages. Only reads: it copies the shown picture and compares the held
/// keys after an update of the host (<see cref="HostLoop.Update"/>); the game knows nothing of it. All memory of the pictures and keys
/// is taken at the start.
/// </summary>
/// <param name="shown">The picture on the screen.</param>
/// <param name="messages">The program's messages (the host writes them there).</param>
public sealed class BugReportRecorder(Func<ShownPicture> shown, RecentLines messages)
{
    /// <summary>Host time between two pictures (four per second) and pictures kept (ten seconds).</summary>
    public const long PictureClocks = HostClock.PitHz / 4;
    public const int PictureCount = 40;

    /// <summary>Host time the keys and the sound log go back.</summary>
    public static readonly TimeSpan Past = TimeSpan.FromMinutes(5);

    private const int KeyCount = 8192;
    private readonly ReportPicture[] _pictures = [.. Enumerable.Range(0, PictureCount).Select(_ => new ReportPicture())];
    private readonly KeyChange[] _keys = new KeyChange[KeyCount];
    private readonly bool[] _held = new bool[256], _now = new bool[256];
    private readonly RecentLines _soundLines = new(2000);
    private SoundLog? _soundLog;
    private long _taken, _changes, _nextPicture;
    private double _updateSeconds;

    /// <summary>The pictures kept, oldest first.</summary>
    public IReadOnlyList<ReportPicture> Pictures =>
        [.. Enumerable.Range(0, (int)Math.Min(_taken, PictureCount)).Select(i => _pictures[(_taken - Math.Min(_taken, PictureCount) + i) % PictureCount])];

    /// <summary>The key changes of the last minutes, oldest first.</summary>
    public IReadOnlyList<KeyChange> Keys(long clocks)
    {
        long from = clocks - (long)(Past.TotalSeconds * HostClock.PitHz), kept = Math.Min(_changes, KeyCount);
        return [.. Enumerable.Range(0, (int)kept).Select(i => _keys[(_changes - kept + i) % KeyCount]).Where(k => k.Clocks >= from)];
    }

    /// <summary>The sound log, as TRADERS_TON_LOG writes it to the console, but only kept here.</summary>
    public IReadOnlyList<string> SoundLines => _soundLines.Lines;

    public RecentLines Messages => messages;

    /// <summary>Updates of the window per second, the mean of about the last hundred.</summary>
    public double UpdatesPerSecond => _updateSeconds > 0 ? 1 / _updateSeconds : 0;

    /// <summary>The picture on the screen now.</summary>
    public ReportPicture Shown((long Frame, long Retrace, long Clocks) at)
    {
        var picture = new ReportPicture();
        picture.Take(shown(), at);
        return picture;
    }

    /// <summary>After an update of the host: where it stands, the keys the game got in it.</summary>
    public void Update((long Frame, long Retrace, long Clocks) at, TimeSpan elapsed, IReadOnlyCollection<byte> held)
    {
        double seconds = elapsed.TotalSeconds;
        _updateSeconds += _updateSeconds == 0 ? seconds : (seconds - _updateSeconds) / 100;
        Array.Clear(_now);
        foreach (byte code in held) _now[code] = true;
        for (int code = 0; code < _now.Length; code++)
        {
            if (_now[code] == _held[code]) continue;
            _held[code] = _now[code];
            _keys[_changes++ % KeyCount] = new KeyChange(at.Frame, at.Retrace, at.Clocks, (byte)code, _now[code]);
        }
        if (at.Clocks < _nextPicture || at.Frame < 0) return;
        // after a stall one picture, not several of the same
        _nextPicture += PictureClocks * (1 + (at.Clocks - _nextPicture) / PictureClocks);
        _pictures[_taken++ % PictureCount].Take(shown(), at);
    }

    /// <summary>One update for the sound log (<see cref="SoundLog.Update"/>).</summary>
    public void Sound(TimeSpan elapsed, AudioThreadState? state) => (_soundLog ??= new SoundLog(_soundLines, TimeSpan.FromSeconds(10))).Update(elapsed, state);
}
