using System.Globalization;

namespace Traders.Vga.Layers;

/// <summary>Memory outside the data segment, addressed by far pointers (segment:offset of the original).</summary>
public interface IFarMemory
{
    byte Read(ushort segment, ushort offset);

    void Write(ushort segment, ushort offset, byte value);
}

/// <summary>
/// Draw command list 0A96: entries of 1Ch bytes collected at the far pointer DS:15BA (count DS:15BE), executed in
/// order by 0A96:06A8 through the handler table DS:01F4 (17 far pointers, type word at entry + 1Ah).
/// </summary>
public sealed partial class GraphicsLayers
{
    /// <summary>DS:0142 – character advance for text shadows (signed byte); DS:0143 – shadow height (signed byte).</summary>
    public const int TextAdvance = 0x0142, ShadowHeight = 0x0143;

    /// <summary>DS:0154 – EGA colour map, 16 bytes per palette DS:09C8 (used when DS:090E ≠ 1).</summary>
    public const int EgaColorMap = 0x0154, EgaPalette = 0x09C8;

    /// <summary>DS:01F4 – far pointers to the 17 handlers (types 0…16).</summary>
    public const int HandlerTable = 0x01F4;

    /// <summary>DS:15BA/15BC – far pointer to the next entry; DS:15BE – number of entries; DS:15C0 – first entry.</summary>
    public const int ListPointer = 0x15BA, ListCount = 0x15BE, ListStart = 0x15C0;

    /// <summary>Size of one entry.</summary>
    public const int EntrySize = 0x1C;

    /// <summary>DS:1126 – fill character for leading blanks of numbers (2295:0062); DS:1127 – format "%*lu".</summary>
    public const int NumberFill = 0x1126;

    /// <summary>Segment value of the data segment in the original's address space (far pointers into DS).</summary>
    public ushort DataSegment { get; set; }

    /// <summary>Memory behind far pointers that do not point into the data segment (optional).</summary>
    public IFarMemory? OtherMemory { get; set; }

    private byte ReadFar(ushort segment, ushort offset)
    {
        if (segment == DataSegment) return Ds[offset];
        return OtherMemory is { } m ? m.Read(segment, offset)
            : throw new InvalidOperationException($"Far pointer {segment:X4}:{offset:X4} outside the data segment without OtherMemory.");
    }

    private void WriteFar(ushort segment, ushort offset, byte value)
    {
        if (segment == DataSegment) Ds[offset] = value;
        else if (OtherMemory is { } m) m.Write(segment, offset, value);
        else throw new InvalidOperationException($"Far pointer {segment:X4}:{offset:X4} outside the data segment without OtherMemory.");
    }

    private ushort ReadFar16(ushort segment, ushort offset) =>
        (ushort)(ReadFar(segment, offset) | (ReadFar(segment, (ushort)(offset + 1)) << 8));

    private void WriteFar16(ushort segment, ushort offset, ushort value)
    {
        WriteFar(segment, offset, (byte)value);
        WriteFar(segment, (ushort)(offset + 1), (byte)(value >> 8));
    }

    /// <summary>Zero-terminated string at a far address (bytes before the 0).</summary>
    private byte[] ReadString(ushort segment, ushort offset)
    {
        var bytes = new List<byte>();
        for (ushort o = offset; ; o++)
        {
            byte b = ReadFar(segment, o);
            if (b == 0) return [.. bytes];
            bytes.Add(b);
            if (bytes.Count > 0x10000) throw new InvalidOperationException("String without terminator.");
        }
    }

    // ------------------------------------------------------------------ list management

    /// <summary>[ORIGINAL] 0A96:000A(advance, height): DS:0142/0143 for the text shadow (bytes).</summary>
    public void SetTextShadow(ushort advance, ushort height)
    {
        // [ORIGINAL] 0A96:000A instruction count 8
        Driver.Charge(8);
        Ds[TextAdvance] = (byte)advance;
        Ds[ShadowHeight] = (byte)height;
    }

