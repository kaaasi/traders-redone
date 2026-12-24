using Microsoft.Xna.Framework.Input;
using Traders.App.Input;
using P = Traders.App.Input.KeyPosition;

namespace Traders.Tests.App;

/// <summary>
/// A US keyboard: every key has the label its place is named after, so tests can hold keys by label where the layout does not matter. And the
/// host's key table as it was until #490, by label: on this keyboard nothing may have changed.
/// </summary>
internal static class UsKeyboard
{
    /// <summary>The place of every key that was mapped until #490, F12 and the left Windows key (never mapped).</summary>
    public static readonly IReadOnlyDictionary<Keys, P> Places = Build();

    private static Dictionary<Keys, P> Build()
    {
        var m = new Dictionary<Keys, P>
        {
            [Keys.Escape] = P.Escape, [Keys.Back] = P.Backspace, [Keys.Tab] = P.Tab, [Keys.Enter] = P.Enter, [Keys.LeftControl] = P.LeftControl,
            [Keys.LeftShift] = P.LeftShift, [Keys.RightShift] = P.RightShift, [Keys.LeftAlt] = P.LeftAlt, [Keys.Space] = P.Space,
            [Keys.CapsLock] = P.CapsLock, [Keys.NumLock] = P.NumLock, [Keys.Scroll] = P.ScrollLock, [Keys.F11] = P.F11, [Keys.F12] = P.F12,
            [Keys.OemMinus] = P.Minus, [Keys.OemPlus] = P.EqualSign, [Keys.OemOpenBrackets] = P.LeftBracket, [Keys.OemCloseBrackets] = P.RightBracket,
            [Keys.OemSemicolon] = P.Semicolon, [Keys.OemQuotes] = P.Apostrophe, [Keys.OemTilde] = P.Grave, [Keys.OemPipe] = P.Backslash,
            [Keys.OemComma] = P.Comma, [Keys.OemPeriod] = P.Period, [Keys.OemQuestion] = P.Slash, [Keys.OemBackslash] = P.IsoBackslash,
            [Keys.Subtract] = P.KeypadMinus, [Keys.Add] = P.KeypadPlus, [Keys.Decimal] = P.KeypadPeriod, [Keys.Multiply] = P.KeypadMultiply,
            [Keys.Divide] = P.KeypadDivide, [Keys.NumPad0] = P.Keypad0, [Keys.D0] = P.Digit0, [Keys.RightControl] = P.RightControl,
            [Keys.RightAlt] = P.RightAlt, [Keys.Home] = P.Home, [Keys.Up] = P.Up, [Keys.PageUp] = P.PageUp, [Keys.Left] = P.Left, [Keys.Right] = P.Right,
            [Keys.End] = P.End, [Keys.Down] = P.Down, [Keys.PageDown] = P.PageDown, [Keys.Insert] = P.Insert, [Keys.Delete] = P.Delete,
            [Keys.LeftWindows] = P.LeftWindows,
        };
        for (int i = 0; i < 26; i++) m[Keys.A + i] = P.A + i;
        for (int i = 0; i < 9; i++) (m[Keys.D1 + i], m[Keys.NumPad1 + i]) = (P.Digit1 + i, P.Keypad1 + i);
        for (int i = 0; i < 10; i++) m[Keys.F1 + i] = P.F1 + i;
        return m;
    }

    /// <summary>The keys of these labels, seen by place and by label.</summary>
    public static HeldKeys Hold(params Keys[] labels) => new([.. labels.Select(k => Places[k])], labels);

    /// <summary>The label of the key at <paramref name="place"/>.</summary>
    public static Keys Label(P place) => Places.First(p => p.Value == place).Key;

