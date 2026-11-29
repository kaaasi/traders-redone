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
}
