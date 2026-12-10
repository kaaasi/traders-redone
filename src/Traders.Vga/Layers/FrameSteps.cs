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

    private IEnumerable<int> RetraceSteps(int count)
    {
        for (int i = 0; i < count; i++)
            foreach (int s in RetraceStep()) yield return s;
    }

    /// <summary>[ORIGINAL] 21FD:03EB(rgb12, steps) as steps: working palette, then on VGA 2295:00C5 (retrace wait, DAC).</summary>
    private IEnumerable<int> BlendSteps(ushort rgb12, ushort steps)
    {
        BlendWorkPalette(rgb12, steps);
        if (!IsVga) yield break;
        Driver.Charge(SetAllBeforeWait);
        foreach (int s in RetraceStep()) yield return s;
        WriteAllColorRegisters(Ds.AsSpan(WorkPalette, 768));
        Driver.Charge(BlendAfterCall);
    }

    private IEnumerable<int> FadeInSteps(int wait)
    {
        for (short n = 7; n >= 0; n--)
        {
            foreach (int s in BlendSteps(U16(BlendColor), (ushort)n)) yield return s;
            foreach (int s in RetraceSteps(wait)) yield return s;
        }
    }

    /// <summary>[ORIGINAL] 21FD:0329 as steps (see <see cref="FadeIn()"/>).</summary>
    public IEnumerable<int> FadeInSteps() => FadeInSteps(3);

    /// <summary>[ORIGINAL] 21FD:0353 as steps (see <see cref="FadeInFast"/>).</summary>
    public IEnumerable<int> FadeInFastSteps() => FadeInSteps(1);

    /// <summary>[ORIGINAL] 21FD:03B4(rgb12) as steps (see <see cref="FadeOutFast"/>).</summary>
    public IEnumerable<int> FadeOutFastSteps(ushort rgb12)
    {
        for (ushort n = 0; n <= 7; n++)
        {
            foreach (int s in BlendSteps(rgb12, n)) yield return s;
            foreach (int s in RetraceSteps(2)) yield return s;
        }
        SetBlendColor(rgb12);
        InvalidateAllRestoreRecords();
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
