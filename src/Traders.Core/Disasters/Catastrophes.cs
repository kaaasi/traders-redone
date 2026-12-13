using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.Pixels;
using Traders.Core.Rules;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.Core.Week;
using E = Traders.Core.Disasters.DisasterEventKind;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Disasters;

/// <summary>
/// The catastrophes 111D:0009 behind the guard (finding docs/routines/111D_0009_katastrophen.md, rest from 111D:001E): the
/// draw whether a catastrophe strikes, its kind, the ranks, the title and the star show 111D:0112 (on the core's rule page,
/// src/Traders.Core/Pixels), then one of the kinds 111D:0264,
/// 03B7, 0519 with its effect on the fields, and the wait loop. Every yielded wait is one frame. random(n) yields 0…n
/// (OriginalRandom.Next).
/// </summary>
public static class Catastrophes
{
    /// <summary>DS:08CE – picture of the field (V-ANBAU); DS:08D2 – picture of the star show (V-BERGE).</summary>
    public const int FieldPicture = 0x08CE, StarPicture = 0x08D2;

    /// <summary>DS:385C – far pointer to the title text of the catastrophe.</summary>
    public const int TitleText = 0x385C;

    /// <summary>DS:3854, 384C, 3834 – far pointers to the message lines of the kinds 0264 (2 lines), 03B7 (2), 0519 (6).</summary>
    public const int Message0264 = 0x3854, Message03B7 = 0x384C, Message0519 = 0x3834;

    /// <summary>
    /// DS:07A0, 0780 – 12-bit palettes of the kinds (0780 is shared by 03B7 and 0519): 111D pushes them for 21FD:026C, which
    /// ignores its argument; 03B7 reads DS:0780 for its colours.
    /// </summary>
    public const int Palette0264 = 0x07A0, Palette03B7 = 0x0780;

    /// <summary>DS:00A8 – palette of the field picture.</summary>
    public const int FieldPalette = 0x00A8;

    private const short Headquarters = 4, Rocket = 3, Empty = -2;

    // Retraces per stage of the fades 21FD:037D (0185(4)) and 21FD:0329 (0185(3)), as in Planting.
    private const int FadeOutRetraces = 4, FadeInRetraces = 3;

    /// <summary>
    /// 111D:001E–0046: random(10) = 0 (1 in 11), or the week a multiple of 15 (signed remainder), strikes; then the kind
    /// random(2) (0 → 0264, 1 → 03B7, 2 → 0519). Null: no catastrophe (only the first number is drawn).
    /// </summary>
    // [ORIGINAL] 111D:0009 – rest 001E–0046: random(10), week % 15 (idiv), random(2)
    public static short? Choose(Dgroup d, OriginalRandom random) => Choose(d, random, null);

    /// <summary>The same, charging its computing time to <paramref name="c"/> (#429).</summary>
    // [ORIGINAL] 111D:0009 instruction count from 001E: mov, push, call 21FD:01BA (3), pop, or, jz (3); a number ≠ 0 mov, mov, cwd, idiv,
    // or, jz (6), no multiple of 15 jmp and pop si, pop bp, retf (4); else mov, push, call 01BA (3), pop, mov (2)
    public static short? Choose(Dgroup d, OriginalRandom random, LogicCost? c)
    {
        if (c is not null) c.Charge(3 + OriginalRandom.Cost(random.Seed, 10) + 3);
        if (random.Next(10) != 0)
        {
            c?.Charge(6);
            if (d.S16(L.Week) % 15 != 0)
            {
                c?.Charge(1 + 3);
                return null;
            }
        }
        if (c is not null) c.Charge(3 + OriginalRandom.Cost(random.Seed, 2) + 2);
        return random.Next(2);
    }

    /// <summary>Instructions of the pixel read 23CD:06DE (the driver's 3764 with 30D1) the star show calls per star.</summary>
    // [ORIGINAL] 23CD:3764 instruction count: 1 (stub 06DE) + 36 (with 23CD:3162) and 23CD:30D1 (16)
    public const long PixelReadCost = 37 + 16;

    /// <summary>Own instructions of 111D:07E2(x, on) (one column; 0A69:002C, 0A96:0030, 001B and 06A8 are the output's).</summary>
    // [ORIGINAL] 111D:07E2 instruction count: 17 to the top test (negative: xor, 1), 8 for the height, call 0A96:001B, cmp, jnz
    // (3); on 10 with the call of 0A69:002C, off 13 with the call of 0A96:0030; call 06A8, pop, pop, mov sp, pop bp, retf (6)
    public static long ColumnCost(short x, bool on) => 17 + (Int16Math.S(0x2D - x / 3) < 0 ? 1 : 0) + 8 + 3 + (on ? 10 : 13) + 6;