    /// <summary>[ORIGINAL] 0A96:001B: empty the list (count 0, pointer DS:15C0).</summary>
    public void ClearList()
    {
        // [ORIGINAL] 0A96:001B instruction count 7
        Driver.Charge(7);
        Set16(ListCount, 0);
        Set16(ListPointer, ListStart);
        Set16(ListPointer + 2, DataSegment);
    }

    /// <summary>
    /// [ORIGINAL] 0A96:06A8: execute all entries from DS:15C0 (pointer and count are reset first, then advance with each
    /// entry). The list is not emptied: afterwards count and pointer stand behind the last entry again, so a second
    /// call draws the same entries once more (21FD:060D uses this for both pages).
    /// </summary>
    public void ExecuteList()
    {
        // [ORIGINAL] 0A96:06A8 instruction count: 13 + 9 per entry (with the far call of its handler) + the handler
        Driver.Charge(13);
        short n = (short)U16(ListCount);
        Set16(ListPointer, ListStart);
        Set16(ListPointer + 2, DataSegment);
        Set16(ListCount, 0);
        while ((short)U16(ListCount) < n)
        {
            ushort type = Field(0x1A);
            ushort handler = U16(HandlerTable + (ushort)(type << 2));
            ushort handlerSegment = U16(HandlerTable + (ushort)(type << 2) + 2);
            Driver.Charge(9);
            Execute(handlerSegment, handler);
            Set16(ListPointer, (ushort)(U16(ListPointer) + EntrySize));
            Set16(ListCount, (ushort)(U16(ListCount) + 1));
        }
    }

    private ushort EntrySegment => U16(ListPointer + 2);

    private ushort EntryOffset => U16(ListPointer);

    private ushort Field(int at) => ReadFar16(EntrySegment, (ushort)(EntryOffset + at));

    private void SetField(int at, ushort value) => WriteFar16(EntrySegment, (ushort)(EntryOffset + at), value);

    /// <summary>Appends an entry: the given fields, then the type at + 1Ah, count + 1, pointer + 1Ch.</summary>
    private void Enqueue(ushort type, params (int At, ushort Value)[] fields)
    {
        Driver.Charge(EnqueueCost[type]);
        foreach (var (at, value) in fields) SetField(at, value);
        SetField(0x1A, type);
        Advance();
    }

    /// <summary>
    /// [ORIGINAL] 0A96:0030 … 0686 instruction counts of the enqueue routines by entry type (straight code): 0030, 0089, 00E2,
    /// 020E 26; 013B 32; 01AA 29; 0267 32; 0311, 035F, 03AD 23; 0433 23; 0481 27; 04D7 23; 0525 25; 0686 11; 03FB 17.
    /// </summary>
    private static readonly int[] EnqueueCost = [26, 26, 26, 32, 29, 26, 32, 23, 23, 23, 27, 23, 25, 0, 11, 17, 23];

    private void Advance()
    {
        Set16(ListCount, (ushort)(U16(ListCount) + 1));
        Set16(ListPointer, (ushort)(U16(ListPointer) + EntrySize));
    }

    // ------------------------------------------------------------------ enqueue (one routine per entry type)

    /// <summary>[ORIGINAL] 0A96:0030: type 0, blit RAM atlas → page.</summary>
    public void AddBlit(ushort sx, ushort sy, ushort w, ushort h, ushort dx, ushort dy) =>
        Enqueue(0, (0x0, sx), (0x2, sy), (0xC, w), (0xE, h), (0x4, dx), (0x6, dy));

    /// <summary>[ORIGINAL] 0A96:0089: type 1, copy RAM atlas → RAM atlas.</summary>
    public void AddAtlasCopy(ushort sx, ushort sy, ushort w, ushort h, ushort dx, ushort dy) =>
        Enqueue(1, (0x0, sx), (0x2, sy), (0xC, w), (0xE, h), (0x4, dx), (0x6, dy));

