using Traders.Core.Disasters;
using Traders.Core.Ending;
using Traders.Core.Events;
using Traders.Core.Extra;
using Traders.Core.FatMike;
using Traders.Core.Field;
using Traders.Core.Harvest;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Pixels;
using Traders.Core.Purchase;
using Traders.Core.Startup;
using Traders.Core.State;
using Traders.Core.Stations;
using Traders.Core.Trade;
using Traders.Core.Week;

namespace Traders.Core.Phases;

/// <summary>
/// Explicit inputs of the screen steps of rounds 6 and 7 (calls 4, 9, 11, 16, 23, 24), filled by the host and the tests from Traders.Assets
/// and the program start: the core reads no file and no output state itself (AGENTS.md §4, R6P-1).
/// </summary>
/// <param name="Files">Lengths of the picture files (picture table of 186C:0002).</param>
/// <param name="Pictures">Pixels of a picture by its number (V-BERGE, V-ANBAU, V-RAKETE …) for the rule pages.</param>
/// <param name="Masks">MASKS.PP decrunched (objects of the stations phase on its rule page).</param>
/// <param name="Font">The graphics driver's current font when call 11 starts (the stations phase types into its panel).</param>
/// <param name="TextBuffer">
/// The text buffer behind DS:4884 after the program start (null before); 2295:0001 of the incidents writes amounts into it,
/// so all steps share this one buffer.
/// </param>
/// <param name="Devices">Control devices besides the key table; keyboard only if null.</param>
/// <param name="OutputPages">
/// The output's data segment image (the graphics layers' own) when a call starts, or null when the core's data segment already
/// holds the output's page state (a test that takes over the original's data segment at the call site). The page state – page
/// indices DS:082E/0830, page numbers DS:40DE…40E5 and the draw page number DS:4516 – belongs to the output layers (21FD:051F,
/// 0590); the rule pages of calls 4 and 11 start on the draw page it names (R6P-1), so it is an input like the key table and
/// the core mirrors it into its data segment at the start of calls 4, 9 and 11 and at the battle field 1E7E:0004 of call 18
/// (its page copy 0A96:0C3F([082E])); the harvest, call 16, the trade, call 23, and the extra phase, call 24, read none of it.
/// </param>
/// <param name="ExtraFrame">
/// Stack frame of 1DEF:000C when call 24 starts (its far pointers into the stack arrays are stored in DS:547C…5480); null =
/// <see cref="ExtraStep.GameFrame"/>, the frame of the game relative to the image's DGROUP (the host's segment numbering).
/// </param>
/// <param name="Fonts">
/// The driver's fonts by number (21FD:05DB) for the evening's rule page of the end screens (call 19 where the game ends);
/// null leaves the end of the game pending (the machine stops at call 19, as up to round 8).
/// </param>
/// <param name="Cost">Receiver of the computing time of the game logic (#429, the robot shop); null charges nothing.</param>
/// <param name="Sound">
/// The program's sound control: the steps' sound requests run on it (<see cref="SoundRequests"/>); null leaves them to the
/// receivers alone (tests of single steps).
/// </param>
public sealed record WeekScreenInputs(
    Func<int, ImageFileLengths> Files,
    Func<int, IndexedImage> Pictures,
    byte[] Masks,
    Func<TextFont> Font,
    Func<byte[]?> TextBuffer,
    IControlDevices? Devices = null,
    Func<ReadOnlyMemory<byte>>? OutputPages = null,
    Func<ExtraFrame>? ExtraFrame = null,
    Func<IReadOnlyList<RuleFont>>? Fonts = null,
    ProgramSound? Sound = null,
    LogicCost? Cost = null);

