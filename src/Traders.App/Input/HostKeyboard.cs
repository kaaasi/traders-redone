using Microsoft.Xna.Framework.Input;
using Traders.App.Audio;
using Traders.App.Deviations;

namespace Traders.App.Input;

/// <summary>
/// The keys held at one moment, seen in two ways: by place for the game, whose original reads scancodes, and by label for the bug report
/// window, where Ctrl+V is the key labelled V.
/// </summary>
/// <param name="Positions">Keys by place.</param>
/// <param name="Labels">Keys by label, as MonoGame gives them.</param>
public readonly record struct HeldKeys(IReadOnlyCollection<KeyPosition> Positions, IReadOnlyCollection<Keys> Labels)
{
    public static readonly HeldKeys None = new([], []);

    /// <summary>
    /// The keys held now. MonoGame DesktopGL knows labels only: its event loop translates SDL's <c>keysym.sym</c>, the key code of the current
    /// layout, and drops <c>keysym.scancode</c>. The places therefore come from SDL's own key state, which the same events fill.
    /// </summary>
    public static HeldKeys Now() => new(SdlPcmOutput.HeldKeys(), Keyboard.GetState().GetPressedKeys());
}

/// <summary>
/// The keyboard of the game: turns the keys held in each update into scancode bytes (<see cref="KeyboardEdges"/>), these into the original's key
/// state (<see cref="KeyStateTable"/>), and gives the scancodes held to the program.
/// </summary>
/// <param name="options">Enter also is the fire key of the cursor keys (<see cref="EnterFires"/>), unless <see cref="HostOptions.OriginalKeys"/> is set.</param>
public sealed class HostKeyboard(HostOptions options)
{
    private readonly bool _enterFires = !options.OriginalKeys;
    private readonly KeyboardEdges _edges = new();
    private readonly List<byte> _bytes = [], _held = [];

    public KeyStateTable Table { get; } = new();

    /// <summary>One update with the keys held now; the scancodes held for the game, ascending (valid until the next update).</summary>
    public IReadOnlyList<byte> Update(IEnumerable<KeyPosition> pressed)
    {
        _bytes.Clear();
        _edges.Update(pressed, _bytes);
        Table.Receive(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_bytes));
        bool fire = _enterFires && EnterFires.Fires(_edges.Held);
        _held.Clear();
        for (int sc = 0; sc < KeyStateTable.Size; sc++)
            if (Table.IsDown((byte)sc) || fire && sc == EnterFires.FireCode) _held.Add((byte)sc);
        return _held;
    }
}