    /// <summary>
    /// 111D:0009 from 001E (after the guard of <see cref="Phases.CatastropheGuardStep"/>), frame by frame. The rule page
    /// <paramref name="page"/> follows the original's drawing where the star show reads it: background and frame of the field
    /// picture on both pages (21FD:060D), then <see cref="StarShow"/>; every page flip and 21FD:0590 change its draw page.
    /// <paramref name="images"/> gives the pixels of picture n (the RAM atlas after 186C:0002(n)). Pixels drawn after the star
    /// show (message windows, flashes, columns) are not applied: nothing in 111D reads them.
    /// </summary>
    // [ORIGINAL] 111D:0009 – rest 001E–010E (ranks, title, star show, kind, wait loop 21FD:0004(3))
    // [ORIGINAL] 111D:0009 instruction count from 0048: call 0825:06CB (1), push, call 186C:0002 (2), pop, mov, push, call
    // 21FD:037D (4); pop, call 0A96:001B, call 0609:1ED9 (3), the frame 9 with the call of 0609:1256, add (1), the title 17 with
    // the call of 0A69:00D3, add, call 21FD:060D (2); push ds, mov, push, call 21FD:026C, pop, pop, call 0329 (7); push, call
    // 186C:0002, pop, mov, push, call 037D (6); pop, call 0112 (2); mov, or, jz (3), kind 1 cmp, jz (2 more), kind 2 4 more,
    // the call (1) and jmp (1); mov, push, call 21FD:0004 (3), pop, pop si, pop bp, retf (4)
    public static IEnumerable<FieldWait> Run(
        Dgroup d, OriginalRandom random, IDisasterHost host, RulePage page, Func<int, IndexedImage> images,
        DisasterTexts texts)
    {
        var c = host.Cost;
        short? kind = Choose(d, random, c);
        if (kind is not { } k) yield break;
        c?.Charge(1);
        Ranking.Apply(d, c);
        c?.Charge(2 + 4);
        var atlas = Load(d, host, images, FieldPicture);
        foreach (var w in FadeOut(d, host, 0x550)) yield return w;
        c?.Charge(3 + ReportCost.Background + 9 + ReportCost.Border + 1 + 17 + 2 + 5);
        Emit(host, E.ClearList);
        Emit(host, E.DrawBackground);
        Emit(host, E.DrawFrame, 0x8C, 0x88, 0xA0, 0x2C);
        Emit(host, E.DrawTitle, 0x8C, 0xA0, 0xA0, d.S16(TitleText), d.S16(TitleText + 2), 5, 0x0B, -1, 1);
        // The title 0A69:00D3 is not drawn on the rule page: it lies below row 146, the lowest row 0112 reads on this page
        // (test: rule page equal to the VRAM in the read rows at the entry of 0112).
        void Backdrop()
        {
            FieldBackdrop.Background(page, atlas);
            FieldBackdrop.Frame(page, atlas, 0x8C, 0x88, 0xA0, 0x2C);
        }
        foreach (var w in BothPages(d, host, page, Backdrop)) yield return w;
        c?.Charge(3 + 7 + Planting.PaletteCopyCost);
        Emit(host, E.BasePalette, FieldPalette);
        foreach (var w in FadeIn(d, host)) yield return w;
        c?.Charge(6);
        atlas = Load(d, host, images, StarPicture);
        foreach (var w in FadeOut(d, host, 0x550)) yield return w;
        c?.Charge(2);
        foreach (var w in StarShow(d, random, host, page, atlas)) yield return w;
        c?.Charge(3 + (k == 1 ? 2 : k == 2 ? 4 : 0) + 1);
        var rest = k switch
        {
            0 => LandRedrawn(d, random, host, page, texts),
            1 => FieldsChanged(d, random, host, page, texts),
            2 => FieldsCleared(d, random, host, page, texts),
            _ => [],
        };
        foreach (var w in rest) yield return w;
        c?.Charge(1 + 3);
        foreach (var w in host.WaitLoop(d, random, 3)) yield return w;
        c?.Charge(4);
    }

    /// <summary>Stars per loop of the star show and the arguments of their positions: x = random(13Fh) ∈ 0…319, y = random(96h) ∈ 0…150.</summary>
    public const int Stars = 0x5A, StarRangeX = 0x13F, StarRangeY = 0x96;