/// <summary>
/// Receivers of the output events of the screen steps of rounds 6 to 8 (scenes, sound); the incidents are drained. A receiver
/// of the trade (call 23), the extra phase (call 24), Fat Mike (call 26), the purchase (call 29) or the contest (call 30) left
/// out discards that step's events (the step still runs in the core).
/// </summary>
/// <param name="FatMikeField">Field-layer requests of Fat Mike (call 26) and of the contest's own scene (call 30).</param>
/// <param name="FatMike">The requests of segment 1F63 (calls 26 and 30).</param>
/// <param name="ContestField">
/// Requests of the contest's second field round 0609:0080; null = <paramref name="FatMikeField"/> (the field of Fat Mike's scene,
/// as in the frame harness of lane fatmike).
/// </param>
/// <param name="Purchase">The purchase's own requests (call 29).</param>
/// <param name="PurchaseField">Field and frame requests of the purchase (call 29).</param>
/// <param name="EndingField">Field-layer requests of the end screens (call 19 where the game ends).</param>
/// <param name="Ending">The requests of segment 20B3 from 20B3:0053 on (call 19).</param>
/// <param name="EndingReport">Requests of the report 0825:000A(0) at the end of the game (call 19).</param>
/// <param name="RobotPurchase">Output calls of the robot purchase 1C68:00A5 (call 18).</param>
/// <param name="RobotField">Drawing commands of the battle field 1E7E:0004 (call 18).</param>
/// <param name="Lineup">The lineup's own drawing requests 0535 (call 18).</param>
/// <param name="RobotShared">Shared requests of call 18: the fade-out 21FD:037D(47h) and those of the lineup.</param>
/// <param name="Combat">The battle's own requests 0EDE:0009 (call 18, R11): fades, palette step, command lists.</param>
/// <param name="CombatShared">Shared requests of the battle (lists, pages, objects, palette, move sound); null = <paramref name="RobotShared"/>.</param>
/// <param name="CombatPanels">Requests of the 0535 panel routines the battle calls; null = <paramref name="Lineup"/>.</param>
public sealed record WeekScreenOutputs(
    Action<DisasterEvent> Disasters,
    Action<StationEvent> Stations,
    Action<FieldEvent> HarvestField,
    Action<HarvestEvent> Harvest,
    Action<TradeEvent>? Trade = null,
    Action<FieldEvent>? ExtraField = null,
    Action<ExtraEvent>? Extra = null,
    Action<FieldEvent>? FatMikeField = null,
    Action<FatMikeEvent>? FatMike = null,
    Action<FieldEvent>? ContestField = null,
    Action<PurchaseEvent>? Purchase = null,
    Action<FieldEvent>? PurchaseField = null,
    Action<FieldEvent>? EndingField = null,
    Action<EndingEvent>? Ending = null,
    Action<WeekEvent>? EndingReport = null,
    Action<Robots.Purchase.PurchaseEvent>? RobotPurchase = null,
    Action<IReadOnlyList<Robots.Field.FieldCommand>>? RobotField = null,
    Action<Robots.Lineup.LineupEvent>? Lineup = null,
    Action<FieldEvent>? RobotShared = null,
    Action<Robots.Combat.CombatEvent>? Combat = null,
    Action<FieldEvent>? CombatShared = null,
    Action<Robots.Lineup.LineupEvent>? CombatPanels = null);

