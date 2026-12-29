using Traders.Assets;
using Traders.Assets.Loading;
using Traders.App.Deviations;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Core;
using Traders.Core.Events;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Pixels;
using Traders.Core.Startup;
using Traders.Core.State;
using Traders.Presentation.Disasters;
using Traders.Presentation.Ending;
using Traders.Presentation.Events;
using Traders.Presentation.Extra;
using Traders.Presentation.FatMike;
using Traders.Presentation.Field;
using Traders.Presentation.Harvest;
using Traders.Presentation.Menus;
using Traders.Presentation.Purchase;
using Traders.Presentation.Robots;
using Traders.Core.Robots.Phase;
using BattleFieldScene = Traders.Presentation.Robots.FieldScene;
using CombatScene = Traders.Presentation.Robots.Combat.CombatScene;
using FieldScene = Traders.Presentation.Field.FieldScene;
using Traders.Presentation.Stations;
using Traders.Presentation.Trade;
using Traders.Presentation.Week;
using Traders.Vga;
using Traders.Vga.Layers;

namespace Traders.App;

/// <summary>
/// The program as the host runs it, without a window: the core's program machine (main 1777:000C with all its call steps and
/// the week loop with the ported steps of <see cref="WeekSteps"/> and <see cref="WeekScreens"/>: rule steps, week report,
/// catastrophes, week planning, planting phase, week incidents, stations, harvest, trade, extra phase, Fat Mike, purchase,
/// contest) and the scenes on the graphics layers – main menu, week report, catastrophes, planting field, incidents, stations,
/// harvest, trade, extra phase, Fat Mike with the contest, purchase, end screens (decisions F1 = B of R6 and R7). Per display
/// frame the host calls <see cref="Frame"/> with the held keys; the core processes the frame exactly once
/// (<see cref="ProgramMachine.Advance"/>), the scenes play the events of that frame. Every call of the week is ported, the robot
/// phase 1C68 (call 18) since R11 too: the program plays it in the core by default (<c>HostArguments.CreateProgram</c>, decision
/// F1 = A of R11); with the robot switch on (<c>--ohne-roboter</c>, the constructor's default; decision F3 = A of R7) the host skips
/// it (<see cref="RobotPhaseSkip"/>) and plays week after week without a halt until the end check (call 19) ends the game
/// (<see cref="GameOver"/>): the end screens run with their scene (<see cref="Ending"/>) up to the any-key wait, then the week
/// loop returns AL = 1 and main ends the program (1777:0184 → teardown 018C, exit code 0) – with the menu switch on (default,
/// decision F3 = B of R9) the host goes back to the main menu instead (<see cref="MenuAfterGameOver"/>). Without the robot
/// switch the machine halts at call 18 as the core does; <see cref="Halt"/> then names the call.
/// The scenes and the layers keep their own data segment image; they read the core's state and never write it. The text
/// buffer of the program start is shared: the core writes the amounts of the incidents into it (2295:0001), the stations
/// scene its numbers (2295:0001 is an output call there), and the core reads the texts from it.
/// </summary>
// [APPROX] Host parts of the program start: the heap addresses (text buffer, page buffer) and the segment value of DS are
// fixed host choices; the display part of 0DFD:000D is reduced to what the menu scene needs (pages 0B67:0002, page numbers
// and first flip 0DFD:0074/0132, fonts from FONTS.PP as the original's driver table, masks). The loading picture and the code
// request are not shown; without the robot switch the week runs up to its first pending call step and halts there with a
// notice (F1 = B of R6 and R7).
// The page state of the output layers (DS:082E/0830, 40DE, 4516) is given to the core at the start of calls 4, 9, 11 and 19
// (WeekScreenInputs.OutputPages; the harvest, trade and extra phase read none of it); the driver's current font likewise for
// call 11. The extra phase stores far pointers into its stack frame; the host gives the frame of the game relative to its
// DS value (ExtraStep.GameFrame), so their segment words are host values.
public sealed class ProgramHost
{
    /// <summary>
    /// Segment value of DS: the image segment of DGROUP, as if T.EXE were loaded at segment 0 (the far pointers in the
    /// initialised data are not relocated by <see cref="Dgroup.FromExe"/>).
    /// </summary>
    public const ushort DataSegmentValue = DgroupLayout.Segment;

    /// <summary>Far address of the text buffer DS:4884 (host heap).</summary>
    public const ushort TextBufferSegment = 0x6000, TextBufferOffset = 0x0000;

    /// <summary>Far address of the page buffer of 0B67:0002 (host heap).</summary>
    public const uint PageBuffer = 0x7000_0000;

    /// <summary>Far address of the RAM atlas buffer DS:45D6 (host heap; 4 + 320 · 256 bytes up to 9400:0004).</summary>
    public const uint AtlasBuffer = 0x8000_0000;

    /// <summary>Far address of the mask atlas DS:4BC6 (host heap, behind the atlas).</summary>
    public const uint MaskBuffer = 0x9800_0000;

    private readonly string _dir;

