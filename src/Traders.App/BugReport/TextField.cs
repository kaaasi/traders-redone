using System.Text;

namespace Traders.App.BugReport;

/// <summary>Movements of the cursor in a <see cref="TextField"/>.</summary>
public enum CursorMove
{
    Left,
    Right,
    Up,
    Down,
    LineStart,
    LineEnd,
}

/// <summary>
/// Text field of several lines (#486): the text with "\n" as line end, a cursor between two characters, and the text broken into
/// lines of <see cref="Columns"/> cells at spaces (a longer word is cut). Knows neither keys nor pixels.
/// </summary>
public sealed class TextField
{
    /// <summary>Most characters taken; more is dropped.</summary>
    public const int MostCharacters = 20_000;

    private readonly StringBuilder _text = new();
    private List<(int Start, int Length)>? _lines;
    private int _columns = 40;
    private int _wanted = -1; // column Up and Down keep to over shorter lines, -1: the cursor's own

    public string Text => _text.ToString();

    /// <summary>Characters before the cursor.</summary>
    public int Cursor { get; private set; }

    /// <summary>Cells per line, at least 1.</summary>
    public int Columns
    {
        get => _columns;
        set
        {
            value = Math.Max(1, value);
            if (value == _columns) return;
            _columns = value;
            _lines = null;
        }
    }

    /// <summary>The lines as shown: start and length in <see cref="Text"/>, without the line end or the space at the break.</summary>
    public IReadOnlyList<(int Start, int Length)> Lines => _lines ??= Break();

    /// <summary>Line and column the cursor is shown at.</summary>
    public (int Line, int Column) CursorPlace
    {
        get
        {
            int line = Lines.Count - 1;
            while (line > 0 && Lines[line].Start > Cursor) line--;
            return (line, Math.Min(Cursor - Lines[line].Start, _columns));
        }
    }

    /// <summary>
    /// Puts <paramref name="text"/> in at the cursor: line ends of every kind become "\n", a tab a space, other control characters are
    /// left out.
    /// </summary>
    public void Insert(string text)
    {
        var clean = new StringBuilder();
        foreach (char c in text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\t', ' '))
            if (c == '\n' || !char.IsControl(c)) clean.Append(c);
        int room = MostCharacters - _text.Length;
        if (clean.Length > room)
        {
            // not half of a character of two units
            if (room > 0 && char.IsHighSurrogate(clean[room - 1])) room--;
            clean.Length = room;
        }
        _text.Insert(Cursor, clean.ToString());
        Changed(Cursor + clean.Length);
    }

    /// <summary>Removes the character before the cursor.</summary>
    public void Backspace()
    {
        int from = Before(Cursor);
        _text.Remove(from, Cursor - from);
        Changed(from);
    }

    /// <summary>Removes the character behind the cursor.</summary>
    public void Delete()
    {
        _text.Remove(Cursor, Behind(Cursor) - Cursor);
        Changed(Cursor);
    }

    public void Move(CursorMove move)
    {
        var (line, column) = CursorPlace;
        int wanted = _wanted >= 0 ? _wanted : column;
        switch (move)
        {
            case CursorMove.Left: Cursor = Before(Cursor); break;
            case CursorMove.Right: Cursor = Behind(Cursor); break;
            case CursorMove.LineStart: Cursor = Lines[line].Start; break;
            case CursorMove.LineEnd: Cursor = End(line); break;
            case CursorMove.Up: Cursor = line == 0 ? 0 : At(line - 1, wanted); break;
            case CursorMove.Down: Cursor = line == Lines.Count - 1 ? _text.Length : At(line + 1, wanted); break;
        }
        _wanted = move is CursorMove.Up or CursorMove.Down ? wanted : -1;
    }

    private int At(int line, int column)
    {
        int at = Math.Min(Lines[line].Start + column, End(line));
        return at > 0 && at < _text.Length && char.IsLowSurrogate(_text[at]) && char.IsHighSurrogate(_text[at - 1]) ? at - 1 : at;
    }

    /// <summary>Last place of the cursor in a line: a line cut inside a word ends before its last character, the place behind it is the next line's start.</summary>
    private int End(int line)
    {
        var (start, length) = Lines[line];
        return line + 1 < Lines.Count && Lines[line + 1].Start == start + length ? Before(start + length) : start + length;
    }

    private int Before(int at) =>
        at == 0 ? 0 : at >= 2 && char.IsLowSurrogate(_text[at - 1]) && char.IsHighSurrogate(_text[at - 2]) ? at - 2 : at - 1;

    private int Behind(int at) =>
        at == _text.Length ? at : at + 1 < _text.Length && char.IsHighSurrogate(_text[at]) && char.IsLowSurrogate(_text[at + 1]) ? at + 2 : at + 1;

    private void Changed(int cursor)
    {
        Cursor = cursor;
        _wanted = -1;
        _lines = null;
    }

    private List<(int, int)> Break()
    {
        var lines = new List<(int, int)>();
        string text = Text;
        int start = 0;
        while (true)
        {
            int end = text.IndexOf('\n', start);
            if (end < 0) end = text.Length;
            while (end - start > _columns)
            {
                // the last space that still leaves a full line; the space itself is not shown
                int space = text.LastIndexOf(' ', start + _columns, _columns);
                if (space > start)
                {
                    lines.Add((start, space - start));
                    start = space + 1;
                }
                else
                {
                    int cut = _columns > 1 && char.IsHighSurrogate(text[start + _columns - 1]) ? _columns - 1 : _columns;
                    lines.Add((start, cut));
                    start += cut;
                }
            }
            lines.Add((start, end - start));
            if (end == text.Length) return lines;
            start = end + 1;
        }
    }
}
