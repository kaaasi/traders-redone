namespace Traders.Core.Rules;

/// <summary>
/// 32-bit arithmetic for amounts of money where the original keeps only 16 bits of a result or 32 bits of a product
/// (#541, inventory docs/analyse/geldbetraege-32-bit.md). Every use is a place where high amounts wrapped to wrong or negative
/// values; where nothing wraps in the original the results are the same.
/// </summary>
// No routine of its own: used at the places listed in the inventory (#541).
public static class MoneyMath
{
    /// <summary>
    /// The value for a word of the data segment: kept if it fits, else the nearest value that does (no wrap to a negative or
    /// small amount).
    /// </summary>
    public static short Word(int value) => (short)Math.Clamp(value, short.MinValue, short.MaxValue);

    /// <summary>a · b / divisor with the whole product (LXMUL keeps 32 bits of it), truncated toward zero like LDIV.</summary>
    public static int MulDiv(int a, int b, int divisor) => Int16Math.L((long)a * b / divisor);
}