    /// <param name="dosDirectory">Directory of the original files.</param>
    /// <param name="clock">Clock values for random(0).</param>
    /// <param name="menuHost">Save file and calibration of the disk menu (SAVEGAME.DAT in the directory if null).</param>
    /// <param name="skipRobotPhase">
    /// Robot switch: true (the constructor's default) skips call 18 (<see cref="RobotPhaseSkip"/>); false plays it in the core with
    /// <paramref name="originalRobots"/> (what the program passes since R11, F1 = A, unless <c>--ohne-roboter</c> skips), else leaves
    /// it pending (the host halts at call 18).
    /// </param>
    /// <param name="originalRobots">
    /// With the robot switch off: call 18 in the core (<see cref="RobotPhaseStep"/> with the battle
    /// <see cref="WeekScreens.Battle"/>, decision F1 = A of R10 and R11): purchase, battle field, lineup and battle with their
    /// scenes. False keeps call 18 pending (the host's week-0 probes halt at its call site).
    /// </param>
    /// <param name="returnToMenu">
    /// Menu switch: true (default) goes back to the main menu after the end of a game (<see cref="MenuAfterGameOver"/>), false
    /// ends the program there as the original does (<c>--original-ende</c>).
    /// </param>
    /// <param name="sound">
    /// The host's end of the sound control; null: <see cref="HostSound"/> on the original files (effect machine, music driver).
    /// </param>
    public ProgramHost(string dosDirectory, IClockInput clock, IMenuHost? menuHost = null, bool skipRobotPhase = true,
        bool returnToMenu = true, ISoundHost? sound = null, bool originalRobots = false)
    {
        _dir = dosDirectory;
        var exe = Load("T.EXE");
        Core = ProgramSteps.InitialState(exe);
        SoundHost = sound ?? HostSound.ForDirectory(dosDirectory, FileName);
        Sound = new ProgramSound(Core, SoundHost);
        Start = new ProgramStart(Lengths, new MenuTextPlaque(), new TextFile(Load(ResourceTable.EnglishText), TextBufferOffset, TextBufferSegment));
        Menu = new MainMenuProgramStep(menuHost ?? new SaveFileHost(dosDirectory), Lengths, Sound);
        var masks = PowerPacker.Decrunch(Load(ResourceTable.Masks));
        var fonts = PowerPacker.Decrunch(Load(ResourceTable.Fonts));
        RuleFont[] ruleFonts = [.. DriverFonts.Select(f => RuleFontOf(fonts, f))];
        Logic = new LogicCost();
        Screens = new WeekScreens(
            new WeekScreenInputs(Lengths, Picture, masks, CurrentFont, () => Start.TextBuffer, OutputPages: () => EarlierPlayed(Layers!).Ds,
                Fonts: () => ruleFonts, Sound: Sound, Cost: Logic),
            new WeekScreenOutputs(Output<Core.Disasters.DisasterEvent>(e => Disasters!.Apply(e)),
                Output<Core.Stations.StationEvent>(e => Stations!.Apply(e)), Output<Core.Field.FieldEvent>(e => Harvest!.Apply(e)),
                Output<Core.Harvest.HarvestEvent>(e => Harvest!.Apply(e)), Output<Core.Trade.TradeEvent>(e => Trade!.Apply(e)),
                Output<Core.Field.FieldEvent>(e => Extra!.Apply(e)), Output<Core.Extra.ExtraEvent>(e => Extra!.Apply(e)),
                // Fat Mike (call 26) and the contest (call 30) on one scene, the contest's second field round 0609:0080 on
                // its field (ContestField left out); the purchase (call 29) on its own scene
                FatMikeField: Output<Core.Field.FieldEvent>(e => FatMike!.Apply(e)),
                FatMike: Output<Core.FatMike.FatMikeEvent>(e => FatMike!.Apply(e)),
                Purchase: Output<Core.Purchase.PurchaseEvent>(e => Purchase!.Apply(e)),
                PurchaseField: Output<Core.Field.FieldEvent>(e => Purchase!.Apply(e)),
                // the end screens (call 19 where the game ends) and their report 0825:000A(0) on one scene
                EndingField: Output<Core.Field.FieldEvent>(e => Ending!.Apply(e)),
                Ending: Output<Core.Ending.EndingEvent>(e => Ending!.Apply(e)),
                EndingReport: Output<Core.Week.WeekEvent>(e => Ending!.Apply(e)),
                // call 18 (played): the shop, the battle field and the lineup (with the fade-out 21FD:037D(47h))
                RobotPurchase: Output<Core.Robots.Purchase.PurchaseEvent>(e => RobotShop!.Apply(e)),
                RobotField: Output<IReadOnlyList<Core.Robots.Field.FieldCommand>>(c => RobotField!.Play(c)),
                Lineup: Output<Core.Robots.Lineup.LineupEvent>(e => Lineup!.Apply(e)),
                RobotShared: Output<Core.Field.FieldEvent>(e => Lineup!.Apply(e)),
                // the battle 0EDE:0009 (R11): its requests, the shared ones and the 0535 panels on the battle scene
                Combat: Output<Core.Robots.Combat.CombatEvent>(e => Combat!.Apply(e)),
                CombatShared: Output<Core.Field.FieldEvent>(e =>
                {
                    if (e.Kind == Traders.Core.Field.FieldEventKind.LastFrame) BattleEnd?.LoopEnded();
                    Combat!.Apply(e);
                }),
                CombatPanels: Output<Core.Robots.Lineup.LineupEvent>(e => Combat!.Apply(e))));
        RobotSkip = skipRobotPhase ? new RobotPhaseSkip() : null;
        Robots = !skipRobotPhase && originalRobots ? Screens.RobotPhase(Screens.Battle()) : null;
        Week = Screens.Week(Output<Core.Field.FieldEvent>(e => Field!.Apply(e)), Lengths,
            robots: (IWeekStepHandler?)RobotSkip ?? Robots);
        var random = new OriginalRandom(clock);
        var steps = ProgramSteps.All(ProgramInitialisation.AdLib, Start, Menu, Sound);
        Machine = new ProgramMachine(Core, random, steps, Week.Handlers, sound: Sound);
        MenuReturn = returnToMenu ? new MenuAfterGameOver(Core, random, steps, Week.Handlers, Sound, ProgramSteps.InitialState(exe)) : null;

        Driver = new ModeXDriver();
        Logic.Charged = Driver.Charge;
        Driver.Fonts = [.. DriverFonts.Select(f => new FontDescriptor(fonts, f.Offset, (ushort)f.Height, (ushort)f.Advance, (ushort)f.First))];
        Driver.Masks = masks;
        var ds = new byte[0x10000];
        ProgramSteps.InitialState(exe).Bytes.CopyTo(ds, 0);
        ds[GraphicsLayers.CardMode] = (byte)ProgramInitialisation.Vga; // word as the initialisation 1777:04E4 leaves it (VGA only)
        ds[GraphicsLayers.CardMode + 1] = 0;
        Layers = new GraphicsLayers(Driver, ds, new VgaDac(), Retraces) { DataSegment = DataSegmentValue };
        Layers.InitializePages(PageBuffer);
        Layers.Effects = Clicks = new TypewriterClicks(Core, Sound, SoundHost);
        SetUpGamePages(Layers);
        var texts = new TextMemory(Start);
        Layers.OtherMemory = texts;
        var pictures = new Pictures(dosDirectory);
        Scene = new MenuScene(Layers, Core, texts, pictures);
        Report = new ReportScene(Layers, Core, texts, pictures);
        // the opening wipe's column pairs at their point in the core's work (#461)
        Week.Report.WipePass = Report.WipePass;
        Field = new FieldScene(Layers, Core) { Pictures = pictures };
        Disasters = new DisasterScene(Layers, Core) { Pictures = pictures };
        Incidents = new IncidentScene(Layers, Core, new TextBufferMemory(Core, () => Start.TextBuffer));
        Stations = new StationScene(Layers, Core, pictures);
        Harvest = new HarvestScene(Layers, Core, pictures);
        Trade = new TradeScene(Layers, Core, pictures);
        Extra = new ExtraScene(Layers, Core, pictures);
        FatMike = new FatMikeScene(Layers, Core, pictures);
        Purchase = new PurchaseScene(Layers, Core, pictures);
        RobotShop = new PurchaseShopScene(Layers, Core, pictures);
        RobotField = new BattleFieldScene(Layers);
        Lineup = new LineupScene(Layers, Core);
        Combat = new CombatScene(Layers, Core);
        Ending = new EndingScene(Layers, Core, texts, pictures);
    }

