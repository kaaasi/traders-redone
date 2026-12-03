namespace Traders.Core.Robots.Combat;

/// <summary>
/// Data segment fields only the battle flow writes or reads (lane kampf; docs/analyse/DATENLAYOUT.md "R11 kampf"). The fields
/// shared by several battle lanes are in <see cref="State.DgroupLayout"/>.
/// </summary>
public static class BattleLayout
{
    /// <summary>DS:075D – sbyte, counter of the flash 0EDE:1D7E: steps = value / 3, minus 1 per pass; below 0 back to 15h.</summary>
    public const int FlashCounter = 0x075D;

    /// <summary>Value of <see cref="FlashCounter"/> after a flash ended (0EDE:1D7E).</summary>
    public const byte FlashStart = 0x15;

    /// <summary>Colour the flash 0EDE:1D7E steps the palette towards (21FD:03EB(777h, steps)).</summary>
    public const short FlashColour = 0x0777;

    /// <summary>DS:077E – byte, BattleMoved of the pass before: 0EDE:23BA compares and then copies DS:40F4 into it.</summary>
    public const int MovedBefore = 0x077E;

    /// <summary>Sound effect of 0EDE:23BA while a robot moved (21A7:0054(1, 47h)).</summary>
    public const short MoveSound = 0x47;

    /// <summary>Tables of the field animation 1E7E:0C87 (initialised data, bytes): source x, source y, grid value / 8, row.</summary>
    public const int AnimSourceX = 0x0F94, AnimSourceY = 0x0FA4, AnimValue = 0x0FB4, AnimRow = 0x0FB7;

    /// <summary>Row width of <see cref="AnimRow"/> (12 per piece kind, 1E7E:0C87 imul 0Ch).</summary>
    public const int AnimRowStride = 12;

    /// <summary>Delay of the field animation between two steps (1E7E:0BCA, DS:0F92).</summary>
    public const short AnimDelay = 0x0A;

    /// <summary>Value of the battle countdown DS:3D1A after it reached 0 (0EDE:0009).</summary>
    public const short CountdownWrap = 0x2710;

    /// <summary>Upper bound of a ware DS:3CF4 after the battle's payout (0EDE:1C2D).</summary>
    public const short StockLimit = 0x03E7;
}
