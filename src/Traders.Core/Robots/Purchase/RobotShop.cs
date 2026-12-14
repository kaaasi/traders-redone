using Traders.Core.Ai;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Robots.Shared;
using Traders.Core.Sound;
using Traders.Core.State;
using K = Traders.Core.Ai.RobotPurchaseLayout;
using L = Traders.Core.State.DgroupLayout;
using S = Traders.Core.Robots.Purchase.RobotShopLayout;

namespace Traders.Core.Robots.Purchase;

/// <summary>
/// The robot purchase 1C68:00A5 frame by frame (docs/routines/1C68_000B_roboterphase.md, lane kauf part 2): set-up, the shop
/// loop 1C68:00FC with the humans' controls (0E9E:000E) and the purchase AI of lane kauf-ki (16D6:000E once, 16D6:06F6 every
/// pass), and the take-over of the shopping copy 03C8. Works on the data segment like the original; every call into the output
/// layers and every pure drawing routine of 1C68 is reported as a <see cref="PurchaseEvent"/> in the original order. The
/// coroutine halts at every frame of the original: one <see cref="FieldWait.Retrace"/> per retrace wait (the flips of
/// 21FD:051F/0665, the fades 21FD:037D/0329), one <see cref="FieldWait.Poll"/> per busy poll of the pause 21FD:0245; the events
/// reported before a wait belong to its frame. Random numbers are drawn only by the AI.
/// </summary>
public sealed class RobotShop
{
    private readonly Dgroup _d;
    private readonly OriginalRandom _random;
    private readonly IControlDevices _devices;
    private readonly List<PurchaseEvent> _events = [];

    public RobotShop(Dgroup state, OriginalRandom random, IControlDevices devices)
    {
        _d = state;
        _random = random;
        _devices = devices;
    }

    /// <summary>Computing time of the shop logic (#429), or null.</summary>
    public LogicCost? Cost { get; init; }

    private void Charge(long instructions) => Cost?.Charge(instructions);

    /// <summary>The sound effect 21A7:0054 (its body; the caller's pushes and call are in the caller's count).</summary>
    private void Sound(short channel, short sound)
    {
        Cost?.ChargeSound(SoundCost.Effect(_d));
        Emit(PurchaseCall.Sound, channel, sound);
    }

    /// <summary>Receiver of every output call at the moment it is reported (the scene plays it with the data segment of that moment).</summary>
    public Action<PurchaseEvent>? Output { get; init; }

    /// <summary>Output calls reported so far (cleared by <see cref="DrainEvents"/>).</summary>
    public IReadOnlyList<PurchaseEvent> Events => _events;

    /// <summary>Passes of the shop loop 1C68:00FC so far (one page flip each).</summary>
    public int Passes { get; private set; }

    public List<PurchaseEvent> DrainEvents()
    {
        var list = new List<PurchaseEvent>(_events);
        _events.Clear();
        return list;
    }

    private const short Ds = PurchaseEvent.DataSegment;

    private void Emit(PurchaseCall call, params short[] args)
    {
        var e = new PurchaseEvent(call, args);
        _events.Add(e);
        Output?.Invoke(e);
    }

    private sbyte P => _d.S8(L.ActivePlayer);

    private void SetP(int p) => _d.Set(L.ActivePlayer, unchecked((sbyte)p));

    // Effective addresses wrap at 64 KB like the original's 16-bit index arithmetic.
    private static int At(int offset) => Int16Math.U(offset);

    private int Obj(int p) => Int16Math.S(p * L.ObjectStride);

    private short PanelX(int p) => _d.S16(At(S.PanelX + Int16Math.S(p << 1)));

    private short PanelY(int p) => _d.S16(At(S.PanelY + Int16Math.S(p << 1)));

    private bool IsHuman(int p) => _d.U8(At(L.IsComputer + p)) == 0;

    // Retraces per stage of the fades 21FD:037D (0185(4)) and 21FD:0329 (0185(3)), as in Planting.
    private const int FadeOutRetraces = 4, FadeInRetraces = 3;

