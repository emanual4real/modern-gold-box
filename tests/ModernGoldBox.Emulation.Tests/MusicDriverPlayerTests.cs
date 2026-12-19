using ModernGoldBox.Emulation.Audio;

namespace ModernGoldBox.Emulation.Tests;

/// <summary>
/// The player ticks the driver at the SndLoad timer rate, 1,193,182 / 5555h = 54.62 Hz (sndload.asm:44-48), measured
/// in device samples. The synthetic driver writes one byte to port 389h on each tick while it plays.
/// </summary>
public sealed class MusicDriverPlayerTests
{
    [Fact]
    public void TheDriverTicksFiftyFourOrFiftyFiveTimesASecond()
    {
        var device = new CountingDevice(sampleRate: 10_000);
        var player = new MusicDriverPlayer(ResidentSoundDriverTests.SyntheticDriver, device, outputSampleRate: 10_000);
        player.Play(new byte[200]);

        player.Render(new short[10_000]);

        Assert.InRange(device.DataWrites, 54, 55);
    }

    [Fact]
    public void StopEndsTheTicksThatWrite()
    {
        var device = new CountingDevice(sampleRate: 10_000);
        var player = new MusicDriverPlayer(ResidentSoundDriverTests.SyntheticDriver, device, outputSampleRate: 10_000);
        player.Play(new byte[200]);
        player.Render(new short[5_000]);
        var before = device.DataWrites;

        player.Stop();
        player.Render(new short[5_000]);

        Assert.Equal(before, device.DataWrites);
    }

    [Fact]
    public void OutputIsResampledFromTheDeviceRate()
    {
        var device = new CountingDevice(sampleRate: 20_000);
        var player = new MusicDriverPlayer(ResidentSoundDriverTests.SyntheticDriver, device, outputSampleRate: 10_000);

        player.Render(new short[10_000]);

        Assert.InRange(device.Generated, 19_999, 20_001);
    }

    private sealed class CountingDevice(double sampleRate) : IMusicDevice
    {
        public double SampleRate { get; } = sampleRate;

        public int DataWrites { get; private set; }

        public int Generated { get; private set; }

        public byte In(ushort port) => 0;

        public void Out(ushort port, byte value)
        {
            if (port == 0x389)
            {
                DataWrites++;
            }
        }

        public short Generate()
        {
            Generated++;
            return 0;
        }
    }
}
