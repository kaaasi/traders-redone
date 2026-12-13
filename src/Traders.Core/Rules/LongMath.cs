namespace Traders.Core.Rules;

/// <summary>
/// 32-bit arithmetic of the Turbo C runtime used by the weekly rules: LXMUL (0000:4F4E, low 32 bits of the product)
/// and LDIV/LMOD (0000:4F89 / 0000:4F98, common body 0000:4FA3). The division works on magnitudes and fixes the sign
/// afterwards, so it truncates toward zero, the remainder takes the dividend's sign and MinValue / -1 wraps to MinValue
/// instead of faulting. A zero divisor always ends in a 16-bit DIV (0000:5027) and raises the divide error.
/// </summary>
// No routine of its own (runtime helpers, listed with docs/routines/21FD_01BA_random.md); checked by the differential
// tests of the rules that use them (tests/Traders.Tests/Rules/).
internal static class LongMath
{
    public static int Mul(int a, int b) => unchecked(a * b);

    /// <summary>Instructions of LXMUL 0000:4F4E (DX:AX = a, CX:BX = b) from its entry to its return (computing time, #429).</summary>
    // [ORIGINAL] 0825:08EB instruction count of its calls of LXMUL 0000:4F4E: 11, one more when a's high word is not 0, three
    // more when b's high word is not 0
    public static long MulCost(int a, int b) => 11 + ((a >> 16) != 0 ? 1 : 0) + ((b >> 16) != 0 ? 3 : 0);

    public static int Div(int a, int b)
    {
        if (b == 0) throw new DivideByZeroException();
        return Int16Math.L((long)a / b);
    }

    /// <summary>
    /// Instructions of LDIV 0000:4F89 (a / b) from its entry to its return (computing time, #429); b ≠ 0.
    /// </summary>
    // [ORIGINAL] 0609:07D6 instruction count of its call of LDIV 0000:4F89 (body 0000:4FA3, shared with LUMOD of 21FD:01BA): 2 to the body 4FA3, 11 to the divisor's high word test; with it 0 2 for the
    // dividend's high word, 0 then 3 + 2 (DIV) + 4; else 2 for the low word; 2 for the routine's flags, 2 (dividend negative:
    // 4 more), 2 (divisor negative: 4 more), 5, the shift-subtract loop 4FEE (32 bits: 7 when the remainder's high word is
    // below the divisor's, 11 above, 10 equal with the low word below, 13 equal and subtracted), 3 + 2 (negative quotient:
    // 3 more), 4 for the return
    public static long DivCost(int a, int b)
    {
        if (b == 0) throw new DivideByZeroException();
        long n = 2 + 11;
        if ((b >> 16) == 0)
        {
            n += 2;
            if ((a >> 16) == 0) return n + 3 + 2 + 4;
            n += 2;
        }
        n += 2 + 2 + (a < 0 ? 4 : 0) + 2 + (b < 0 ? 4 : 0) + 5;
        uint dividend = a < 0 ? unchecked((uint)-(long)a) : (uint)a, divisor = b < 0 ? unchecked((uint)-(long)b) : (uint)b;
        ushort bp = (ushort)(divisor >> 16), bx = (ushort)divisor;
        uint remainder = 0;
        for (int i = 0; i < 32; i++)
        {
            remainder = (remainder << 1) | (dividend >> 31);
            dividend <<= 1;
            ushort di = (ushort)(remainder >> 16), si = (ushort)remainder;
            if (di < bp) n += 7;
            else if (di > bp) { n += 11; remainder -= divisor; }
            else if (si < bx) n += 10;
            else { n += 13; remainder -= divisor; }
        }
        return n + 3 + 2 + ((a < 0) != (b < 0) ? 3 : 0) + 4;
    }

    /// <summary>
    /// Instructions of LUDIV 0000:4F90 (a / b, unsigned) from its entry to its return (computing time, #429); b ≠ 0.
    /// </summary>
    // [ORIGINAL] 150F:004C instruction count of its call of LUDIV 0000:4F90 (body 0000:4FA3 with flag 1): 2 to the body, 11 to
    // the divisor's high word test; with it 0 2 for the dividend's high word, 0 then 3 + 2 (DIV) + 4; else 2 for the low word;
    // with the divisor's high word not 0 straight on; 2 for the flags (no sign handling), 5, the shift-subtract loop 4FEE as in
    // LDIV, 3 + 2, 4 for the return
    public static long UDivCost(uint a, uint b)
    {
        if (b == 0) throw new DivideByZeroException();
        long n = 2 + 11;
        if ((b >> 16) == 0)
        {
            n += 2;
            if ((a >> 16) == 0) return n + 3 + 2 + 4;
            n += 2;
        }
        n += 2 + 5;
        uint dividend = a, remainder = 0;
        ushort bp = (ushort)(b >> 16), bx = (ushort)b;
        for (int i = 0; i < 32; i++)
        {
            remainder = (remainder << 1) | (dividend >> 31);
            dividend <<= 1;
            ushort di = (ushort)(remainder >> 16), si = (ushort)remainder;
            if (di < bp) n += 7;
            else if (di > bp) { n += 11; remainder -= b; }
            else if (si < bx) n += 10;
            else { n += 13; remainder -= b; }
        }
        return n + 3 + 2 + 4;
    }

    /// <summary>
    /// Instructions of LMOD 0000:4F98 (a mod b) from its entry to its return (computing time, #429); b ≠ 0.
    /// </summary>
    // [ORIGINAL] 0825:047D instruction count of its call of LMOD 0000:4F98 (body 0000:4FA3 with flag 2): 13 to the divisor's
    // high word test as LDIV; with it 0 2 for the dividend's high word, 0 then DIV, test, jz, xchg, xor, jmp and 4 for the return
    // (10); else 2 for the low word; the sign handling and the loop 4FEE as LDIV, then pop, test, jz, mov, mov, shr (6), test,
    // jz (2, negative dividend: 3 more), 4 for the return
    public static long ModCost(int a, int b)
    {
        if (b == 0) throw new DivideByZeroException();
        long n = 2 + 11;
        if ((b >> 16) == 0)
        {
            n += 2;
            if ((a >> 16) == 0) return n + 10;
            n += 2;
        }
        n += 2 + 2 + (a < 0 ? 4 : 0) + 2 + (b < 0 ? 4 : 0) + 5 + LoopCost(a, b);
        return n + 6 + 2 + (a < 0 ? 3 : 0) + 4;
    }

    /// <summary>Instructions of the shift-subtract loop 0000:4FEE for the magnitudes of a and b (32 passes).</summary>
    private static long LoopCost(int a, int b)
    {
        uint dividend = a < 0 ? unchecked((uint)-(long)a) : (uint)a, divisor = b < 0 ? unchecked((uint)-(long)b) : (uint)b;
        ushort bp = (ushort)(divisor >> 16), bx = (ushort)divisor;
        uint remainder = 0;
        long n = 0;
        for (int i = 0; i < 32; i++)
        {
            remainder = (remainder << 1) | (dividend >> 31);
            dividend <<= 1;
            ushort di = (ushort)(remainder >> 16), si = (ushort)remainder;
            if (di < bp) n += 7;
            else if (di > bp) { n += 11; remainder -= divisor; }
            else if (si < bx) n += 10;
            else { n += 13; remainder -= divisor; }
        }
        return n;
    }

    public static int Mod(int a, int b)
    {
        if (b == 0) throw new DivideByZeroException();
        return Int16Math.L((long)a % b);
    }
}
