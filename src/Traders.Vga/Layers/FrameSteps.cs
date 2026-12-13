namespace Traders.Vga.Layers;

/// <summary>
/// Frame-stepped forms of the presenting routines: the same operations in the same order as <see cref="FadeOutFast"/>,
/// <see cref="FadeIn()"/>, <see cref="FadeInFast"/> and <see cref="FlipPages"/>, but every retrace wait (0D73:00D3, counted
/// through <see cref="Retrace"/>) is followed by a yield. A scene runs such a sequence up to the next yield per frame, so
/// the work after each retrace lands in the frame after it, as in the original.
/// </summary>
public sealed partial class GraphicsLayers
{
    /// <summary>[ORIGINAL] 0D73:00D3 as a step: one retrace wait, then the frame ends.</summary>
    private IEnumerable<int> RetraceStep()
    {
        Retrace.WaitForRetrace();
        yield return 0;
        Driver.Charge(RetraceReturn);
    }

    /// <summary>[ORIGINAL] 21FD:03EB(rgb12, steps) as steps: working palette, then on VGA 2295:00C5 (retrace wait, DAC).</summary>
    public IEnumerable<int> BlendSteps(ushort rgb12, ushort steps)
    {
        BlendWorkPalette(rgb12, steps);
        if (!IsVga) yield break;
        Driver.Charge(SetAllBeforeWait);
        foreach (int s in RetraceStep()) yield return s;
        WriteAllColorRegisters(Ds.AsSpan(WorkPalette, 768));
        Driver.Charge(BlendAfterCall);
    }

    /// <summary>
    /// [ORIGINAL] 21FD:0185(n) as steps: n retrace waits, n a long (low, high); none when n ≤ 0. Instruction count: 6 + the
    /// loop test, per wait 1 for the call, 2 for the increment and the test again, 3 at the end; the test is 7 when the high
    /// words are equal, 4 when the counter's is less (jl) and 5 when it is greater.
    /// </summary>
    public IEnumerable<int> WaitRetracesSteps(short low, short high)
    {
        Driver.Charge(6);
        int count = 0;
        while (true)
        {
            short countHigh = (short)(count >> 16);
            if (countHigh < high)
            {
                Driver.Charge(4);
            }
            else if (countHigh != high)
            {
                Driver.Charge(5);
                break;
            }
            else
            {
                Driver.Charge(7);
                if ((ushort)count >= (ushort)low) break;
            }
            Driver.Charge(1);
            foreach (int s in RetraceStep()) yield return s;
            Driver.Charge(2);
            count++;
        }
        Driver.Charge(3);
    }

    // [ORIGINAL] 21FD:0329/0353 instruction count: 5 + 2 for the loop, per stage 3 + 03EB + 8 + 0185(wait) + 3 + 2, 3 at the end
    private IEnumerable<int> FadeInSteps(int wait)
    {
        Driver.Charge(5 + 2);
        for (short n = 7; n >= 0; n--)
        {
            Driver.Charge(3);
            foreach (int s in BlendSteps(U16(BlendColor), (ushort)n)) yield return s;
            Driver.Charge(8);
            foreach (int s in WaitRetracesSteps((short)wait, 0)) yield return s;
            Driver.Charge(3 + 2);
        }
        Driver.Charge(3);
    }

    /// <summary>[ORIGINAL] 21FD:0329 as steps (see <see cref="FadeIn()"/>).</summary>
    public IEnumerable<int> FadeInSteps() => FadeInSteps(3);

    /// <summary>[ORIGINAL] 21FD:0353 as steps (see <see cref="FadeInFast"/>).</summary>
    public IEnumerable<int> FadeInFastSteps() => FadeInSteps(1);

    /// <summary>[ORIGINAL] 21FD:03B4(rgb12) as steps (see <see cref="FadeOutFast"/>).</summary>
    public IEnumerable<int> FadeOutFastSteps(ushort rgb12)
    {
        // [ORIGINAL] 21FD:03B4 instruction count: 5 + 2 for the loop, per stage 3 + 03EB + 8 + 0185(2) + 3 + 2, then 2 + 04DA
        // + 2 + 21AF:04CD + 3
        Driver.Charge(5 + 2);
        for (ushort n = 0; n <= 7; n++)
        {
            Driver.Charge(3);
            foreach (int s in BlendSteps(rgb12, n)) yield return s;
            Driver.Charge(8);
            foreach (int s in WaitRetracesSteps(2, 0)) yield return s;
            Driver.Charge(3 + 2);
        }
        Driver.Charge(2);
        SetBlendColor(rgb12);
        Driver.Charge(2);
        InvalidateAllRestoreRecords();
        Driver.Charge(3);
    }