    /// <summary>
    /// 111D:0112 – the star show on the picture in the atlas (V-BERGE). The picture to the draw page; 90 stars at
    /// (random(13Fh), random(96h)), each read on the draw page (23CD:06DE) and, where it is colour 1, set in colour
    /// random(2) + 8; the list executed, the pages flipped. Then on the other page the picture three rows lower with three
    /// rows of colour 1 above, and the same 90 positions read at (x, y − 3) – on that page as it was before 0112, since the
    /// list is executed only afterwards – and set at (x, y) where colour 1. The number of draws depends on the pixels read.
    /// </summary>
    // [ORIGINAL] 111D:0112
    // [ORIGINAL] 111D:0112 instruction count: 24 to the star loop (with the calls of 0A96:001B, 0030, 06A8, 001B); per test
    // cmp, jl (2); per star 3 + 5 with the calls of 21FD:01BA, 9 + 6 for the stores, 3 + 4 around the pixel read 23CD:06DE,
    // colour 1 3 with the call of 01BA, 6 with the call of 0A96:03FB, add (1); inc (1); call 06A8, call 21FD:051F (2); 29 to the
    // second loop (0A96:001B, 0030, 04D7); per star 7 + 8, 3 + 4 around 06DE, colour 1 3 + 8 + 1, inc (1); call 06A8, pop, pop,
    // mov sp, pop bp, retf (6)
    public static IEnumerable<FieldWait> StarShow(
        Dgroup d, OriginalRandom random, IDisasterHost host, RulePage page, IndexedImage atlas)
    {
        var c = host.Cost;
        var list = new List<Action>();
        void Execute()
        {
            Emit(host, E.ExecuteList);
            foreach (var step in list) step();
        }
        void Clear()
        {
            Emit(host, E.ClearList);
            list.Clear();
        }
        void Blit(short sx, short sy, short w, short h, short dx, short dy)
        {
            Emit(host, E.Blit, sx, sy, w, h, dx, dy);
            list.Add(() => page.Blit(atlas, sx, sy, w, h, dx, dy));
        }
        void Star(short x, short y)
        {
            short colour = Int16Math.S(random.Next(2) + 8);
            Emit(host, E.SetPixel, x, y, colour);
            list.Add(() => page.SetPixel(x, y, (byte)colour));
        }

        c?.Charge(24);
        Clear();
        Blit(0, 0, 0x140, 0xC8, 0, 0);
        Execute();
        Clear();
        var stars = new (short X, short Y)[Stars];
        for (int i = 0; i < Stars; i++)
        {
            if (c is not null) c.Charge(2 + 3 + OriginalRandom.Cost(random.Seed, StarRangeX));
            short x = random.Next(StarRangeX);
            if (c is not null) c.Charge(5 + OriginalRandom.Cost(random.Seed, StarRangeY));
            short y = random.Next(StarRangeY);
            c?.Charge(9 + 6 + 3 + PixelReadCost + 4);
            stars[i] = (x, y);
            if (page.Get(x, y) == 1)
            {
                if (c is not null) c.Charge(3 + OriginalRandom.Cost(random.Seed, 2) + 6 + 1);
                Star(x, y);
            }
            c?.Charge(1);
        }
        c?.Charge(2 + 2);
        Execute();
        foreach (var w in FlipPages(d, host, page)) yield return w;
        c?.Charge(29);
        Clear();
        Blit(0, 0, 0x140, 0xC5, 0, 3);
        Emit(host, E.FillRect, 0, 0, 0x140, 3, 1);
        list.Add(() => page.FillRect(0, 0, 0x140, 3, 1));
        foreach (var (x, y) in stars)
        {
            c?.Charge(2 + 7 + 8 + 3 + PixelReadCost + 4);
            short above = Int16Math.S(y - 3);
            if (page.Get(x, above) == 1)
            {
                if (c is not null) c.Charge(3 + OriginalRandom.Cost(random.Seed, 2) + 8 + 1);
                Star(x, Int16Math.S(above + 3));
            }
            c?.Charge(1);
        }
        c?.Charge(2 + 6);
        Execute();
    }