    /// <summary>
    /// 1C68:00A5 followed by 1C68:006B: picture, pointer objects (177F), start state (01A8), fade-out to 553h, the shop
    /// (0B75), the purchase plan of the computers (16D6:000E), objects shown (17FE), palette, fade-in, the shop loop (00FC),
    /// all objects hidden (21AF:0472) and the take-over (03C8); then whether anybody fights (006B, AL in <paramref name="fights"/>).
    /// </summary>
    // [ORIGINAL] 1C68:00A5
    public IEnumerable<FieldWait> Run(Action<bool>? fights = null)
    {
        Emit(PurchaseCall.LoadPicture, _d.S16(S.Picture));
        SetUpObjects();
        RobotPurchaseRules.Setup(_d); // 01A8
        Emit(PurchaseCall.FadeOut, 0x553);
        foreach (var w in Planting.Fade(_d, FadeOutRetraces)) yield return w;
        DrawShop();
        RobotPurchase.Plan(_d, _random); // 16D6:000E
        Charge(SetUpCost());
        ShowObjects();
        Emit(PurchaseCall.BasePalette, S.Palette, Ds);
        Emit(PurchaseCall.FadeIn);
        foreach (var w in Planting.Fade(_d, FadeInRetraces)) yield return w;
        Emit(PurchaseCall.ClearList);
        // [ORIGINAL] 1C68:00A5 instruction count between the fade-in and the shop loop: the calls of 0A96:001B and 00FC
        Charge(2);
        foreach (var w in Loop()) yield return w;
        // [ORIGINAL] 1C68:00A5 instruction count after the shop loop: 1 with the call of 21AF:0472 (138), 1 with the call of
        // 03C8, 2 for the return; then 1C68:000B's call of 006B (1C68:0027)
        Charge(1 + ObjectsHideCost + 1 + RobotPurchaseRules.CommitCost + 2 + 1);
        HideObjects();
        RobotPurchaseRules.Commit(_d); // 03C8
        fights?.Invoke(RobotReadiness.AnyoneFights(_d, Cost)); // 006B, same frame
    }

    /// <summary>Instructions of 21AF:0472 (045E for the objects 0…7) from its entry to its return.</summary>
    // [ORIGINAL] 21AF:0472 instruction count: 5 to the loop, per object 2 + 3 with the near call of 045E (9) + 2, 2 + 3
    public const long ObjectsHideCost = 5 + 8 * (2 + 3 + 9 + 2) + 2 + 3;

    /// <summary>
    /// Instructions of the set-up between the fade-out and the fade-in that are not counted routine by routine (#429): the
    /// purchase plan 16D6:000E of the computers, the own instructions of 1C68:0B75 and of 00A5 around them, 17FE, the palette.
    /// </summary>
    // [APPROX] Measured in the RefEmu (default game, robot week 0): 32 943 instructions with four computers, 26 652 with three;
    // per computer 6 291 (mostly 16D6:000E, 26 358 for four), the rest 7 779. The plan's work depends on the computers' robots
    // and draws; the frame of the set-up (7 in both measurements) is what counts here (finding 0D73_00D3_rechenzeit.md).
    private long SetUpCost()
    {
        int computers = 0;
        for (int p = 0; p < 4; p++)
            if (!IsHuman(p)) computers++;
        return 7_779 + 6_291L * computers;
    }

    /// <summary>1C68:177F – per player the pointer object: layer word +2 = 0Bh, save buffers and frame 0.</summary>
    // [ORIGINAL] 1C68:177F
    public void SetUpObjects()
    {
        for (SetP(0); P < 4; SetP(P + 1))
        {
            int p = P;
            _d.Set(At(L.ObjectHeight + Obj(p)), (short)0x0B);
            short x = Int16Math.S(p << 5);
            Emit(PurchaseCall.ObjectBuffers, (short)p, x, 0xF5, Int16Math.S(x + 0x80), 0xF5);
            short y = Int16Math.S(p << 4);
            Emit(PurchaseCall.ObjectImage, (short)p, 0, Int16Math.S(y + 0x90), 0x12, y, 0x51);
        }
    }

    /// <summary>
    /// 1C68:0B75 – drawn by the scene; its player loop runs DS:37AA from 0 to 4. The part levels its 0E87 reads through 0B02 for
    /// each player (pairs 0…2) go to the scene with the event (<see cref="PurchaseEvent.Levels"/>), so the scene need not run
    /// the loop on the data segment.
    /// </summary>
    // [ORIGINAL] 1C68:0B75 – core part only (DS:37AA = 0…3 for 0B02, 4 after the loop); the drawing is the scene's
    public void DrawShop()
    {
        var levels = new short[12];
        for (int p = 0; p < 4; p++)
        {
            SetP(p);
            for (short pair = 0; pair <= 2; pair++) levels[p * 3 + pair] = RobotHelpers.PartPairAverage(_d, pair);
        }
        SetP(4);
        var e = new PurchaseEvent(PurchaseCall.DrawShop) { Levels = levels };
        _events.Add(e);
        Output?.Invoke(e);
    }

