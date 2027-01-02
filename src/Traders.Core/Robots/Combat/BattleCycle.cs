using Traders.Core.Ai.Combat;
using Traders.Core.Input;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.Core.Trade;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Robots.Combat;

/// <summary>
/// Proves that the battle 0EDE:0009 repeats itself for ever (#559, finding docs/routines/0EDE_0009_kampf.md, section "Kampf ohne Ende"),
/// whatever makes it do so: a robot that runs in circles around an obstacle (150F:0844), one that stands and holds fire (150F:0C7E, #557), or several.
/// <para>
/// The proof is no time limit. Asked before every pass of the loop, it remembers one earlier state and reports an endless battle when that state
/// has come back and nothing from outside had a say in between: no random number decided anything (<see cref="OriginalRandom.Decisions"/>), only
/// computers were in the battle, and no shot, rocket, damage, mine or field animation was under way. A pass depends on nothing else, so
/// the same passes follow again and again. The whole data segment is compared. Left out is only what no move depends on (<see cref="Ignored"/>), and the
/// three clocks as long as nobody looks at them: the countdown DS:3D1A is asked modulo 6 by damage and explosions (none here) and modulo 50 by a waiting
/// computer that looks for a new target, which only matters if it would find one in some pass of the round; the mine clocks DS:0749/0751 run on their own and only matter if a mine looks for a robot while one is in its reach, which
/// <see cref="MinesNeverMeet"/> rules out for all time. Something forgotten here would only keep the proof from succeeding.
/// </para>
/// A battle that ends by itself never comes back to an earlier state this way, so it runs unchanged: state, random numbers, output and computing time.
/// The remembered state moves on at growing distances (1, 2, 4 … passes after the last event; Brent's algorithm), so a round is found
/// after at most about three times the longer of its length and the time it took to get into it, with one comparison per pass.
/// </summary>
public sealed class BattleCycle
{
    /// <summary>Bytes of the key table DS:3D47.</summary>
    internal const int Keys = 0x80;

    /// <summary>
    /// Data no move of the battle depends on: the random state (sparks draw from it all the time, see <see cref="OriginalRandom.NextUndecided"/>), the blinking of the
    /// option frames (0535:0AE1), the restore records of the drawn objects (23CD:071C) and the keys (only a human's; 0E9E:000E).
    /// </summary>
    private static readonly (int Offset, int Length)[] Ignored =
    [
        (L.RandomSeed, 4), (LineupLayout.Blink, 2 * L.PlayerCount), (Moves.CombatMovesLayout.ObjectRestoreRecords, 8 * L.PlayerCount * 2), (L.KeyState, Keys),
        (L.BattleCountdown, 2),
    ];

    /// <summary>Per player fields of the control reader; the human's only count through the key "down" that brings him back (0EDE:0224).</summary>
    private static readonly (int Offset, int Size)[] Controls =
    [
        (ControlReader.Bits, 1), (ControlReader.Action, 1), (ControlReader.FlagRight, 1), (ControlReader.FlagLeft, 1), (ControlReader.FlagUp, 1),
        (ControlReader.FlagDown, 1), (ControlReader.FlagFire, 1), (ControlReader.MoveDelay, 4), (ControlReader.FireDelay, 4),
    ];

    private const byte InField = 0x10, Waiting = 0x0F, NoGoal = 2, Down = 0x08;

    /// <summary>Distance in cells within which a mine looks for a robot (0EDE:189C).</summary>
    private const int MineReach = 3;

    /// <summary>Passes between two choices of a target by a computer that waits outside the battle (150F:06E4).</summary>
    private const int TargetPeriod = 50;

    private readonly byte[] _kept = new byte[L.Size], _now = new byte[L.Size];

    /// <summary>Passes since the remembered state and the number after which the next one is remembered; 0: none remembered.</summary>
    private int _passes, _until;

    private long _decisions;

    /// <summary>In a pass since the remembered state a waiting computer would have found a target, had the countdown been 0 modulo 50.</summary>
    private bool _targetClock;

    private readonly OriginalRandom _any = new(new RecordedClock([]));

    /// <summary>Per pass since the remembered state the mines a robot was in reach of (<see cref="MinesInReach"/>).</summary>
    private readonly List<uint> _reached = [];