    /// <summary>
    /// Font table of the driver as 0DFD:0158 leaves it: small 5/6 at 5A0h, large 12/14 at 0, digits 5/5 from "/" at 7F8h
    /// (offset in FONTS.PP, rows, advance, first character).
    /// </summary>
    // [APPROX] Checked against the original's table in MenuSceneHarness and by the menu picture; 0158 itself is not ported.
    private static readonly (int Offset, int Height, int Advance, int First)[] DriverFonts =
        [(0x5A0, 5, 6, 0x20), (0, 12, 14, 0x20), (0x7F8, 5, 5, 0x2F)];

    /// <summary>A font of the driver as input of the core's rule page (R6P-1): 16-bit rows, high byte first.</summary>
    private static RuleFont RuleFontOf(byte[] data, (int Offset, int Height, int Advance, int First) f)
    {
        int glyphs = (data.Length - f.Offset) / (2 * f.Height);
        var rows = new ushort[glyphs * f.Height];
        for (int i = 0; i < rows.Length; i++) rows[i] = (ushort)(data[f.Offset + 2 * i] << 8 | data[f.Offset + 2 * i + 1]);
        return new RuleFont(f.Height, f.Advance, f.First, rows);
    }

    /// <summary>
    /// Scene of the end screens (call 19 where the game ends: closing picture, evening, ranking, report 0825:000A(0)); the
    /// core's events reach it while the frame is processed.
    /// </summary>
    public EndingScene Ending { get; }

    /// <summary>The handlers of the calls 4, 9, 11, 16 (round 6), 23 and 24 (round 7) and their inputs.</summary>
    public WeekScreens Screens { get; }

    /// <summary>Scene of the catastrophes (call 4 beyond its guard).</summary>
    public DisasterScene Disasters { get; }

    /// <summary>Scene of the week incidents (call 9); its events are drained after each frame.</summary>
    public IncidentScene Incidents { get; }

    /// <summary>Scene of the stations phase (call 11); the core's calls reach it while the frame is processed.</summary>
    public StationScene Stations { get; }

