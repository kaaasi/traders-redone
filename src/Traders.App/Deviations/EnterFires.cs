using Traders.App.Input;

namespace Traders.App.Deviations;

/// <summary>
/// Enter, on the main block and on the keypad, is a fire key of the control "right keys" (type 4: cursor keys): while it is held the game sees
/// scancode 52h as well as 1Ch. Ins and keypad 0 stay the fire keys they are in the original (0E9E:00AF reads 52h); with several of
/// them held, 52h stays until the last one is released. The switch <c>--original-tasten</c> turns this off.
/// </summary>
/// <remarks>
/// The two codes do not meet in one place: the original reads 1Ch in the menus 192D only and 52h in the control reader 0E9E only, which the
/// menus do not call; and every menu waits until Enter is released before it goes on, so the Enter that confirms the controls menu is up
/// before the game reads a control (docs/routines/27C6_0043_eingabe_zeitgeber.md, "Enter als Feuer").
/// </remarks>
// [APPROX] bewusste Abweichung, Nutzer 24.12.2026 (#490): in the original Enter does not fire.
public static class EnterFires
{
    /// <summary>Set-1 code of Ins and keypad 0, the fire key of control type 4.</summary>
    public const byte FireCode = 0x52;

    /// <summary>True while an Enter key is among <paramref name="held"/>.</summary>
    public static bool Fires(IReadOnlyCollection<KeyPosition> held) => held.Contains(KeyPosition.Enter) || held.Contains(KeyPosition.KeypadEnter);
}
