using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Traders.App.Audio;
using Traders.App.BugReport;
using Traders.App.Deviations;
using Traders.App.Input;
using Traders.App.Rendering;
using Traders.App.Timing;
using Traders.Vga;

namespace Traders.App;

/// <summary>Start options of the host window.</summary>
public sealed record HostOptions
{
    /// <summary>Integer scale of the 320 × 200 picture in the initial window.</summary>
    public int Scale { get; init; } = 3;

    /// <summary>Stretch to 4:3 like a CRT (pixels 1.2 times as high as wide) instead of square pixels.</summary>
    public bool AspectCorrection { get; init; }

    /// <summary>Exit after this many frames (manual smoke test); null = run until the window is closed.</summary>
    public long? MaxFrames { get; init; }

    /// <summary>The keys and controls of the original (<c>--original-tasten</c>, #490, #501): Enter does not fire, Q, A, Z and X by place are the left keys, all control types in the menu.</summary>
    public bool OriginalKeys { get; init; }

    /// <summary>The command line as given, for the bug report.</summary>
    public string CommandLine { get; init; } = "";
}

/// <summary>
/// Desktop host: counts timer ticks and frames from host time, turns key presses into scancode bytes for the key-state table
/// and, with a <see cref="ProgramHost"/>, hands every frame with the held keys to the core's program machine (R4) and shows
/// the page the scene drew. Without one (no original files) it shows the message of <see cref="OriginalFilesStart"/> and starts the game once a folder
/// dropped on the window has them (#503). Everything that does not need the window –
/// clock, program, sound – is in <see cref="HostLoop"/>, the bug report of F12 (#486) in <see cref="BugReportControl"/>; here is only
/// what MonoGame calls and gives.
/// </summary>
public sealed class HostGame : Game
{
    /// <summary>Longest host interval taken over in one update; longer stalls are dropped.</summary>
    // [APPROX] Like lost timer interrupts on a busy PC: after a stall (window moved, debugger) the host does not
    // catch up on more than a quarter second of ticks and frames.
    public static readonly TimeSpan MaxStep = TimeSpan.FromSeconds(0.25);

    private readonly GraphicsDeviceManager _graphics;
    private readonly HostOptions _options;
    private readonly uint[] _pixels = new uint[FramePresenter.Width * FramePresenter.Height];
    private SpriteBatch _batch = null!;
    private Texture2D _texture = null!;

    private readonly OriginalFilesStart _start;
    private ShownPicture _message;
    private IReadOnlyList<string>? _dropped;
    private Canvas? _messageCanvas;

    // the game that runs, or the message without one; another one after a drop
    private ProgramHost? _program;
    private HostKeyboard _keyboard;
    private bool _haltReported;
    private HostLoop _loop;
    private BugReportControl _report;
    private readonly RecentLines _messages = new(500, Console.Out, () => $"{DateTime.Now:HH:mm:ss.fff} ");
    private string _soundDevice = "kein Tongerät";
    private Texture2D? _reportTexture;