    /// <summary>Scene of the harvest (call 16); the core's events reach it while the frame is processed.</summary>
    public HarvestScene Harvest { get; }

    /// <summary>
    /// Scene of the trade (call 23); the core's events reach it while the frame is processed and are applied at once (the scene
    /// reads the core's data segment when it applies a request).
    /// </summary>
    public TradeScene Trade { get; }

    /// <summary>Scene of the extra phase (call 24); the core's events reach it while the frame is processed.</summary>
    public ExtraScene Extra { get; }

    /// <summary>
    /// Scene of Fat Mike (call 26) and of the contest (call 30, with its second field round); the core's events reach it while
    /// the frame is processed.
    /// </summary>
    public FatMikeScene FatMike { get; }

    /// <summary>Scene of the purchase (call 29); the core's events reach it while the frame is processed.</summary>
    public PurchaseScene Purchase { get; }

    /// <summary>Scene of the robot purchase 1C68:00A5 (call 18 played).</summary>
    public PurchaseShopScene RobotShop { get; }

    /// <summary>Scene of the battle field 1E7E:0004 (call 18 played).</summary>
    public BattleFieldScene RobotField { get; }

    /// <summary>Scene of the lineup 0535 and the fade-out before the battle field (call 18 played).</summary>
    public LineupScene Lineup { get; }

    /// <summary>Scene of the battle 0EDE:0009 (call 18 with the robot phase played, R11).</summary>
    public CombatScene Combat { get; }

    /// <summary>Call 18 in the core with the battle (robot switch off, <c>originalRobots</c>), else null.</summary>
    public RobotPhaseStep? Robots { get; }

    /// <summary>The ported call steps of the week loop.</summary>
    public WeekSteps Week { get; }

    /// <summary>Scene of the week report (call 3).</summary>
    public ReportScene Report { get; }

    /// <summary>Scene of the planting phase (call 8); the core's field events reach it while the frame is processed.</summary>
    public FieldScene Field { get; }

    /// <summary>
    /// True once the end check (call 19) has ended the game: the end screens run (<see cref="Ending"/>) and the week loop
    /// returns AL = 1 (exit B), after which main goes to its teardown and the program ends (1777:0184 → 018C).
    /// </summary>
    public bool GameOver => Week.End.GameOver;

    /// <summary>
    /// Notice when the week loop halts (null while it runs): the call step that is not ported yet (call 18 without the robot
    /// switch) with its routine and the week.
    /// </summary>
    public string? Halt => Machine.WeekMachine is { Status: PhaseStatus.Blocked } w
        ? Robots is { Halted: true } && w.NextStep == WeekSteps.RobotCall
            ? $"week {w.Week}: call {WeekLoop.Step(w.NextStep)} halted before the battle 0EDE:0009"
            : $"week {w.Week}: call {WeekLoop.Step(w.NextStep)} is not ported yet - halted"
        : null;

    /// <summary>The host's stand-in for the robot phase (call 18) when the robot switch is on, else null.</summary>
    public RobotPhaseSkip? RobotSkip { get; }

    /// <summary>The program's sound control (core): the sound calls of main and the sound requests of the menus.</summary>
    public ProgramSound Sound { get; }

    /// <summary>Key clicks of the typewriter text of the scenes, to <see cref="SoundHost"/> (#262).</summary>
    public TypewriterClicks Clicks { get; }

    /// <summary>The host's end of the sound control (executes the commands; <see cref="HostSound"/> unless given).</summary>
    public ISoundHost SoundHost { get; }

    /// <summary>The name of a music file behind a far pointer into the core's data segment (int 64h function 00h).</summary>
    private string? FileName(ushort segment, ushort offset)
    {
        if (segment != DgroupLayout.Segment) return null;
        var bytes = Core.Bytes;
        int end = Array.IndexOf(bytes, (byte)0, offset);
        return end < 0 ? null : System.Text.Encoding.ASCII.GetString(bytes, offset, end - offset);
    }

    /// <summary>The host's return to the main menu after the end of a game when the menu switch is on, else null.</summary>
    public MenuAfterGameOver? MenuReturn { get; }

    /// <summary>Note for the status line while a deviation switch is on (null when both are off).</summary>
    public string? Deviation => (RobotSkip, MenuReturn) switch
    {
        (null, null) => null,
        (not null, null) => "robot phase skipped (deviation --ohne-roboter)",
        (null, not null) => "back to the menu after the end (deviation, --original-ende turns it off)",
        _ => "robot phase skipped, back to the menu after the end (deviations --ohne-roboter; --original-ende turns the menu off)",
    };

    public Dgroup Core { get; }

    /// <summary>
    /// The core's program machine; after the end of a game with the menu switch on, the machine that goes on at the loop start
    /// (<see cref="MenuAfterGameOver"/>).
    /// </summary>
    public ProgramMachine Machine { get; private set; }

    public ProgramStart Start { get; }

    public MainMenuProgramStep Menu { get; }

    public ModeXDriver Driver { get; }

    public GraphicsLayers Layers { get; }

    public MenuScene Scene { get; }

    /// <summary>Retrace waits of the layers (the scene steps its fades and flips frame by frame instead).</summary>
    public RetraceCounter Retraces { get; } = new();