/// <summary>
/// The handlers of the screen steps of round 6 for <see cref="WeekSteps"/> (lane ernte part 3): call 4 beyond its guard
/// (<see cref="CatastropheStep"/> of lane katastrophen behind <see cref="CatastropheGuardStep"/>), call 9
/// (<see cref="WeekIncidentsStep"/> of lane ereignisse), call 11 (<see cref="StationsStep"/> of lane stationen) and call 16
/// (<see cref="HarvestStep"/>). The steps whose inputs depend on the moment of the call – the rule page of 111D:0009 on the
/// draw page DS:40DE[DS:082E] of that moment, the stations' picture DS:08D0, font and text buffer – are made anew at every
/// call (<see cref="DeferredStep"/>). Round 7 (lane ende part 3) adds call 23 (<see cref="TradeStep"/> of lane handel with the
/// trading computer <see cref="TradeComputer"/> of lane handelski) and call 24 (<see cref="ExtraStep"/> of lane zusatz), also
/// made anew at every call (the frame of 1DEF:000C and the text buffer are those of the moment). Round 8 (lane woche part 1)
/// adds call 26 (<see cref="FatMikeStep"/> of lane fatmike), call 29 (<see cref="PurchaseStep"/> of lane einkauf) and call 30
/// (<see cref="ContestStep"/> of lane fatmike with its second field round on <see cref="ContestFieldHost"/>), made anew at
/// every call on the text buffer of the moment.
/// </summary>
public sealed class WeekScreens
{
    public WeekScreens(WeekScreenInputs inputs, WeekScreenOutputs outputs)
    {
        _sound = inputs.Sound;
        outputs = WithSound(outputs, inputs.Sound);
        var devices = inputs.Devices ?? KeyboardOnlyDevices.Instance;
        _outputs = outputs;
        _devices = devices;
        _files = inputs.Files;
        _outputPages = inputs.OutputPages;
        _cost = inputs.Cost;
        byte[] Texts() => inputs.TextBuffer() ?? throw new InvalidOperationException("Text buffer used before the program start.");
        StepContext Pages(StepContext c)
        {
            if (inputs.OutputPages?.Invoke() is { } output) MirrorPages(c.State, output.Span);
            return c;
        }

        Catastrophes = new DeferredStep(c => new CatastropheStep(new DisasterHost(outputs.Disasters, devices, inputs.Cost), inputs.Files,
            new RulePage(RulePage.DrawPageOf(Pages(c).State)), inputs.Pictures, new DisasterTexts(Texts())));
        Incidents = new DeferredStep(c => new WeekIncidentsStep(new TextBufferMemory(Pages(c).State, inputs.TextBuffer), devices, inputs.Cost));
        Stations = new DeferredStep(c => new StationsStep(
            new StationsInputs(inputs.Pictures(Pages(c).State.S16(StationsLayout.Picture)), inputs.Masks, inputs.Font(),
                new TextFile(Texts(), c.State.U16(MenuLayout.TextBuffer), c.State.U16(MenuLayout.TextBuffer + 2))),
            devices, outputs.Stations, inputs.Files, inputs.Cost));
        Harvest = new DeferredStep(c => new HarvestStep(new HarvestHost(outputs.HarvestField, outputs.Harvest,
            (offset, segment) => FarString(c.State, Texts(), offset, segment), devices, inputs.Cost), inputs.Files));
        var trade = outputs.Trade ?? (_ => { });
        Trade = new DeferredStep(_ => new TradeStep(new TradeHost(trade, devices, inputs.Cost), new TradeComputer(inputs.Cost), inputs.Files));
        var extraField = outputs.ExtraField ?? (_ => { });
        var extra = outputs.Extra ?? (_ => { });
        Extra = new DeferredStep(c => new ExtraStep(new ExtraHost(extraField, extra,
            (offset, segment) => FarString(c.State, Texts(), offset, segment), devices, inputs.Cost), inputs.Files, inputs.ExtraFrame?.Invoke()));
        var fatMikeField = outputs.FatMikeField ?? (_ => { });
        var fatMike = outputs.FatMike ?? (_ => { });
        var contestField = outputs.ContestField ?? fatMikeField;
        Func<ushort, ushort, byte[]> Far(StepContext c) => (offset, segment) => FarString(c.State, Texts(), offset, segment);
        FatMike = new DeferredStep(c => new FatMikeStep(new FatMikeHost(fatMikeField, fatMike, Far(c), devices, cost: inputs.Cost), inputs.Files));
        var purchase = outputs.Purchase ?? (_ => { });
        var purchaseField = outputs.PurchaseField ?? (_ => { });
        Purchase = new DeferredStep(c => new PurchaseStep(
            new PurchaseHost(purchase, purchaseField, new TextBufferMemory(c.State, inputs.TextBuffer), devices, inputs.Cost),
            inputs.Files));
        Contest = new DeferredStep(c => new ContestStep(new FatMikeHost(fatMikeField, fatMike, Far(c), devices,
            new ContestFieldHost(contestField, Far(c), devices, c.State, inputs.Files, inputs.Cost), inputs.Cost), inputs.Files));
        if (inputs.Fonts is { } fonts)
        {
            var endingHost = new GameEndingHost(outputs.EndingField ?? (_ => { }), outputs.Ending ?? (_ => { }),
                outputs.EndingReport ?? (_ => { }), inputs.Cost);
            // the evening's rule page starts on the draw page of the moment and draws its texts in the driver's font of the
            // moment (EndingStep reads both from the data segment)
            Ending = new DeferredStep(c =>
            {
                if (inputs.OutputPages?.Invoke() is { } output)
                {
                    MirrorPages(c.State, output.Span);
                    MirrorFont(c.State, output.Span);
                }
                return new EndingStep(endingHost, inputs.Files, inputs.Pictures, fonts());
            });
        }
    }

