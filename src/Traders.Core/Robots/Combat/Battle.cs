using Traders.Core.Ai;
using Traders.Core.Ai.Combat;
using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Combat.Moves;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using static Traders.Core.Robots.Combat.BattleLayout;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Robots.Combat;

/// <summary>
/// The robot battle 0EDE:0009 with its flow routines and the follow-up 0535:06CE (R11 lane kampf; finding
/// docs/routines/0EDE_0009_kampf.md). The head fades out, sets up the objects (20AC), starts the battle AI (150F:004C), puts every
/// robot at its start with its panel (0388, four page flips in 051C), sets the battle state and fades in; then one pass of the
/// loop per frame (flip, restore, list, pause, flags 0362, the AI's moves 150F:06E4, the controls, per player move and hits 00F1,
/// the move sound 23BA, the field animation 1E7E:0BCA, list, objects) while a robot is in the battle, a flag is set or a rocket
/// flies; Esc ends the loop without a frame. The end flips once more (21FD:0665) and per player hides robot and shot and pays the
/// loot (1C2D); 0535:06CE counts the pieces left on the field. Works on the data segment like the original (player loops on
/// DS:37AA, re-read at every access); drawing and sound go to the <see cref="ICombatOutput"/> in the original's order, every
/// yielded <see cref="FieldWait"/> is one frame. The routines of lanes kampf-ki, zug and treffer are called, not rebuilt.
/// </summary>
public static class Battle
{
    private static short P(Dgroup d) => d.S8(L.ActivePlayer);

    private static int At(int table, int index) => Int16Math.U(table + Int16Math.S(index));

    private static int Byte4(int table, short p) => At(table, p);

    private static int Word4(int table, short p) => At(table, Int16Math.S(p << 1));

    private static int Dword4(int table, short p) => At(table, Int16Math.S(p << 2));

    private static int Object(short obj, int field) => At(L.ObjectRecords + field, Int16Math.S(obj * L.ObjectStride));

    private static short Add(short a, int b) => Int16Math.S(a + b);

    private static void Emit(ICombatOutput o, FieldEventKind k, params short[] args) => o.Emit(new FieldEvent(k, args));

    private static void Emit(ICombatOutput o, CombatEventKind k, params short[] args) => o.Emit(new CombatEvent(k, args));

    private static void Emit(ICombatOutput o, List<CombatCommand> commands)
    {
        if (commands.Count > 0) o.Emit(new CombatEvent(CombatEventKind.Commands, [], Commands: [.. commands]));
        commands.Clear();
    }

    private static void Emit(ICombatOutput o, List<HitCommand> hits)
    {
        if (hits.Count > 0) o.Emit(new CombatEvent(CombatEventKind.Hits, [], Hits: [.. hits]));
        hits.Clear();
    }

    /// <summary>Player loop on DS:37AA from 0 while the signed byte is below 4, re-read after every body.</summary>
    private static void ForPlayers(Dgroup d, Action body)
    {
        for (d.Set(L.ActivePlayer, (sbyte)0); d.S8(L.ActivePlayer) < 4;
             d.Set(L.ActivePlayer, unchecked((sbyte)(d.S8(L.ActivePlayer) + 1))))
            body();
    }

    private static IEnumerable<FieldWait> ForPlayers(Dgroup d, Func<IEnumerable<FieldWait>> body)
    {
        for (d.Set(L.ActivePlayer, (sbyte)0); d.S8(L.ActivePlayer) < 4;
             d.Set(L.ActivePlayer, unchecked((sbyte)(d.S8(L.ActivePlayer) + 1))))
            foreach (var w in body()) yield return w;
    }

    // ---------------------------------------------------------------- 0EDE:0009