    /// <summary>[ORIGINAL] 0A96:00E2: type 2, copy page → page.</summary>
    public void AddPageCopy(ushort sx, ushort sy, ushort w, ushort h, ushort dx, ushort dy) =>
        Enqueue(2, (0x0, sx), (0x2, sy), (0xC, w), (0xE, h), (0x4, dx), (0x6, dy));

    /// <summary>[ORIGINAL] 0A96:013B: type 3, masked blit (mask at mx, my).</summary>
    public void AddMaskedBlit(ushort sx, ushort sy, ushort mx, ushort my, ushort w, ushort h, ushort dx, ushort dy) =>
        Enqueue(3, (0x0, sx), (0x2, sy), (0xC, w), (0xE, h), (0x4, dx), (0x6, dy), (0x8, mx), (0xA, my));

    /// <summary>[ORIGINAL] 0A96:01AA: type 4, fill the mask in a colour.</summary>
    public void AddMaskFill(ushort mx, ushort my, ushort w, ushort h, ushort dx, ushort dy, ushort color) =>
        Enqueue(4, (0x0, mx), (0x2, my), (0xC, w), (0xE, h), (0x4, dx), (0x6, dy), (0x10, color));

    /// <summary>[ORIGINAL] 0A96:020E: type 5, OR blit.</summary>
    public void AddOrBlit(ushort sx, ushort sy, ushort w, ushort h, ushort dx, ushort dy) =>
        Enqueue(5, (0x0, sx), (0x2, sy), (0xC, w), (0xE, h), (0x4, dx), (0x6, dy));

    /// <summary>[ORIGINAL] 0A96:0267: type 6, area w × h tiled with the tile tw × th.</summary>
    public void AddTiles(ushort sx, ushort sy, ushort tw, ushort th, ushort dx, ushort dy, ushort w, ushort h) =>
        Enqueue(6, (0x0, sx), (0x2, sy), (0xC, tw), (0xE, th), (0x4, dx), (0x6, dy), (0x8, w), (0xA, h));

    /// <summary>[ORIGINAL] 0A96:0311: type 7, blit 8 pixels wide.</summary>
    public void AddBlit8(ushort sx, ushort sy, ushort h, ushort dx, ushort dy) => AddFixed(7, sx, sy, h, dx, dy);

    /// <summary>[ORIGINAL] 0A96:035F: type 8, blit 16 pixels wide.</summary>
    public void AddBlit16(ushort sx, ushort sy, ushort h, ushort dx, ushort dy) => AddFixed(8, sx, sy, h, dx, dy);

    /// <summary>[ORIGINAL] 0A96:03AD: type 16, blit 32 pixels wide.</summary>
    public void AddBlit32(ushort sx, ushort sy, ushort h, ushort dx, ushort dy) => AddFixed(16, sx, sy, h, dx, dy);

    private void AddFixed(ushort type, ushort sx, ushort sy, ushort h, ushort dx, ushort dy) =>
        Enqueue(type, (0x0, sx), (0x2, sy), (0xE, h), (0x4, dx), (0x6, dy));

    /// <summary>[ORIGINAL] 0A96:02D6: five type-7 blits side by side (source and target x + 8 each).</summary>
    public void AddBlit40(ushort sx, ushort sy, ushort h, ushort dx, ushort dy)
    {
        // [ORIGINAL] 0A96:02D6 instruction count: 13 + 16 per call of 0311 (its own 23 charged there)
        Driver.Charge(13 + 5 * 16);
        for (int i = 0; i < 5; i++)
        {
            AddBlit8(sx, sy, h, dx, dy);
            sx = (ushort)(sx + 8);
            dx = (ushort)(dx + 8);
        }
    }

    /// <summary>[ORIGINAL] 0A96:03FB: type 15, pixel.</summary>
    public void AddPixel(ushort x, ushort y, ushort color) => Enqueue(15, (0x0, x), (0x2, y), (0x10, color));

