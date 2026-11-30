namespace Traders.Core.Robots.Purchase;

/// <summary>
/// Output calls of the robot purchase 1C68:00A5 (docs/routines/1C68_000B_roboterphase.md), one per call the original makes into
/// the output layers (graphics list 0A96, objects 21AF/23CD, palette and frames 21FD, sound 21A7, picture loader 186C) or into
/// one of the pure drawing routines of segment 1C68 itself. The core reports them in the original order with the original
/// arguments; the scene (part 3) plays them back. A drawing routine of 1C68 is reported as a whole: it writes nothing in the data
/// segment except the command list and reads its inputs (DS:37AA, budget, stock, parts, prices) from the data segment at the
/// moment it is reported. The routine address is given with each kind (<see cref="PurchaseEvent.Address"/>).
/// </summary>
public enum PurchaseCall
{
    /// <summary>186C:0002(picture) – load a picture (the step records it in the picture table).</summary>
    LoadPicture,
    /// <summary>21AF:022B(object, x1, y1, x2, y2) – save buffers of an object.</summary>
    ObjectBuffers,
    /// <summary>21AF:00CA(object, frame, x, y, mx, my) – image and mask of an object frame.</summary>
    ObjectImage,
    /// <summary>21AF:0412(object, frame) – show an object (core part: record +0, +18h).</summary>
    ShowObject,
    /// <summary>21AF:0472 – hide all eight objects (core part: record +0).</summary>
    HideObjects,
    /// <summary>21FD:037D(rgb12) – fade out to a colour.</summary>
    FadeOut,
    /// <summary>21FD:026C(offset, DS) – load the base palette.</summary>
    BasePalette,
    /// <summary>21FD:0329 – fade in.</summary>
    FadeIn,
    /// <summary>0A96:001B – empty the graphics list.</summary>
    ClearList,
    /// <summary>0A96:06A8 – execute the graphics list.</summary>
    RunList,
    /// <summary>21FD:051F – flip the pages.</summary>
    Flip,
    /// <summary>23CD:071C(page) – restore the backgrounds of the objects; the page DS:082E is the output's, so no argument.</summary>
    RestoreObjects,
    /// <summary>23CD:06E9(page) – draw the objects; the page DS:082E is the output's, so no argument.</summary>
    DrawObjects,
    /// <summary>21FD:0245 – pause check (P).</summary>
    Pause,
    /// <summary>21FD:0665 – last frame: flip, restore, list, objects.</summary>
    LastFrame,
    /// <summary>21A7:0054(channel, sound) – sound effect.</summary>
    Sound,
    /// <summary>0A96:0030(…6) – blit from the RAM atlas (shop animations).</summary>
    Blit,
    /// <summary>0A96:0311(…5) – 8-pixel blit (shop animation 14D7).</summary>
    Blit8,
    /// <summary>0A96:035F(…5) – 16-pixel blit (shop animations 152E, 15BB).</summary>
    Blit16,

    // Drawing routines of segment 1C68, reported as a whole (the scene's, part 3)

    /// <summary>1C68:0B75 – the shop and every player's panel (uses DS:37AA as its loop variable; the core leaves it at 4).</summary>
    DrawShop,
    /// <summary>1C68:0D8C(x, y) – frame of the type picture.</summary>
    DrawTypeFrame,
    /// <summary>1C68:0DEA(x, y, flag) – type picture of the player DS:37AA.</summary>
    DrawType,
    /// <summary>1C68:0E87(x, y, pair) – part picture of a pair of the player DS:37AA.</summary>
    DrawPart,
    /// <summary>1C68:0EF6 – budget of the player DS:37AA.</summary>
    DrawBudget,
    /// <summary>1C68:0F41 – stock of the selected item of the player DS:37AA.</summary>
    DrawStock,
    /// <summary>1C68:0FE9 – type text of the player DS:37AA.</summary>
    DrawTypeText,
    /// <summary>1C68:1061 – clears the panel of the player DS:37AA.</summary>
    ClearPanel,
    /// <summary>1C68:10A3 – panel of the player DS:37AA without a selected item.</summary>
    DrawEmptyPanel,
    /// <summary>1C68:10DC – panel of the player DS:37AA with the selected item and its price.</summary>
    DrawItemPanel,
    /// <summary>1C68:1372(pair) – part bar of a pair of the player DS:37AA.</summary>
    DrawPartBar,
    /// <summary>1C68:1422(n) – part bars of the player DS:37AA.</summary>
    DrawPartBars,
}