    /// <summary>
    /// 0EDE:0009 – the battle: fade-out 21FD:03B4(0), objects 20AC, battle AI 150F:004C, start 0388; BattleFlags = 0,
    /// BattleAlive = 0Fh, BattleCountdown = 1, RocketsInFlight = 0; palette 1CBB, fade-in 21FD:0353, an empty list; the loop
    /// (tested first) while BattleAlive, BattleFlags or RocketsInFlight ≠ 0, left without a frame when Esc (DS:3D48) is held or the battle only repeats itself (<see cref="BattleForecast"/>, #559);
    /// the last frame 21FD:0665; per player 2333, 23AA and 1C2D.
    /// </summary>
    // [ORIGINAL] 0EDE:0009
    // [ORIGINAL] 21FD:0665 – 21FD:051F, 23CD:071C, 0A96:06A8, 23CD:06E9
    // [ORIGINAL] 0EDE:0009 instruction count of the head (#429): 5 to the call of 21FD:03B4, 1 + 1 with the call of 20AC, 1
    // with the call of 150F:004C, 1 with the call of 0388; 4 for the battle state, 1 with the call of 1CBB, 1 with the call of
    // 21FD:0353; 1 + 1 to the loop test. The loop test 2 (BattleAlive ≠ 0), 4 (BattleFlags ≠ 0) or 6; 2 for the Esc test, 1 to
    // leave. A pass: see PassFrames. The end: 1 with the call of 21FD:0665 (its own work the output's), 2 to the player loop, 2 per
    // loop test, per player 1 with the call of 2333, 1 with the call of 23AA, 1 with the call of 1C2D and 1; 2 for the return
    public static IEnumerable<FieldWait> Run(Dgroup d, OriginalRandom random, ICombatHost host)
    {
        var c = host.Cost;
        c?.Charge(5);
        foreach (var w in FadeOut(d, host, 0)) yield return w;
        c?.Charge(1 + 1 + ObjectsCost);
        Objects(d, host);
        c?.Charge(1);
        CombatAi.StartBattle(d, random, c);
        c?.Charge(1);
        foreach (var w in Start(d, random, host)) yield return w;
        d.Set(L.BattleFlags, (byte)0);
        d.Set(L.BattleAlive, (byte)0x0F);
        d.Set(L.BattleCountdown, (short)1);
        d.Set(L.RocketsInFlight, (byte)0);
        c?.Charge(4 + 1);
        Palette(d, host);
        c?.Charge(1);
        foreach (var w in FadeIn(d, host)) yield return w;
        c?.Charge(1 + 1);
        Emit(host, FieldEventKind.ClearList);
        var forecast = new BattleForecast();
        while (true)
        {
            c?.Charge(d.U8(L.BattleAlive) != 0 ? 2 : d.U8(L.BattleFlags) != 0 ? 4 : 6);
            if (!Running(d)) break;
            c?.Charge(2);
            if (d.U8(L.BattleEscKey) != 0 || forecast.Endless(d, random)) // #559: a battle that only repeats itself ends as with Esc
            {
                c?.Charge(1);
                break;
            }
            foreach (var w in PassFrames(d, random, host)) yield return w;
        }
        c?.Charge(1);
        Emit(host, FieldEventKind.LastFrame);
        foreach (var w in Planting.Flip(d)) yield return w;
        c?.Charge(2 + 2 + 2);
        ForPlayers(d, () =>
        {
            c?.Charge(2 + 1 + 1 + 1 + 1);
            CombatHelpers.HideRobot(d, c);
            CombatHelpers.HideShot(d, c);
            Payout(d, c);
        });
    }

    /// <summary>True while the battle loop runs another pass: BattleAlive, BattleFlags or RocketsInFlight ≠ 0 (0EDE:00B4).</summary>
    public static bool Running(Dgroup d) =>
        d.U8(L.BattleAlive) != 0 || d.U8(L.BattleFlags) != 0 || d.U8(L.RocketsInFlight) != 0;

    /// <summary>21FD:03B4(rgb12) – fade-out: eight stages of 03EB and 0185(2) (<see cref="Planting.Fade"/>).</summary>
    // [ORIGINAL] 21FD:03B4 – frames only; the palette work is the output layers'
    private static IEnumerable<FieldWait> FadeOut(Dgroup d, ICombatOutput o, short rgb12)
    {
        Emit(o, CombatEventKind.FadeOut, rgb12);
        return Planting.Fade(d, 2);
    }

    /// <summary>21FD:0353 – fade-in: eight stages of 03EB and 0185(1) (<see cref="Planting.Fade"/>).</summary>
    // [ORIGINAL] 21FD:0353 – frames only
    private static IEnumerable<FieldWait> FadeIn(Dgroup d, ICombatOutput o)
    {
        Emit(o, CombatEventKind.FadeIn);
        return Planting.Fade(d, 1);
    }

    /// <summary>21FD:060D – list executed, page flip 21FD:051F (its frames), list executed.</summary>
    // [ORIGINAL] 21FD:060D – 0A96:06A8, 21FD:051F, 0A96:06A8
    private static IEnumerable<FieldWait> BothPages(Dgroup d, ICombatOutput o)
    {
        Emit(o, FieldEventKind.ListOnBothPages);
        return Planting.Flip(d);
    }

    /// <summary>One pass of the loop of 0EDE:0009 with its frames drained (see <see cref="PassFrames"/>).</summary>
    public static void Pass(Dgroup d, OriginalRandom random, ICombatHost host)
    {
        foreach (var _ in PassFrames(d, random, host)) { }
    }