    /// <summary>
    /// 111D:0264 – first kind: flashes (80 double flips), the message, new land quality (0E31:0361 as at a new game), then
    /// every headquarters field gets quality 3 and every rocket field with quality 3 the quality random(2).
    /// </summary>
    // [ORIGINAL] 111D:0264
    // [ORIGINAL] 111D:0264 instruction count: 7 with the call of 21FD:026C, pop, pop, call 0329 (3); xor, mov, push, push, call
    // 21FD:0185 (5) per delay, pop, pop after it (2); mov, push, xor, push, call 21A7:0054 (5), pop, pop, xor, jmp (4); per test
    // cmp, jl (2), per flash call 21FD:0245 (1), call 051F (1), the delay, pop, pop, call 051F (3), the delay, pop, pop, inc (3);
    // the sound off 5 + 2, mov, push, push ds, mov, push, call 0757 (6), add (1), call 0E31:0361 (1), mov, jmp (2); the field
    // loops (per test of a row or column 6, continuing 1 more; per row mov, jmp (2); per field 11 to the kind test, headquarters
    // 11, else 11, rocket 11 more, quality 3 3 with the call of 01BA and 13; inc (1)); the delay, pop, pop, pop si, pop bp, retf
    public static IEnumerable<FieldWait> LandRedrawn(
        Dgroup d, OriginalRandom random, IDisasterHost host, RulePage page, DisasterTexts texts)
    {
        var c = host.Cost;
        c?.Charge(7 + Planting.PaletteCopyCost + 3);
        Emit(host, E.BasePalette, Palette0264);
        foreach (var w in FadeIn(d, host)) yield return w;
        c?.Charge(5);
        foreach (var w in Delay(host, 100)) yield return w;
        c?.Charge(2 + 5);
        c?.ChargeSound(SoundCost.Effect(d));
        c?.Charge(2 + 2);
        Emit(host, E.Sound, 0, 0x48);
        for (int i = 0; i < 0x50; i++)
        {
            c?.Charge(2 + 1 + Planting.PauseCheckCost);
            foreach (var w in host.PauseCheck(d)) yield return w;
            foreach (var w in FlipAndDelay(d, host, page, c)) yield return w;
            c?.Charge(2);
            foreach (var w in FlipAndDelay(d, host, page, c)) yield return w;
            c?.Charge(2 + 1);
        }
        // the stop (0, 0) is no effect command of the host's sound: counted without a point in the work
        if (c is not null) c.Charge(2 + 5 + SoundCost.Effect(d) + 2 + 6);
        Emit(host, E.Sound, 0, 0);
        foreach (var w in Message(d, host, page, texts, Message0264, 2)) yield return w;
        c?.Charge(1 + 1);
        NewGameLand.Create(d, random, c);
        c?.Charge(2);
        ForFields(d, c, cell =>
        {
            sbyte kind = d.S8(Int16Math.U(L.FieldKind + cell));
            int quality = Int16Math.U(L.FieldQuality + cell);
            c?.Charge(11 + 11);
            if (kind == Headquarters) d.Set(quality, (sbyte)3);
            else
            {
                if (kind != Rocket) return;
                c?.Charge(11);
                if (d.S8(quality) != 3) return;
                if (c is not null) c.Charge(3 + OriginalRandom.Cost(random.Seed, 2) + 13);
                d.Set(quality, unchecked((byte)random.Next(2)));
            }
        });
        c?.Charge(5);
        foreach (var w in Delay(host, 100)) yield return w;
        c?.Charge(2 + 3);
    }

    /// <summary>
    /// 111D:03B7 – second kind: colours 2…7 − i of palette DS:0780 brightened step by step and back, the message, then
    /// random(15) + 10 draws of a field (column random(columns − 1), row random(rows − 1), i.e. every column and row); a field that is not a headquarters keeps its owner and gets the kind random(2) (0609:10D2).
    /// </summary>
    // [ORIGINAL] 111D:03B7
    // [ORIGINAL] 111D:03B7 instruction count: 10 with the call of 21FD:026C, pop, pop, call 0329 (3); the delay 5, pop, pop,
    // xor, jmp (4); per di test 2 (cmp, jng; the second loop or, jnl), mov, jmp (2), per si test 4, per colour 8 (7 going back)
    // with the call of 2295:006D and pop, pop, inc (3), the delay 5 and pop, pop, inc (dec) (3); the sounds 5 + 2 each around
    // the delay 5 + 2, mov, jmp (2); mov, push, push ds, mov, push, call 0757 (6), add (1); mov, push, call 01BA (3), pop, add,
    // mov (3), xor, jmp (2); per test mov, dec, cmp, jnl (4), per draw 4 and 6 with the calls of 01BA, 2 + 11 to the headquarters
    // test (headquarters jmp, 1), else 3 with the call of 01BA and 21 with the call of 0609:10D2, add (1); inc (1); 5 to return
    public static IEnumerable<FieldWait> FieldsChanged(
        Dgroup d, OriginalRandom random, IDisasterHost host, RulePage page, DisasterTexts texts)
    {
        var c = host.Cost;
        c?.Charge(10 + Planting.PaletteCopyCost + 3);
        Emit(host, E.BasePalette, Palette03B7);
        foreach (var w in FadeIn(d, host)) yield return w;
        c?.Charge(5);
        foreach (var w in Delay(host, 100)) yield return w;
        c?.Charge(2 + 2);
        for (short di = 0; di <= 5; di++)
        {
            c?.Charge(2 + 2);
            for (short si = 2; 7 - di >= si; si++)
            {
                c?.Charge(4 + 8 + 3);
                Emit(host, E.SetColour, si, Int16Math.S(d.U16(Int16Math.U(Palette03B7 + 2 * si)) + di + 1));
            }
            c?.Charge(4 + 5);
            foreach (var w in Delay(host, 10)) yield return w;
            c?.Charge(3);
        }
        c?.Charge(2 + 5);
        c?.ChargeSound(SoundCost.Effect(d));
        c?.Charge(2 + 5);
        Emit(host, E.Sound, 0, 0x49);
        foreach (var w in Delay(host, 250)) yield return w;
        if (c is not null) c.Charge(2 + 5 + SoundCost.Effect(d) + 2 + 2);
        Emit(host, E.Sound, 0, 0);
        for (short di = 5; di >= 0; di--)
        {
            c?.Charge(2 + 2);
            for (short si = 2; 7 - di >= si; si++)
            {
                c?.Charge(4 + 7 + 3);
                Emit(host, E.SetColour, si, Int16Math.S(d.U16(Int16Math.U(Palette03B7 + 2 * si)) + di));
            }
            c?.Charge(4 + 5);
            foreach (var w in Delay(host, 10)) yield return w;
            c?.Charge(3);
        }
        c?.Charge(2 + 6);
        foreach (var w in Message(d, host, page, texts, Message03B7, 2)) yield return w;
        if (c is not null) c.Charge(1 + 3 + OriginalRandom.Cost(random.Seed, 15) + 3 + 2);
        short count = Int16Math.S(random.Next(15) + 10);
        for (short si = 0; Int16Math.S(count - 1) >= si; si++)
        {
            short columns = Int16Math.S(d.S16(L.FieldColumns) - 1), rows = Int16Math.S(d.S16(L.FieldRows) - 1);
            if (c is not null) c.Charge(4 + 4 + OriginalRandom.Cost(random.Seed, columns));
            d.Set(L.LoopX, unchecked((byte)random.Next(columns)));
            if (c is not null) c.Charge(6 + OriginalRandom.Cost(random.Seed, rows));
            d.Set(L.LoopY, unchecked((byte)random.Next(rows)));
            c?.Charge(2 + 11);
            int cell = Cell(d);
            if (d.S8(Int16Math.U(L.FieldKind + cell)) == Headquarters)
            {
                c?.Charge(1 + 1);
                continue;
            }
            if (c is not null) c.Charge(3 + OriginalRandom.Cost(random.Seed, 2));
            short kind = random.Next(2);
            short owner = d.S8(Int16Math.U(L.FieldOwner + cell));
            if (c is not null) c.Charge(21 + FieldGrid.SetCost(d, d.S8(L.LoopX), d.S8(L.LoopY), owner, kind) + 1 + 1);
            FieldGrid.Set(d, d.S8(L.LoopX), d.S8(L.LoopY), owner, kind);
        }
        c?.Charge(4 + 5);
    }