    /// <summary>1C68:17FE – 21AF:0412(p, 0) for every player (core part: frame +18h = 0, active +0 = 1).</summary>
    // [ORIGINAL] 1C68:17FE
    public void ShowObjects()
    {
        for (SetP(0); P < 4; SetP(P + 1))
        {
            int p = P;
            Emit(PurchaseCall.ShowObject, (short)p, 0);
            _d.Set(At(Planting.ObjectFrame + Obj(p)), (short)0);
            _d.Set(At(Planting.Objects + Obj(p)), (byte)1);
        }
    }

    /// <summary>21AF:0472 – 21AF:045E for the objects 0…7, core part: their visible bytes (+0) cleared.</summary>
    // [ORIGINAL] 21AF:0472 – core part only (object records +0)
    public void HideObjects()
    {
        Emit(PurchaseCall.HideObjects);
        for (int i = 0; i < 8; i++) _d.Set(At(Planting.Objects + Obj(i)), (byte)0);
    }

    /// <summary>
    /// 1C68:00FC – the shop loop: every pass flips, restores the objects, runs and empties the list; when all four players have
    /// left (DS:547A = 4) it ends with 21FD:0665. Otherwise the pause check, the computers' controls (16D6:06F6), all controls
    /// (0E9E:000E), per player by mode walking (04A9, 0641) or at a counter (0681), the walking sound (1824), the shop animations
    /// (14B9), the panel of player DS:0E72 (0B51), list and objects; DS:0E72 counts 0…3.
    /// </summary>
    // [ORIGINAL] 1C68:00FC
    public IEnumerable<FieldWait> Loop()
    {
        // [ORIGINAL] 1C68:00FC instruction count (calls included, the callees' bodies charged by them): 2 + 1 for the flip,
        // 7 after it (5 when done + 2 + 1 + 1 for 21FD:0665), 1 + 6 for the pause 21FD:0245 (not paused), 1 + 1 for the
        // controls, 4 for the player loop and per player 10 + 3 (walking), 4 (counter) or 3 (other), 4 calls, 3 for the
        // objects, 5 (+ 1 at the wrap) and 1 for the jump back; 2 after the last flip
        Charge(2);
        while (true)
        {
            Charge(1);
            Emit(PurchaseCall.Flip);
            Passes++;
            foreach (var w in Planting.Flip(_d)) yield return w;
            Emit(PurchaseCall.RestoreObjects);
            Emit(PurchaseCall.RunList);
            Emit(PurchaseCall.ClearList);
            if (_d.S16(L.RobotPlayersDone) == 4)
            {
                Charge(5 + 2 + 1 + 1);
                break;
            }
            Charge(7 + 1 + 6 + 1 + 1 + 4);
            Emit(PurchaseCall.Pause);
            foreach (var w in Planting.Pause(_d)) yield return w;
            RobotPurchase.Control(_d, Cost); // 16D6:06F6
            ControlReader.ReadAll(_d, _devices, Cost); // 0E9E:000E
            for (SetP(0); P < 4; SetP(P + 1))
            {
                switch (_d.U8(At(L.RobotPhaseMode + P)))
                {
                    case 0x0B:
                        Charge(10 + 3);
                        Walk();
                        RobotPurchaseRules.MovePointer(_d, Cost); // 0641
                        break;
                    case 0x0C:
                        Charge(10 + 4);
                        AtCounter();
                        break;
                    default:
                        Charge(10 + 3);
                        break;
                }
            }
            Charge(4 + 3 + 5 + 1);
            WalkSound();
            Animate();
            DrawPanel();
            Emit(PurchaseCall.RunList);
            Emit(PurchaseCall.DrawObjects);
            short next = Int16Math.S(_d.S16(L.RobotDrawPlayer) + 1);
            if (next > 3) Charge(1);
            _d.Set(L.RobotDrawPlayer, next > 3 ? (short)0 : next);
        }
        Emit(PurchaseCall.LastFrame);
        foreach (var w in Planting.Flip(_d)) yield return w;
        Charge(2);
    }

    /// <summary>
    /// 1C68:04A9 – walking player DS:37AA: right sets the step to +2, else left to −2 (no direction keeps it); up enters the
    /// counter (0515), and a human then gets the move delay 1000.
    /// </summary>
    // [ORIGINAL] 1C68:04A9
    public void Walk()
    {
        // [ORIGINAL] 1C68:04A9 instruction count: 7 + 5 (+ 4 for left without right) + 5, then 2 (no up) or 6 + 0515
        // (+ 7 for a human) + 2
        int p = P;
        Charge(7 + 5 + 5 + 2);
        if (_d.U8(At(ControlReader.FlagRight + p)) != 0) _d.Set(At(L.RobotStep + p), (sbyte)2);
        else if (_d.U8(At(ControlReader.FlagLeft + p)) != 0)
        {
            Charge(4);
            _d.Set(At(L.RobotStep + p), (sbyte)-2);
        }
        if (_d.U8(At(ControlReader.FlagUp + p)) == 0) return;
        Charge(6);
        EnterCounter();
        p = P;
        if (IsHuman(p))
        {
            Charge(7);
            _d.Set(At(L.MoveDelay + Int16Math.S(p << 2)), 1000);
        }
    }

