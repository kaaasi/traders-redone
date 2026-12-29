#:property PublishAot=false
#:property RestorePackagesWithLockFile=false
#:property BuiltInComInteropSupport=true
// WASAPI loopback recorder (default render device, shared mode, no admin rights).
// Usage: loopback <out.wav> <stop-file> [max-seconds]. Ends when the stop file appears, after max-seconds (default 3600,
// so a caller that died leaves no recorder behind) or when the device fails; the WAV header is complete in all three
// cases and the JSON says which one it was ("ended_by"). Silence gaps (no render stream) are padded from the QPC position, so the
// sample position stays equal to time. A JSON side file holds the UTC epoch of sample 0 and capture discontinuities.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

string wav = args[0], stop = args[1];
double maxSeconds = args.Length > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 3600;
var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
Check(enumerator.GetDefaultAudioEndpoint(0, 0, out var device));
var iidClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
Check(device.Activate(ref iidClient, 23, IntPtr.Zero, out var o));
var client = (IAudioClient)o;
Check(client.GetMixFormat(out var pFormat));
int channels = Marshal.ReadInt16(pFormat, 2);
int rate = Marshal.ReadInt32(pFormat, 4);
int align = Marshal.ReadInt16(pFormat, 12);
int bits = Marshal.ReadInt16(pFormat, 14);
try
{
    Check(client.Initialize(0, 0x00020000, 10_000_000, 0, pFormat, IntPtr.Zero));
}
finally
{
    Marshal.FreeCoTaskMem(pFormat); // GetMixFormat allocates it for the caller; Initialize keeps its own copy
}
var iidCapture = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
Check(client.GetService(ref iidCapture, out var c));
var capture = (IAudioCaptureClient)c;

using var file = new FileStream(wav, FileMode.Create);
using var w = new BinaryWriter(file);
w.Write("RIFF"u8); w.Write(0u); w.Write("WAVE"u8); w.Write("fmt "u8); w.Write(16);
w.Write((short)(bits == 32 ? 3 : 1)); w.Write((short)channels); w.Write(rate); w.Write(rate * align);
w.Write((short)align); w.Write((short)bits); w.Write("data"u8); w.Write(0u);
// both length fields of a WAV file are 32 bit unsigned; stop one minute short of the limit
long maxFrames = Math.Min((long)Math.Min(maxSeconds * rate, long.MaxValue / 2), (uint.MaxValue - 36L) / align - 60L * rate);

// QPC position of the packets is in 100 ns units of the performance counter
double Now100ns() => Stopwatch.GetTimestamp() * 1e7 / Stopwatch.Frequency;
double start = Now100ns();
double startEpoch = (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
long frames = 0, padded = 0;
var breaks = new List<string>();
Check(client.Start());
var buffer = new byte[0];
var silence = new byte[rate * align];

void PadTo(long target)
{
    while (frames < target)
    {
        int n = (int)Math.Min(target - frames, rate);
        w.Write(silence, 0, n * align);
        frames += n;
        padded += n;
    }
}

string endedBy = "stop";
bool timedOut = false;
try
{
    while (!File.Exists(stop) && !(timedOut = (Now100ns() - start) / 1e7 >= maxSeconds || frames >= maxFrames))
    {
        Thread.Sleep(10);
        Check(capture.GetNextPacketSize(out var size));
        while (size > 0)
        {
            Check(capture.GetBuffer(out var data, out var count, out var flags, out _, out var qpc));
            long at = (long)Math.Round((qpc - start) / 1e7 * rate);
            if (at - frames > rate / 50) PadTo(at);              // gap > 20 ms: nothing was rendered
            if ((flags & 1) != 0 && frames > 0)
                breaks.Add((frames / (double)rate).ToString("F3", CultureInfo.InvariantCulture));
            int bytes = (int)count * align;
            if (buffer.Length < bytes) buffer = new byte[bytes];
            if ((flags & 2) != 0) Array.Clear(buffer, 0, bytes);
            else Marshal.Copy(data, buffer, 0, bytes);
            w.Write(buffer, 0, bytes);
            frames += count;
            Check(capture.ReleaseBuffer(count));
            Check(capture.GetNextPacketSize(out size));
        }
    }
    if (timedOut) endedBy = "timeout";
    PadTo(Math.Min((long)((Now100ns() - start) / 1e7 * rate) - rate / 50, maxFrames));
    client.Stop();
}
catch (Exception e) when (e is COMException or InvalidCastException or ArgumentException)
{
    endedBy = "error"; // e.g. the output device was removed: keep what was recorded
    Console.Error.WriteLine($"loopback: {e.Message}");
    Environment.ExitCode = 1;
}
finally
{
    w.Flush();
    long length = file.Length;
    file.Position = 4; w.Write((uint)(length - 8));
    file.Position = 40; w.Write((uint)(length - 44));
}
File.WriteAllText(wav + ".json", string.Create(CultureInfo.InvariantCulture,
    $"{{\"start_epoch\": {startEpoch:F6}, \"rate\": {rate}, \"channels\": {channels}, \"bits\": {bits}, \"seconds\": {frames / (double)rate:F3}, \"padded_seconds\": {padded / (double)rate:F3}, \"discontinuities_s\": [{string.Join(", ", breaks)}], \"ended_by\": \"{endedBy}\"}}"));

static void Check(int hr) => Marshal.ThrowExceptionForHR(hr);

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MMDeviceEnumerator { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}

[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient
{
    [PreserveSig] int Initialize(int shareMode, int streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr session);
    [PreserveSig] int GetBufferSize(out uint frames);
    [PreserveSig] int GetStreamLatency(out long latency);
    [PreserveSig] int GetCurrentPadding(out uint padding);
    [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
    [PreserveSig] int GetMixFormat(out IntPtr format);
    [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    [PreserveSig] int Reset();
    [PreserveSig] int SetEventHandle(IntPtr handle);
    [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}

[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioCaptureClient
{
    [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
    [PreserveSig] int ReleaseBuffer(uint frames);
    [PreserveSig] int GetNextPacketSize(out uint frames);
}