    /// <summary>
    /// 111D:0519 – third kind (random(2) = 2 in 0009): sweeps of columns over the page shown, flashes, the six-line message,
    /// then every owned field that is not a headquarters is cleared (kind −2, owner kept, 0609:10D2) if random(19) ≤
    /// 11 − 3 · rank of its owner (DS:3D42). DS:37AA is left at the owner of the last field read.
    /// </summary>
    // [ORIGINAL] 111D:0519
    // [ORIGINAL] 111D:0519 instruction count: 10 with the call of 21FD:026C, pop, pop, call 0329 (3); per delay 5 and pop, pop
    // (2); call 21FD:0590 (1); per colour mov, push, mov, push, call 2295:006D (5), pop, pop (2); mov, jmp (2); per test of the
    // sweeps cmp, jl (2), call 21FD:0245 (1), per sound 5 and pop, pop (2), mov si, jmp (2), per column test 2, per column 4 +
    // 3 around 111D:07E2, then the delay and call 0245, mov, jmp (2), the columns back, inc (1); after the sweeps the delay, the
    // colour, two sounds around the delay 1, xor, jmp (2), the columns on and off around the delay 10 and 0245, the sound, xor,
    // jmp (2); per flash test 2, call 0245 (1), call 051F (1), the delay, pop, pop, call 051F (3), the delay, pop, pop, inc (3);
    // the sound off, mov, push, push ds, mov, push, call 0757 (6), add (1), mov, jmp (2); the field loops (per field 13 to the
    // owner test, free jmp (1), else 11, headquarters jmp (1), else 3 with the call of 01BA and 14, above the limit jmp (1), else
    // 12 with the call of 0609:10D2 and add (1); inc (1)); pop, pop, mov sp, pop bp, retf (5)
    public static IEnumerable<FieldWait> FieldsCleared(
        Dgroup d, OriginalRandom random, IDisasterHost host, RulePage page, DisasterTexts texts)
    {
        var c = host.Cost;
        void Effect(short a, short b)
        {
            c?.Charge(5);
            c?.ChargeSound(SoundCost.Effect(d));
            c?.Charge(2);
            Emit(host, E.Sound, a, b);
        }
        IEnumerable<FieldWait> Pause()
        {
            c?.Charge(1 + Planting.PauseCheckCost);
            return host.PauseCheck(d);
        }
        void Columns(bool up, short on)
        {
            for (short si = up ? (short)0 : (short)0xE5; up ? si <= 0xE5 : si >= 0; si = (short)(si + (up ? 1 : -1)))
            {
                c?.Charge(2 + 4 + ColumnCost(si, on != 0) + 3);
                Emit(host, E.Column, si, on);
            }
            c?.Charge(2);
        }
        IEnumerable<FieldWait> DelayCounted(short n)
        {
            c?.Charge(5);
            foreach (var w in Delay(host, n)) yield return w;
            c?.Charge(2);
        }
        c?.Charge(10 + Planting.PaletteCopyCost + 3);
        Emit(host, E.BasePalette, Palette03B7);
        foreach (var w in FadeIn(d, host)) yield return w;
        foreach (var w in DelayCounted(100)) yield return w;
        c?.Charge(1);
        foreach (var w in DrawOnShownPage(host, page)) yield return w;
        c?.Charge(5 + 2 + 2);
        Emit(host, E.SetColour, 0x0C, 0x770);
        for (int n = 0; n < 4; n++)
        {
            c?.Charge(2);
            foreach (var w in Pause()) yield return w;
            Effect(1, 0x4C);
            c?.Charge(2);
            Columns(false, 1);
            foreach (var w in DelayCounted(5)) yield return w;
            foreach (var w in Pause()) yield return w;
            c?.Charge(2);
            Columns(false, 0);
            c?.Charge(1);
        }
        c?.Charge(2);
        foreach (var w in DelayCounted(100)) yield return w;
        c?.Charge(5 + 2);
        Emit(host, E.SetColour, 0x0C, 0x700);
        Effect(1, 0x4B);
        foreach (var w in DelayCounted(1)) yield return w;
        Effect(2, 0x4B);
        c?.Charge(2);
        Columns(true, 1);
        foreach (var w in DelayCounted(10)) yield return w;
        foreach (var w in Pause()) yield return w;
        c?.Charge(2);
        Columns(true, 0);
        Effect(0, 0x4A);
        c?.Charge(2);
        for (int n = 0; n < 0x32; n++)
        {
            c?.Charge(2);
            foreach (var w in Pause()) yield return w;
            foreach (var w in FlipAndDelay(d, host, page, c)) yield return w;
            c?.Charge(2);
            foreach (var w in FlipAndDelay(d, host, page, c)) yield return w;
            c?.Charge(2 + 1);
        }
        // the stop (0, 0) is no effect command of the host's sound: counted without a point in the work
        if (c is not null) c.Charge(2 + 5 + SoundCost.Effect(d) + 2 + 6);
        Emit(host, E.Sound, 0, 0);
        foreach (var w in Message(d, host, page, texts, Message0519, 6)) yield return w;
        c?.Charge(1 + 2);
        ForFields(d, c, cell =>
        {
            sbyte owner = d.S8(Int16Math.U(L.FieldOwner + cell));
            d.Set(L.ActivePlayer, owner);
            c?.Charge(13);
            if (owner == -1)
            {
                c?.Charge(1);
                return;
            }
            c?.Charge(11);
            if (d.S8(Int16Math.U(L.FieldKind + cell)) == Headquarters)
            {
                c?.Charge(1);
                return;
            }
            if (c is not null) c.Charge(3 + OriginalRandom.Cost(random.Seed, 0x13) + 14);
            short r = random.Next(0x13);
            short limit = Int16Math.S(0x0B - d.U8(Int16Math.U(L.Rank + owner)) * 3);
            if (r > limit)
            {
                c?.Charge(1);
                return;
            }
            if (c is not null) c.Charge(12 + FieldGrid.SetCost(d, d.S8(L.LoopX), d.S8(L.LoopY), owner, Empty) + 1);
            FieldGrid.Set(d, d.S8(L.LoopX), d.S8(L.LoopY), owner, Empty);
        });
        c?.Charge(5);
    }