    /// <summary>
    /// 1C68:0515 – the pointer stops (step 0), sound (0, 32h); the first counter 0…4 whose edges DS:08B2/08B4 (signed) hold the
    /// pointer's x: mode 0Ch, shop DS:0E85[c], item DS:0E8A[c] and its price (1C68:0A28, sign-extended); shop 1 draws the type
    /// frame, the type and the part bars, shop 0 (the exit) counts the player as done.
    /// </summary>
    // [ORIGINAL] 1C68:0515
    public void EnterCounter()
    {
        // [ORIGINAL] 1C68:0515 instruction count: 23 with the sound call, 3 per loop test (2 for the last), per counter 7
        // (left edge fails) or 12 (right edge fails), the matching one 10 + 41 + 0A28 + 40 (shop 1), 6 (shop 0) or 5 (other)
        // + 1; 4 at the end
        int p = P;
        short x = _d.S16(At(L.ObjectX + Obj(p)));
        _d.Set(At(L.RobotStep + p), (sbyte)0);
        Charge(23 + 3 + 4);
        Sound(0, 0x32);
        bool found = false;
        for (int c = 0; c <= 4; c++)
        {
            if (_d.S16(At(K.ShopLeft + (c << 2))) > x)
            {
                Charge(7 + (c < 4 ? 3 : 2));
                continue;
            }
            if (_d.S16(At(K.ShopRight + (c << 2))) < x)
            {
                Charge(12 + (c < 4 ? 3 : 2));
                continue;
            }
            found = true;
            _d.Set(At(L.RobotPhaseMode + p), (byte)0x0C);
            _d.Set(At(L.RobotShop + p), _d.U8(At(S.CounterShop + c)));
            _d.Set(At(L.RobotItem + p), _d.U8(At(S.CounterItem + c)));
            Charge(10 + 41 + RobotHelpers.ItemPriceCost(_d, _d.S8(At(L.RobotItem + p))) + 1);
            SetPrice(p);
            byte shop = _d.U8(At(L.RobotShop + p));
            Charge(shop == 1 ? 40 : shop == 0 ? 6 : 5);
            if (shop == 1)
            {
                Emit(PurchaseCall.DrawTypeFrame, Int16Math.S(PanelX(p) + 0x61), Int16Math.S(PanelY(p) + 0x2F));
                Emit(PurchaseCall.DrawType, Int16Math.S(PanelX(p) + 0x7B), Int16Math.S(PanelY(p) + 0x2E), 0);
                Emit(PurchaseCall.DrawPartBars, 0);
            }
            else if (shop == 0)
                _d.Set(L.RobotPlayersDone, Int16Math.S(_d.S16(L.RobotPlayersDone) + 1));
            break;
        }
        _ = found;
    }

    /// <summary>DS:3CBC[p] = 1C68:0A28(item), sign-extended to the dword (cwd).</summary>
    private void SetPrice(int p)
    {
        short price = RobotHelpers.ItemPrice(_d, _d.S8(At(L.RobotItem + p)));
        _d.Set(At(L.RobotPrice + Int16Math.S(p << 2)), (int)price);
    }

