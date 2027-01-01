using System.Globalization;
using Traders.RefEmu;
using Traders.RefEmu.Cpu;

namespace Traders.Tests;

/// <summary>
/// The corrections of #541 (docs/analyse/geldbetraege-32-bit.md) in the original, for runs with amounts the unchanged original
/// cannot hold: each hook sits at the one instruction where a 32-bit value is cut to 16 bits, a product to 32 bits, or a signed
/// amount is compared or printed without sign, and puts in the value the wide arithmetic gives there. It is worked out here from
/// the original's registers, stack and data segment, never taken from the port. A hook that finds nothing to correct changes
/// nothing, so a run without a <c>hit</c> is a run of the unchanged original.
/// </summary>
internal static partial class CorrectedOriginal
{
    /// <summary>Most units of a ware in a word that are a multiple of a lot.</summary>
    private const int MostUnits = 32_760;

    /// <summary>Installs the corrections; <paramref name="hit"/> gets the place (image address) of each one that took effect.</summary>
    /// <remarks>
    /// The instruction count stays that of the original's path, but for the divisions put in as quotient / 1 (the places with
    /// segment 0825:095F, 141D:01EA, 141D:0075, 0B9F:0747, 0EDE:160B).
    /// </remarks>
    public static OriginalProgram CorrectMoney(this OriginalProgram p, Action<(ushort Segment, ushort Offset)>? hit = null)
    {
        var m = p.Machine;
        var c = m.Cpu;
        const ushort cash = 0x3CD2, scale = 0x1584;

        void At(ushort segment, ushort offset, Action<Action> action) =>
            m.AddCodeHook(p.Segment(segment), offset, _ => action(() => hit?.Invoke((segment, offset))));
        int Local(int at) => (int)(m.Mem.Read16(c.Ss, (ushort)(c.Bp + at)) | (uint)m.Mem.Read16(c.Ss, (ushort)(c.Bp + at + 2)) << 16);
        short LocalWord(int at) => (short)m.Mem.Read16(c.Ss, (ushort)(c.Bp + at));
        short Word(int at) => (short)p.ReadWord((ushort)at);
        int Dword(int at) => (int)((ushort)Word(at) | (uint)(ushort)Word(at + 2) << 16);
        int DxAx() => c.Dx << 16 | c.Ax;
        void SetDxAx(int v) => (c.Dx, c.Ax) = ((ushort)(v >> 16), (ushort)v);
        static int Fit(long v) => (int)Math.Clamp(v, short.MinValue, short.MaxValue);

        // ---- products: imul gives 32 bits in DX:AX, the cwd after it throws the upper ones away
        foreach (var (segment, cwd) in new (ushort, ushort)[] { (0x0825, 0x0998), (0x0825, 0x09B6), (0x141D, 0x0108) })
        {
            ushort high = 0;
            At(segment, cwd, _ => high = c.Dx);
            At(segment, (ushort)(cwd + 1), done =>
            {
                if (c.Dx == high) return;
                c.Dx = high;
                done();
            });
        }

        // ---- long divisions whose dividend (LXMUL) or divisor (a word) was cut: the true quotient is put in as quotient / 1
        At(0, 0x4F89, _ =>
        {
            ushort ip = m.Mem.Read16(c.Ss, c.Sp), cs = (ushort)(m.Mem.Read16(c.Ss, (ushort)(c.Sp + 2)) - m.LoadSegment);
            int Argument(int at) => (int)(m.Mem.Read16(c.Ss, (ushort)(c.Sp + at)) | (uint)m.Mem.Read16(c.Ss, (ushort)(c.Sp + at + 2)) << 16);
            int dividend = Argument(4), divisor = Argument(8);
            long quotient;
            switch (cs, ip)
            {
                case (0x0825, 0x095F): // base unit · credit / 100
                    quotient = (long)Dword(0x3CF0) * Word(0x300E + 2 * p.ReadByte(0x37AA)) / 100;
                    break;
                case (0x141D, 0x01EA): // cash · percent / 100
                    quotient = (long)Dword(cash + 4 * p.ReadByte(0x37AA)) * LocalWord(-8 + 2 * Word(0x45D0)) / 100;
                    break;
                case (0x0EDE, 0x160B): // cash · share / 100
                    quotient = (long)Dword(cash + 4 * LocalWord(6)) * Local(-0x14) / 100;
                    break;
                case (0x0B9F, 0x0747) when 300 - (10_000L - dividend) / 58 is var d && d != (short)d:
                    quotient = dividend / d;
                    break;
                case (0x141D, 0x0075) when 150 - (10_000L - dividend) / 83 is var d && d != (short)d:
                    quotient = dividend / d;
                    break;
                default: return;
            }
            if (divisor != 0 && quotient == (long)dividend / divisor) return;
            for (int i = 0; i < 4; i++) m.Mem.Write8(c.Ss, (ushort)(c.Sp + 4 + i), (byte)(quotient >> 8 * i));
            m.Mem.Write16(c.Ss, (ushort)(c.Sp + 8), 1);
            m.Mem.Write16(c.Ss, (ushort)(c.Sp + 10), 0);
            hit?.Invoke((cs, ip));
        });
        // the shop's oil stock: sum of the cash · week mod divisor
        At(0, 0x4F98, _ =>
        {
            ushort ip = m.Mem.Read16(c.Ss, c.Sp), cs = (ushort)(m.Mem.Read16(c.Ss, (ushort)(c.Sp + 2)) - m.LoadSegment);
            if ((cs, ip) != (0x1777, 0x039F)) return;
            long product = (long)Local(-8) * Word(0x4B9A);
            if (product == (int)product) return;
            int rest = (int)(product % (int)(m.Mem.Read16(c.Ss, (ushort)(c.Sp + 8)) | (uint)m.Mem.Read16(c.Ss, (ushort)(c.Sp + 10)) << 16));
            for (int i = 0; i < 4; i++) m.Mem.Write8(c.Ss, (ushort)(c.Sp + 4 + i), (byte)(rest >> 8 * i));
            hit?.Invoke((cs, ip));
        });

        // ---- prices: quotient DX:AX stored as a word
        foreach (ushort store in new ushort[] { 0x03C1, 0x03FA, 0x0464, 0x047B, 0x0492, 0x04C2 })
            At(0x1777, store, done =>
            {
                if (Fit(DxAx()) == DxAx()) return;
                c.Ax = (ushort)Fit(DxAx());
                done();
            });
        At(0x1777, 0x041D, done => // average / 70 (DX:AX) + 1, AX already increased
        {
            long price = (long)(c.Dx << 16 | (ushort)(c.Ax - 1)) + 1;
            if (price == Fit(price)) return;
            c.Ax = (ushort)Fit(price);
            done();
        });
        At(0x1777, 0x043B, done => // the doubled rocket price
        {
            int price = 2 * Word(0x48A0);
            if (price == Fit(price)) return;
            c.Ax = (ushort)Fit(price);
            done();
        });

        // ---- units a rich computer plans
        At(0x11A3, 0x1205, done =>
        {
            int units = DxAx();
            if (units == Math.Clamp(units, short.MinValue, MostUnits)) return;
            c.Ax = (ushort)Math.Clamp(units, short.MinValue, MostUnits);
            done();
        });
        At(0x141D, 0x0338, done => // neg ax: need + reserve
        {
            int bx = 2 * p.ReadByte(0x37AA), sum = Word(0x2D78 + bx) + Word(0x2D64 + bx);
            if (sum <= short.MaxValue) return;
            c.Ax = 0x7FFF;
            done();
        });
        At(0x141D, 0x06F3, done => // add [bp-6],ax: reserve + need
        {
            if (LocalWord(-6) + (short)c.Ax <= MostUnits) return;
            c.Ax = (ushort)(MostUnits - LocalWord(-6));
            done();
        });

        // ---- compares without sign: the carry of the high words as a signed compare gives it
        void Signed(ushort segment, ushort jump, Func<(int Left, int Right)> high) => At(segment, jump, done =>
        {
            var (left, right) = high();
            if (c.GetFlag(Cpu286.CF) == left < right && c.GetFlag(Cpu286.ZF) == (left == right)) return;
            c.SetFlag(Cpu286.CF, left < right);
            c.SetFlag(Cpu286.ZF, left == right);
            done();
        });
        Signed(0x20B3, 0x002A, () => ((short)c.Ax, Word(0x08F6)));
        Signed(0x08CF, 0x0BCC, () => ((short)c.Dx, LocalWord(-2)));
        Signed(0x150F, 0x00BE, () => (c.Dx, // the threshold itself is without sign
             Word(c.Bx + 0x2F08)));

        // ---- the money loot of the robots, DS:4BDA
        var loot = new int[4];
        int Loot(int player) => (short)loot[player] == Word(0x4BDA + 2 * player) ? loot[player] : Word(0x4BDA + 2 * player);
        bool Player() => c.Bx < 8; // the tests also call with stray player numbers: only the word then
        At(0x0EDE, 0x0444, _ => loot[c.Bx / 2] = 0);
        At(0x0EDE, 0x1656, done =>
        {
            if (!Player()) return;
            loot[c.Bx / 2] = Loot(c.Bx / 2) + Local(-8);
            if (loot[c.Bx / 2] != (short)loot[c.Bx / 2]) done();
        });
        At(0x0EDE, 0x1CA5, done =>
        {
            if (!Player()) return;
            int amount = Loot(c.Bx / 2);
            if (amount == DxAx()) return;
            SetDxAx(amount);
            done();
        });

        // ---- the scale of the wealth graph: at least 1, 32 bit where the drawing reads it, 7FFFh in its word if it does not fit
        int Scale()
        {
            int richest = 0;
            for (int i = 0; i < 4; i++)
                if (p.ReadByte((ushort)(0x3D42 + i)) == 0) richest = Dword(0x2F06 + 4 * i);
            int v = Math.Max(1, richest / 120 + 1);
            foreach (int step in new[] { 10, 100 })
                if (v > step) v = v - v % step + step;
            return v;
        }
        At(0x0825, 0x0360, done =>
        {
            int v = Fit(Scale());
            if (v == Word(scale)) return;
            p.WriteWord(scale, (ushort)v);
            done();
        });
        foreach (ushort after in new ushort[] { 0x0394, 0x041F, 0x0453, 0x05A6 })
            At(0x0825, after, _ =>
            {
                if (Word(scale) == short.MaxValue) SetDxAx(Scale());
            });
        At(0x0825, 0x05C8, done => // height of a point: the low word was kept, and only the upper bound tested
        {
            int v = DxAx();
            if (v == Math.Clamp(v, 0, short.MaxValue)) return;
            c.Ax = (ushort)Math.Clamp(v, 0, short.MaxValue);
            done();
        });

        // ---- negative amounts as text, in the list entry after 2295:0001: every "$" number, and the cash in the trade
        void Print(string text, int back)
        {
            ushort offset = (ushort)((ushort)LocalWord(-4) - back), segment = (ushort)LocalWord(-2);
            for (int i = 0; i < text.Length; i++) m.Mem.Write8(segment, (ushort)(offset + i), (byte)text[i]);
        }
        At(0x0A96, 0x066E, done =>
        {
            if (Local(0x0A) >= 0) return;
            Print(Debt(Local(0x0A), LocalWord(0x0E), "$", (char)p.ReadByte(0x1126)), 1);
            done();
        });
        At(0x0A96, 0x05E3, done =>
        {
            if (Local(0x0A) >= 0 || LocalWord(0x0E) != 5 || (ushort)LocalWord(4) != p.Segment(0x0C29)) return;
            Print(Debt(Local(0x0A), 5, "", (char)p.ReadByte(0x1126)), 0);
            done();
        });
        p.LettersInTheTradeFont();
        return p;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Traders.RefEmu.Machine.PcMachine, object> Lettered = [];

    /// <summary>The trade's font 2 (table entry ES:SI) has only digits: sign and letters from font 0. Once per machine.</summary>
    private static void LettersInTheTradeFont(this OriginalProgram p)
    {
        if (!Lettered.TryAdd(p.Machine, p)) return;
        p.Machine.AddCodeHook(p.Segment(0x23CD), 0x0642, m =>
        {
            if (m.Mem.Read16(m.Cpu.Cs, 0x0586) == 2 && (char)m.Cpu.Ax is '-' or 'K' or 'M' or 'G') m.Cpu.Si -= 2 * 10;
        });
    }

    /// <summary>
    /// How a debt is printed: the first of "$-12345", "-12345", then the same in thousands, millions … that fits into the field of
    /// <paramref name="width"/> characters and its "$". Literal samples: <c>NegativeAmountTextTests</c>.
    /// </summary>
    public static string Debt(int amount, int width, string dollar, char fill)
    {
        string digits = Math.Abs((long)amount).ToString(CultureInfo.InvariantCulture);
        foreach (string letter in new[] { "", "K", "M", "G" })
        {
            if (digits.Length + letter.Length + 1 <= width) return dollar + ("-" + digits + letter).PadLeft(width, fill);
            if (digits.Length + letter.Length + 1 <= width + dollar.Length) return "-" + digits + letter;
            if (digits.Length <= 3) break;
            digits = digits[..^3];
        }
        return new string('-', width + dollar.Length);
    }
}