    /// <summary>
    /// 111D:0757(lines, count) – message window: field picture, fade-out, background and frame on both pages, field palette,
    /// fade-in, then <paramref name="count"/> lines typed from the far pointers at DS:<paramref name="lines"/>, vertically
    /// centred in the frame (<see cref="TypeLines"/>).
    /// </summary>
    // [ORIGINAL] 111D:0757
    // [ORIGINAL] 111D:0757 instruction count: push, mov, push, call 186C:0002 (4), pop, mov, push, call 21FD:037D (4); pop, call
    // 0A96:001B, call 0609:1ED9 (3), the frame 9 with the call of 0609:1256, add, call 21FD:060D (2); push ds, mov, push, call
    // 21FD:026C, pop, pop, call 0329 (7); 24 with the call of 0A69:0288, add, pop bp, retf (3)
    public static IEnumerable<FieldWait> Message(
        Dgroup d, IDisasterHost host, RulePage page, DisasterTexts texts, short lines, short count)
    {
        var c = host.Cost;
        c?.Charge(4 + 4);
        Emit(host, E.LoadImage, d.S16(FieldPicture));
        foreach (var w in FadeOut(d, host, 4)) yield return w;
        c?.Charge(3 + ReportCost.Background + 9 + ReportCost.Border + 2 + 5);
        Emit(host, E.ClearList);
        Emit(host, E.DrawBackground);
        Emit(host, E.DrawFrame, 0x28, 0x4B, 0xF0, 0x32);
        foreach (var w in BothPages(d, host, page, null)) yield return w;
        c?.Charge(3 + 7 + Planting.PaletteCopyCost);
        Emit(host, E.BasePalette, FieldPalette);
        foreach (var w in FadeIn(d, host)) yield return w;
        c?.Charge(24);
        short y = Int16Math.S((short)(0x32 - Int16Math.S(count * 6)) / 2 + 0x51);
        foreach (var w in TypeLines(d, host, page, texts, 0x28, y, 0xF0, lines, count, 5, 3)) yield return w;
        c?.Charge(3);
    }