    /// <summary>
    /// 1C68:0681 – player DS:37AA at a counter: down leaves it (the exit takes the player back from done; item and shop FFh, mode
    /// 0Bh, panel cleared, sound (0, 33h)); left or right steps the item with wrap inside the counter's range DS:0898/089D
    /// (signed), new price, sound (0, 34h) or (0, 35h) and move delay 3; fire or up buys (0812).
    /// </summary>
    // [ORIGINAL] 1C68:0681
    public void AtCounter()
    {
        // [ORIGINAL] 1C68:0681 instruction count: 14 + 3 (end); down 2 (+ 1 at the exit) + 5 + 13 + 3; left 5 + 13 (+ 7 at the
        // wrap) + 7 + 0A28 + 16 + 10; right 5 + 5 + the same; else 5 + 5 + 5 (+ 1 + 0812 for fire, + 5 (+ 1 + 0812 for up))
        int p = P;
        int c = _d.U8(At(L.RobotShop + p));
        Charge(14 + 3);
        if (_d.U8(At(ControlReader.FlagDown + p)) != 0)
        {
            Charge(2 + (c == 0 ? 1 : 0) + 5 + 13 + 3);
            if (c == 0) _d.Set(L.RobotPlayersDone, Int16Math.S(_d.S16(L.RobotPlayersDone) - 1));
            _d.Set(At(L.RobotItem + p), (byte)0xFF);
            Emit(PurchaseCall.ClearPanel);
            p = P;
            _d.Set(At(L.RobotShop + p), (byte)0xFF);
            _d.Set(At(L.RobotPhaseMode + p), (byte)0x0B);
            Sound(0, 0x33);
        }
        else if (_d.U8(At(ControlReader.FlagLeft + p)) != 0)
        {
            sbyte item = unchecked((sbyte)(_d.S8(At(L.RobotItem + p)) - 1));
            _d.Set(At(L.RobotItem + p), item);
            Charge(5 + 13 + 7 + 16 + 10);
            if (item < _d.S8(At(K.ShopFirstItem + c)))
            {
                Charge(7);
                _d.Set(At(L.RobotItem + p), _d.U8(At(K.ShopLastItem + c)));
            }
            Charge(RobotHelpers.ItemPriceCost(_d, _d.S8(At(L.RobotItem + p))));
            SetPrice(p);
            Sound(0, 0x34);
            _d.Set(At(L.MoveDelay + Int16Math.S(p << 2)), 3);
        }
        else if (_d.U8(At(ControlReader.FlagRight + p)) != 0)
        {
            sbyte item = unchecked((sbyte)(_d.S8(At(L.RobotItem + p)) + 1));
            _d.Set(At(L.RobotItem + p), item);
            Charge(5 + 5 + 13 + 7 + 16 + 10);
            if (item > _d.S8(At(K.ShopLastItem + c)))
            {
                Charge(7);
                _d.Set(At(L.RobotItem + p), _d.U8(At(K.ShopFirstItem + c)));
            }
            Charge(RobotHelpers.ItemPriceCost(_d, _d.S8(At(L.RobotItem + p))));
            SetPrice(p);
            Sound(0, 0x35);
            _d.Set(At(L.MoveDelay + Int16Math.S(p << 2)), 3);
        }
        else if (_d.U8(At(ControlReader.FlagFire + p)) != 0)
        {
            Charge(5 + 5 + 5 + 1);
            Buy();
        }
        else if (_d.U8(At(ControlReader.FlagUp + p)) != 0)
        {
            Charge(5 + 5 + 5 + 5 + 1);
            Buy();
        }
        else Charge(5 + 5 + 5 + 5);
    }

    /// <summary>
    /// 1C68:0812 – the player DS:37AA buys the selected item k: nothing if k &lt; 8 and the stock DS:48A4 is at the limit DS:08A2
    /// (unsigned) or the budget minus the price is negative (32 bit, signed); else the budget is lowered and drawn (0EF6); item 0
    /// buys nothing more, items 1…7 add one to the stock (drawn, 0F41), 8…11 set the type k − 8 (0FE9) and 12… a part (099D),
    /// both with the new price. Then sound (1, 36h) and for a human the fire and move delays (10000 for k ≥ 8, else 7 and 3).
    /// </summary>
    // [ORIGINAL] 1C68:0812
    public void Buy()
    {
        // [ORIGINAL] 1C68:0812 instruction count: 11, + 13 for stock (+ 1 + 3 at the limit), 20 for the budget (+ 1 + 1 + 3
        // when short, + 3 for a high word 0), 12 with 0EF6, then 1 (item 0), 2 + 11 (stock), 2 + 2 + 11 + 0A28 + 12 (type),
        // 2 + 2 + 4 + 099D + 3 + 0A28 + 11 (part); 12 with the sound, then 3 (computer) or 2 + 2/1 + 12 + 2/1 + 10 + 3
        int p = P;
        short k = _d.S8(At(L.RobotItem + p));
        int p4 = Int16Math.S(p << 2);
        Charge(11);
        if (k < 8)
        {
            Charge(13);
            int cell = At(L.RobotStock + Int16Math.S(Int16Math.S(p << 4) + Int16Math.S(k << 1)));
            if (_d.U16(cell) >= _d.U16(At(L.RobotItemLimit + Int16Math.S(k << 1))))
            {
                Charge(1 + 3);
                return;
            }
        }
        int rest = unchecked(_d.S32(At(L.RobotBudget + p4)) - _d.S32(At(L.RobotPrice + p4)));
        Charge(20 + (rest >> 16 == 0 ? 3 : 0));
        if (rest < 0)
        {
            Charge(1 + 1 + 3);
            return;
        }
        _d.Set(At(L.RobotBudget + Int16Math.S(P << 2)), rest);
        Charge(12);
        Emit(PurchaseCall.DrawBudget);
        p = P;
        if (k != 0)
        {
            if (k < 8)
            {
                Charge(2 + 11);
                int cell = At(L.RobotStock + Int16Math.S(Int16Math.S(p << 4) + Int16Math.S(k << 1)));
                _d.Set(cell, unchecked((ushort)(_d.U16(cell) + 1)));
                Emit(PurchaseCall.DrawStock);
            }
            else if (k < 12)
            {
                Charge(2 + 2 + 11 + 12);
                _d.Set(At(L.RobotType + p), unchecked((byte)(k - 8)));
                Emit(PurchaseCall.DrawTypeText);
                Charge(RobotHelpers.ItemPriceCost(_d, k));
                SetItemPrice(k);
            }
            else
            {
                Charge(2 + 2 + 4 + 3 + 11);
                BuyPart(Int16Math.S(k - 12));
                Charge(RobotHelpers.ItemPriceCost(_d, k));
                SetItemPrice(k);
            }
        }
        else Charge(1);
        Charge(12);
        Sound(1, 0x36);
        p = P;
        if (!IsHuman(p))
        {
            Charge(3);
            return;
        }
        Charge(2 + (k >= 8 ? 2 : 1) + 12 + (k >= 8 ? 2 : 1) + 10 + 3);
        int pp = Int16Math.S(p << 2);
        _d.Set(At(L.FireDelay + pp), k >= 8 ? 10000 : 7);
        _d.Set(At(L.MoveDelay + pp), k >= 8 ? 10000 : 3);
    }