    /// <summary>Last frame processed (−1 before the first).</summary>
    public long LastFrame => Machine.LastFrame;

    /// <summary>
    /// Display frames up to <paramref name="frame"/>: every frame after <see cref="LastFrame"/> is processed on its own, the
    /// core first (with the keys held now), then the scene steps its fade or flip and draws the menu events of that frame.
    /// A host that skipped frames (short stall) thus gets the same core state and picture as one that presented each frame.
    /// With the computing time on (<see cref="Time"/>) <paramref name="frame"/> counts display frames, and only the frames in
    /// which a retrace wait of the original ends are processed.
    /// </summary>
    public void Frame(long frame, IReadOnlyCollection<byte> held)
    {
        Walk?.See(held);
        BattleEnd?.See(held);
        if (Time is { } time)
        {
            // computing time (#429): display frames, a retrace only where the original's wait ends
            while (time.VideoFrame < frame && Machine.Status != ProgramStatus.Ended)
                if (time.NextFrame()) time.Retrace(() => Retrace(held));
            return;
        }
        while (Machine.LastFrame < frame && Machine.Status != ProgramStatus.Ended) Retrace(held);
    }

    /// <summary>
    /// Computing time of the original (#429), null when off: <see cref="Frame"/> then counts display frames, and a retrace
    /// whose work takes the original longer than a frame is followed by display frames without a retrace
    /// (<see cref="ComputingTime"/>); <see cref="LastFrame"/> keeps counting retraces. Off by default (the frame differential
    /// tests step retrace by retrace); the window host turns it on (<c>HostArguments.CreateProgram</c>).
    /// </summary>
    public ComputingTime? Time { get; private set; }

    /// <summary>
    /// Computing time of the core's game logic (#429): what the core charges goes to the driver's count
    /// (<see cref="ModeXDriver.Instructions"/>), which <see cref="Time"/> turns into frames.
    /// </summary>
    public LogicCost Logic { get; }

    /// <summary>Turns the computing time on (see <see cref="Time"/>); before the first frame only.</summary>
    public ComputingTime UseComputingTime()
    {
        if (LastFrame >= 0) throw new InvalidOperationException("computing time must be chosen before the first frame");
        if (Time is null)
        {
            Time = new ComputingTime(Driver, Layers.Dac);
            if (SoundHost is HostSound sound)
            {
                // the sound ticks with the model's timer interrupts (their lengths are the counts of the game's side, #429)
                sound.Game.CountInterrupts();
                var timer = new TimerTicks();
                long tick = 0;
                Time.TimerTick = () =>
                {
                    sound.Tick(++tick, timer.Tick());
                    return sound.Game.LastInterrupt;
                };
                // the effects from their point in the work on (the shop charges 21A7:0054 where the original queues them)
                sound.Game.Defer = true;
                Logic.SoundIssued = () => sound.Game.EffectPoints.Enqueue(Driver.Instructions);
                Time.RunSound = until =>
                {
                    sound.RunDeferred(until);
                    if (until == long.MaxValue) sound.Game.EffectPoints.Clear();
                };
            }
        }
        return Time;
    }

    /// <summary>True when human players get key controls only (<see cref="UseKeyboardControls"/>).</summary>
    public bool KeyboardControlsOnly { get; private set; }

    /// <summary>
    /// Human players control the game with the keyboard only (<see cref="KeyboardControls"/>, #490). Off by default (the differential tests compare
    /// with the original); the window host turns it on (<c>HostArguments.CreateProgram</c>).
    /// </summary>
    public void UseKeyboardControls()
    {
        KeyboardControlsOnly = true;
        KeyboardControls.Apply(Core, []);
    }

    /// <summary>The keys W, A, S and D of the control "left keys" (<see cref="LeftHandKeys"/>, #501), null when off.</summary>
    public LeftHandKeys? LeftHand { get; private set; }

    /// <summary>
    /// The control "left keys" is steered with W, A, S and D. Off by default as <see cref="UseKeyboardControls"/>; the window host turns it on; before the
    /// first frame only.
    /// </summary>
    public void UseLeftHandKeys()
    {
        if (LastFrame >= 0) throw new InvalidOperationException("the keys must be chosen before the first frame");
        LeftHand = new LeftHandKeys();
    }

    /// <summary>Humans walk in the robot shop only while a key is held (<see cref="WalkWhileHeld"/>, #511), null when off.</summary>
    public WalkWhileHeld? Walk { get; private set; }

    /// <summary>
    /// Humans walk in the robot shop only while left or right is held. Off by default as <see cref="UseKeyboardControls"/>; the window host turns it on;
    /// before the first frame only.
    /// </summary>
    public void UseWalkWhileHeld()
    {
        if (LastFrame >= 0) throw new InvalidOperationException("the walking must be chosen before the first frame");
        Walk = new WalkWhileHeld();
    }

    /// <summary>The robot shop while call 18 is in it, else null.</summary>
    private Core.Robots.Purchase.RobotShop? Shop =>
        Machine.WeekMachine?.NextStep == WeekSteps.RobotCall && Robots is { Parts: [.., (RobotPhasePart.Purchase, _)] } robots ? robots.Purchase.Shop : null;

