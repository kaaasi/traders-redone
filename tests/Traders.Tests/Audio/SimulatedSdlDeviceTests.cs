namespace Traders.Tests.Audio;

/// <summary>The device model the sound tests rest on (<see cref="SimulatedSdlDevice"/>).</summary>
public class SimulatedSdlDeviceTests
{
    private const int Rate = 44_100, Chunk = 256, Period = 441;

    /// <summary>
    /// A device that pulls in bursts as SDL2 over WASAPI does (Windows measurement #447 of 21.12.2026: 0–4 periods of 256 between two
    /// updates of 16.6 ms): between two updates of 1/60 s it takes 1–4 chunks (two at a WASAPI wake-up, now and then one), with
    /// updates of 1/120 s in between also none; on average 441 samples per 10 ms.
    /// </summary>
    [Fact]
    public void Wasapi_device_takes_whole_chunks_in_bursts()
    {
        var device = new SimulatedSdlDevice(Rate, Chunk, Period);
        var block = new short[8192];
        var taken = new List<int>();
        double wall = 0;
        long before = 0;
        device.Submit(block);
        for (int n = 0; n < 600; n++)
        {
            wall += n % 5 == 0 ? 1.0 / 120 : 1.0 / 60;
            device.Advance(wall);
            long pulled = device.Submitted - device.QueuedSamples;
            taken.Add((int)(pulled - before));
            before = pulled;
            if (device.QueuedSamples < 4096) device.Submit(block);
        }
        Assert.All(taken, t => Assert.Equal(0, t % Chunk));
        Assert.Equal(4 * Chunk, taken.Max());
        Assert.Contains(0, taken);
        Assert.Equal(0, device.Underruns);
        Assert.InRange((double)before / wall, Rate - Period / wall, Rate + 2 * Chunk / wall);
    }
}