    /// <summary>
    /// One pass of the loop of 0EDE:0009 (0053–00B3): flip 21FD:051F, restore 23CD:071C, list, empty list; BattleCountdown − 1
    /// (0 → 2710h); pause 21FD:0245; flags 0362; the AI's moves 150F:06E4; controls 0E9E:000E; BattleMoved = 0; moves and hits
    /// 00F1; move sound 23BA; field animation 1E7E:0BCA; list; objects 23CD:06E9.
    /// </summary>
    // [ORIGINAL] 0EDE:0009 instruction count of a pass (own instructions, #429): 1 with the call of 21FD:051F; 3 + 1 + 1 with the
    // calls of 23CD:071C, 0A96:06A8 and 001B, 5 for the countdown (+ 1 at 0), 1 with the call of 21FD:0245 (6 for its body
    // without a pause), 1 with the call of 0362; 10 with the calls of 150F:06E4, 0E9E:000E, 00F1, 23BA, 1E7E:0BCA, 0A96:06A8
    // and 23CD:06E9 and the store of BattleMoved
    public static IEnumerable<FieldWait> PassFrames(Dgroup d, OriginalRandom random, ICombatHost host)
    {
        var c = host.Cost;
        c?.Charge(1);
        Emit(host, FieldEventKind.FlipPages);
        foreach (var w in Planting.Flip(d)) yield return w;
        Emit(host, FieldEventKind.RestoreObjects);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.ClearList);
        short countdown = Int16Math.S(d.S16(L.BattleCountdown) - 1);
        d.Set(L.BattleCountdown, countdown);
        if (countdown == 0) d.Set(L.BattleCountdown, CountdownWrap);
        c?.Charge(3 + 1 + 1 + 5 + (countdown == 0 ? 1 : 0) + 1 + (d.U8(L.KeyState + 0x19) == 0 ? Planting.PauseCheckCost : 0) + 1);
        foreach (var w in host.PauseCheck(d)) yield return w;
        foreach (var w in Flags(d, host)) yield return w;
        c?.Charge(10);
        LostThreat.GiveUp(d); // #557; never in a battle that ends by itself in the original
        CombatAi.ChooseMoves(d, random, c);
        host.ReadControls(d);
        d.Set(L.BattleMoved, (byte)0);
        MovesAndHits(d, random, host);
        MoveSound(d, host);
        FieldAnimation(d, host);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.DrawObjects);
    }

    // ---------------------------------------------------------------- head: 20AC, 0388, 051C, 1CBB

    /// <summary>
    /// 0EDE:20AC – per player p (DS:37AA): the robot object p + 4 with layer (+2) 9, save buffers 21AF:022B(p + 4, 20h·p, D0h,
    /// 20h·p, D9h) and the frames 21AF:00CA(p + 4, i, 10h·i + 40h, 9p + 7Ch, 10h·i, 5Fh) for i = 0..0Fh, (p + 4, i + 10h,
    /// 10h·i + 90h, 0, 10h·i, 3Fh) for i = 0..2, (p + 4, i + 13h, 10h·p + 80h, 9i + 1Dh, 10h·i + 100h, 5Fh) for i = 0..1; the
    /// shot object p with layer 9, save buffers (p, 20h·p, E2h, 20h·p, EBh) and the frames (p, i, 10h·i + 90h, 9, 10h·i, 48h)
    /// for i = 0..3, (p, i + 4, 10h·i + C0h, 0, 10h·i + 30h, 3Fh) for i = 0..1.
    /// </summary>
    // [ORIGINAL] 0EDE:20AC
    public static void Objects(Dgroup d, ICombatOutput o)
    {
        ForPlayers(d, () =>
        {
            d.Set(Object(Add(P(d), 4), 2), (short)9);
            short p = P(d), robot = Add(p, 4), x = Int16Math.S(p << 5);
            Emit(o, FieldEventKind.ObjectBuffers, robot, x, 0xD0, x, 0xD9);
            for (short i = 0; i < 0x10; i++)
                Emit(o, FieldEventKind.ObjectImage, Add(P(d), 4), i, Add(Int16Math.S(i << 4), 0x40),
                    Add(Int16Math.S(P(d) * 9), 0x7C), Int16Math.S(i << 4), 0x5F);
            for (short i = 0; i < 3; i++)
                Emit(o, FieldEventKind.ObjectImage, Add(P(d), 4), Add(i, 0x10), Add(Int16Math.S(i << 4), 0x90), 0,
                    Int16Math.S(i << 4), 0x3F);
            for (short i = 0; i < 2; i++)
                Emit(o, FieldEventKind.ObjectImage, Add(P(d), 4), Add(i, 0x13), Add(Int16Math.S(P(d) << 4), 0x80),
                    Add(Int16Math.S(i * 9), 0x1D), Add(Int16Math.S(i << 4), 0x100), 0x5F);
            d.Set(Object(P(d), 2), (short)9);
            x = Int16Math.S(P(d) << 5);
            Emit(o, FieldEventKind.ObjectBuffers, P(d), x, 0xE2, x, 0xEB);
            for (short i = 0; i < 4; i++)
                Emit(o, FieldEventKind.ObjectImage, P(d), i, Add(Int16Math.S(i << 4), 0x90), 9, Int16Math.S(i << 4), 0x48);
            for (short i = 0; i < 2; i++)
                Emit(o, FieldEventKind.ObjectImage, P(d), Add(i, 4), Add(Int16Math.S(i << 4), 0xC0), 0,
                    Add(Int16Math.S(i << 4), 0x30), 0x3F);
        });
    }

    /// <summary>Instructions of 0EDE:20AC with the bodies of 21AF:022B (8 calls) and 21AF:00CA (108 calls) (#429).</summary>
    // [ORIGINAL] 0EDE:20AC instruction count on VGA: 18 022 with the object routines, the same for every data segment (the loops
    // run a fixed number of times, the object routines take the card mode's branch; BattleCostTests.Objects_cost…)
    public const long ObjectsCost = 18_022;

    /// <summary>Instructions of the body of 21FD:026C (the base palette of 0EDE:1CBB, 300h bytes) (#429).</summary>
    // [ORIGINAL] 21FD:026C instruction count: 5 392, the same for every palette (BattleCostTests.Palette_costs…)
    public const long BasePaletteCost = 5_392;

    /// <summary>Instructions of the body of 21FD:02C9 (one colour of the palette buffer) (#429).</summary>
    // [ORIGINAL] 21FD:02C9 instruction count: 45 (BattleCostTests.Palette_costs…)
    public const long ColourCost = 45;

    /// <summary>
    /// 0EDE:0388 – per player: pose 1D67(0), start cell 0489, RobotDirection = 0, panel 051C (one page flip), mode 0Fh,
    /// ShotState = 0, Robot37A6 = 0, HitFlash = 0, Robot3C98 (dword) = 0, FireDelay (dword) = 0, Robot3D22[0..3] = 0 (loop
    /// on DS:45D0, left at 4), Robot4BDA = 0. Then per computer (DS:0840 = 1) its orders 150F:000B(p) and target 150F:18A0.
    /// </summary>
    // [ORIGINAL] 0EDE:0388
    // [ORIGINAL] 0EDE:0388 instruction count: 4 + 3 to the first player; per player 11 with the calls of 1D67(0), 0489 and
    // 051C, 93 after 051C, 3 to the next player (2 after the last); 2, per seat 2 + 5, a computer 4 + 150F:000B (18) + 2 with
    // the call of 150F:18A0 (its body counted by CombatAi.ChooseTarget), 1 for the next seat; 2 + 2 for the return. 1D67: 10 with 22CF (26 when HitFlash[p] ≠ 0, else 27); 0489: 67
    public static IEnumerable<FieldWait> Start(Dgroup d, OriginalRandom random, ICombatOutput o)
    {
        var c = o.Cost;
        c?.Charge(4 + 3);
        foreach (var w in ForPlayers(d, () => StartPlayer(d, o))) yield return w;
        c?.Charge(2 + 2 + 2);
        ForPlayers(d, () =>
        {
            c?.Charge(2 + 5 + 1);
            if (d.U8(Byte4(L.IsComputer, P(d))) != 1) return;
            c?.Charge(4 + 18 + 2);
            CombatAi.ResetOrders(d, P(d));
            CombatAi.ChooseTarget(d, random, c);
        });
    }

    private static IEnumerable<FieldWait> StartPlayer(Dgroup d, ICombatOutput o)
    {
        o.Cost?.Charge(11 + 10 + (d.U8(Byte4(L.HitFlash, P(d))) != 0 ? 26 : 27) + 67);
        CombatHelpers.SetTurn(d, 0);
        CombatHelpers.PlaceAtStart(d);
        d.Set(Word4(L.RobotDirection, P(d)), (short)0);
        foreach (var w in Panel(d, o)) yield return w;
        o.Cost?.Charge(93 + (P(d) < 3 ? 3 : 2));
        d.Set(Byte4(L.RobotPhaseMode, P(d)), (byte)0x0F);
        d.Set(Word4(L.ShotState, P(d)), (short)0);
        d.Set(Byte4(L.Robot37A6, P(d)), (byte)0);
        d.Set(Byte4(L.HitFlash, P(d)), (byte)0);
        int at = Dword4(L.Robot3C98, P(d));
        d.Set(at, (short)0);
        d.Set(At(at, 2), (short)0);
        at = Dword4(L.FireDelay, P(d));
        d.Set(at, (short)0);
        d.Set(At(at, 2), (short)0);
        for (d.Set(L.LoopWare, (short)0); d.S16(L.LoopWare) <= 3; d.Set(L.LoopWare, Add(d.S16(L.LoopWare), 1)))
            d.Set(Ware(L.Robot3D22, d), (short)0);
        d.SetRobotLoot(P(d), 0);
    }

    /// <summary>Address <c>table + 8·p + 2·DS:45D0</c> (16-bit sums, as 0388 and 1C2D compute it).</summary>
    private static int Ware(int table, Dgroup d) =>
        At(table, Int16Math.S(Int16Math.S(P(d) << 3) + Int16Math.S(d.S16(L.LoopWare) << 1)));

    /// <summary>
    /// 0EDE:051C – the panel of DS:37AA: an empty list, the panel with its part bars (1DB2), the damage marks 1DFF(0..5), the
    /// battle level 150F:1B56, then 21FD:060D (list on both pages, one page flip).
    /// </summary>
    // [ORIGINAL] 0EDE:051C
    // [ORIGINAL] 0EDE:051C instruction count: 47 with the calls (six of 1DFF); 1DB2 29 with 0535:095C (26) and three calls of
    // 1DCF (21 with 1C68:0E87: 29 with 1C68:0B02 (38), 17 more for level 0, 4); 1DFF 67, 10 more for a part of at least 10;
    // 150F:1B56 16 (Robot376C[p] at most 5) or 74; 21FD:060D 5 before its flip and 3 after it; 3 for the return
    public static IEnumerable<FieldWait> Panel(Dgroup d, ICombatOutput o)
    {
        if (o.Cost is { } c)
        {
            long n = 47 + 29 + 26 + 5;
            for (short pair = 0; pair <= 2; pair++)
                n += 21 + 29 + RobotHelpers.PartPairAverageCost + (RobotHelpers.PartPairAverage(d, pair) == 0 ? 17 : 0) + 4;
            for (int part = 0; part <= 5; part++)
                n += 67 + (d.U8(At(L.RobotParts + part, Int16Math.S(P(d) * 6))) >= 10 ? 10 : 0);
            n += d.U16(Dword4(L.Robot376C, P(d))) <= 5 ? 16 : 74;
            c.Charge(n);
        }
        Emit(o, FieldEventKind.ClearList);
        var commands = new List<CombatCommand>();
        CombatHelpers.DrawPanel(d, commands);
        for (short si = 0; si <= 5; si++) CombatHelpers.DrawPartMark(d, si, commands);
        Emit(o, commands);
        RobotHelpers.UpdateBattleLevel(d);
        foreach (var w in BothPages(d, o)) yield return w;
        o.Cost?.Charge(3 + 3);
    }

    /// <summary>0EDE:1CBB – base palette 21FD:026C(DS:0E4C), then the weather colours 0535:0B8D.</summary>
    // [ORIGINAL] 0EDE:1CBB
    // [ORIGINAL] 0EDE:1CBB instruction count: 11 with the calls of 21FD:026C and 0535:0B8D; the bodies of 21FD:02C9 in 0B8D
    // (four calls in weather 3, six in weather 5) 45 each
    public static void Palette(Dgroup d, ICombatOutput o)
    {
        byte weather = d.U8(L.Weather);
        o.Cost?.Charge(11 + BasePaletteCost + (weather == 3 ? 4 : weather == 5 ? 6 : 0) * ColourCost);
        Emit(o, FieldEventKind.BasePalette, Lineup.LineupLayout.Palette);
        Lineup.Lineup.WeatherColours(d, o);
    }

    // ---------------------------------------------------------------- the pass: 0362, 1D7E, 00F1, 23BA, 1E7E:0BCA

    /// <summary>
    /// 0EDE:0362 – nothing while BattleFlags = 0; bit 0 → the computers' battle preparation 150F:012E (R10, clears the bit),
    /// bit 1 → the flash 1D7E (its frame).
    /// </summary>
    // [ORIGINAL] 0EDE:0362
    // [ORIGINAL] 0EDE:0362 instruction count: 4 to the flag test, 1 + 2 to the return when no flag is set; else 2 for bit 0
    // (+ 1 for the call of 150F:012E), 2 for bit 1 (+ 1 for the call of 1D7E), 2 for the return
    public static IEnumerable<FieldWait> Flags(Dgroup d, ICombatOutput o)
    {
        var c = o.Cost;
        c?.Charge(4);
        if (d.U8(L.BattleFlags) == 0)
        {
            c?.Charge(1 + 2);
            yield break;
        }
        c?.Charge(2);
        if ((d.U8(L.BattleFlags) & 1) != 0)
        {
            c?.Charge(1);
            RobotBattlePreparation.Prepare(d, c);
        }
        c?.Charge(2);
        if ((d.U8(L.BattleFlags) & 2) != 0)
        {
            c?.Charge(1);
            foreach (var w in Flash(d, o)) yield return w;
        }
        c?.Charge(2);
    }

    /// <summary>
    /// 0EDE:1D7E – one palette step 21FD:03EB(777h, FlashCounter / 3) (signed; one retrace on VGA, DS:090E = 1), then
    /// FlashCounter − 1; below 0 (signed byte) bit 1 of BattleFlags is cleared and FlashCounter = 15h.
    /// </summary>
    // [ORIGINAL] 0EDE:1D7E
    // [ORIGINAL] 21FD:03EB – 2295:00C5 (one retrace) only when DS:090E = 1; the palette work is the output layers'
    // [ORIGINAL] 0EDE:1D7E instruction count: 11 with the call of 21FD:03EB; after it 2 + 5, 4 when the counter turns negative,
    // 2 for the return
    public static IEnumerable<FieldWait> Flash(Dgroup d, ICombatOutput o)
    {
        o.Cost?.Charge(11);
        Emit(o, CombatEventKind.PaletteStep, FlashColour, Int16Math.Div(d.S8(FlashCounter), 3));
        if (d.S16(Planting.CardMode) == 1) yield return FieldWait.Retrace;
        sbyte counter = unchecked((sbyte)(d.S8(FlashCounter) - 1));
        d.Set(FlashCounter, counter);
        o.Cost?.Charge(2 + 5 + 2 + (counter < 0 ? 4 : 0));
        if (counter >= 0) yield break;
        d.Set(L.BattleFlags, (byte)(d.U8(L.BattleFlags) & 0xFD));
        d.Set(FlashCounter, FlashStart);
    }

    /// <summary>
    /// 0EDE:00F1 – per player (DS:37AA), mode 0Fh → 0224, 10h → 016D; ShotState 1 → 0BEF, 2 → 0FA1; LaserCooldown ≠ 0 → 1D26;
    /// then 189C. The command lists go out after each routine.
    /// </summary>
    // [ORIGINAL] 0EDE:00F1
    // [ORIGINAL] 0EDE:00F1 instruction count: 4 to the loop, 2 per loop test, 2 for the return; per player 7 for the mode, 0Fh 1
    // with the call of 0224 and 1, else 2 and for 10h 1 with the call of 016D and 1, else 1; 7 for the shot state, 1 with the
    // call of 0BEF and 1, else 2 and for 2 1 with the call of 0FA1 and 1, else 1; 6 for the cooldown (+ 1 with the call of
    // 1D26), 1 with the call of 189C, 1 for the next player
    public static void MovesAndHits(Dgroup d, OriginalRandom random, ICombatOutput o)
    {
        var c = o.Cost;
        var commands = new List<CombatCommand>();
        var hits = new List<HitCommand>();
        c?.Charge(4 + 2 + 2);
        ForPlayers(d, () =>
        {
            c?.Charge(2 + 7 + 7 + 6 + 1 + 1);
            switch (d.U8(Byte4(L.RobotPhaseMode, P(d))))
            {
                case 0x0F:
                    c?.Charge(1 + 1);
                    CombatMoves.WaitMove(d, commands, c);
                    break;
                case 0x10:
                    c?.Charge(2 + 1 + 1);
                    CombatMoves.FieldMove(d, random, commands, c);
                    break;
                default:
                    c?.Charge(2 + 1);
                    break;
            }
            Emit(o, commands);
            switch (d.S16(Word4(L.ShotState, P(d))))
            {
                case 1:
                    c?.Charge(1 + 1);
                    CombatHits.Fly(d, random, hits, c);
                    break;
                case 2:
                    c?.Charge(2 + 1 + 1);
                    CombatHits.FadeExplosion(d, c);
                    break;
                default:
                    c?.Charge(2 + 1);
                    break;
            }
            Emit(o, hits);
            if (d.S16(Word4(L.LaserCooldown, P(d))) != 0)
            {
                c?.Charge(1);
                CombatHits.CountDownCooldown(d, c);
            }
            CombatHits.Mines(d, random, hits, c);
            Emit(o, hits);
        });
    }

    /// <summary>
    /// 0EDE:23BA – move sound on channel 1: with BattleMoved = 0 and MovedBefore = 1 21A7:0054(1, 0) (off); with BattleMoved ≠ 0
    /// and MovedBefore = 0 21A7:0054(1, 47h); then MovedBefore = BattleMoved (the tail at 23F1, past the segment size of the
    /// listing).
    /// </summary>
    // [ORIGINAL] 0EDE:23BA
    // [ORIGINAL] 0EDE:23BA instruction count: 4 to the test of BattleMoved, 2 for the test of MovedBefore, 5 with the call of
    // 21A7:0054 and 2 after it, 1 for the jump of the first branch, 4 for the tail 23F1 with the return
    public static void MoveSound(Dgroup d, ICombatOutput o)
    {
        var c = o.Cost;
        c?.Charge(4 + 2 + 4);
        if (d.U8(L.BattleMoved) == 0)
        {
            c?.Charge(1);
            if (d.U8(MovedBefore) == 1) Sound(d, o, 0);
        }
        else if (d.U8(MovedBefore) == 0)
            Sound(d, o, BattleLayout.MoveSound);
        d.Set(MovedBefore, d.U8(L.BattleMoved));
    }

    /// <summary>The sound call 21A7:0054(1, <paramref name="b"/>) of 23BA with its instructions (5 before, 2 after).</summary>
    private static void Sound(Dgroup d, ICombatOutput o, short b)
    {
        o.Cost?.Charge(5);
        o.Cost?.ChargeSound(Traders.Core.Sound.SoundCost.Effect(d));
        Emit(o, FieldEventKind.Sound, 1, b);
        o.Cost?.Charge(2);
    }

    /// <summary>
    /// 1E7E:0BCA – one step of the field animation while FieldAnimFrames ≠ 0, every 0Ah frames (FieldAnimDelay − 1, nothing
    /// while not 0): with step y = 0 the pieces 0C87(x, y, 0), (x, y + 1, 4), (x, y + 2, 1) and x + step x; otherwise (x, y, 2),
    /// (x + 1, y, 5), (x + 2, y, 3) and y + step y (signed bytes); then FieldAnimFrames − 1 and FieldAnimDelay = 0Ah.
    /// </summary>
    // [ORIGINAL] 1E7E:0BCA
    // [ORIGINAL] 1E7E:0BCA instruction count: 4 to the frame test, 1 + 2 to the return without frames; 5 for the delay, 1 + 2 to
    // the return while it is not 0; 2 for the step test; with step y = 0 the calls of 0C87 with 5, 7 and 8 before and 1 after
    // each, 4 for x; otherwise 5, 7 and 8 before and 1 after each, 3 for y; 2 for the counters and 2 for the return
    public static void FieldAnimation(Dgroup d, ICombatOutput o)
    {
        var c = o.Cost;
        c?.Charge(4);
        if (d.S16(L.FieldAnimFrames) == 0)
        {
            c?.Charge(1 + 2);
            return;
        }
        short delay = Int16Math.S(d.S16(L.FieldAnimDelay) - 1);
        d.Set(L.FieldAnimDelay, delay);
        c?.Charge(5);
        if (delay != 0)
        {
            c?.Charge(1 + 2);
            return;
        }
        var cells = new List<FieldCommand>();
        c?.Charge(2 + 5 + 1 + 7 + 1 + 8 + 1 + 2 + 2);
        if (d.U8(L.FieldAnimStepY) == 0)
        {
            AnimationPiece(d, d.S16(L.FieldAnimX), d.S16(L.FieldAnimY), 0, cells, c);
            AnimationPiece(d, d.S16(L.FieldAnimX), Add(d.S16(L.FieldAnimY), 1), 4, cells, c);
            AnimationPiece(d, d.S16(L.FieldAnimX), Add(d.S16(L.FieldAnimY), 2), 1, cells, c);
            d.Set(L.FieldAnimX, Add(d.S16(L.FieldAnimX), d.S8(L.FieldAnimStepX)));
            c?.Charge(4);
        }
        else
        {
            AnimationPiece(d, d.S16(L.FieldAnimX), d.S16(L.FieldAnimY), 2, cells, c);
            AnimationPiece(d, Add(d.S16(L.FieldAnimX), 1), d.S16(L.FieldAnimY), 5, cells, c);
            AnimationPiece(d, Add(d.S16(L.FieldAnimX), 2), d.S16(L.FieldAnimY), 3, cells, c);
            d.Set(L.FieldAnimY, Add(d.S16(L.FieldAnimY), d.S8(L.FieldAnimStepY)));
            c?.Charge(3);
        }
        d.Set(L.FieldAnimFrames, Int16Math.S(d.S16(L.FieldAnimFrames) - 1));
        d.Set(L.FieldAnimDelay, AnimDelay);
        if (cells.Count > 0) o.Emit(new CombatEvent(CombatEventKind.Cells, [], Cells: cells));
    }

    /// <summary>
    /// 1E7E:0C87(x, y, piece) – one piece of the field animation on cell (x, y): v = grid[26x + y] / 8; nothing for v = 2, 3, 4
    /// or 7..0Ch; piece 4 → cell 1E7E:0DB3(50h, 10h, x, y, 0), piece 5 → (68h, 10h, x, y, 0); otherwise the row k = 3 (v = 0),
    /// 0 (v = 6) or AnimRow[12·piece + v], and the cell (AnimSourceX[4k + piece], AnimSourceY[4k + piece], x, y,
    /// AnimValue[4k + piece]·8).
    /// </summary>
    // [ORIGINAL] 1E7E:0C87
    // [ORIGINAL] 1E7E:0C87 instruction count: 19 to the test v = 4, 2 for v = 3, 2 for v below 7, 2 for v up to 0Ch, 2 for v = 2
    // (each exit 1 + 5); 2 for piece 4 and 2 for piece 5 (each 9 + 0DB3 + 1 + 1 + 5); 4 for v = 0 (+ 2), 2 for v = 6 (+ 2), else
    // 1 + 20 for the row; 31 + 0DB3 + 1 + 5
    public static void AnimationPiece(Dgroup d, short x, short y, short piece, IList<FieldCommand> cells, LogicCost? c = null)
    {
        int grid = At(BattleFieldLayout.Grid + y, Int16Math.S(x * BattleFieldLayout.Stride));
        byte v = (byte)(d.U8(grid) / 8);
        c?.Charge(19);
        if (v == 4)
        {
            c?.Charge(1 + 5);
            return;
        }
        c?.Charge(2);
        if (v == 3)
        {
            c?.Charge(1 + 5);
            return;
        }
        c?.Charge(2);
        if (v >= 7)
        {
            c?.Charge(2);
            if (v <= 0x0C)
            {
                c?.Charge(1 + 5);
                return;
            }
        }
        c?.Charge(2);
        if (v == 2)
        {
            c?.Charge(1 + 5);
            return;
        }
        ushort ux = Int16Math.U(x), uy = Int16Math.U(y);
        c?.Charge(2);
        if (piece == 4)
        {
            c?.Charge(9 + FieldCells.CellCost(uy) + 1 + 1 + 5);
            FieldCells.Cell(d, 0x50, 0x10, ux, uy, 0, cells);
            return;
        }
        c?.Charge(2);
        if (piece == 5)
        {
            c?.Charge(9 + FieldCells.CellCost(uy) + 1 + 1 + 5);
            FieldCells.Cell(d, 0x68, 0x10, ux, uy, 0, cells);
            return;
        }
        c?.Charge(4 + (v == 0 ? 2 : 2 + (v == 6 ? 2 : 1 + 20)) + 31 + FieldCells.CellCost(uy) + 1 + 5);
        byte k = v switch
        {
            0 => 3,
            6 => 0,
            _ => d.U8(At(AnimRow, Int16Math.S(Int16Math.S(piece * AnimRowStride) + (byte)(d.U8(grid) / 8)))),
        };
        int row = Int16Math.S((k << 2) + piece);
        byte value = unchecked((byte)(d.U8(At(AnimValue, row)) << 3));
        FieldCells.Cell(d, d.U8(At(AnimSourceX, row)), d.U8(At(AnimSourceY, row)), ux, uy, value, cells);
    }

    // ---------------------------------------------------------------- end: 1C2D, 0535:06CE

    /// <summary>
    /// 0EDE:1C2D – the loot of DS:37AA: for DS:45D0 = 0..3 (left at 4) Stock[p][w] + Robot3D22[p][w], at most 3E7h (signed);
    /// then Cash[p] (dword) + the money loot, 32 bit (<see cref="Dgroup.RobotLoot"/>; the original: Robot4BDA[p] sign-extended).
    /// </summary>
    // [ORIGINAL] 0EDE:1C2D
    // [ORIGINAL] 0EDE:1C2D instruction count: 4 to the loop, 2 per loop test, per ware 25 (+ 10 above 3E7h) and 1, 17 for the cash
    // and the return
    public static void Payout(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(4 + 2 + 17);
        for (d.Set(L.LoopWare, (short)0); d.S16(L.LoopWare) <= 3; d.Set(L.LoopWare, Add(d.S16(L.LoopWare), 1)))
        {
            k?.Charge(2 + 25 + 1);
            short loot = d.S16(Ware(L.Robot3D22, d));
            int stock = Ware(L.Stock, d);
            d.Set(stock, Int16Math.S(d.S16(stock) + loot));
            if (d.S16(stock) > StockLimit)
            {
                k?.Charge(10);
                d.Set(Ware(L.Stock, d), StockLimit);
            }
        }
        int money = d.RobotLoot(P(d));
        int cash = Dword4(L.Cash, P(d));
        d.Set(cash, (uint)(d.U32(cash) + money));
    }

    /// <summary>
    /// 0535:06CE – the pieces on the field after the battle: for every cell (x inner, y outer, 0..19h) v = grid[26x + y] / 8,
    /// DS:37AA = quadrant 0EDE:09C3(x, y); v = 4 → Robot3016[q] + 1, v = 3 → Robot33DC[q] + 1, v = 7..0Ch → Robot40EC[q]
    /// + v − 6 (words).
    /// </summary>
    // [ORIGINAL] 0535:06CE
    // [ORIGINAL] 0535:06CE instruction count: 5 to the loops, 3 for the return; per row 2 + 1 for its test, 2, 2 after its cells and
    // 1; per cell 2 + 1 for its test, 21 with the call of 0EDE:09C3, 5 after it, 6 for v = 4, else 2 and 6 for v = 3, else 2 for
    // v below 7, 2 for v above 0Ch, 13 to add; 1 for the next cell; 2 after the rows
    public static void CountPieces(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(5 + 2 + 3);
        for (byte y = 0; y <= 0x19; y++)
        {
            k?.Charge(2 + 1 + 2 + 2 + 1);
            for (byte x = 0; x <= 0x19; x++)
            {
                byte v = (byte)(d.U8(At(BattleFieldLayout.Grid, x * BattleFieldLayout.Stride + y)) / 8);
                k?.Charge(2 + 1 + 21 + CombatHelpers.QuadrantCost(x, y) + 5 + 1
                    + (v == 4 ? 6 : 2 + (v == 3 ? 6 : 2 + (v < 7 ? 0 : 2 + (v > 0x0C ? 0 : 13)))));
                d.Set(L.ActivePlayer, CombatHelpers.Quadrant(x, y));
                if (v == 4) Increment(d, L.Robot3016, 1);
                else if (v == 3) Increment(d, L.Robot33DC, 1);
                else if (v >= 7 && v <= 0x0C) Increment(d, L.Robot40EC, v - 6);
            }
        }
    }

    private static void Increment(Dgroup d, int table, int by)
    {
        int at = Word4(table, P(d));
        d.Set(at, Int16Math.S(d.S16(at) + by));
    }
}