    /// <summary>[ORIGINAL] 0A96:0433: type 9, line.</summary>
    public void AddLine(ushort x1, ushort y1, ushort x2, ushort y2, ushort color) =>
        Enqueue(9, (0x0, x1), (0x2, y1), (0x4, x2), (0x6, y2), (0x10, color));

    /// <summary>[ORIGINAL] 0A96:0481: type 10, rectangle outline (corners x, y and x + w − 1, y + h − 1).</summary>
    public void AddFrame(ushort x, ushort y, ushort w, ushort h, ushort color) =>
        Enqueue(10, (0x0, x), (0x2, y), (0x4, (ushort)(x + w - 1)), (0x6, (ushort)(y + h - 1)), (0x10, color));

    /// <summary>[ORIGINAL] 0A96:04D7: type 11, filled rectangle.</summary>
    public void AddFilledRect(ushort x, ushort y, ushort w, ushort h, ushort color) =>
        Enqueue(11, (0x0, x), (0x2, y), (0xC, w), (0xE, h), (0x10, color));

    /// <summary>[ORIGINAL] 0A96:0525: type 12, text at a far address with colour and shadow colour (&lt; 0 = none).</summary>
    public void AddText(ushort x, ushort y, ushort textOffset, ushort textSegment, ushort color, ushort shadow) =>
        Enqueue(12, (0x12, textOffset), (0x14, textSegment), (0x0, x), (0x2, y), (0x10, color), (0x8, shadow));

    /// <summary>
    /// [ORIGINAL] 0A96:057A: type 13, number as text: the digits are formatted by 2295:0001 into the entry itself
    /// (from + 12h, terminated after <paramref name="digits"/> characters, which may run into the next entry).
    /// </summary>
    public void AddNumber(ushort x, ushort y, uint number, ushort digits, ushort color, ushort shadow) =>
        AddNumber(x, y, number, digits, color, shadow, dollar: false, amount: false);

    /// <summary>0A96:057A for an amount of money without "$" (cash in the trade): a negative one as <see cref="NegativeAmount"/>.</summary>
    public void AddPlainAmount(ushort x, ushort y, uint number, ushort digits, ushort color, ushort shadow) =>
        AddNumber(x, y, number, digits, color, shadow, dollar: false, amount: true);

    /// <summary>
    /// 0A96:057A for a count in a box without room for more than <paramref name="digits"/> characters (the stock in the trade): a
    /// longer number in whole thousands, 1,040 as " 1K" (the letters of <see cref="NegativeAmount"/>).
    /// </summary>
    // [APPROX] 0A96:057A – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#546): the original cuts the number, 1,040 appeared as 104.
    public void AddBoxedNumber(ushort x, ushort y, uint number, ushort digits, ushort color, ushort shadow)
    {
        string s = number.ToString(CultureInfo.InvariantCulture);
        if (unchecked((int)number) < 0 || s.Length <= digits)
        {
            AddNumber(x, y, number, digits, color, shadow);
            return;
        }
        Driver.Charge(41 + FormatNumberCost(number, (short)digits)); // the computing time stays that of the original's call
        AddNumberText(x, y, digits, color, shadow, ((number / 1_000).ToString(CultureInfo.InvariantCulture) + "K").PadLeft(digits, (char)Ds[NumberFill]));
    }

    /// <summary>A type 13 entry (0A96:057A) with its text given.</summary>
    private void AddNumberText(ushort x, ushort y, ushort digits, ushort color, ushort shadow, string s)
    {
        ushort seg = EntrySegment, text = StartNumber(x, y, digits, color, shadow);
        for (int i = 0; i < s.Length; i++) WriteFar(seg, (ushort)(text + i), (byte)s[i]);
        WriteFar(seg, (ushort)(text + s.Length), 0);
        Advance();
    }

