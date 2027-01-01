namespace Traders.Core.Rules;

/// <summary>
/// Width of the number fields whose values outgrow the original's fixed digits (docs/analyse/anzeigefelder.md). 2295:0001 cuts a
/// longer number behind its first digits: a stock of 1,040 appeared as 104.
/// </summary>
public static class NumberFields
{
    /// <summary>Digits of a stock of goods in the original; the harvest and the battle keep it to 999, Fat Mike's gift does not.</summary>
    public const short StockDigits = 3;

    /// <summary>The digits <paramref name="value"/> needs, at least the original's <paramref name="digits"/>; a negative one keeps them.</summary>
    // [APPROX] 2295:0001 – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#546): the original cuts the number to the field.
    public static short Digits(int value, short digits)
    {
        if (value < 0) return digits;
        int n = 1;
        for (int v = value; v >= 10; v /= 10) n++;
        return (short)Math.Max(n, digits);
    }
}
