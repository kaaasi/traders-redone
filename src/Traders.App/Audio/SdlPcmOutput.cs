using System.Reflection;
using System.Runtime.InteropServices;

namespace Traders.App.Audio;

/// <summary>
/// SDL2 audio device as <see cref="IPcmOutput"/> (fix ton-sdl2, #379): 16-bit signed little-endian mono PCM at
/// <see cref="SampleRate"/>, queued with <c>SDL_QueueAudio</c> (no callback) from the audio thread (<see cref="AudioThread"/>, #475). SDL locks the device
/// in these calls, so opening here and queueing there needs no lock of our own; only closing must wait for the thread. SDL2 converts to the
/// device's own format and rate if they differ, so the format is the same on every platform. SDL2 is the library MonoGame
/// DesktopGL already ships and loads for window and input; the host no longer uses MonoGame's audio classes, so OpenAL Soft
/// is neither loaded nor shipped.
/// </summary>
public sealed class SdlPcmOutput : IPcmOutput
{
    /// <summary>Output rate of the host in Hz.</summary>
    public const int DefaultSampleRate = 44_100;

    /// <summary>
    /// Samples of the device's own buffer asked for (SDL rounds to its needs, <see cref="DeviceSamples"/>); about 5.8 ms at
    /// 44.1 kHz. 512 before fix ton-latenz (#447): every period of it is in the delay of a write twice (the period SDL takes at
    /// once from the queue and the one the device plays).
    /// </summary>
    public const ushort RequestedDeviceSamples = 256;

    private readonly uint _device;
    private byte[] _bytes = [];
    private bool _disposed;

    /// <summary>
    /// Opens an SDL2 audio device and starts it. <paramref name="device"/> is SDL's device name (null: the default device);
    /// <paramref name="driver"/> chooses SDL's audio driver (null: SDL's choice, or the environment variable SDL_AUDIODRIVER).
    /// Throws <see cref="InvalidOperationException"/> when SDL2 has no device, <see cref="DllNotFoundException"/> without SDL2.
    /// </summary>
    public SdlPcmOutput(int sampleRate, string? device = null, string? driver = null)
    {
        if (driver is not null) Sdl.SDL_SetHint(Sdl.HintAudioDriver, driver);
        try
        {
            if (Sdl.SDL_InitSubSystem(Sdl.InitAudio) != 0) throw new InvalidOperationException($"SDL_InitSubSystem: {Sdl.Error()}");
        }
        finally
        {
            if (driver is not null) Sdl.SDL_ResetHint(Sdl.HintAudioDriver);
        }

        var desired = new Sdl.AudioSpec
        {
            Freq = sampleRate,
            Format = Sdl.AudioS16Lsb,
            Channels = 1,
            Samples = RequestedDeviceSamples,
        };
        _device = Sdl.SDL_OpenAudioDevice(device, 0, ref desired, out var obtained, 0);
        if (_device == 0)
        {
            string error = Sdl.Error();
            Sdl.SDL_QuitSubSystem(Sdl.InitAudio);
            throw new InvalidOperationException($"SDL_OpenAudioDevice: {error}");
        }
        SampleRate = sampleRate;
        Frequency = obtained.Freq;
        Channels = obtained.Channels;
        Format = obtained.Format;
        Driver = Sdl.CurrentDriver();
        DeviceSamples = obtained.Samples > 0 ? obtained.Samples : RequestedDeviceSamples;
        Sdl.SDL_PauseAudioDevice(_device, 0);
    }

    /// <summary>Opens the device as the constructor does; null, with a line in <paramref name="log"/>, when there is none or no SDL2.</summary>
    public static SdlPcmOutput? TryOpen(int sampleRate, TextWriter? log = null, string? driver = null, string? device = null)
    {
        try
        {
            var output = new SdlPcmOutput(sampleRate, device, driver);
            log?.WriteLine($"Ton: SDL2 ({output.Driver}), {sampleRate} Hz mono, Gerätepuffer {output.DeviceSamples} Samples");
            return output;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException
                                      or TypeInitializationException or InvalidOperationException or PlatformNotSupportedException)
        {
            log?.WriteLine($"Ton: kein Tongerät ({e.GetType().Name}: {e.Message}) – weiter ohne Ton");
            return null;
        }
    }

    /// <summary>The text of the clipboard (SDL's, as the library is bound here; for the bug report's Ctrl+V), "" without one.</summary>
    public static string ClipboardText()
    {
        try
        {
            return Sdl.ClipboardText();
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or TypeInitializationException)
        {
            return "";
        }
    }

    /// <summary>
    /// The keys held now by their place on the keyboard (SDL's, as the library is bound here; for <see cref="Input.HeldKeys.Now"/>). SDL keeps this state
    /// up to date while MonoGame's loop fetches the events, and clears it when the window loses the keyboard.
    /// </summary>
    public static IReadOnlyCollection<Input.KeyPosition> HeldKeys()
    {
        var held = new List<Input.KeyPosition>();
        IntPtr state = Sdl.SDL_GetKeyboardState(out int keys);
        for (int k = 0; k < keys; k++)
            if (Marshal.ReadByte(state, k) != 0) held.Add((Input.KeyPosition)k);
        return held;
    }

    public int SampleRate { get; }

    /// <summary>Sample rate of the device as opened (SDL converts if it differs from <see cref="SampleRate"/>; not allowed to here).</summary>
    public int Frequency { get; }

    /// <summary>Channels of the device as opened (1: mono).</summary>
    public int Channels { get; }

    /// <summary>SDL sample format of the device as opened (0x8010: signed 16-bit little-endian).</summary>
    public ushort Format { get; }