    /// <summary>K ends the battle when only one robot is left in it (<see cref="EndBattleKey"/>, #517), null when off.</summary>
    public EndBattleKey? BattleEnd { get; private set; }

    /// <summary>
    /// K ends the battle when only one robot is left in it. Off by default as <see cref="UseKeyboardControls"/>; the window host turns it on; before the
    /// first frame only.
    /// </summary>
    public void UseEndBattleKey()
    {
        if (LastFrame >= 0) throw new InvalidOperationException("the key must be chosen before the first frame");
        BattleEnd = new EndBattleKey();
    }

    /// <summary>True while call 18 is in the battle 0EDE:0009.</summary>
    private bool InBattle => Machine.WeekMachine?.NextStep == WeekSteps.RobotCall && Robots is { Parts: [.., (RobotPhasePart.Battle, _)] };

    private HostSound? _menuMusic;

    /// <summary>
    /// The music goes on under the clicks of the menus (<see cref="MenuMusic"/>, #502). Off by default (the differential tests compare with the
    /// original); the window host turns it on. Before the first frame only; nothing without the host's own sound.
    /// </summary>
    public void UseMenuMusic()
    {
        if (LastFrame >= 0) throw new InvalidOperationException("the menu music must be chosen before the first frame");
        _menuMusic = SoundHost as HostSound;
        _menuMusic?.UseMenuMusic();
    }

    /// <summary>Where the program is, for the menu music: between menu and week loop nothing changes, so a piece the program starts for the menu is not anticipated.</summary>
    private void TellMenuMusic(HostSound sound)
    {
        if (Machine.Status is ProgramStatus.InWeek or ProgramStatus.Ended) sound.Menu(MenuMusicState.Off);
        else if (Machine is { Status: ProgramStatus.Waiting, NextStep: ProgramLoop.MainMenu })
            sound.Menu(Core.S16(DgroupLayout.Sound) == 0 ? MenuMusicState.Silent : MenuMusicState.On);
    }

    /// <summary>
    /// True when the program ticks its sound host itself (computing time on with <see cref="HostSound"/>): the host's own timer
    /// then must not tick it (<see cref="HostSound.Tick"/>).
    /// </summary>
    public bool TicksSound => Time?.TimerTick is not null;

    /// <summary>Video memory of the picture on the screen (the frozen picture while the original computes).</summary>
    public ModeXMemory ShownVram => Time?.Vram ?? Driver.Vram;

    /// <summary>CRTC start of the picture on the screen.</summary>
    public ushort ShownDisplayStart => Time?.DisplayStart ?? Driver.DisplayStart;

    /// <summary>DAC of the picture on the screen.</summary>
    public byte[] ShownDac => Time?.Dac ?? Layers.Dac.Registers;

    /// <summary>One retrace: the core first (with the keys held now), then the scene steps its fade or flip and draws the menu events.</summary>
    private void Retrace(IReadOnlyCollection<byte> held)
    {
        // the scenes of the steps with retrace waits step first (a scene not presenting does nothing); the core's events
        // of planting, catastrophes, stations, harvest, trade and extra phase reach them during Advance, those of the
        // week report and the incidents before the first event of a later step in the same frame and after Advance
        // (PlayEarlier)
        int makes = Makes(held);
        var pressed = held;
        if (Walk is { } walk && Shop is { } shop) held = walk.Keys(Core, shop, held, LeftHand is not null);
        if (LeftHand is { } left) held = left.Translate(held, Machine.Status == ProgramStatus.InWeek);
        if (BattleEnd is { } end) held = end.Keys(held); // last: this Esc is no key pressed (DS:115D)
        Field.NextFrame(held);
        Disasters.NextFrame(held);
        Incidents.NextFrame();
        Stations.NextFrame(held);
        Harvest.NextFrame(held);
        Trade.NextFrame(held);
        Extra.NextFrame(held);
        FatMike.NextFrame(held);
        Purchase.NextFrame(held);
        RobotShop.NextFrame(held);
        Lineup.NextFrame(held);
        Combat.NextFrame(held);
        Ending.NextFrame(held);
        Report.NextFrame();
        Machine.Advance(new PhaseTick(Machine.LastFrame + 1, held, makes));
        Walk?.Done(pressed);
        BattleEnd?.Done(Core, InBattle);
        var events = Machine.DrainEvents();
        Machine.DrainWeekEvents();
        Sound.Flush();
        if (MenuReturn?.Continue(Machine, events) is { } next) Machine = next;
        if (_menuMusic is not null) TellMenuMusic(_menuMusic);
        var menuEvents = Menu.DrainEvents();
        if (KeyboardControlsOnly) KeyboardControls.Apply(Core, menuEvents);
        Scene.NextFrame();
        foreach (var e in menuEvents) Scene.Apply(e);
        PlayEarlier();
    }

    private readonly HashSet<byte> _held = [];

    /// <summary>
    /// Makes for the keyboard handler's counter DS:115D: keys held in this frame that were not held in the frame before (the
    /// host sees the keys once per frame). Keys as they are pressed: one that changes its meaning (<see cref="LeftHandKeys"/>) is no new one.
    /// </summary>
    // [APPROX] 27C6:0043 counts every make byte of IRQ 1; the host counts per frame, so two makes of one key within a frame
    // and the typematic repeats of a held key are not counted.
    private int Makes(IReadOnlyCollection<byte> held)
    {
        int makes = held.Count(k => !_held.Contains(k));
        _held.Clear();
        _held.UnionWith(held);
        return makes;
    }

