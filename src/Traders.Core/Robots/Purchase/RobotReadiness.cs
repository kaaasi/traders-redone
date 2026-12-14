using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Robots.Purchase;

/// <summary>
/// "Does anyone fight?" after the robot purchase (docs/routines/1C68_000B_roboterphase.md): 1C68:006B with the per-player
/// readiness 0EDE:0322 and its part check 0EDE:1826. Pure functions on the data segment, no random numbers; R11 calls
/// 0322 and 1826 again from the battle.
/// </summary>
public static class RobotReadiness
{
    /// <summary>Part values below this mean "not bought" (1C68:099D stores 10 * level + 9).</summary>
    public const int BoughtPartMinimum = 10;

    private static int Player(Dgroup d) => d.S8(L.ActivePlayer);

    /// <summary>
    /// 0EDE:1826 – true (AL = 1) if all six part bytes DS:43CE + 6p of player DS:37AA are below 10 (unsigned compare),
    /// false (AL = 0) at the first part of 10 or more.
    /// </summary>
    // [ORIGINAL] 0EDE:1826
    public static bool HasNoParts(Dgroup d)
    {
        int row = Int16Math.S(Player(d) * L.RobotPartCount);
        for (int i = 0; i <= 5; i++)
            if (d.U8(L.RobotParts + Int16Math.S(row + i)) >= BoughtPartMinimum) return false;
        return true;
    }

    /// <summary>
    /// 0EDE:0322 – DS:45D2[p] for player DS:37AA: 0 without bought parts (1826), otherwise 1 if the word DS:376C + 4p is
    /// not 0. No result (AL holds the player index afterwards).
    /// </summary>
    // [ORIGINAL] 0EDE:0322
    public static void UpdateFights(Dgroup d)
    {
        int p = Player(d);
        bool fights = !HasNoParts(d) && d.U16(L.Robot376C + Int16Math.S(p * 4)) != 0;
        d.Set(L.RobotFights + p, (byte)(fights ? 1 : 0));
    }

    /// <summary>
    /// 1C68:006B – updates DS:45D2 of all four players (0322, loop variable DS:37AA ends at 4) and returns true (AL = 1)
    /// if at least one of them fights.
    /// </summary>
    // [ORIGINAL] 1C68:006B
    public static bool AnyoneFights(Dgroup d) => AnyoneFights(d, null);

    /// <summary>The same, charging the instructions of the original from the entry to the return to <paramref name="c"/> (#429).</summary>
    // [ORIGINAL] 1C68:006B instruction count: 7 to the loop; per player 2 + 1 with the call of 0EDE:0322, 5 (+ 1 when he
    // fights) + 1; 2 after the last, 5 for the return
    public static bool AnyoneFights(Dgroup d, Phases.LogicCost? c)
    {
        bool any = false;
        c?.Charge(7 + 2 + 5);
        for (d.Set(L.ActivePlayer, (sbyte)0); Player(d) < 4; d.Set(L.ActivePlayer, (sbyte)(Player(d) + 1)))
        {
            if (c is not null) c.Charge(2 + 1 + UpdateFightsCost(d) + 5 + 1);
            UpdateFights(d);
            if (d.U8(L.RobotFights + Player(d)) == 1)
            {
                c?.Charge(1);
                any = true;
            }
        }
        return any;
    }

    /// <summary>Instructions of 0EDE:1826 for player DS:37AA from its entry to its return.</summary>
    // [ORIGINAL] 0EDE:1826 instruction count: 5 to the loop; per part 2 + 7, a bought part 2 (done), else 1; with none bought
    // 2 + 2; 3 for the return
    public static long HasNoPartsCost(Dgroup d)
    {
        int row = Int16Math.S(Player(d) * L.RobotPartCount);
        long n = 5 + 3;
        for (int i = 0; i <= 5; i++)
        {
            n += 2 + 7;
            if (d.U8(L.RobotParts + Int16Math.S(row + i)) >= BoughtPartMinimum) return n + 2;
            n += 1;
        }
        return n + 2 + 2;
    }

    /// <summary>Instructions of 0EDE:0322 for player DS:37AA (with 1826) from its entry to its return.</summary>
    // [ORIGINAL] 0EDE:0322 instruction count: 5 with the call of 1826, 2; no parts 2; else 7 and 2 (word 0) or 1; 8 for the
    // store and the return
    public static long UpdateFightsCost(Dgroup d)
    {
        int p = Player(d);
        long n = 5 + HasNoPartsCost(d) + 2 + 8;
        if (HasNoParts(d)) return n + 2;
        return n + 7 + (d.U16(L.Robot376C + Int16Math.S(p * 4)) == 0 ? 2 : 1);
    }
}