    /// <summary>To be asked before every pass of the loop: true if the battle will never end by itself. Changes nothing.</summary>
    // [APPROX] 0EDE:0009 – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#559): in the original a battle that only repeats itself ends with Esc alone.
    public bool Endless(Dgroup d, OriginalRandom random)
    {
        if (!Possible(d))
        {
            Restart();
            return false;
        }
        if (_until == 0 || random.Decisions != _decisions)
        {
            _until = 1;
            Remember(d, random);
            return false;
        }
        _passes++;
        Look(d);
        if (Same(d, L.RobotX10, 4 * L.PlayerCount) && Repeated(d)) return true;
        if (_passes < _until) return false;
        _until *= 2;
        Remember(d, random);
        return false;
    }

    /// <summary>Forgets the remembered state.</summary>
    public void Restart() => _until = 0;

    /// <summary>A pass from this state depends on nothing but the state and the random numbers: only computers fight, and nothing is under way.</summary>
    public static bool Possible(Dgroup d) => OnlyComputers(d) && Quiet(d);

    private void Remember(Dgroup d, OriginalRandom random)
    {
        d.Bytes.AsSpan(0, L.Size).CopyTo(_kept);
        _passes = 0;
        _decisions = random.Decisions;
        _targetClock = false;
        _reached.Clear();
        Look(d);
    }

    /// <summary>At least one robot is in the battle, all that are belong to computers, and no human is coming back.</summary>
    private static bool OnlyComputers(Dgroup d)
    {
        bool any = false;
        for (int p = 0; p < L.PlayerCount; p++)
        {
            bool inBattle = (d.U8(L.BattleAlive) & d.U8(TradeLayout.PlayerBits + p)) != 0 || d.U8(L.RobotPhaseMode + p) == InField;
            if (d.U8(L.IsComputer + p) != 1 && (inBattle || (d.U8(ControlReader.Bits + p) & Down) != 0)) return false;
            any |= inBattle;
        }
        return any;
    }

    /// <summary>Nothing flies, explodes, moves on the field or is about to do damage: what depends on the countdown modulo 6 or ends by itself.</summary>
    private static bool Quiet(Dgroup d)
    {
        if (d.U8(L.BattleFlags) != 0 || d.U8(L.RocketsInFlight) != 0 || d.S16(L.FieldAnimFrames) != 0) return false;
        for (int p = 0; p < L.PlayerCount; p++)
            if (d.S16(L.ShotState + 2 * p) != 0 || d.S16(HitsLayout.MineTarget + 2 * p) != -1
                || (d.S8(L.Robot37A6 + p) > 0 && d.U8(L.RobotPhaseMode + p) == InField)) return false;
        return true;
    }

    /// <summary>Notes which clocks the pass from this state looks at.</summary>
    private void Look(Dgroup d)
    {
        for (int p = 0; p < L.PlayerCount && !_targetClock; p++)
            _targetClock = d.U8(L.IsComputer + p) == 1 && d.U8(L.RobotPhaseMode + p) == Waiting && d.U8(CombatAiLayout.Goal + p) == NoGoal
                && d.U8(L.RobotFights + p) != 0 && ChoiceMatters(d, p);
        _reached.Add(MinesInReach(d));
    }

    /// <summary>
    /// The choice of a target 150F:18A0 by the waiting player <paramref name="p"/>, made now, would change one of the three fields it writes. Tried on the data segment itself, which
    /// is then as before. Where the search starts is random, but whether it finds a target is not (<see cref="CombatAi.ChooseAttackTarget(Dgroup, OriginalRandom)"/>).
    /// </summary>
    private bool ChoiceMatters(Dgroup d, int p)
    {
        byte active = d.U8(L.ActivePlayer), goal = d.U8(CombatAiLayout.Goal + p), target = d.U8(CombatAiLayout.AttackTarget + p), threat = d.U8(CombatAiLayout.Threat + p);
        d.Set(L.ActivePlayer, (byte)p);
        CombatAi.ChooseTarget(d, _any);
        bool matters = d.U8(CombatAiLayout.Goal + p) != goal || d.U8(CombatAiLayout.AttackTarget + p) != target || d.U8(CombatAiLayout.Threat + p) != threat;
        d.Set(L.ActivePlayer, active);
        d.Set(CombatAiLayout.Goal + p, goal);
        d.Set(CombatAiLayout.AttackTarget + p, target);
        d.Set(CombatAiLayout.Threat + p, threat);
        return matters;
    }

