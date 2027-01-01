using Traders.RefEmu;

namespace Traders.Tests;

/// <summary>
/// The corrections of #546 (docs/analyse/anzeigefelder.md) in the original: each hook sits at the call that draws a number into
/// a field too narrow for it, and gives the call the digits the number needs, or at the index of a heap or dial beyond its
/// tables. The values come from the original's own stack, registers and data segment, never from the port. A hook that finds
/// nothing to correct changes nothing, so a run without a <c>hit</c> is a run of the unchanged original.
/// </summary>
internal static partial class CorrectedOriginal
{
    /// <summary>Installs the corrections; <paramref name="hit"/> gets the place (image address) of each one that took effect.</summary>
    /// <param name="fill">Gets the arguments of the one call put in (0A96:04D7 in the harvest) instead of the command list, for tests
    /// that replace the routines of the list and record their calls.</param>
    public static OriginalProgram CorrectFields(this OriginalProgram p, Action<(ushort Segment, ushort Offset)>? hit = null,
        Action<short[]>? fill = null)
    {
        var m = p.Machine;
        var c = m.Cpu;
        ushort Arg(int i) => m.Mem.Read16(c.Ss, (ushort)(c.Sp + 2 * i));
        void SetArg(int i, int v) => m.Mem.Write16(c.Ss, (ushort)(c.Sp + 2 * i), (ushort)v);
        int Long(int i) => (int)(Arg(i) | (uint)Arg(i + 1) << 16);
        ushort Frame(int at) => m.Mem.Read16(c.Ss, (ushort)(c.Bp + at));
        void At(ushort segment, ushort offset, Func<bool> correct) =>
            m.AddCodeHook(p.Segment(segment), offset, _ => { if (correct()) hit?.Invoke((segment, offset)); });
        static int Length(int v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;

        // the amount of the week incidents, 2295:0001(number, width, far text + 2): from 10,000 on also over the blank before it
        foreach (ushort call in new ushort[] { 0x0355, 0x0436 })
            At(0x17CB, call, () =>
            {
                m.Mem.Write8(Arg(4), (ushort)(Arg(3) - 1), (byte)' ');
                if (Long(0) < 10_000) return false;
                SetArg(2, 5);
                SetArg(3, Arg(3) - 1);
                return true;
            });

        // 0A96:057A / 0A69:011B(x, y, number, digits, …): the digits the number needs, x moved left by <paramref name="shift"/> per digit
        bool Widen(int digits, int shift)
        {
            int n = Long(2);
            if (n < 0 || Length(n) <= digits) return false;
            SetArg(4, Length(n));
            SetArg(0, Arg(0) - shift * (Length(n) - digits));
            return true;
        }
        At(0x0825, 0x0532, () => Widen(2, 3));   // week axis, centred on its line
        At(0x1DEF, 0x0747, () => Widen(3, 0));   // gains of the gift phase
        At(0x0EDE, 0x156C, () => Widen(3, 0));   // goods looted in the robot battle

        // price line of the shops, 08CF:1543(far text, value, digits) at its entry (return address first)
        At(0x08CF, 0x1543, () =>
        {
            int value = Long(4);
            if (value < 0 || Length(value) <= (short)Arg(6)) return false;
            SetArg(6, Length(value));
            return true;
        });

        // stock in the harvest's panel, 0A96:057A from 22A3:0874: four digits 3 pixels further left, before the player's bar
        int Stock() => (short)p.ReadWord((ushort)(0x3CF4 + 8 * (sbyte)p.ReadByte(0x37AA) + 2 * (short)p.ReadWord(0x45D0)));
        At(0x22A3, 0x08B7, () => Widen(3, 3));
        // the running stock 22A3:082F (at most 999): while the four digits stand there, a filled area 0A96:04D7 (type 11) before it
        At(0x22A3, 0x0869, () =>
        {
            if (Stock() <= 999) return false;
            int x = Arg(0) - 3, y = Arg(1) - 4;
            if (fill is not null)
            {
                fill([(short)x, (short)y, 23, 5, 5]);
                return true;
            }
            ushort entry = p.ReadWord(0x15BA);
            foreach (var (field, value) in new[] { (0x00, x), (0x02, y), (0x0C, 23), (0x0E, 5), (0x10, 5), (0x1A, 11) })
                p.WriteWord((ushort)(entry + field), (ushort)value);
            p.WriteWord(0x15BA, (ushort)(entry + 0x1C));
            p.WriteWord(0x15BE, (ushort)(p.ReadWord(0x15BE) + 1));
            return true;
        });

        // Fat Mike and the contest, 1F63:0EC7: the number 0A69:011B, and the box 0A96:00E2 before it as wide as the longer of the
        // number and the one shown until now (after a payment, 1F63:05C8: the price DS:54B8 more)
        At(0x1F63, 0x0F3C, () => Widen(3, 0));
        At(0x1F63, 0x0EF4, () =>
        {
            int stock = (short)p.ReadWord((ushort)(0x3CFA + 8 * (sbyte)p.ReadByte(0x37AA)));
            if (Frame(2) == 0x05CD) stock = Math.Max(stock, (short)(stock + (short)p.ReadWord(0x54B8)));
            if (stock <= 999) return false;
            SetArg(2, 24);
            return true;
        });

        // the trade: a stock from 1,000 on as whole thousands in its box (after 2295:0001 in 0A96:057A) …
        At(0x0A96, 0x05E3, () =>
        {
            int number = Frame(0x0A) | Frame(0x0C) << 16;
            if (number < 1_000 || Frame(0x0E) != 3 || Frame(4) != p.Segment(0x0C29)) return false;
            string text = $"{number / 1000}K".PadLeft(3, (char)p.ReadByte(0x1126));
            for (int i = 0; i < 3; i++) m.Mem.Write8(Frame(-2), (ushort)(Frame(-4) + i), (byte)text[i]);
            return true;
        });
        p.LettersInTheTradeFont();
        // … its tank: rows 0 … 99, as many as its tables have (count at 0C29:10E2, one row at 0C29:1171, where BX = 4 is a player the routine draws nothing for)
        At(0x0C29, 0x10E2, () =>
        {
            if ((short)c.Ax <= 100) return false;
            c.Ax = 100;
            return true;
        });
        At(0x0C29, 0x1171, () =>
        {
            if ((short)c.Di <= 99) return false;
            c.Bx = 4;
            return true;
        });
        // … the line of the need (need / 10 in AX) and the hand of the dial (position in SI, tables of 101 bytes)
        At(0x0C29, 0x0BAB, () =>
        {
            if ((short)c.Ax <= 100) return false;
            c.Ax = 100;
            return true;
        });
        At(0x0C29, 0x1472, () =>
        {
            if ((short)c.Si <= 100) return false;
            c.Si = 100;
            return true;
        });
        return p;
    }
}