    /// <summary>
    /// The table of <c>HostKeyMap</c> before #490 (commit 1ff18e1), written down again from there: set-1 code of each label, with E0h in the high
    /// byte for extended keys.
    /// </summary>
    public static IReadOnlyDictionary<Keys, int> Before490 { get; } = new Dictionary<Keys, int>
    {
        [Keys.Escape] = 0x01, [Keys.D1] = 0x02, [Keys.D2] = 0x03, [Keys.D3] = 0x04, [Keys.D4] = 0x05, [Keys.D5] = 0x06, [Keys.D6] = 0x07,
        [Keys.D7] = 0x08, [Keys.D8] = 0x09, [Keys.D9] = 0x0A, [Keys.D0] = 0x0B, [Keys.OemMinus] = 0x0C, [Keys.OemPlus] = 0x0D, [Keys.Back] = 0x0E,
        [Keys.Tab] = 0x0F, [Keys.Q] = 0x10, [Keys.W] = 0x11, [Keys.E] = 0x12, [Keys.R] = 0x13, [Keys.T] = 0x14, [Keys.Y] = 0x15, [Keys.U] = 0x16,
        [Keys.I] = 0x17, [Keys.O] = 0x18, [Keys.P] = 0x19, [Keys.OemOpenBrackets] = 0x1A, [Keys.OemCloseBrackets] = 0x1B, [Keys.Enter] = 0x1C,
        [Keys.LeftControl] = 0x1D, [Keys.A] = 0x1E, [Keys.S] = 0x1F, [Keys.D] = 0x20, [Keys.F] = 0x21, [Keys.G] = 0x22, [Keys.H] = 0x23,
        [Keys.J] = 0x24, [Keys.K] = 0x25, [Keys.L] = 0x26, [Keys.OemSemicolon] = 0x27, [Keys.OemQuotes] = 0x28, [Keys.OemTilde] = 0x29,
        [Keys.LeftShift] = 0x2A, [Keys.OemPipe] = 0x2B, [Keys.Z] = 0x2C, [Keys.X] = 0x2D, [Keys.C] = 0x2E, [Keys.V] = 0x2F, [Keys.B] = 0x30,
        [Keys.N] = 0x31, [Keys.M] = 0x32, [Keys.OemComma] = 0x33, [Keys.OemPeriod] = 0x34, [Keys.OemQuestion] = 0x35, [Keys.RightShift] = 0x36,
        [Keys.Multiply] = 0x37, [Keys.LeftAlt] = 0x38, [Keys.Space] = 0x39, [Keys.CapsLock] = 0x3A, [Keys.F1] = 0x3B, [Keys.F2] = 0x3C,
        [Keys.F3] = 0x3D, [Keys.F4] = 0x3E, [Keys.F5] = 0x3F, [Keys.F6] = 0x40, [Keys.F7] = 0x41, [Keys.F8] = 0x42, [Keys.F9] = 0x43,
        [Keys.F10] = 0x44, [Keys.NumLock] = 0x45, [Keys.Scroll] = 0x46, [Keys.NumPad7] = 0x47, [Keys.NumPad8] = 0x48, [Keys.NumPad9] = 0x49,
        [Keys.Subtract] = 0x4A, [Keys.NumPad4] = 0x4B, [Keys.NumPad5] = 0x4C, [Keys.NumPad6] = 0x4D, [Keys.Add] = 0x4E, [Keys.NumPad1] = 0x4F,
        [Keys.NumPad2] = 0x50, [Keys.NumPad3] = 0x51, [Keys.NumPad0] = 0x52, [Keys.Decimal] = 0x53, [Keys.OemBackslash] = 0x56, [Keys.F11] = 0x57,
        [Keys.RightControl] = 0xE01D, [Keys.Divide] = 0xE035, [Keys.RightAlt] = 0xE038, [Keys.Home] = 0xE047, [Keys.Up] = 0xE048,
        [Keys.PageUp] = 0xE049, [Keys.Left] = 0xE04B, [Keys.Right] = 0xE04D, [Keys.End] = 0xE04F, [Keys.Down] = 0xE050, [Keys.PageDown] = 0xE051,
        [Keys.Insert] = 0xE052, [Keys.Delete] = 0xE053,
    };
}