    private readonly ProgramSound? _sound;
    private readonly WeekScreenOutputs _outputs;
    private readonly IControlDevices _devices;
    private readonly Func<int, ImageFileLengths> _files;
    private readonly Func<ReadOnlyMemory<byte>>? _outputPages;
    private readonly LogicCost? _cost;

    /// <summary>
    /// Call 18 in the core, the robot phase 1C68:000B (R10 lane roboter): a new <see cref="Robots.Phase.RobotPhaseStep"/> on the
    /// receivers <see cref="WeekScreenOutputs.RobotPurchase"/>, <see cref="WeekScreenOutputs.RobotField"/>,
    /// <see cref="WeekScreenOutputs.Lineup"/> and <see cref="WeekScreenOutputs.RobotShared"/> (a receiver left out discards its
    /// output), to be passed as <c>robots</c> to <see cref="Week"/>. Without <paramref name="battle"/> the step halts at the
    /// battle 0EDE:0009 and the machine is blocked there (R10: up to before the battle).
    /// </summary>
    /// <param name="battle">The rest 0EDE:0009 and 0535:06CE (R11, or the RefEmu oracle of a test); null = pending.</param>
    public Robots.Phase.RobotPhaseStep RobotPhase(IWeekStepHandler? battle = null) => new(_devices,
        new Robots.Phase.RobotPhaseOutputs(_outputs.RobotPurchase ?? (_ => { }), _outputs.RobotField ?? (_ => { }),
            _outputs.Lineup ?? (_ => { }), _outputs.RobotShared ?? (_ => { })), _files, battle, _outputPages, _cost);

    /// <summary>
    /// The rest of call 18 in the core (R11 lane kampf): a new <see cref="Robots.Combat.BattleStep"/> – the battle 0EDE:0009 and
    /// the follow-up 0535:06CE – on the receivers <see cref="WeekScreenOutputs.Combat"/>, <see cref="WeekScreenOutputs.CombatShared"/>
    /// (else <see cref="WeekScreenOutputs.RobotShared"/>) and <see cref="WeekScreenOutputs.CombatPanels"/> (else
    /// <see cref="WeekScreenOutputs.Lineup"/>), with the control reader 0E9E:000E on the devices of the week; to be passed as
    /// <c>battle</c> to <see cref="RobotPhase"/>.
    /// </summary>
    public Robots.Combat.BattleStep Battle() => new(new Robots.Combat.CombatHost(_outputs.Combat,
        _outputs.CombatShared ?? _outputs.RobotShared, _outputs.CombatPanels ?? _outputs.Lineup, _devices, _cost));