/// <summary>One output call with its word arguments (first argument first). <see cref="DataSegment"/> stands for DS.</summary>
public sealed record PurchaseEvent(PurchaseCall Call, params short[] Args)
{
    /// <summary>
    /// <see cref="PurchaseCall.DrawShop"/> only: the part levels 1C68:0B02(pair) of player p at index 3p + pair, as 0B75 reads
    /// them with DS:37AA = p (not an argument of the original; left out of <see cref="ToString"/>).
    /// </summary>
    public short[] Levels { get; init; } = [];

    /// <summary>Placeholder for the data segment pushed as the segment of a far pointer.</summary>
    public const short DataSegment = unchecked((short)0xD5D5);

    /// <summary>Address (image segment, offset) of the original routine behind <paramref name="call"/>.</summary>
    public static (ushort Segment, ushort Offset) Address(PurchaseCall call) => call switch
    {
        PurchaseCall.LoadPicture => (0x186C, 0x0002),
        PurchaseCall.ObjectBuffers => (0x21AF, 0x022B),
        PurchaseCall.ObjectImage => (0x21AF, 0x00CA),
        PurchaseCall.ShowObject => (0x21AF, 0x0412),
        PurchaseCall.HideObjects => (0x21AF, 0x0472),
        PurchaseCall.FadeOut => (0x21FD, 0x037D),
        PurchaseCall.BasePalette => (0x21FD, 0x026C),
        PurchaseCall.FadeIn => (0x21FD, 0x0329),
        PurchaseCall.ClearList => (0x0A96, 0x001B),
        PurchaseCall.RunList => (0x0A96, 0x06A8),
        PurchaseCall.Flip => (0x21FD, 0x051F),
        PurchaseCall.RestoreObjects => (0x23CD, 0x071C),
        PurchaseCall.DrawObjects => (0x23CD, 0x06E9),
        PurchaseCall.Pause => (0x21FD, 0x0245),
        PurchaseCall.LastFrame => (0x21FD, 0x0665),
        PurchaseCall.Sound => (0x21A7, 0x0054),
        PurchaseCall.Blit => (0x0A96, 0x0030),
        PurchaseCall.Blit8 => (0x0A96, 0x0311),
        PurchaseCall.Blit16 => (0x0A96, 0x035F),
        PurchaseCall.DrawShop => (0x1C68, 0x0B75),
        PurchaseCall.DrawTypeFrame => (0x1C68, 0x0D8C),
        PurchaseCall.DrawType => (0x1C68, 0x0DEA),
        PurchaseCall.DrawPart => (0x1C68, 0x0E87),
        PurchaseCall.DrawBudget => (0x1C68, 0x0EF6),
        PurchaseCall.DrawStock => (0x1C68, 0x0F41),
        PurchaseCall.DrawTypeText => (0x1C68, 0x0FE9),
        PurchaseCall.ClearPanel => (0x1C68, 0x1061),
        PurchaseCall.DrawEmptyPanel => (0x1C68, 0x10A3),
        PurchaseCall.DrawItemPanel => (0x1C68, 0x10DC),
        PurchaseCall.DrawPartBar => (0x1C68, 0x1372),
        PurchaseCall.DrawPartBars => (0x1C68, 0x1422),
        _ => throw new ArgumentOutOfRangeException(nameof(call)),
    };

    public override string ToString()
    {
        var (s, o) = Address(Call);
        return $"{s:X4}:{o:X4}({string.Join(", ", Args.Select(a => a == DataSegment ? "DS" : a.ToString()))})";
    }
}
