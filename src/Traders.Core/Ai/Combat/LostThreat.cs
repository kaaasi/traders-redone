using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Lineup;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using Traders.Core.Trade;
using static Traders.Core.Ai.Combat.CombatAiLayout;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Ai.Combat;

/// <summary>
/// Ends the endless stand of the last computer robot in the battle (#557, finding docs/routines/150F_0000_kampf_ki.md, section
/// "Endloses Stehen"). 150F:0C7E answers a threat that is much stronger or has a battle level of 4 or more by holding fire for a rocket
/// (0C0B) as long as there are rockets, before it looks whether the threat is still on the field. A rocket needs a robot on the
/// field as its target (0EDE:0A37); once all others have left, none is ever fired, none is used up, and the robot stands and holds fire for ever.
/// <para>
/// The stand is proved from the data segment, not guessed from a time: the only robot left belongs to a computer, its turn can only
/// be that branch of 0C7E, and nothing else can change its state any more – no shot, rocket, field animation or pending damage, no
/// mine within reach, and no other computer that would come back. Then the robot gives the threat up as the original itself does
/// two tests later in the same routine (0DCC) and goes on with its orders. Only a key of a human could change anything; a human who has left the
/// battle can still come back. Every battle that ends by itself in the original runs unchanged: state, random numbers, output and computing time.
/// </para>
/// </summary>
public static class LostThreat
{
    /// <summary>Distance in cells within which a mine looks for a robot (0EDE:189C).</summary>
    private const int MineReach = 3;

    /// <summary>Hold counter from which a released fire key is no rocket any more but leaves the field or acts on it (0EDE:0548).</summary>
    private const int ActionHold = 0x32;

    private const byte InField = 0x10, Waiting = 0x0F, None = 0xFF;

    /// <summary>Called once per pass of the battle loop before the computers' moves 150F:06E4.</summary>
    // [APPROX] 150F:0C7E – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#557): in the original the last computer robot
    // holds fire at a robot that has left the battle, and the battle never ends.
    public static void GiveUp(Dgroup d)
    {
        if (StandsForEver(d) is not { } c) return;
        byte active = d.U8(L.ActivePlayer);
        d.Set(L.ActivePlayer, (byte)c);
        CombatAi.GiveUpThreat(d);
        d.Set(L.ActivePlayer, active);
    }

    /// <summary>The computer player whose robot is the last one and can never do anything again, or null.</summary>
    public static int? StandsForEver(Dgroup d)
    {
        if (Last(d) is not { } c || !HoldsFire(d, c)) return null;
        if (d.U8(L.BattleFlags) != 0 || d.U8(L.RocketsInFlight) != 0 || d.S16(L.FieldAnimFrames) > 0 || d.S8(L.Robot37A6 + c) > 0) return null;
        for (int p = 0; p < L.PlayerCount; p++)
            if (d.S16(L.ShotState + 2 * p) != 0 || d.S16(HitsLayout.MineTarget + 2 * p) != -1 || (p != c && (MineNear(d, p, c) || ComesBack(d, p)))) return null;
        return c;
    }

    /// <summary>The player of the only robot in the battle if it is a computer's and on the field; all others wait at their start.</summary>
    private static int? Last(Dgroup d)
    {
        int? last = null;
        for (int p = 0; p < L.PlayerCount; p++)
        {
            bool inBattle = (d.U8(L.BattleAlive) & d.U8(TradeLayout.PlayerBits + p)) != 0;
            byte mode = d.U8(L.RobotPhaseMode + p);
            if (inBattle && last is null && mode == InField && d.U8(L.IsComputer + p) == 1) last = p;
            else if (inBattle || mode != Waiting) return null;
        }
        return last;
    }

    /// <summary>150F:07C2 leads to 0C60 and 0C7E, and 0C7E to 0C0B: no order before the threat, and the threat too strong with rockets left.</summary>
    private static bool HoldsFire(Dgroup d, int c)
    {
        byte t = d.U8(Threat + c);
        if (t >= L.PlayerCount || t == c || d.U8(Goal + c) == 1) return false;
        if (d.U8(L.Robot43C6 + c) != None || d.U8(Order37C8 + c) != None || d.U8(Order3480 + c) != None) return false;
        if (d.U16(L.Robot376E + 4 * c) == 0 || d.U32(L.Robot3C98 + 4 * c) >= ActionHold) return false;
        sbyte threat = d.S8(RobotSharedLayout.BattleLevel + t), own = d.S8(RobotSharedLayout.BattleLevel + c);
        return threat > own + 1 || threat >= 4;
    }

    /// <summary>A mine of <paramref name="p"/> can find the robot of <paramref name="c"/> (0EDE:189C, 1AAC).</summary>
    private static bool MineNear(Dgroup d, int p, int c)
    {
        if (d.U16(L.Robot2EF8 + 2 * p) == 0) return false;
        for (int i = 7 * p; i < 7 * p + 7; i++)
            if (d.U8(LineupLayout.MarkerX + i) != None
                && Math.Abs(d.S8(LineupLayout.MarkerX + i) - d.S16(L.RobotCellX + 2 * c)) <= MineReach
                && Math.Abs(d.S8(LineupLayout.MarkerY + i) - d.S16(L.RobotCellY + 2 * c)) <= MineReach) return true;
        return false;
    }

    /// <summary>
    /// 150F:06E4 would send the computer <paramref name="p"/> into the battle again: its robot fights and it has a goal, or the
    /// choice 18A0 it makes every 50 passes finds one. Whether it finds one does not depend on the random start of its search.
    /// </summary>
    private static bool ComesBack(Dgroup d, int p)
    {
        if (d.U8(L.IsComputer + p) != 1 || d.U8(L.RobotFights + p) == 0) return false;
        if (d.U8(Goal + p) != 2) return true;
        var copy = new Dgroup((byte[])d.Bytes.Clone());
        copy.Set(L.ActivePlayer, (byte)p);
        CombatAi.ChooseTarget(copy, new OriginalRandom(new RecordedClock([]), 1));
        return copy.U8(Goal + p) != 2;
    }
}