    /// <summary>DS:3CBC[37AA] = 1C68:0A28(k) with cwd (0812 after a type or a part).</summary>
    private void SetItemPrice(short k)
    {
        short price = RobotHelpers.ItemPrice(_d, k);
        _d.Set(At(L.RobotPrice + Int16Math.S(P << 2)), (int)price);
    }

    /// <summary>
    /// 1C68:099D(k) – part k of the player DS:37AA: pair k / 7, both bytes of the pair (DS:43CE + 6p + 2·pair) = (k mod 7)·10 + 9
    /// (signed division, byte result); the part picture (0E87 at the panel + (8, 3)) and the part bar (1372) are drawn.
    /// </summary>
    // [ORIGINAL] 1C68:099D
    public void BuyPart(short k)
    {
        // [ORIGINAL] 1C68:099D instruction count: 63 (straight-line, both drawing calls included)
        Charge(63);
        short pair = Int16Math.Div(k, 7);
        byte value = unchecked((byte)(Int16Math.Mod(k, 7) * 10 + 9));
        int p = P;
        int at = Int16Math.S(Int16Math.S(p * 6) + Int16Math.S(pair << 1));
        _d.Set(At(L.RobotParts + at), value);
        _d.Set(At(L.RobotParts + 1 + at), value);
        Emit(PurchaseCall.DrawPart, Int16Math.S(PanelX(p) + 8), Int16Math.S(PanelY(p) + 3), pair);
        Emit(PurchaseCall.DrawPartBar, pair);
    }

    /// <summary>
    /// 1C68:1824 – walking sound: while any pointer moves (DS:443E[0…3] ≠ 0) it starts once (2, 37h; DS:0F0A = 1), when all stand
    /// it stops once (2, 0; DS:0F0A = 0).
    /// </summary>
    // [ORIGINAL] 1C68:1824
    public void WalkSound()
    {
        // [ORIGINAL] 1C68:1824 instruction count: 2, 2 per pointer tested (up to the first moving one), moving 2 + 1 (+ 8 to
        // start the sound), standing 2 (+ 8 to stop it), 2 at the end
        bool moving = false;
        int tested = 4;
        for (int i = 0; i < 4; i++)
            if (_d.U8(L.RobotStep + i) != 0)
            {
                moving = true;
                tested = i + 1;
                break;
            }
        Charge(2 + 2 * tested + 2);
        if (moving)
        {
            Charge(2 + 1);
            if (_d.U8(L.RobotWalkSound) != 0) return;
            Charge(8);
            Sound(2, 0x37);
            _d.Set(L.RobotWalkSound, (byte)1);
        }
        else
        {
            Charge(2);
            if (_d.U8(L.RobotWalkSound) != 1) return;
            Charge(8);
            Sound(2, 0);
            _d.Set(L.RobotWalkSound, (byte)0);
        }
    }

