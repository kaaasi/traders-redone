namespace Traders.Core.Ai;

/// <summary>
/// DGROUP offsets of the robot purchase AI 16D6 (docs/routines/16D6_000E_roboterkauf_ki.md). Names are tentative.
/// Offsets that lane <c>kauf</c> names in <see cref="State.DgroupLayout"/> (PR #294, not merged yet) are repeated here under the
/// same names and marked "lane kauf"; once that lane is merged they move to <see cref="State.DgroupLayout"/> only.
/// "[4]" arrays are indexed by player, "[4][8]" by player (stride 16) and purchase item 0..7.
/// </summary>
public static class RobotPurchaseLayout
{
    // Written by 16D6:0067 and its helpers (the plan of one computer player)
    public const int PlanCount = 0x4610;       // word[4][8]   stride 16: units of item 0..7 the plan wants (0499)
    public const int PlanPartLevel = 0x2E7E;   // byte[4][3]   stride 3: level 1..6 of the part pair 0..2 the plan buys, 0 none (02F7)
    public const int PlanType = 0x3D1E;        // sbyte[4]     robot type 0..3 the plan buys, FF none (057C)
    public const int PlanPrice = 0x2E5C;       // word[8]      ItemPrice(0..7) of the current player (0067)
    public const int PlanCredit = 0x2E6C;      // word[8]      units of item 1..7 the robot already has, used up first (0067, 0499); [0] unused
    public const int PartCredit = 0x2E56;      // word[3]      price already booked for part pair 0..2 (01ED, 02F7)
    public const int TypeCredit = 0x2E7C;      // word         price already booked for the robot type (037C, 057C)
    public const int PlanMoney = 0x2E8A;       // dword        money left while planning (01ED, 037C)

    // Written by 16D6:05DB / 000E / 074B (the shopping list that drives the computer in the shop)
    public const int ShoppingList = 0x458A;    // byte[4][12]  stride 12: items to buy in order, ended by 0 (05DB)
    public const int ListIndex = 0x301E;       // byte[4]      position in ShoppingList (000E: 0, 074B: +1)
    public const int TargetItem = 0x3009;      // sbyte[4]     item the computer goes for, ShoppingList[ListIndex]
    public const int TargetShop = 0x451A;      // byte[4]      counter 0..4 whose item range holds TargetItem, 5 none (08D6)
    public const int TargetX = 0x2E4E;         // word[4]      x position in front of TargetShop, even (08D6)

    // Read by 16D6 (initialised data)
    public const int ShopFirstItem = 0x0898;   // sbyte[5]     first item sold at counter 0..4
    public const int ShopLastItem = 0x089D;    // sbyte[5]     last item sold at counter 0..4
    public const int ShopLeft = 0x08B2;        // word[5][2]   stride 4: left x of counter 0..4
    public const int ShopRight = 0x08B4;       // word[5][2]   stride 4: right x of counter 0..4

    // Lane kauf (PR #294) names these in DgroupLayout; repeated here until it is merged
    public const int RobotBudget = 0x4BF4;     // dword[4]     money left for the robot purchase (1C68:01A8, 0812)
    public const int RobotShop = 0x3CB7;       // byte[4]      counter the pointer stands at (0..4), FF none
    public const int RobotItem = 0x44C2;       // sbyte[4]     selected item (0..7 stock, 8..11 type, 12.. parts), FF none
    public const int RobotStep = 0x443E;       // sbyte[4]     horizontal step of the pointer per frame (-2, 0, +2)
    public const int RobotStock = 0x48A4;      // word[4][8]   stride 16: purchase items 0..7 while shopping
    public const int RobotItemLimit = 0x08A2;  // word[8]      upper limit per stock item
    public const int RobotDrawPlayer = 0x0E72; // word         player whose panel is redrawn this frame, cycles 0..3
    public const int ObjectX = 0x3320;         // word[8]      stride 26: x of the object record (pointer of player p)
    public const int ObjectStride = 26;
    public const int RobotPhaseMode = 0x43B2;  // byte[4]      in the purchase: 0Bh walking, 0Ch at a counter
}