    /// <summary>The fields of a type 13 entry without its text; returns the offset of the text.</summary>
    private ushort StartNumber(ushort x, ushort y, ushort digits, ushort color, ushort shadow)
    {
        SetField(0x0, x);
        SetField(0x2, y);
        SetField(0x10, color);
        SetField(0x8, shadow);
        SetField(0x4, digits);
        SetField(0x1A, 13);
        return (ushort)(EntryOffset + 0x12);
    }

    /// <summary>
    /// [ORIGINAL] 0A96:05FB: like 057A with a leading "$" (digits from + 13h). Everything the game prints with it is money, so a
    /// number with the sign bit is a debt (<see cref="NegativeAmount"/>).
    /// </summary>
    public void AddAmount(ushort x, ushort y, uint number, ushort digits, ushort color, ushort shadow) =>
        AddNumber(x, y, number, digits, color, shadow, dollar: true, amount: true);

    private void AddNumber(ushort x, ushort y, uint number, ushort digits, ushort color, ushort shadow, bool dollar, bool amount)
    {
        // [ORIGINAL] 0A96:057A instruction count 41, 0A96:05FB 44 (each with its call of 2295:0001, charged there)
        Driver.Charge(dollar ? 44 : 41);
        if (amount && unchecked((int)number) < 0)
        {
            string s = NegativeAmount(unchecked((int)number), (short)digits, dollar, (char)Ds[NumberFill]);
            Driver.Charge(FormatNumberCost(number, (short)digits)); // the computing time stays that of the original's call
            AddNumberText(x, y, digits, color, shadow, s);
            return;
        }
        ushort seg = EntrySegment, text = StartNumber(x, y, digits, color, shadow);
        if (dollar)
        {
            WriteFar(seg, text, (byte)'$');
            text++;
        }
        FormatNumber(number, digits, text, seg);
        WriteFar(seg, (ushort)(text + digits), 0);
        Advance();
    }

    /// <summary>
    /// Text of a negative amount in the field of 0A96:057A (<paramref name="width"/> characters) or, with
    /// <paramref name="dollar"/>, of 0A96:05FB (one more for the "$"): minus sign and digits, right-aligned like the original's
    /// numbers. If that is too long, the minus sign takes the place of the "$"; then the amount is cut to whole thousands (K),
    /// millions (M) or thousand millions (G). It never leaves the
    /// field; one too narrow for all of this (none in the game) is filled with minus signs. The core has the same rule for the end
    /// screens (<c>Traders.Core.Rules.AmountText</c>).
    /// </summary>
    // [APPROX] 0A96:05FB – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original prints every number
    // without sign and cuts it to the field: −1 appeared as $42949 (of 4294967295).
    public static string NegativeAmount(int amount, int width, bool dollar, char fill)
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

    /// <summary>[ORIGINAL] 0A96:0686: type 14, line pattern.</summary>
    public void AddLinePattern(ushort pattern) => Enqueue(14, (0x0, pattern));

    /// <summary>[ORIGINAL] 2295:0062(c): DS:1126 = fill character for numbers.</summary>
    public void SetNumberFill(ushort c)
    {
        // [ORIGINAL] 2295:0062 instruction count 6
        Driver.Charge(6);
        Ds[NumberFill] = (byte)c;
    }