    /// <summary>The receivers with the sound requests run on <paramref name="sound"/> first (<see cref="SoundRequests"/>).</summary>
    private static WeekScreenOutputs WithSound(WeekScreenOutputs o, ProgramSound? sound)
    {
        if (sound is null) return o;
        Action<FieldEvent>? F(Action<FieldEvent>? a) => a is null ? null : SoundRequests.Field(a, sound);
        return new WeekScreenOutputs(SoundRequests.Disasters(o.Disasters, sound), SoundRequests.Stations(o.Stations, sound),
            SoundRequests.Field(o.HarvestField, sound), o.Harvest,
            o.Trade is null ? null : SoundRequests.Trade(o.Trade, sound), F(o.ExtraField), o.Extra, F(o.FatMikeField), o.FatMike,
            F(o.ContestField), o.Purchase is null ? null : SoundRequests.Purchase(o.Purchase, sound), F(o.PurchaseField),
            F(o.EndingField), o.Ending is null ? null : SoundRequests.Ending(o.Ending, sound),
            o.EndingReport is null ? null : SoundRequests.Week(o.EndingReport, sound),
            o.RobotPurchase is null ? null : SoundRequests.RobotPurchase(o.RobotPurchase, sound), o.RobotField, o.Lineup,
            F(o.RobotShared), o.Combat is null ? null : SoundRequests.Combat(o.Combat, sound), F(o.CombatShared), o.CombatPanels);
    }

    /// <summary>
    /// Rest of call 19 where the game ends (an <see cref="EndingStep"/> per call, from 20B3:0005 on), or null without
    /// <see cref="WeekScreenInputs.Fonts"/> (the end of the game stays pending).
    /// </summary>
    public DeferredStep? Ending { get; }

    /// <summary>Rest of call 4 behind its guard (a <see cref="CatastropheStep"/> per call).</summary>
    public DeferredStep Catastrophes { get; }

    /// <summary>Call 9 (a <see cref="WeekIncidentsStep"/> per call); its events: <see cref="DrainIncidentEvents"/>.</summary>
    public DeferredStep Incidents { get; }

    /// <summary>Call 11 (a <see cref="StationsStep"/> per call).</summary>
    public DeferredStep Stations { get; }

    /// <summary>Call 16 (a <see cref="HarvestStep"/> per call).</summary>
    public DeferredStep Harvest { get; }

    /// <summary>Call 23, the trade 0B9F:0002 (a <see cref="TradeStep"/> per call).</summary>
    public DeferredStep Trade { get; }

    /// <summary>Call 24, the extra phase 1DEF:000C (an <see cref="ExtraStep"/> per call).</summary>
    public DeferredStep Extra { get; }

    /// <summary>Call 26, Fat Mike 1F63:000F (a <see cref="FatMikeStep"/> per call).</summary>
    public DeferredStep FatMike { get; }

    /// <summary>Call 29, the purchase 08CF:0004 (a <see cref="PurchaseStep"/> per call).</summary>
    public DeferredStep Purchase { get; }

    /// <summary>Call 30, the contest 1F63:0B03 (a <see cref="ContestStep"/> per call).</summary>
    public DeferredStep Contest { get; }

    /// <summary>Events of the running or last week incidents since the last drain (empty before the first call).</summary>
    public List<IncidentEvent> DrainIncidentEvents() =>
        (Incidents.Current as WeekIncidentsStep)?.Incidents?.DrainEvents() ?? [];

