using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Robots.Combat;

/// <summary>
/// Looks ahead whether the battle 0EDE:0009 will ever end (#559, finding docs/routines/0EDE_0009_kampf.md, section "Kampf ohne Ende"). While only
/// computers fight and nothing is under way, a pass follows from the state alone, so a copy can run ahead of the battle: <see cref="Step"/> passes for each
/// pass of the battle, until something happens that is not certain beforehand or ends by itself (a random number decides, a robot fires, a mine
/// goes off, the battle is over) – the battle is then left alone until it has got there – or until <see cref="BattleCycle"/> proves that the copy only
/// repeats itself. As nothing uncertain lies between, that holds for the battle as well; it is ended as soon as the robots that
/// still get home have left it. Rounds of several robots together can be many times as long as
/// that of each; without the copy the players would have to watch them.
/// <para>The battle itself is not touched: state, random numbers, output and computing time are those of the original.</para>
/// </summary>
public sealed class BattleForecast
{
    /// <summary>Passes the copy runs per pass of the battle; a pass takes about a microsecond, a pass of the battle at least two frames.</summary>
    public const int Step = 256;

    private static readonly CombatHost Silent = new(null, null);

    private readonly Dgroup _copy = new(new byte[L.Size]);
    private readonly BattleCycle _cycle = new();

    private OriginalRandom _random = null!;

    private bool _running, _proven;

    /// <summary>Passes of the copy and of the battle since the copy was taken.</summary>
    private int _ahead, _passed;

    /// <summary>To be asked before every pass of the battle loop: true if the battle will never end by itself. Changes nothing.</summary>
    public bool Endless(Dgroup d, OriginalRandom random)
    {
        if (!BattleCycle.Possible(d)) // also a human who comes back: whatever the copy did is void
        {
            _running = _proven = false;
            _ahead = _passed = 0;
            return false;
        }
        if (_proven) return AsInTheRound(d);
        if (!_running)
        {
            if (_passed < _ahead)
            {
                _passed++;
                return false;
            }
            Start(d, random);
        }
        _passed++;
        for (int i = 0; i < Step; i++)
        {
            if (_cycle.Endless(_copy, _random))
            {
                _proven = true;
                return AsInTheRound(d);
            }
            if (_random.Decisions != 0 || !Battle.Running(_copy) || !BattleCycle.Possible(_copy))
            {
                _running = false;
                return false;
            }
            Battle.Pass(_copy, _random, Silent);
            _ahead++;
        }
        return false;
    }

    /// <summary>The same robots are in the battle as in the copy, which repeats itself.</summary>
    private bool AsInTheRound(Dgroup d) => d.U8(L.BattleAlive) == _copy.U8(L.BattleAlive);

    private void Start(Dgroup d, OriginalRandom random)
    {
        d.Bytes.AsSpan(0, L.Size).CopyTo(_copy.Bytes);
        _copy.Bytes.AsSpan(L.KeyState, BattleCycle.Keys).Clear(); // no pause, no key of a human who has left
        _random = new OriginalRandom(new RecordedClock([]), random.Seed);
        _cycle.Restart();
        _running = true;
        _ahead = _passed = 0;
    }
}