    /// <summary>
    /// [ORIGINAL] 2295:0001(number, width, far target): sprintf("%*lu", width, number) into a 22-byte stack buffer,
    /// leading blanks and zeros (at most width − 1) replaced by DS:1126, then exactly width characters copied (a longer
    /// number loses its last digits). Widths above 21 overflow the original's buffer and are not supported.
    /// </summary>
    public void FormatNumber(uint number, ushort width, ushort targetOffset, ushort targetSegment)
    {
        short w = (short)width;
        if (w > 21) throw new ArgumentOutOfRangeException(nameof(width), "The original's buffer holds 22 bytes.");
        string s = number.ToString(CultureInfo.InvariantCulture);
        Driver.Charge(FormatNumberCost(number, w, s.Length));
        s = w >= 0 ? s.PadLeft(w) : s.PadRight(-w);
        var buffer = new byte[Math.Max(s.Length + 1, 22)];
        for (int i = 0; i < s.Length; i++) buffer[i] = (byte)s[i];
        for (int i = 0; w - 1 > i; i++)
        {
            if (buffer[i] is (byte)' ' or (byte)'0') buffer[i] = Ds[NumberFill];
            else break;
        }
        for (int i = 0; i < w; i++) WriteFar(targetSegment, (ushort)(targetOffset + i), buffer[i]);
    }

    /// <summary>
    /// [ORIGINAL] 2295:0001 instruction count with sprintf (0000:3382, __vprinter 0000:462E, __longtoa 0000:3E68) for a width
    /// w ≥ 0 and a number of L digits: 2295:0001 itself 32 + 7 per character copied + 10 per leading blank replaced + 5 when
    /// the replacement stops at a digit; __longtoa 6 per digit + 2, or with k divisions of a number ≥ 65536 (div of the high
    /// word) 3 + 3·k more; the digit output 8 per digit; __vprinter 289 + 6 per digit + 1 for an odd number of digits + 79
    /// per pad blank, 2 more for a number ≥ 2^31 (sign test), 2 for a low word 0 and 1 more for 0. Measured and checked
    /// against the RefEmu for random numbers and widths 0…12 (CommandListCostTests).
    /// </summary>
    // [APPROX] negative widths (left-justified, not used by the game) are charged like width 0
    private static long FormatNumberCost(uint number, short w, int digits)
    {
        int k = 0;
        for (uint n = number; n >= 0x10000; n /= 10) k++;
        long cost = 289 + 32 + 20L * digits + (k == 0 ? 2 : 3 + 3 * k) + (digits & 1);
        if (number >= 0x8000_0000) cost += 2;
        if ((ushort)number == 0) cost += number == 0 ? 3 : 2;
        if (w <= 0) return cost;
        int pad = Math.Max(w - digits, 0);
        return cost + 7L * w + 89L * pad + (w - 1 > pad ? 5 : 0);
    }

    /// <summary>The count of 2295:0001 for a number written by the core (the week incidents' amounts).</summary>
    public static long FormatNumberCost(uint number, short w) =>
        FormatNumberCost(number, w, number.ToString(CultureInfo.InvariantCulture).Length);

    // ------------------------------------------------------------------ execution (handlers of DS:01F4)