    /// <summary>
    /// The week steps with these handlers bound: everything up to call 16 runs in the core, call 18 (robot phase) is the
    /// only pending call unless <paramref name="robots"/> stands in for it; then the week runs on through the end check
    /// (call 19), the trade (call 23), the extra phase (call 24), Fat Mike (call 26), the purchase (call 29) and the contest
    /// (call 30) to the next week (DS:4B9A + 1) – up to where the end check ends the game.
    /// </summary>
    /// <param name="round8">
    /// False leaves calls 26, 29 and 30 pending (the machine stops at Fat Mike, as up to round 7): for counter-checks of a
    /// host that halts at call 26 (the host wires the scenes of round 8 since lane woche part 3).
    /// </param>
    /// <param name="ending">False leaves the end of the game pending even with <see cref="Ending"/> (counter-checks).</param>
    public WeekSteps Week(Action<FieldEvent> planting, Func<int, ImageFileLengths> files, IControlDevices? devices = null,
        IWeekStepHandler? robots = null, bool round8 = true, bool ending = true) =>
        new(SoundRequests.Field(planting, _sound), files, devices, Catastrophes,
            _sound is null ? Incidents : new SoundAfterStep(Incidents,
                () => (Incidents.Current as WeekIncidentsStep)?.Incidents?.Events is { } e ? [.. SoundRequests.Of(e)] : null, _sound),
            Stations, Harvest, robots, trade: Trade, extra: Extra,
            fatMike: round8 ? FatMike : null, purchase: round8 ? Purchase : null, contest: round8 ? Contest : null,
            endRest: ending ? Ending : null, sound: _sound, cost: _cost);

    /// <summary>Bytes of the output's page state: indices DS:082E/0830, numbers DS:40DE…40E5, draw page number DS:4516.</summary>
    public static IReadOnlyList<(int Offset, int Length)> PageState { get; } =
        [(RulePage.DrawPageIndex, 4), (RulePage.PageNumbers, 8), (0x4516, 2)];

    /// <summary>
    /// Bytes of the driver's current font as 21FD:05DB leaves them: advance DS:3CA8 and line height DS:34A4 (the font of the
    /// output layers; the core's rule page of the end screens picks its <see cref="Pixels.RuleFont"/> by them).
    /// </summary>
    public static IReadOnlyList<(int Offset, int Length)> FontState { get; } =
        [(Pixels.EndingPage.Advance, 2), (Pixels.EndingPage.Height, 2)];

    /// <summary>Copies the output's font state (<see cref="FontState"/>) into the core's data segment.</summary>
    // [APPROX] Host input: 21FD:05DB runs in the output layers (the scenes select the fonts); the core takes the font state at
    // the start of call 19 where the game ends (its evening draws texts on the rule page) instead of following every font
    // selection of the earlier steps itself.
    public static void MirrorFont(Dgroup d, ReadOnlySpan<byte> output)
    {
        foreach (var (offset, length) in FontState)
            for (int i = 0; i < length; i++) d.Set(offset + i, output[offset + i]);
    }

    /// <summary>Copies the output's page state (<see cref="PageState"/>) into the core's data segment.</summary>
    // [APPROX] Host input: the page state is the output layers' (21FD:051F/0590 run in Traders.Vga); the core takes it at the
    // start of calls 4, 9 and 11 and at the battle field of call 18 instead of following every flip of the earlier steps itself.
    public static void MirrorPages(Dgroup d, ReadOnlySpan<byte> output)
    {
        foreach (var (offset, length) in PageState)
            for (int i = 0; i < length; i++) d.Set(offset + i, output[offset + i]);
    }

    /// <summary>The zero-terminated far text at <paramref name="segment"/>:<paramref name="offset"/> in the text buffer.</summary>
    private static byte[] FarString(Dgroup d, byte[] buffer, ushort offset, ushort segment)
    {
        int start = (segment - d.U16(MenuLayout.TextBuffer + 2)) * 16 + offset - d.U16(MenuLayout.TextBuffer);
        if (start < 0 || start >= buffer.Length)
            throw new InvalidOperationException($"text {segment:X4}:{offset:X4} lies outside the text buffer");
        int end = Array.IndexOf(buffer, (byte)0, start);
        if (end < 0) throw new InvalidOperationException($"text {segment:X4}:{offset:X4} is not terminated in the buffer");
        return buffer[start..end];
    }
}