    /// <summary>
    /// Plays the events of the week report (call 3) and of the week incidents (call 9) the core reported since the last time.
    /// The core collects them, the other screen steps report theirs while the core advances; a step that follows call 3 or 9
    /// in the same frame therefore plays the rest of the report or the incidents first, as the original runs them: the last
    /// pass of the wait loop 21FD:0004 returns before the next call starts. After the incidents the last pass still restores
    /// and draws the objects of the field, and only then 1B03:148B gives the objects their save buffers in the atlas (finding
    /// #189: played afterwards, the wait loop saved the window under the rockets of the stations into the picture just loaded
    /// and drew them on the hidden page); after the report its last pass comes before the first outputs of 0609:0004 (call 8)
    /// or 111D:0009 (call 4) (R7E-2, #201).
    /// </summary>
    /// <remarks>
    /// Where it takes effect (R7E-3): the page state for the core (<see cref="WeekScreenInputs.OutputPages"/>), read when the
    /// handler of call 4, 9 or 11 is made, plays them before that step's first event – for the incidents this is what puts
    /// them in front of the stations; and the wrapper of the planting output, the first output after the report in week 0.
    /// The wrappers of the other outputs only guard a step that starts without reading the page state (the harvest, trade
    /// and extra phase never follow call 3 or 9 in the same frame).
    /// </remarks>
    private void PlayEarlier()
    {
        if (Week?.Report.Report is { } report)
            foreach (var e in report.DrainEvents())
            {
                Played?.Invoke(e);
                Report.Apply(e);
            }
        foreach (var e in Screens.DrainIncidentEvents())
        {
            Played?.Invoke(e);
            Incidents.Apply(e);
        }
    }

    /// <summary><paramref name="receiver"/> once the report and incidents reported so far are played (<see cref="PlayEarlier"/>).</summary>
    private T EarlierPlayed<T>(T receiver)
    {
        PlayEarlier();
        return receiver;
    }

    /// <summary>Receiver of a screen step's events: plays the report and incidents first (<see cref="PlayEarlier"/>).</summary>
    private Action<T> Output<T>(Action<T> apply) where T : notnull => e =>
    {
        PlayEarlier();
        Played?.Invoke(e);
        apply(e);
    };

    /// <summary>
    /// Diagnostics: every event of a week step in the order the scenes get it (week report, incidents and the outputs of the
    /// other screen steps; not the menus). Read-only observation for tests of the order (R7E-2); null by default.
    /// </summary>
    public Action<object>? Played { get; set; }

    /// <summary>
    /// [ORIGINAL] 0DFD:0074 (page part) and 0DFD:0132 (flip part) on the layers' data segment: page numbers DS:40DE…40E5 =
    /// 1, 2 (longs), 0B67:0238(40DE[082E], 40DE[0830]), then the first flip 21FD:051F. Afterwards the game draws on the
    /// hidden page and every flip of the menus shows the other page (DS:082E = 1, 0830 = 0, 4516 = 2 at the menu entry).
    /// Without the page numbers 21FD:051F neither shows nor selects a page (finding R4W-1): the host kept showing page 0
    /// while the menus drew their changes on page 1.
    /// </summary>
    // [APPROX] The heap buffers of 0074 (atlas DS:45D6, masks DS:4BC6: host addresses, only their distinct ranges matter to the
    // object layer) and the pointer copies of 0132 (DS:44DE, 45BC) are the host's; the retrace waits of
    // the first flip are counted but take no display frames (the loading picture is not shown, F1 = B).
    internal static void SetUpGamePages(GraphicsLayers layers)
    {
        var ds = layers.Ds;
        void Set32(int at, uint v)
        {
            for (int i = 0; i < 4; i++) ds[at + i] = (byte)(v >> (8 * i));
        }
        uint Page(int index) => BitConverter.ToUInt32(ds, GraphicsLayers.PageNumbers + 4 * index);
        int Index(int at) => (ushort)(ds[at] | ds[at + 1] << 8);

        // heap buffers of the RAM atlas and the masks (0DFD:0074): the object layer 21AF resolves the image, mask and save
        // buffer pointers of the moving objects by these addresses; left at 0000:0000 both overlap and every mask was read
        // from the picture atlas (finding #147: the figures in the planting phase drawn as narrow stripes)
        Set32(GraphicsLayers.AtlasPointer, AtlasBuffer);
        Set32(GraphicsLayers.MaskPointer, MaskBuffer);
        Set32(GraphicsLayers.PageNumbers, 1);
        Set32(GraphicsLayers.PageNumbers + 4, 2);
        layers.SelectPages(Page(Index(GraphicsLayers.DrawPageIndex)), Page(Index(GraphicsLayers.ShownPageIndex)));
        layers.FlipPages(); // [ORIGINAL] 0DFD:0132 – first flip 21FD:051F
    }

    private byte[] Load(string name) => File.ReadAllBytes(Path.Combine(_dir, name));