    /// <summary>
    /// [ORIGINAL] 21FD:051F as steps (see <see cref="FlipPages"/>): page indices, 0B67:0238 with the show-page retrace of
    /// 0B67:0196/01B5, then 0B67:028F unless DS:3D95 is set and four more retraces if DS:3D91 is set.
    /// </summary>
    public IEnumerable<int> FlipPagesSteps()
    {
        // instruction counts as in FlipPages, SelectPages, ShowPage0/1, WaitForRetrace and WaitRetraces
        Driver.Charge(25);
        ushort draw = (ushort)(U16(DrawPageIndex) ^ 1);
        Set16(DrawPageIndex, draw);
        ushort shown = (ushort)(draw == 0 ? 1 : 0);
        Set16(ShownPageIndex, shown);
        uint drawNumber = U32(PageNumbers + (ushort)(draw << 2));
        Set16(CurrentDrawPage, (ushort)drawNumber);
        Set16(CurrentDrawPage + 2, (ushort)(drawNumber >> 16));
        uint showNumber = U32(PageNumbers + (ushort)(shown << 2));
        // 0B67:0238(draw, show): show first (with its retrace), then the draw page
        Driver.Charge(2 + SelectTest(showNumber, 1));
        if (showNumber == 1)
            foreach (int s in ShowPageSteps(Page0, 0)) yield return s;
        Driver.Charge(SelectTest(showNumber, 2));
        if (showNumber == 2)
            foreach (int s in ShowPageSteps(Page1, 1)) yield return s;
        Driver.Charge(drawNumber >> 16 != 0 || drawNumber == 1 ? 4 : 8);
        if (drawNumber is 1 or 2)
        {
            bool same = drawNumber == showNumber;
            Driver.Charge(4 + (drawNumber >> 16 == showNumber >> 16 ? 2 : 0) + 2);
            if (same) DrawOnShownPage(); else DrawOnHiddenPage();
            if (same) Driver.Charge(1);
        }
        Driver.Charge(2 + 3);
        if (Ds[NoFlipWait] == 0)
        {
            Driver.Charge(1 + 3);
            foreach (int s in RetraceStep()) yield return s;
            Driver.Charge(2);
        }
        Driver.Charge(2);
        if (Ds[SlowFlip] != 0)
        {
            Driver.Charge(6 + 14);
            for (int i = 0; i < 4; i++)
            {
                foreach (int s in RetraceStep()) yield return s;
                Driver.Charge(i < 3 ? 10 : 12);
            }
            Driver.Charge(2);
        }
        Driver.Charge(2);
    }

    /// <summary>
    /// [ORIGINAL] 21FD:0590 as steps: draw on the page shown – DS:082E = DS:0830, DS:4516 = its page number, 0B67:0238(that
    /// page, page of DS:0830) with its show-page retrace, then 0B67:028F with its retrace.
    /// </summary>
    public IEnumerable<int> DrawOnShownPageSteps()
    {
        // [ORIGINAL] 21FD:0590 instruction count: 21 up to the call of 0B67:0238, add sp and the call of 028F (2), pop bp,
        // retf (2); 0B67:028F 3 before its retrace wait, 2 after it
        Driver.Charge(21);
        Set16(DrawPageIndex, U16(ShownPageIndex));
        int at = PageNumbers + (U16(DrawPageIndex) << 2);
        uint page = U32(at);
        Set16(CurrentDrawPage, (ushort)page);
        Set16(CurrentDrawPage + 2, (ushort)(page >> 16));
        foreach (int s in SelectPagesSteps(page, page)) yield return s;
        Driver.Charge(2 + 3);
        foreach (int s in RetraceStep()) yield return s;
        Driver.Charge(2 + 2);
    }

    /// <summary>[ORIGINAL] 0B67:0238 as steps (see <see cref="SelectPages"/>).</summary>
    private IEnumerable<int> SelectPagesSteps(uint draw, uint show)
    {
        Driver.Charge(2 + SelectTest(show, 1));
        if (show == 1)
            foreach (int s in ShowPageSteps(Page0, 0)) yield return s;
        Driver.Charge(SelectTest(show, 2));
        if (show == 2)
            foreach (int s in ShowPageSteps(Page1, 1)) yield return s;
        Driver.Charge(draw >> 16 != 0 || draw == 1 ? 4 : 8);
        if (draw is 1 or 2)
        {
            bool same = draw == show;
            Driver.Charge(4 + (draw >> 16 == show >> 16 ? 2 : 0) + 2);
            if (same) DrawOnShownPage(); else DrawOnHiddenPage();
            if (same) Driver.Charge(1);
        }
        Driver.Charge(2);
    }

    /// <summary>[ORIGINAL] 0B67:0196 / 01B5 as steps (see <see cref="ShowPage0"/>).</summary>
    private IEnumerable<int> ShowPageSteps(int page, ushort shownPage)
    {
        Set16(ShownPage, shownPage);
        Driver.Charge(ShowPageBeforeStart);
        Driver.SetDisplayStart(U16(page), U16(page + 2));
        Driver.Charge(ShowPageBeforeWait);
        foreach (int s in RetraceStep()) yield return s;
        Driver.Charge(ShowPageAfterWait);
    }
}
