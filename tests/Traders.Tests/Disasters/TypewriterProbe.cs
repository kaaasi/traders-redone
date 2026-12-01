using Traders.Core.Disasters;
using Traders.RefEmu;
using Xunit.Sdk;

namespace Traders.Tests.Disasters;

/// <summary>
/// Check of the typewriter 0A69:0288, which the original runs as a stub in the differential tests of the catastrophes. The port
/// emits every typed character (<see cref="DisasterEventKind.TypeCharacter"/>) and the key click after it
/// (<see cref="DisasterEventKind.Sound"/>(1, 16h), 21A7:0054 inside 0A69:01AD) – both are hidden inside the stub, so the call
/// list cannot show them. This probe takes them out of the call list and checks them instead (#313):
/// <list type="bullet">
/// <item>every character that is not a blank is followed directly by the click with exactly the arguments (1, 16h);</item>
/// <item>after a blank no click is consumed (a click there stays in the call list, where it differs from the original);</item>
/// <item>the typed characters (line, index, character) equal those of the zero-terminated texts behind the far pointers at
/// DS:lines + 4i of the original's memory, for the arguments of every <see cref="DisasterEventKind.TypeLines"/> call.</item>
/// </list>
/// Expected values come from the original's memory, not from the port.
/// </summary>
internal sealed class TypewriterProbe(OriginalProgram original)
{
    private readonly List<(short Line, short Index, byte Character)> _typed = [];
    private readonly List<(short Line, short Index, byte Character)> _expected = [];
    private (short Line, short Index, byte Character)? _clickDue;

    /// <summary>Number of characters typed so far.</summary>
    public int Typed => _typed.Count;

    /// <summary>True when the event belongs to the stubbed typewriter and is consumed; the other events go to the call list.</summary>
    public bool Consume(DisasterEvent e)
    {
        if (_clickDue is { } due)
        {
            _clickDue = null;
            if (e.Kind != DisasterEventKind.Sound || e.Args is not [1, 0x16])
                throw new XunitException($"key click Sound(1, 22) missing after typed character {Show(due)}, got {e}");
            return true;
        }
        switch (e.Kind)
        {
            case DisasterEventKind.TypeLines:
                AddExpected(e.Args);
                return false;
            case DisasterEventKind.TypeCharacter:
                var typed = (e.Args[0], e.Args[1], (byte)e.Args[2]);
                _typed.Add(typed);
                if (typed.Item3 != (byte)' ') _clickDue = typed;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Call after the run: the last click has come and the typed characters are those of the original's texts.</summary>
    public void AssertDone(string label)
    {
        if (_clickDue is { } due) throw new XunitException($"{label}: key click missing after the last typed character {Show(due)}");
        Assert.Equal(_expected.Select(Show), _typed.Select(Show));
    }

    /// <summary>The characters 0A69:0288 types for (x, y, w, lines, count, colour, wait): every line i &lt; count with a non-null far pointer.</summary>
    private void AddExpected(short[] args)
    {
        ushort lines = (ushort)args[3];
        for (short i = 0; i < args[4]; i++)
        {
            ushort at = (ushort)(lines + 4 * i);
            ushort offset = original.ReadWord(at), segment = original.ReadWord((ushort)(at + 2));
            if (offset == 0 && segment == 0) continue;
            int linear = segment * 16 + offset;
            for (short c = 0; ; c++)
            {
                byte b = original.Machine.Mem.Read8((ushort)((linear + c) >> 4), (ushort)((linear + c) & 0xF));
                if (b == 0) break;
                _expected.Add((i, c, b));
            }
        }
    }

    private static string Show((short Line, short Index, byte Character) t) => $"line {t.Line} index {t.Index} 0x{t.Character:X2}";
}
