using System.Text;

namespace Traders.App.BugReport;

/// <summary>
/// The last lines written, kept in memory for a bug report (#486). With <paramref name="also"/> every line goes on to that writer
/// as well (the console); safe for writers of several threads.
/// </summary>
/// <param name="capacity">Lines kept.</param>
/// <param name="also">Gets everything written, or null.</param>
/// <param name="stamp">Put in front of every line kept, or null.</param>
public sealed class RecentLines(int capacity, TextWriter? also = null, Func<string>? stamp = null) : TextWriter
{
    private readonly Queue<string> _lines = new();
    private readonly StringBuilder _open = new();
    private readonly Lock _lock = new();

    public override Encoding Encoding => Encoding.UTF8;

    /// <summary>The lines kept, oldest first.</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_lock) return [.. _lines];
        }
    }

    public override void Write(char value)
    {
        lock (_lock)
        {
            if (value == '\n') EndLine();
            else if (value != '\r') _open.Append(value);
        }
        also?.Write(value);
    }

    public override void Write(string? value)
    {
        foreach (char c in value ?? "") Write(c);
    }

    public override void WriteLine(string? value)
    {
        Keep(value ?? "");
        also?.WriteLine(value);
    }

    /// <summary>Keeps a line without writing it on.</summary>
    public void Keep(string line)
    {
        lock (_lock)
        {
            _open.Append(line);
            EndLine();
        }
    }

    private void EndLine()
    {
        if (_lines.Count == capacity) _lines.Dequeue();
        _lines.Enqueue(stamp?.Invoke() + _open);
        _open.Clear();
    }
}