    /// <summary>1C68:0B51 – DS:37AA = DS:0E72; its panel without (10A3) or with a selected item (10DC).</summary>
    // [ORIGINAL] 1C68:0B51 – core part (DS:37AA); 10A3 and 10DC are the scene's
    public void DrawPanel()
    {
        // [ORIGINAL] 1C68:0B51 instruction count: 9, then 2 (10A3) or 1 (10DC), 2 at the end; the panels are the scene's
        Charge(9 + (_d.S8(At(L.RobotItem + _d.U8(L.RobotDrawPlayer))) == -1 ? 2 : 1) + 2);
        _d.Set(L.ActivePlayer, _d.U8(L.RobotDrawPlayer));
        Emit(_d.S8(At(L.RobotItem + P)) == -1 ? PurchaseCall.DrawEmptyPanel : PurchaseCall.DrawItemPanel);
    }

    // ------------------------------------------------------------------ shop animations 14B9

    private const int A0 = L.RobotAnimation; // DS:5470 … 5478

    private sbyte Count(int i) => _d.S8(A0 + i);

    private void SetCount(int i, int v) => _d.Set(A0 + i, unchecked((byte)v));

    private sbyte Dec(int i)
    {
        sbyte v = unchecked((sbyte)(Count(i) - 1));
        SetCount(i, v);
        return v;
    }

    /// <summary>1C68:14B9 – the five shop animations 14D7, 152E, 15BB, 1617, 16F4 in this order.</summary>
    // [ORIGINAL] 1C68:14B9
    public void Animate()
    {
        // [ORIGINAL] 1C68:14B9 instruction count: 9 (five calls included)
        Charge(9);
        Animate14D7();
        Animate152E();
        Animate15BB();
        Animate1617();
        Animate16F4();
    }

    /// <summary>1C68:14D7 – counter DS:5470 − 1: at 0Fh one 8-pixel blit, at ≤ 0 the other and the counter back to 1Eh.</summary>
    // [ORIGINAL] 1C68:14D7
    public void Animate14D7()
    {
        // [ORIGINAL] 1C68:14D7 instruction count: 7 + 13 + 2 (0Fh), 7 + 2 + 2 (> 0), 7 + 2 + 13 + 2 (≤ 0)
        sbyte c = Dec(0);
        Charge(c == 0x0F ? 22 : c > 0 ? 11 : 24);
        if (c == 0x0F) Emit(PurchaseCall.Blit8, 0x110, 0x28, 5, 0x68, 0x63);
        else if (c <= 0)
        {
            Emit(PurchaseCall.Blit8, 0x68, 0xE8, 5, 0x68, 0x63);
            SetCount(0, 0x1E);
        }
    }

    /// <summary>
    /// 1C68:152E – counter DS:5471 − 1; at ≤ 0 step DS:5472 (signed) is drawn (≤ 17h one column of the first, else of the second
    /// row), counts 0…2Fh, and the counter restarts at 33h on steps 0 and 17h, else at 3.
    /// </summary>
    // [ORIGINAL] 1C68:152E
    public void Animate152E()
    {
        // [ORIGINAL] 1C68:152E instruction count: 7 + 2 (> 0); else 7 + 2 + 17 (first row) or 16, 5 (+ 1 at the wrap), 2 + 2
        // (step 0) or 2 + 2 + 2 (17h) or 2 + 2 + 1, and 2
        if (Dec(1) > 0)
        {
            Charge(9);
            return;
        }
        short s = Count(2);
        Charge(7 + 2 + (s <= 0x17 ? 17 : 16) + 5 + 2 + 2);
        if (s <= 0x17) Emit(PurchaseCall.Blit16, 0x30, Int16Math.S(s + 0x80), 1, 0x50, Int16Math.S(s + 0x4B));
        else Emit(PurchaseCall.Blit16, 0x50, Int16Math.S(s + 0xB8), 1, 0x50, Int16Math.S(s + 0x33));
        sbyte n = unchecked((sbyte)(Count(2) + 1));
        SetCount(2, n);
        if (n > 0x2F)
        {
            Charge(1);
            SetCount(2, 0);
        }
        Charge(Count(2) == 0 ? 2 : Count(2) == 0x17 ? 4 : 3);
        SetCount(1, Count(2) == 0 || Count(2) == 0x17 ? 0x33 : 0x03);
    }