    public HostGame(HostOptions options, OriginalFilesStart start)
    {
        _options = options;
        _start = start;
        _program = start.Begin();
        _message = start.Picture();
        (_keyboard, _loop, _report) = Connect(_program);
        AppDomain.CurrentDomain.FirstChanceException += KeepException;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = FramePresenter.Width * options.Scale,
            PreferredBackBufferHeight = (int)(FramePresenter.Height * options.Scale * (options.AspectCorrection ? 1.2 : 1.0)),
            SynchronizeWithVerticalRetrace = true,
        };
        IsFixedTimeStep = false;
        Window.AllowUserResizing = true;
        Window.Title = $"Traders Redone {HostArguments.ShortVersionText}";
        Window.TextInput += (_, e) => _report.Type(e.Character);
        // comes while MonoGame fetches the events, before an update; the next update looks at it
        Window.FileDrop += (_, e) => _dropped = e.Files;
    }

    /// <summary>Keyboard, clock with sound, and bug report for <paramref name="program"/> or, without one, for the message.</summary>
    private (HostKeyboard, HostLoop, BugReportControl) Connect(ProgramHost? program)
    {
        var recorder = new BugReportRecorder(() => Shown, _messages);
        var loop = new HostLoop(program, TimeProvider.System, OpenSound, _messages, SoundLog.FromEnvironment(Console.Out)) { Recorder = recorder };
        return (new HostKeyboard(_options), loop,
            new BugReportControl(loop, program, recorder, Surroundings, ReportStore.ForPackage(), SdlPcmOutput.ClipboardText, () => DateTime.Now));
    }

    /// <summary>Something was dropped on the message: starts the game if the original files are there. A running game takes nothing.</summary>
    private void Drop(IReadOnlyList<string> paths)
    {
        if (_program is not null || _report.Window is not null) return;
        _program = _start.Drop(paths);
        ShowMessageAnew();
        if (_program is null) return;
        _loop.Dispose();
        (_keyboard, _loop, _report) = Connect(_program);
        LoadLoop();
    }

    private void ShowMessageAnew()
    {
        _messageCanvas = null;
        _message = _start.Picture();
    }

    /// <summary>Sound and music of the game; with files that cannot be used the message comes back.</summary>
    private void LoadLoop()
    {
        try
        {
            _loop.Load();
            if (_program is not null) _start.Runs();
        }
        catch (Exception e) when (_program is not null)
        {
            _start.Fail(e);
            ShowMessageAnew();
            _loop.Dispose();
            _program = null;
            (_keyboard, _loop, _report) = Connect(null);
            _loop.Load();
        }
    }

    private SdlPcmOutput? OpenSound()
    {
        var output = SdlPcmOutput.TryOpen(SdlPcmOutput.DefaultSampleRate, _messages);
        if (output is not null) _soundDevice = $"SDL2 ({output.Driver}), {output.SampleRate} Hz mono, Gerätepuffer {output.DeviceSamples} Samples";
        return output;
    }

    /// <summary>Every exception of the program, also one that is caught, for the bug report.</summary>
    private void KeepException(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e) =>
        _messages.Keep($"Ausnahme {e.Exception.GetType().FullName}: {e.Exception.Message.ReplaceLineEndings(" ")} {e.Exception.StackTrace?.ReplaceLineEndings(" ").Trim()}");

    /// <summary>The picture on the screen: with the computing time the one of the retrace before while the original computes.</summary>
    private ShownPicture Shown => _program is null ? _message : new(_program.ShownVram, _program.ShownDisplayStart, _program.ShownDac);

    private ReportSurroundings Surroundings() => new(HostArguments.VersionText, HostArguments.CommitText, _options.CommandLine,
        $"{System.Runtime.InteropServices.RuntimeInformation.OSDescription} ({System.Runtime.InteropServices.RuntimeInformation.OSArchitecture})",
        $"Fenster {GraphicsDevice.Viewport.Width} × {GraphicsDevice.Viewport.Height}, Bildschirm {GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Width} × {GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Height}{(_options.AspectCorrection ? ", 4:3" : "")}",
        _soundDevice + (_loop.Audio?.State.Error is { } error ? $", Fehler: {error}" : ""), Privacy.Here());

    protected override void LoadContent()
    {
        LoadLoop();
        _batch = new SpriteBatch(GraphicsDevice);
        _texture = new Texture2D(GraphicsDevice, FramePresenter.Width, FramePresenter.Height, false, SurfaceFormat.Color);
    }

    protected override void Update(GameTime gameTime)
    {
        if (_dropped is { } dropped)
        {
            _dropped = null;
            Drop(dropped);
        }
        _report.Update(IsActive, HeldKeys.Now(), gameTime.ElapsedGameTime, pressed => _loop.Update(gameTime.ElapsedGameTime, _keyboard.Update(pressed)));
        if (_program?.Machine.Status == Traders.Core.Phases.ProgramStatus.Ended) Exit();

        if (_program?.Halt is { } notice && !_haltReported)
        {
            _haltReported = true;
            _messages.WriteLine($"Traders: {notice}");
        }
        Window.Title = _program is null
            ? $"Traders Redone {HostArguments.ShortVersionText} – Originaldateien fehlen"
            : _program.Halt is { } halt
                ? $"Traders Redone {HostArguments.ShortVersionText} – {halt}"
                : $"Traders Redone {HostArguments.ShortVersionText}"
                  + (_program.Deviation is { } deviation ? $" – {deviation}" : "");
        if (_options.MaxFrames is long max && _loop.Clock.Frames >= max) Exit();
        base.Update(gameTime);
    }

    protected override void UnloadContent()
    {
        _loop.Dispose();
        base.UnloadContent();
    }

    /// <summary>Ends the audio thread before the base class shuts SDL down, also when the content was never unloaded.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _loop.Dispose();
            AppDomain.CurrentDomain.FirstChanceException -= KeepException;
        }
        base.Dispose(disposing);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(samplerState: SamplerState.PointClamp);
        if (_program is null) DrawMessage();
        else
        {
            var shown = Shown;
            FramePresenter.Present(shown.Vram, shown.DisplayStart, shown.Dac, _pixels);
            _texture.SetData(_pixels);
            _batch.Draw(_texture, Viewport(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height, _options.AspectCorrection),
                Color.White);
        }
        if (_report.Window is { } window) DrawReport(window);
        else if (_program?.BattleEnd is { Offered: true }) DrawHint();
        _batch.End();
        base.Draw(gameTime);
    }

    /// <summary>The bug report window over the held picture.</summary>
    private void DrawReport(ReportWindow window)
    {
        int width = GraphicsDevice.Viewport.Width, height = GraphicsDevice.Viewport.Height;
        DrawCanvas(window.Draw(width, height), ReportWindow.Scale(width, height), ref _reportTexture);
    }

    private Canvas? _hint;
    private Texture2D? _hintTexture;

    /// <summary>The hint of <see cref="EndBattleKey"/> over the picture; the picture itself, and so a bug report, is without it (#517).</summary>
    private void DrawHint()
    {
        var (x, y, scale) = EndBattleKey.Place(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
        DrawCanvas(_hint ??= EndBattleKey.Draw(), scale, ref _hintTexture, x, y);
    }

    private (int Width, int Height, int Scale) _messageSize;
    private Texture2D? _messageTexture;

    /// <summary>What to do without the original files; made anew only when the window or the message has changed.</summary>
    private void DrawMessage()
    {
        int width = GraphicsDevice.Viewport.Width, height = GraphicsDevice.Viewport.Height;
        if (_messageCanvas is null || (_messageSize.Width, _messageSize.Height) != (width, height))
        {
            _messageCanvas = _start.Draw(width, height, out int scale);
            _messageSize = (width, height, scale);
        }
        DrawCanvas(_messageCanvas, _messageSize.Scale, ref _messageTexture);
    }

    private void DrawCanvas(Canvas canvas, int scale, ref Texture2D? texture, int x = 0, int y = 0)
    {
        if (texture is null || texture.Width != canvas.Width || texture.Height != canvas.Height)
        {
            texture?.Dispose();
            texture = new Texture2D(GraphicsDevice, canvas.Width, canvas.Height, false, SurfaceFormat.Color);
        }
        texture.SetData(canvas.Pixels);
        _batch.Draw(texture, new Rectangle(x, y, canvas.Width * scale, canvas.Height * scale), Color.White);
    }

    /// <summary>
    /// Last frame the program has to have processed when the host clock stands at <paramref name="clock"/>: frames are
    /// numbered from 0, so after <see cref="HostClock.Frames"/> completed frames it is the one before (−1 before the first).
    /// <see cref="HostLoop.Update"/> hands it to <see cref="ProgramHost.Frame"/>, which catches up frame by frame (issue #158).
    /// </summary>
    public static long TargetFrame(HostClock clock) => clock.Frames - 1;

    /// <summary>
    /// Largest rectangle for the picture inside a window of the given size, centred: integer multiples of 320 × 200
    /// when the window allows at least 1×, with aspect correction the largest 4:3 rectangle.
    /// </summary>
    public static Rectangle Viewport(int windowWidth, int windowHeight, bool aspectCorrection)
    {
        int w, h;
        if (aspectCorrection)
        {
            w = Math.Min(windowWidth, windowHeight * 4 / 3);
            h = w * 3 / 4;
        }
        else
        {
            int s = Math.Max(1, Math.Min(windowWidth / FramePresenter.Width, windowHeight / FramePresenter.Height));
            w = FramePresenter.Width * s;
            h = FramePresenter.Height * s;
        }
        return new Rectangle((windowWidth - w) / 2, (windowHeight - h) / 2, w, h);
    }
}
