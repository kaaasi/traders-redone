namespace Traders.App.Input;

/// <summary>
/// A key by its place on the keyboard, whatever is printed on it: the values are SDL's scancodes (<c>SDL_Scancode</c>, the USB usage numbers),
/// the names those of the US keyboard. On a German keyboard <see cref="Z"/> is the key labelled Y, <see cref="Y"/> the one labelled Z.
/// </summary>
public enum KeyPosition
{
    A = 4, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
    Digit1 = 30, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9, Digit0,
    Enter = 40, Escape, Backspace, Tab, Space, Minus, EqualSign, LeftBracket, RightBracket,

    /// <summary>The key of code 2Bh; SDL also has a number of its own for its place on ISO keyboards, which its PC drivers do not use.</summary>
    Backslash = 49, IsoHash = 50,
    Semicolon = 51, Apostrophe, Grave, Comma, Period, Slash, CapsLock,
    F1 = 58, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,
    ScrollLock = 71, Insert = 73, Home, PageUp, Delete, End, PageDown, Right, Left, Down, Up,
    NumLock = 83, KeypadDivide, KeypadMultiply, KeypadMinus, KeypadPlus, KeypadEnter,
    Keypad1 = 89, Keypad2, Keypad3, Keypad4, Keypad5, Keypad6, Keypad7, Keypad8, Keypad9, Keypad0, KeypadPeriod,

    /// <summary>The key next to the left Shift key that US keyboards do not have (German: &lt; &gt; |).</summary>
    IsoBackslash = 100,
    KeypadDecimal = 220,
    LeftControl = 224, LeftShift, LeftAlt, LeftWindows, RightControl, RightShift, RightAlt, RightWindows,
}