    private readonly Dictionary<int, IndexedImage> _pictures = [];

    /// <summary>Pixels of picture <paramref name="number"/> (input of the core's rule pages, R6P-1).</summary>
    private IndexedImage Picture(int number)
    {
        if (!_pictures.TryGetValue(number, out var image))
        {
            var vga = VgaImage.Load(Path.Combine(_dir, ResourceTable.Pictures[number].Vga));
            _pictures[number] = image = new IndexedImage(VgaImage.Width, VgaImage.Height, vga.Pixels);
        }
        return image;
    }

    /// <summary>The driver's current font as input of the stations phase (it types into its panel).</summary>
    private TextFont CurrentFont()
    {
        var f = Driver.Fonts[Driver.Font];
        return new TextFont(f.Data, f.Offset, f.Height, f.Advance, f.FirstChar);
    }

    private ImageFileLengths Lengths(int number)
    {
        var (file, unpacked) = ImageFiles.Lengths(number, Load);
        return new ImageFileLengths(file, unpacked);
    }

    /// <summary>
    /// The text buffer of the program start behind its far address: the scenes read the texts there, the layers write the
    /// numbers of the stations phase (2295:0001, an output call of 1B03) into it.
    /// </summary>
    private sealed class TextMemory(ProgramStart start) : IFarMemory
    {
        private int Index(ushort seg, ushort off)
        {
            int i = (seg - TextBufferSegment) * 16 + off - TextBufferOffset;
            var buffer = start.TextBuffer ?? throw new InvalidOperationException("Text buffer read before the program start.");
            if (i < 0 || i >= buffer.Length) throw new InvalidOperationException($"Far read {seg:X4}:{off:X4} outside the text buffer.");
            return i;
        }

        public byte Read(ushort seg, ushort off) => start.TextBuffer![Index(seg, off)];

        public void Write(ushort seg, ushort off, byte value) => start.TextBuffer![Index(seg, off)] = value;
    }

    private sealed class Pictures(string dir) : IPictureSource
    {
        private readonly Dictionary<int, byte[]> _cache = [];

        public byte[] Decrunched(int resource)
        {
            if (!_cache.TryGetValue(resource, out var data))
                _cache[resource] = data = PowerPacker.Decrunch(File.ReadAllBytes(Path.Combine(dir, ResourceTable.Pictures[resource].Vga)));
            return data;
        }
    }
}

/// <summary>
/// Save file of the disk menu (decision F2 = A): SAVEGAME.DAT through <see cref="SaveGame"/> (2336:000A/0539); the joystick
/// calibration always fails, as the host has no joystick (F3 = A): the original without a device waits at every step of
/// 27C6:00E6 for a button and Esc fails it (AX = 1), so the joystick is not chosen (#403).
/// </summary>
/// <remarks>
/// Where the file lives is a deliberate host decision (R12A-3, user 03.12.2026), not original behaviour; its content is unchanged.
/// Saving goes to <c>directory</c> (package: "spielstaende" next to the program), and to <c>fallbackDirectory</c> (per-user folder)
/// if that cannot be created or written. Loading takes the newest file of both; if neither exists, a file in
/// <c>legacyDirectory</c> (the former place, the folder of the original files) is read, never changed or deleted.
/// </remarks>
// [APPROX] Disk changes and DOS errors of the original's disk menu are not modelled; a missing or wrong-sized file fails the load.
public sealed class SaveFileHost(string directory, string? fallbackDirectory = null, string? legacyDirectory = null) : IMenuHost
{
    /// <summary>Name of the save folder next to the program and in the per-user folder.</summary>
    public const string FolderName = "spielstaende";

    /// <summary>Host for the release package: "spielstaende" next to the program, fallback in the user's local application data.</summary>
    public static SaveFileHost ForPackage(string dosDirectory) => new(
        Path.Combine(AppContext.BaseDirectory, FolderName),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TradersRedone", FolderName),
        dosDirectory);

    private static string FileIn(string folder) => Path.Combine(folder, Core.State.SaveGame.FileName);

    private string? Newest()
    {
        string? best = null;
        var bestTime = DateTime.MinValue;
        foreach (var folder in new[] { directory, fallbackDirectory })
        {
            if (folder is null) continue;
            var file = FileIn(folder);
            try
            {
                if (!File.Exists(file)) continue;
                var time = File.GetLastWriteTimeUtc(file);
                if (best is null || time > bestTime) (best, bestTime) = (file, time);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
        return best ?? (legacyDirectory is null || !File.Exists(FileIn(legacyDirectory)) ? null : FileIn(legacyDirectory));
    }

    public bool LoadGame(Dgroup state)
    {
        try
        {
            var file = Newest();
            return file is not null && Core.State.SaveGame.Read(File.ReadAllBytes(file), state);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public bool SaveGame(Dgroup state)
    {
        var data = Core.State.SaveGame.Write(state);
        foreach (var folder in new[] { directory, fallbackDirectory })
        {
            if (folder is null) continue;
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(FileIn(folder), data);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
        return false;
    }

    // [ORIGINAL] 27C6:00E6 – no joystick: no button ever comes (port 201h reads FFh), Esc fails the calibration (returns 1).
    public bool CalibrationFailed(int stick, int step) => true;
}