    /// <summary>
    /// 0A69:0288(x, y, w, lines, count, colour, wait), its frames: for every line i = 0 … count − 1 with a non-null far pointer
    /// at DS:lines + 4i (0A69:0243) every character of the text (0A69:01AD, while strlen &gt; i, unsigned) is drawn alone into
    /// the emptied list (<see cref="DisasterEventKind.TypeCharacter"/>), then 21FD:060D (list, flip, list), the key click
    /// 21A7:0054(1, 16h) unless a blank (<see cref="DisasterEventKind.Sound"/>, to the sound control), the pause check
    /// 21FD:0245 and 21FD:0185(wait). No final wait (−1). The drawing is the scene's; the rule page only follows the flips.
    /// </summary>
    // [ORIGINAL] 0A69:0288, 0A69:0243, 0A69:01AD
    // [ORIGINAL] 0A69:0288 – instruction counts in TypewriterCost
    public static IEnumerable<FieldWait> TypeLines(Dgroup d, IDisasterHost host, RulePage page, DisasterTexts texts,
        short x, short y, short w, short lines, short count, short colour, short wait)
    {
        var cost = host.Cost;
        cost?.Charge(TypewriterCost.Entry);
        Emit(host, E.TypeLines, x, y, w, lines, count, colour, wait);
        for (short i = 0; i < count; i++)
        {
            cost?.Charge(TypewriterCost.Line);
            int at = Int16Math.U(lines + 4 * i);
            ushort offset = d.U16(at), segment = d.U16(Int16Math.U(at + 2));
            if (offset == 0 && segment == 0)
            {
                cost?.Charge(TypewriterCost.NullLine);
                continue;
            }
            cost?.Charge(TypewriterCost.LineStart(segment));
            for (int c = 0; c < texts.Length(d, offset, segment); c++)
            {
                cost?.Charge(TypewriterCost.BeforeFlip(segment));
                byte character = texts.At(d, offset, segment, c);
                Emit(host, E.TypeCharacter, i, (short)c, character);
                page.Flip();
                foreach (var f in Planting.Flip(d)) yield return f;
                cost?.Charge(TypewriterCost.AfterFlip);
                // the key click after 21FD:060D unless a blank (0A69:01F3–0207, #297)
                if (character != (byte)' ')
                {
                    cost?.Charge(TypewriterCost.ClickBefore);
                    cost?.ChargeSound(SoundCost.Effect(d));
                    cost?.Charge(TypewriterCost.ClickAfter);
                    Emit(host, E.Sound, 1, 0x16);
                }
                cost?.Charge(TypewriterCost.PauseCall + Planting.PauseCheckCost + TypewriterCost.DelayCall);
                foreach (var f in Planting.Pause(d)) yield return f;
                foreach (var f in Planting.Retraces(wait, (short)(wait >> 15))) yield return f;
                cost?.Charge(TypewriterCost.AfterDelay);
            }
            cost?.Charge(TypewriterCost.LineEnd(segment));
        }
        cost?.Charge(TypewriterCost.Exit);
    }

    /// <summary>
    /// The global field loop of 0264 and 0519: DS:2F00 (row) outside, DS:2EB0 (column) inside, both bytes compared as signed
    /// words with rows − 1 and columns − 1; the cell is column · 6 + row. Both are left one past the end.
    /// </summary>
    private static void ForFields(Dgroup d, Action<int> body)
    {
        for (d.Set(L.LoopY, (byte)0); d.S8(L.LoopY) <= Int16Math.S(d.S16(L.FieldRows) - 1);
             d.Set(L.LoopY, unchecked((byte)(d.U8(L.LoopY) + 1))))
            for (d.Set(L.LoopX, (byte)0); d.S8(L.LoopX) <= Int16Math.S(d.S16(L.FieldColumns) - 1);
                 d.Set(L.LoopX, unchecked((byte)(d.U8(L.LoopX) + 1))))
                body(Cell(d));
    }