    private void Execute(ushort segment, ushort offset)
    {
        if (segment != 0x0A96 && segment != (ushort)(DataSegment - 0x28DC + 0x0A96))
            throw new NotSupportedException($"Handler {segment:X4}:{offset:X4} outside 0A96.");
        // [ORIGINAL] 0A96:06A8 – instruction counts of its handlers 06E4 … 0C3E (VGA; other cards 9 more for the colour map), the driver
        // routines charged there: 06E4, 0720, 075C, 0848 18; 0798 22; 07E4 25; 094F, 0987, 09BF 18; 09F7 23; 0A51 53; 0B20 23;
        // 0B7A 17 and 0BB2 18 (with 0C68 charged there); 0BE9 8; 0BFB 17; 0884 below
        Driver.Charge(offset switch
        {
            0x06E4 or 0x0720 or 0x075C or 0x0848 or 0x094F or 0x0987 or 0x09BF or 0x0BB2 => 18,
            0x0798 => 22,
            0x07E4 => IsVga ? 25 : 34,
            0x09F7 or 0x0B20 => IsVga ? 23 : 32,
            0x0A51 => IsVga ? 53 : 62,
            0x0B7A or 0x0BFB => offset == 0x0BFB && !IsVga ? 26 : 17,
            0x0BE9 => 8,
            _ => 0,
        });
        switch (offset)
        {
            case 0x06E4: Driver.BlitAtlasToPage(Field(0x0), Field(0x2), Field(0xC), Field(0xE), Field(0x4), Field(0x6)); break;
            case 0x0720: Driver.CopyAtlasToAtlas(Field(0x0), Field(0x2), Field(0xC), Field(0xE), Field(0x4), Field(0x6)); break;
            case 0x075C: Driver.CopyPageToPage(Field(0x0), Field(0x2), Field(0xC), Field(0xE), Field(0x4), Field(0x6)); break;
            case 0x0798:
                Driver.MaskedBlit(Field(0x0), Field(0x2), Field(0xC), Field(0xE), Field(0x4), Field(0x6), Field(0x8), Field(0xA));
                break;
            case 0x07E4:
                Driver.MaskFill(Field(0x0), Field(0x2), Field(0xC), Field(0xE), Field(0x4), Field(0x6), MapColor(Field(0x10)));
                break;
            case 0x0848: Driver.OrAtlasToPage(Field(0x0), Field(0x2), Field(0xC), Field(0xE), Field(0x4), Field(0x6)); break;
            case 0x0884: ExecuteTiles(); break;
            case 0x094F: Driver.BlitAtlasToPageFixed(Field(0x0), Field(0x2), 1, Field(0xE), Field(0x4), Field(0x6)); break;
            case 0x0987: Driver.BlitAtlasToPageFixed(Field(0x0), Field(0x2), 2, Field(0xE), Field(0x4), Field(0x6)); break;
            case 0x09BF: Driver.BlitAtlasToPageFixed(Field(0x0), Field(0x2), 4, Field(0xE), Field(0x4), Field(0x6)); break;
            case 0x09F7:
                Driver.Color = MapColor(Field(0x10));
                Driver.DrawLine(Field(0x0), Field(0x2), Field(0x4), Field(0x6));
                break;
            case 0x0A51: ExecuteFrame(); break;
            case 0x0B20:
                Driver.Color = MapColor(Field(0x10));
                Driver.FillRect(Field(0x0), Field(0x2), Field(0xC), Field(0xE));
                break;
            case 0x0B7A: DrawText(Field(0x0), Field(0x2), Field(0x12), Field(0x14), Field(0x10), Field(0x8)); break;
            case 0x0BB2: DrawText(Field(0x0), Field(0x2), (ushort)(EntryOffset + 0x12), EntrySegment, Field(0x10), Field(0x8)); break;
            case 0x0BE9: Driver.LinePattern = Field(0x0); break;
            case 0x0BFB: Driver.SetPixel(Field(0x0), Field(0x2), MapColor(Field(0x10))); break;
            default: throw new NotSupportedException($"Handler 0A96:{offset:X4} is not a list handler.");
        }
    }

    /// <summary>
    /// [ORIGINAL] 0A96:07E4 and others: on cards other than VGA the colour is mapped through DS:0154 + 16·[09C8] +
    /// (colour ∧ 0Fh) (signed byte); VGA uses it unchanged.
    /// </summary>
    private ushort MapColor(ushort color)
    {
        if (IsVga) return color;
        ushort at = (ushort)((U16(EgaPalette) << 4) + (color & 0x0F));
        return (ushort)(short)(sbyte)Ds[(EgaColorMap + at) & 0xFFFF];
    }

