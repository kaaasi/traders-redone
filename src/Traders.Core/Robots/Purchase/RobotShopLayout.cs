namespace Traders.Core.Robots.Purchase;

/// <summary>
/// DGROUP offsets read only by the purchase screen 1C68:00A5/00FC (initialised data; docs/analyse/DATENLAYOUT.md, section
/// "Runde 10, Spur kauf"). The purchase state itself is named in <see cref="State.DgroupLayout"/> (block "robot purchase"),
/// the counter ranges and edges in <see cref="Ai.RobotPurchaseLayout"/> (lane kauf-ki).
/// </summary>
public static class RobotShopLayout
{
    public const int Picture = 0x08DE;        // word        picture of the shop (186C:0002, 1C68:00A8)
    public const int Palette = 0x0E4C;        // far pointer base palette of the shop (21FD:026C, 1C68:00D6)
    public const int CounterShop = 0x0E85;    // byte[5]     shop number of counter 0..4 (0 = exit), copied to RobotShop (0515)
    public const int CounterItem = 0x0E8A;    // byte[5]     item selected first at counter 0..4 (0515)
    public const int PanelX = 0x0888;         // word[4]     x of the panel of player p (0515, 099D)
    public const int PanelY = 0x0890;         // word[4]     y of the panel of player p (0515, 099D)

    // Tables of the shop animations 15BB and 1617
    public const int LampX = 0x0EE1;          // word[4]     first argument of 0A96:035F in 15BB
    public const int LampY = 0x0EE9;          // byte[4]     second argument
    public const int LampSource = 0x0EED;     // word[4]     fourth argument
    public const int DoorFrame = 0x0EF5;      // sbyte[8]    frame index of step 0..7 in 1617
    public const int DoorOffset = 0x0EFC;     // sbyte[7]    x offset per frame index
    public const int DoorWidth = 0x0F03;      // sbyte[7]    width per frame index

    // Tables of the drawing routines 0B75…1422 (read by the scene, Traders.Presentation.Robots.PurchaseShopScene; part 3)
    public const int PartBarColour = 0x0E6C;  // byte[6]     colour of the bar of part byte 2·pair + half (1372, 1422)
    public const int PartSourceX = 0x0E74;    // word[7]     atlas x of a part picture by its level (0E87, 10DC)
    public const int PartSourceY = 0x0E82;    // byte[3]     atlas y of the picture of pair 0..2 (0E87, 10DC)
    public const int PartOffsetY = 0x0EA7;    // byte[3]     y offset of the picture of pair 0..2 in the panel (0E87)
    public const int PartHeight = 0x0EAA;     // byte[3]     height of the picture of pair 0..2 (0E87)
    public const int TypeText = 0x0EAD;       // far[4]      text of robot type 0..3 (0FE9)
    public const int ItemSourceX = 0x0EBD;    // word[12]    atlas x of the picture of item 0..11 (10DC)
    public const int ItemSourceY = 0x0ED5;    // byte[12]    atlas y of the picture of item 0..11 (10DC)
    public const int NoTypeText = 0x0F1B;     // text        type text without a type (0FE9, DS:2F01 = FFh)
    public const int NegativePriceText = 0x0F1F; // text     mark after a negative price (129F)
    public const int ItemZeroText = 0x3B58;   // far         text of item 0 (0FA3)
}