    /// <summary>
    /// The same, charging the loops' own instructions (#429): per test of a row or column mov, cbw, mov, dec, cmp, jg (6), when
    /// it goes on jmp (1); per row mov, jmp (2) and the row's inc (1); per field the column's inc (1). The body charges its own.
    /// </summary>
    // [ORIGINAL] 111D:0264 instruction count of its field loops from 02ED (the same in 111D:0519 from 069D)
    private static void ForFields(Dgroup d, LogicCost? c, Action<int> body)
    {
        if (c is null)
        {
            ForFields(d, body);
            return;
        }
        for (d.Set(L.LoopY, (byte)0); ; d.Set(L.LoopY, unchecked((byte)(d.U8(L.LoopY) + 1))))
        {
            c.Charge(6);
            if (d.S8(L.LoopY) > Int16Math.S(d.S16(L.FieldRows) - 1)) break;
            c.Charge(1 + 2);
            for (d.Set(L.LoopX, (byte)0); ; d.Set(L.LoopX, unchecked((byte)(d.U8(L.LoopX) + 1))))
            {
                c.Charge(6);
                if (d.S8(L.LoopX) > Int16Math.S(d.S16(L.FieldColumns) - 1)) break;
                c.Charge(1);
                body(Cell(d));
                c.Charge(1);
            }
            c.Charge(1);
        }
    }

    private static int Cell(Dgroup d) => Int16Math.S(d.S8(L.LoopX) * 6 + d.S8(L.LoopY));

    private static void Emit(IDisasterHost host, E kind, params short[] args) => host.Emit(new DisasterEvent(kind, args));

    private static IEnumerable<FieldWait> FadeOut(Dgroup d, IDisasterHost host, short rgb)
    {
        Emit(host, E.FadeOut, rgb);
        return Planting.Fade(d, FadeOutRetraces);
    }

    private static IEnumerable<FieldWait> FadeIn(Dgroup d, IDisasterHost host)
    {
        Emit(host, E.FadeIn);
        return Planting.Fade(d, FadeInRetraces);
    }

    /// <summary>21FD:060D; <paramref name="draw"/> (if any) is applied to the rule page before and after its flip.</summary>
    // [ORIGINAL] 21FD:060D – 0A96:06A8, 21FD:051F, 0A96:06A8
    private static IEnumerable<FieldWait> BothPages(Dgroup d, IDisasterHost host, RulePage page, Action? draw)
    {
        Emit(host, E.ListOnBothPages);
        draw?.Invoke();
        page.Flip();
        draw?.Invoke();
        return Planting.Flip(d);
    }

    private static IndexedImage Load(Dgroup d, IDisasterHost host, Func<int, IndexedImage> images, int picture)
    {
        short n = d.S16(picture);
        Emit(host, E.LoadImage, n);
        return images(n);
    }

    private static IEnumerable<FieldWait> FlipPages(Dgroup d, IDisasterHost host, RulePage page)
    {
        Emit(host, E.FlipPages);
        page.Flip();
        return Planting.Flip(d);
    }

    private static IEnumerable<FieldWait> Delay(IDisasterHost host, short n)
    {
        Emit(host, E.Delay, n, 0);
        return Planting.Retraces(n, 0);
    }

    /// <summary>
    /// 21FD:0590 – draw on the page shown: 0B67:0238 shows the page of DS:0830 once more (0196/01B5, one retrace), then
    /// 0B67:028F (one retrace); no key is read, unlike 21FD:051F.
    /// </summary>
    // [ORIGINAL] 21FD:0590 – 0B67:0238 (show, retrace), 0B67:028F (retrace)
    private static IEnumerable<FieldWait> DrawOnShownPage(IDisasterHost host, RulePage page)
    {
        Emit(host, E.DrawOnShownPage);
        page.DrawOnShownPage();
        yield return FieldWait.Retrace;
        yield return FieldWait.Retrace;
    }

    /// <summary>
    /// 21FD:051F, then 21FD:0185(1) (one half of a flash in 0264 and 0519), with the caller's own instructions: call 051F (1),
    /// xor, mov, push, push, call 0185 (5); the pops after it are the caller's.
    /// </summary>
    private static IEnumerable<FieldWait> FlipAndDelay(Dgroup d, IDisasterHost host, RulePage page, LogicCost? c)
    {
        c?.Charge(1);
        foreach (var w in FlipPages(d, host, page)) yield return w;
        c?.Charge(5);
        foreach (var w in Delay(host, 1)) yield return w;
    }
}