    /// <summary>1C68:15BB – counter DS:5473 − 1; at ≤ 0 lamp DS:5474 (0…3) from the tables 0EE1/0EE9/0EED, counter 29h.</summary>
    // [ORIGINAL] 1C68:15BB
    public void Animate15BB()
    {
        // [ORIGINAL] 1C68:15BB instruction count: 7 + 2 (> 0); else 7 + 27 (+ 1 at the wrap) + 1 + 2
        if (Dec(3) > 0)
        {
            Charge(9);
            return;
        }
        short i = Count(4);
        Charge(7 + 27 + 1 + 2 + (Count(4) + 1 > 3 ? 1 : 0));
        Emit(PurchaseCall.Blit16, _d.S16(At(S.LampX + Int16Math.S(i << 1))), _d.U8(At(S.LampY + i)), 0x0B,
            _d.S16(At(S.LampSource + Int16Math.S(i << 1))), 0x4E);
        sbyte n = unchecked((sbyte)(Count(4) + 1));
        SetCount(4, n);
        if (n > 3) SetCount(4, 0);
        SetCount(3, 0x29);
    }

    /// <summary>
    /// 1C68:1617 – counter DS:5475 − 1; at ≤ 0 step DS:5476: steps 0…7 open (frame DS:0EF5[step]), 8…15 close (frame step − 8)
    /// with the offsets and widths DS:0EFC/0F03; the step counts 0…0Fh, the counter restarts at 67h on steps 7 and 0, else 10h.
    /// </summary>
    // [ORIGINAL] 1C68:1617
    public void Animate1617()
    {
        // [ORIGINAL] 1C68:1617 instruction count: 9 + 1 + 3 (> 0); else 9 + 2 + 34 (opening) or 31, 5 (+ 1 at the wrap),
        // 2 + 2 (step 7) or 2 + 2 + 2 (0) or 2 + 2 + 1, and 3
        if (Dec(5) > 0)
        {
            Charge(13);
            return;
        }
        short step = Count(6);
        Charge(9 + 2 + (step <= 7 ? 34 : 31) + 5 + 3 + 2);
        if (step <= 7)
        {
            short f = _d.S8(At(S.DoorFrame + step));
            short o = _d.S8(At(S.DoorOffset + f)), w = _d.S8(At(S.DoorWidth + f));
            Emit(PurchaseCall.Blit, Int16Math.S(o + 0xE0), 0x28, w, 8, Int16Math.S(o + 0xB8), 0x55);
        }
        else
        {
            short f = unchecked((sbyte)(step - 8));
            short o = _d.S8(At(S.DoorOffset + f)), w = _d.S8(At(S.DoorWidth + f));
            Emit(PurchaseCall.Blit, Int16Math.S(o + 0xB8), 0xDA, w, 8, Int16Math.S(o + 0xB8), 0x55);
        }
        sbyte n = unchecked((sbyte)(Count(6) + 1));
        SetCount(6, n);
        if (n > 0x0F)
        {
            Charge(1);
            SetCount(6, 0);
        }
        Charge(Count(6) == 7 ? 2 : Count(6) == 0 ? 4 : 3);
        SetCount(5, Count(6) == 7 || Count(6) == 0 ? 0x67 : 0x10);
    }

    /// <summary>
    /// 1C68:16F4 – counter DS:5477 − 1; at ≤ 0 frame DS:5478 (word): column (frame / 8)·32 (signed division), even frames from
    /// one row, odd from the other; the frame counts 0…0Fh and the counter restarts at 15h.
    /// </summary>
    // [ORIGINAL] 1C68:16F4
    public void Animate16F4()
    {
        // [ORIGINAL] 1C68:16F4 instruction count: 8 + 3 (> 0); else 8 + 9 + 17 (even) or 16, 5 (+ 1 at the wrap), 1 + 3
        if (Dec(7) > 0)
        {
            Charge(11);
            return;
        }
        short frame = _d.S16(A0 + 8);
        Charge(8 + 9 + ((frame & 1) == 0 ? 17 : 16) + 5 + 1 + 3 + (frame + 1 > 0x0F ? 1 : 0));
        short si = Int16Math.S(Int16Math.Div(frame, 8) << 5);
        if ((frame & 1) == 0) Emit(PurchaseCall.Blit, Int16Math.S(si + 0xE0), 0x30, 0x20, 7, Int16Math.S(si + 0x10), 0x4D);
        else Emit(PurchaseCall.Blit, Int16Math.S(si + 0x10), 0xD2, 0x20, 7, Int16Math.S(si + 0x10), 0x4D);
        short n = Int16Math.S(_d.S16(A0 + 8) + 1);
        _d.Set(A0 + 8, n > 0x0F ? (short)0 : n);
        SetCount(7, 0x15);
    }
}
