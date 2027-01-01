using System.Globalization;

namespace Traders.Core.Rules;

/// <summary>Negative amounts of money as text, for the pictures the core follows (end screens). The layers of
/// Traders.Vga, which know no core, have the same rule (<c>GraphicsLayers.NegativeAmount</c>).</summary>
public static class AmountText
{
    /// <summary>
    /// Text of a negative amount in the field of 0A96:057A (<paramref name="width"/> characters) or, with
    /// <paramref name="dollar"/>, of 0A96:05FB (one more for the "$"): minus sign and digits, right-aligned like the original's
    /// numbers. If that is too long, the minus sign takes the place of the "$"; then the amount is cut to whole thousands (K),
    /// millions (M) or thousand millions (G). It never leaves the
    /// field; one too narrow for all of this (none in the game) is filled with minus signs.
    /// </summary>
    // [APPROX] 2295:0001 – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original prints every number
    // without sign and cuts it to the field: −1 appeared as 42949 (of 4294967295).
    public static string Negative(int amount, int width, bool dollar, char fill)
    {
        long value = -(long)amount;
        int room = width + (dollar ? 1 : 0);
        foreach (var (unit, letter) in Units)
        {
            if (value < unit) break; // never "-0K"
            string s = "-" + (value / unit).ToString(CultureInfo.InvariantCulture) + letter;
            if (s.Length <= width) return (dollar ? "$" : "") + s.PadLeft(width, fill);
            if (s.Length <= room) return s;
        }
        return new string('-', room);
    }

    private static readonly (long Unit, string Letter)[] Units = [(1, ""), (1_000, "K"), (1_000_000, "M"), (1_000_000_000, "G")];
}
