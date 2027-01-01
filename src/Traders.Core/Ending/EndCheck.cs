using Traders.Core.Phases;
using Traders.Core.Rules;
using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Ending;

/// <summary>
/// The decision of the end check 20B3:0005 (call 19 of the week loop; finding docs/routines/20B3_0005_endpruefung.md): the
/// ranking 0825:06CB writes every player's wealth to DS:2F06, then the players 0..3 are compared with the target DS:08F4
/// (32 bit with sign, high word first; the original compares without sign). The first player at or above the target stops the loop with DS:37AA = that player;
/// without one DS:37AA = 4, and the game goes on only if the key with scancode 44h (F10) is not held either.
/// </summary>
public static class EndCheck
{
    /// <summary>Scancode of the key that ends the game at the end check (F10; key table DS:3D47 + 44h = DS:3D8B).</summary>
    public const byte EndKey = 0x44;

    /// <summary>
    /// 20B3:0005–0051 on <paramref name="d"/>: ranking, comparison loop with DS:37AA, key test. True if the game ends (the
    /// original goes on to the end screens at 20B3:0053), false if it returns AL = 0 (20B3:004F).
    /// </summary>
    // [ORIGINAL] 20B3:0005 – up to the decision (20B3:0005–0051); the end screens from 20B3:0053 on are ported (EndScreens.Run, R9)
    public static bool Decide(Dgroup d) => Decide(d, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 20B3:0005 instruction count: 3 with the call of 0825:06CB, 2 + 2 to and with the first loop test; per player
    // 8 to the high word compare, then below: jc, inc and the next test (4); above: jc, jnz, jmp (3), the loop left; equal:
    // jc, jnz, cmp, jc (4), then below 1 + inc and test (3), else jmp (1), the loop left. Then 2 for the player test (not 4:
    // on to 0053), with 4 the key test 2 (held: on to 0053), else 2 + 2 for the return
    public static bool Decide(Dgroup d, LogicCost? c)
    {
        c?.Charge(3);
        Ranking.Apply(d, c); // 0825:06CB
        c?.Charge(2 + 2);
        sbyte player = 0;
        for (; player < L.PlayerCount; player++)
        {
            d.Set(L.ActivePlayer, player);
            // cmp ax,[08F6] / jc / jnz / cmp dx,[08F4] / jc: high word first
            // [APPROX] 20B3:0005 – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original compares without
            // sign (jc), so a negative wealth counted as more than every target and ended the game. The same count of instructions.
            int w = d.S32(L.CurrentWealth + 4 * player), t = d.S32(L.Target);
            int wh = w >> 16, th = t >> 16;
            if (c is not null) c.Charge(8 + (wh < th ? 4 : wh > th ? 3 : 4 + (w < t ? 3 : 1)));
            if (w >= t) break;
        }
        d.Set(L.ActivePlayer, player);
        c?.Charge(2);
        if (player != L.PlayerCount) return true;
        c?.Charge(2);
        if (d.U8(L.KeyState + EndKey) != 0) return true;
        c?.Charge(2 + 2);
        return false;
    }

    /// <summary>True if the end check would end the game in <paramref name="d"/>; works on a copy, <paramref name="d"/> stays as it is.</summary>
    public static bool Ends(Dgroup d) => Decide(new Dgroup((byte[])d.Bytes.Clone()));
}

/// <summary>
/// Call 19 of the week loop, 20B3:0005, as a step of the phase machine: where the game goes on, the decision runs on the
/// data segment and the step returns AL = 0 at once. Where it ends, the end screens, 0825:07C4, 0825:000A(0), the any-key wait
/// 27C6:00D2 and <c>inc word [DS:4B9A]</c> at 20B3:0071 are ported since R9 (<c>EndScreens.Run</c>, bound through
/// WeekScreens); this step itself only decides: without <paramref name="rest"/> the call stays pending and the machine
/// stops there ("game over"), or <paramref name="rest"/> (the host's end screens, or the RefEmu oracle of a test) carries out the
/// whole call 20B3:0005 from the unchanged state. The decision for <see cref="IsPending"/> is made on a copy (R7P-2): it depends on
/// DS:2F06, which only 0825:06CB in 20B3:0005 writes fresh.
/// </summary>
/// <param name="rest">Handler of the whole call for the states in which the game ends; null = pending.</param>
/// <param name="cost">Receiver of the computing time of the decision where the game goes on (#429); null charges nothing.</param>
public sealed class EndCheckStep(IWeekStepHandler? rest = null, LogicCost? cost = null) : IPartialWeekStepHandler
{
    /// <summary>Call number of 20B3:0005 in <see cref="WeekLoop"/>.</summary>
    public const int Call = 19;

    private IWeekStepHandler? _running;

    /// <summary>True if the last call ended the game (it went to the rest).</summary>
    public bool GameOver { get; private set; }

    public bool IsPending(Dgroup state) => rest is null && EndCheck.Ends(state);

    public StepOutcome Begin(StepContext context)
    {
        _running = null;
        GameOver = EndCheck.Ends(context.State);
        if (!GameOver)
        {
            EndCheck.Decide(context.State, cost);
            return StepOutcome.Finished(0); // mov al,0 at 20B3:004F
        }
        _running = rest ?? throw new InvalidOperationException("20B3:0005 beyond its decision (end of the game) needs the handler of the whole call (rest)");
        return _running.Begin(context);
    }

    public StepOutcome Tick(StepContext context) =>
        (_running ?? throw new InvalidOperationException("the end check finishes at once where the game goes on")).Tick(context);
}