    /// <summary>
    /// [ORIGINAL] 0A96:0884: rows si = 0, th, 2·th … while si &lt; h and columns di = 0, tw … while di &lt; w (signed);
    /// the last row/column is cut to h − si / w − di; each cell is a type-0 blit to (dx + di, dy + si).
    /// </summary>
    private void ExecuteTiles()
    {
        ushort sx = Field(0x0), sy = Field(0x2), dx = Field(0x4), dy = Field(0x6);
        ushort tw = Field(0xC), th = Field(0xE), w = Field(0x8), h = Field(0xA);
        // [ORIGINAL] 0A96:0884 instruction count: 38 + 14 per row + 22 per cell (the blit charged there)
        Driver.Charge(38);
        for (ushort si = 0; (short)si < (short)h; si = (ushort)(si + th))
        {
            Driver.Charge(14);
            ushort rowH = (short)(ushort)(si + th) > (short)h ? (ushort)(h - si) : th;
            for (ushort di = 0; (short)di < (short)w; di = (ushort)(di + tw))
            {
                ushort colW = (short)(ushort)(di + tw) > (short)w ? (ushort)(w - di) : tw;
                Driver.Charge(22);
                Driver.BlitAtlasToPage(sx, sy, colW, rowH, (ushort)(dx + di), (ushort)(dy + si));
            }
        }
    }

    /// <summary>[ORIGINAL] 0A96:0A51: four lines (top, right, bottom, left) between the stored corners.</summary>
    private void ExecuteFrame()
    {
        Driver.Color = MapColor(Field(0x10));
        ushort x1 = Field(0x0), y1 = Field(0x2), x2 = Field(0x4), y2 = Field(0x6);
        Driver.DrawLine(x1, y1, x2, y1);
        Driver.DrawLine(x2, y1, x2, y2);
        Driver.DrawLine(x2, y2, x1, y2);
        Driver.DrawLine(x1, y2, x1, y1);
    }

    /// <summary>
    /// [ORIGINAL] 0A96:0C68(x, y, far text, colour, shadow): nothing for a null pointer. Colours mapped on non-VGA
    /// cards (the shadow only if ≥ 0). Shadow ≥ 0: rectangle (x, y − [0143] + 1, strlen · [0142], [0143]) in the shadow
    /// colour, both bytes signed; then the text in the colour (23CD:05DD).
    /// </summary>
    public void DrawText(ushort x, ushort y, ushort textOffset, ushort textSegment, ushort color, ushort shadow)
    {
        // [ORIGINAL] 0A96:0C68 instruction count: 14 for a null pointer; else 26, 43 more with a shadow (with strlen
        // 0000:42E5, 16 for a segment ≠ 0), other cards 11 more and 9 for a mapped shadow; 05C3, 31A6 and 05DD charged there
        if (textOffset == 0 && textSegment == 0)
        {
            Driver.Charge(14);
            return;
        }
        Driver.Charge(26 + (IsVga ? 0 : (short)shadow >= 0 ? 20 : 11) + ((short)shadow >= 0 ? 27 + StrlenCost(textSegment) : 0));
        if (!IsVga)
        {
            color = MapColor(color);
            if ((short)shadow >= 0) shadow = MapColor(shadow);
        }
        var text = ReadString(textSegment, textOffset);
        if ((short)shadow >= 0)
        {
            Driver.Color = shadow;
            short height = (sbyte)Ds[ShadowHeight], advance = (sbyte)Ds[TextAdvance];
            Driver.FillRect(x, (ushort)(y - height + 1), (ushort)(text.Length * advance), (ushort)height);
        }
        Driver.Color = color;
        Driver.DrawText(x, y, text);
    }

    /// <summary>
    /// [ORIGINAL] 0A96:0C3F(i): copy the hidden page – 0B67:0299 with the low word of the page number DS:40DE[i]; on
    /// the Tandy cards (2, 63h) 21FD:051F first.
    /// </summary>
    public void CopyGamePage(ushort index)
    {
        ushort mode = U16(CardMode);
        if (mode is 2 or 0x63) throw new NotSupportedException($"Display mode {mode}: only VGA is ported.");
        // [ORIGINAL] 0A96:0C3F instruction count on VGA: 6 to the card tests, 5 with the call of 0B67:0299, 3 for the return
        // (computing time, #429)
        Driver.Charge(6 + 5 + 3);
        CopyPage(U16(PageNumbers + (ushort)(index << 2)));
    }
}
