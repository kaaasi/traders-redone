using K = Traders.App.Input.KeyPosition;

namespace Traders.App.Input;

/// <summary>
/// Maps the places of the keys to the set-1 scancode bytes a PC/AT keyboard sends on make and break: extended keys (separate cursor
/// block, right Ctrl/Alt, keypad Enter and slash) are preceded by E0h, all others are single bytes. Both sides count places, not labels,
/// so the layout of the keyboard does not matter, as in the original (#490).
/// </summary>
/// <remarks>
/// Pause/Print Screen (multi-byte sequences) and the Windows keys are not mapped; the original does not read them. F12 (58h) is not mapped
/// either: it opens the bug report (#486, deliberate extension) and never reaches the game, not even where the original waits for any key.
/// </remarks>
public static class HostKeyMap
{
    public const byte ExtendedPrefix = 0xE0;

    private static readonly Dictionary<K, (byte Code, bool Extended)> Map = Build();

    private static Dictionary<K, (byte, bool)> Build()
    {
        var m = new Dictionary<K, (byte, bool)>();
        void Row(byte first, params ReadOnlySpan<K> keys)
        {
            foreach (var key in keys) m.Add(key, (first++, false));
        }

        // the rows of the keyboard from left to right have consecutive codes
        Row(0x01, K.Escape, K.Digit1, K.Digit2, K.Digit3, K.Digit4, K.Digit5, K.Digit6, K.Digit7, K.Digit8, K.Digit9, K.Digit0, K.Minus, K.EqualSign, K.Backspace);
        Row(0x0F, K.Tab, K.Q, K.W, K.E, K.R, K.T, K.Y, K.U, K.I, K.O, K.P, K.LeftBracket, K.RightBracket, K.Enter);
        Row(0x1D, K.LeftControl, K.A, K.S, K.D, K.F, K.G, K.H, K.J, K.K, K.L, K.Semicolon, K.Apostrophe, K.Grave);
        Row(0x2A, K.LeftShift, K.Backslash, K.Z, K.X, K.C, K.V, K.B, K.N, K.M, K.Comma, K.Period, K.Slash, K.RightShift, K.KeypadMultiply);
        Row(0x38, K.LeftAlt, K.Space, K.CapsLock, K.F1, K.F2, K.F3, K.F4, K.F5, K.F6, K.F7, K.F8, K.F9, K.F10, K.NumLock, K.ScrollLock);
        Row(0x47, K.Keypad7, K.Keypad8, K.Keypad9, K.KeypadMinus, K.Keypad4, K.Keypad5, K.Keypad6, K.KeypadPlus, K.Keypad1, K.Keypad2, K.Keypad3,
            K.Keypad0, K.KeypadPeriod);
        Row(0x56, K.IsoBackslash, K.F11);
        Row(0x2B, K.IsoHash);
        Row(0x53, K.KeypadDecimal);
        foreach (var (key, code) in new[]
                 {
                     (K.KeypadEnter, 0x1C), (K.RightControl, 0x1D), (K.KeypadDivide, 0x35), (K.RightAlt, 0x38), (K.Home, 0x47), (K.Up, 0x48),
                     (K.PageUp, 0x49), (K.Left, 0x4B), (K.Right, 0x4D), (K.End, 0x4F), (K.Down, 0x50), (K.PageDown, 0x51), (K.Insert, 0x52),
                     (K.Delete, 0x53),
                 })
            m.Add(key, ((byte)code, true));
        return m;
    }

    /// <summary>All mapped keys.</summary>
    public static IEnumerable<K> MappedKeys => Map.Keys;

    /// <summary>Scancode (make code, bit 7 clear) and whether the key is extended (E0h prefix).</summary>
    public static bool TryGetScancode(K key, out byte makeCode, out bool extended)
    {
        if (Map.TryGetValue(key, out var e))
        {
            (makeCode, extended) = e;
            return true;
        }
        makeCode = 0;
        extended = false;
        return false;
    }

    /// <summary>Bytes the keyboard sends when <paramref name="key"/> is pressed or released; empty for unmapped keys.</summary>
    public static byte[] Bytes(K key, bool make)
    {
        if (!TryGetScancode(key, out byte code, out bool extended)) return [];
        byte b = make ? code : (byte)(code | 0x80);
        return extended ? [ExtendedPrefix, b] : [b];
    }
}