    /// <summary>The mines that can find a robot where the robots are now (0EDE:189C, 1AAC): bit 7p + i for the marker i of player p.</summary>
    private static uint MinesInReach(Dgroup d)
    {
        uint mines = 0;
        for (int p = 0; p < L.PlayerCount; p++)
        {
            if (d.U16(L.Robot2EF8 + 2 * p) == 0) continue;
            for (int q = 0; q < L.PlayerCount; q++)
            {
                if (q == p || d.U8(L.RobotPhaseMode + q) != InField) continue;
                int x = d.S16(L.RobotCellX + 2 * q), y = d.S16(L.RobotCellY + 2 * q);
                for (int i = HitsLayout.Markers * p; i < HitsLayout.Markers * (p + 1); i++)
                    if (d.U8(LineupLayout.MarkerX + i) != 0xFF && Math.Abs(d.S8(LineupLayout.MarkerX + i) - x) <= MineReach
                        && Math.Abs(d.S8(LineupLayout.MarkerY + i) - y) <= MineReach) mines |= 1u << i;
            }
        }
        return mines;
    }

    /// <summary>
    /// While the robots go on repeating the passes since the remembered state, no mine of <paramref name="p"/> ever looks for a robot when one is in its
    /// reach. The mines look in turn, one every <c>MineTicks</c> passes, so it is enough to go through the looks until mine and place
    /// in the round come together as before. A robot that changes its cell in a pass counts with both, as it may move before or after the look.
    /// </summary>
    private bool MinesNeverMeet(Dgroup d, int p)
    {
        uint own = ((1u << HitsLayout.Markers) - 1) << HitsLayout.Markers * p, met = 0;
        foreach (uint mines in _reached) met |= mines;
        if ((met & own) == 0) return true;
        int ticks = d.S16(HitsLayout.MineTicks + 2 * unchecked((sbyte)(d.U8(L.RobotType + p) + 1)));
        int timer = d.S16(HitsLayout.MineTimer + 2 * p), slot = d.S8(HitsLayout.MineSlot + p);
        if (ticks <= 0 || timer <= 0 || timer > ticks || slot is < 0 or >= HitsLayout.Markers) return false;
        int pass = (timer - 1) % _passes, first = pass;
        for (int look = 1; ; look++)
        {
            int mine = HitsLayout.Markers * p + (slot + look) % HitsLayout.Markers;
            if (((_reached[pass] | _reached[pass + 1]) >> mine & 1) != 0) return false;
            pass = (pass + ticks) % _passes;
            if (pass == first && look % HitsLayout.Markers == 0) return true;
        }
    }

    private bool Same(Dgroup d, int offset, int length) => d.Bytes.AsSpan(offset, length).SequenceEqual(_kept.AsSpan(offset, length));

    /// <summary>The remembered state is there again, apart from what nobody has looked at since.</summary>
    private bool Repeated(Dgroup d)
    {
        if (_targetClock && _passes % TargetPeriod != 0) return false;
        d.Bytes.AsSpan(0, L.Size).CopyTo(_now);
        int clocks = 0; // mine clocks that stand as before
        foreach (var (offset, length) in Ignored) Keep(offset, length);
        for (int p = 0; p < L.PlayerCount; p++)
        {
            if (d.U8(L.IsComputer + p) != 1)
                foreach (var (offset, size) in Controls) Keep(offset + size * p, size);
            if (Same(d, HitsLayout.MineTimer + 2 * p, 2) && Same(d, HitsLayout.MineSlot + p, 1)) clocks |= 1 << p;
            Keep(HitsLayout.MineTimer + 2 * p, 2);
            Keep(HitsLayout.MineSlot + p, 1);
        }
        if (!_now.AsSpan().SequenceEqual(_kept)) return false;
        for (int p = 0; p < L.PlayerCount; p++)
            if ((clocks & 1 << p) == 0 && !MinesNeverMeet(d, p)) return false;
        return true;
    }

    /// <summary>Leaves a field out of the comparison.</summary>
    private void Keep(int offset, int length) => _kept.AsSpan(offset, length).CopyTo(_now.AsSpan(offset));
}