    /// <summary>SDL's audio driver in use (e.g. pulseaudio, alsa, wasapi, disk).</summary>
    public string Driver { get; }

    /// <summary>Samples per period of the device as opened (SDL's obtained.samples; SDL's audio thread takes this many at once).</summary>
    public int DeviceSamples { get; }

    /// <summary>Samples still in SDL's queue (SDL_GetQueuedAudioSize; the device's own buffer not counted).</summary>
    public int QueuedSamples => (int)(Sdl.SDL_GetQueuedAudioSize(_device) / 2);

    public void Submit(ReadOnlySpan<short> samples)
    {
        int n = samples.Length * 2;
        if (n == 0) return;
        if (_bytes.Length < n) _bytes = new byte[n];
        for (int i = 0; i < samples.Length; i++)
        {
            _bytes[2 * i] = (byte)samples[i];
            _bytes[2 * i + 1] = (byte)(samples[i] >> 8);
        }
        if (Sdl.SDL_QueueAudio(_device, _bytes, (uint)n) != 0) throw new InvalidOperationException($"SDL_QueueAudio: {Sdl.Error()}");
    }

    /// <summary>
    /// Locks SDL's audio thread out, empties the queue and fills it with what <paramref name="replacement"/> makes of the number of samples
    /// that were in it. SDL's lock may be taken again by the same thread, as the queue's own functions do.
    /// </summary>
    public void Replace(Func<int, short[]> replacement)
    {
        Sdl.SDL_LockAudioDevice(_device);
        try
        {
            var samples = replacement(QueuedSamples);
            Sdl.SDL_ClearQueuedAudio(_device);
            Submit(samples);
        }
        finally
        {
            Sdl.SDL_UnlockAudioDevice(_device);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Sdl.SDL_CloseAudioDevice(_device);
        Sdl.SDL_QuitSubSystem(Sdl.InitAudio);
    }

    /// <summary>The few SDL2 audio functions the host needs (SDL 2.0.4+, <c>SDL_ResetHint</c> 2.24+).</summary>
    private static class Sdl
    {
        private const string Library = "SDL2";
        public const uint InitAudio = 0x10;
        public const ushort AudioS16Lsb = 0x8010;
        public const string HintAudioDriver = "SDL_AUDIODRIVER";

        static Sdl() => NativeLibrary.SetDllImportResolver(typeof(Sdl).Assembly, Resolve);

        /// <summary>SDL_AudioSpec.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct AudioSpec
        {
            public int Freq;
            public ushort Format;
            public byte Channels;
            public byte Silence;
            public ushort Samples;
            public ushort Padding;
            public uint Size;
            public IntPtr Callback;
            public IntPtr UserData;
        }

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int SDL_InitSubSystem(uint flags);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SDL_QuitSubSystem(uint flags);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SDL_SetHint([MarshalAs(UnmanagedType.LPUTF8Str)] string name,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SDL_ResetHint([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern uint SDL_OpenAudioDevice([MarshalAs(UnmanagedType.LPUTF8Str)] string? device, int isCapture,
            ref AudioSpec desired, out AudioSpec obtained, int allowedChanges);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SDL_PauseAudioDevice(uint device, int pauseOn);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int SDL_QueueAudio(uint device, byte[] data, uint length);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern uint SDL_GetQueuedAudioSize(uint device);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SDL_ClearQueuedAudio(uint device);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SDL_LockAudioDevice(uint device);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SDL_UnlockAudioDevice(uint device);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SDL_CloseAudioDevice(uint device);

        /// <summary>One byte per scancode, 1 = held; the memory is SDL's.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr SDL_GetKeyboardState(out int keys);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetClipboardText();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_free(IntPtr memory);

        public static string ClipboardText()
        {
            var text = SDL_GetClipboardText();
            if (text == IntPtr.Zero) return "";
            try
            {
                return Marshal.PtrToStringUTF8(text) ?? "";
            }
            finally
            {
                SDL_free(text);
            }
        }

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetError();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetCurrentAudioDriver();

        public static string Error() => Marshal.PtrToStringUTF8(SDL_GetError()) ?? "";

        public static string CurrentDriver() => Marshal.PtrToStringUTF8(SDL_GetCurrentAudioDriver()) ?? "";

        /// <summary>The file name MonoGame DesktopGL ships SDL2 under on this platform.</summary>
        private static string FileName =>
            OperatingSystem.IsWindows() ? "SDL2.dll" : OperatingSystem.IsMacOS() ? "libSDL2-2.0.0.dylib" : "libSDL2-2.0.so.0";

        /// <summary>
        /// Finds SDL2 where MonoGame's own loader does: the app's native assets (deps.json), the app directory, its
        /// runtimes/&lt;rid&gt;/native folder, then the system. A library already loaded by MonoGame is found again, not loaded twice.
        /// </summary>
        private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? path)
        {
            if (name != Library) return IntPtr.Zero;
            string file = FileName;
            if (NativeLibrary.TryLoad(file, assembly, path, out var handle)) return handle;
            string arch = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
            string rid = OperatingSystem.IsWindows() ? $"win-{arch}" : OperatingSystem.IsMacOS() ? "osx" : $"linux-{arch}";
            foreach (string candidate in new[]
                     {
                         Path.Combine(AppContext.BaseDirectory, file),
                         Path.Combine(AppContext.BaseDirectory, "runtimes", rid, "native", file),
                     })
                if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out handle)) return handle;
            return NativeLibrary.TryLoad(file, out handle) ? handle : IntPtr.Zero;
        }
    }
}
