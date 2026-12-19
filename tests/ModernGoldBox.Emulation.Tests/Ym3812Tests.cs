using ModernGoldBox.Emulation.Audio.Opl;

namespace ModernGoldBox.Emulation.Tests;

/// <summary>
/// The YM3812 port, checked against the OPL2's documented behaviour as ymfm models it: frequency is
/// fnum * rate / 2^(20 - block), release decays to silence, waveform select needs register 01h bit 5, and the DAC
/// keeps a 3.10 floating-point value.
/// </summary>
public sealed class Ym3812Tests
{
    [Fact]
    public void PowerOnIsSilent()
    {
        var chip = new Ym3812();

        Assert.All(Render(chip, 2_000), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void Fnum580AtBlock4SoundsAt440Hertz()
    {
        var chip = new Ym3812();
        KeyOnTone(chip, release: 0);

        var samples = Render(chip, (int)chip.SampleRate);
        var crossings = 0;
        for (var index = 1; index < samples.Length; index++)
        {
            if (samples[index - 1] < 0 && samples[index] >= 0)
            {
                crossings++;
            }
        }

        // 580 * 49,715.9 / 2^16 = 440.0 Hz.
        Assert.InRange(crossings, 437, 443);
    }

    [Fact]
    public void KeyOffWithFastReleaseFallsSilent()
    {
        var chip = new Ym3812();
        KeyOnTone(chip, release: 15);
        Render(chip, 1_000);

        chip.Write(0xB0, 0x12);
        Render(chip, 2_000);

        Assert.All(Render(chip, 1_000), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void WaveformSelectNeedsTheEnableBit()
    {
        var plain = new Ym3812();
        plain.Write(0xE3, 0x01);
        KeyOnTone(plain, release: 0);
        var enabled = new Ym3812();
        enabled.Write(0x01, 0x20);
        enabled.Write(0xE3, 0x01);
        KeyOnTone(enabled, release: 0);

        Assert.True(Render(plain, 4_000).Min() < -1_000);
        Assert.True(Render(enabled, 4_000).Min() >= 0);
    }

    [Theory]
    [InlineData(100, 100)]
    [InlineData(0x1234, 0x1230)]
    [InlineData(-0x1234, -0x1240)]
    [InlineData(40_000, 32_767)]
    [InlineData(-40_000, -32_768)]
    public void TheDacKeepsTenBitsOfMantissa(int input, int expected)
    {
        Assert.Equal(expected, Ym3812.RoundTripFloatingPoint(input));
    }

    [Fact]
    public void AdLibPortsSelectThenWriteARegister()
    {
        var chip = new Ym3812();
        var ports = new AdLibPortBus(chip);
        ports.Out(0x388, 0x23);
        ports.Out(0x389, 0x01);
        ports.Out(0x388, 0x43);
        ports.Out(0x389, 0x00);
        ports.Out(0x388, 0x63);
        ports.Out(0x389, 0xF0);
        ports.Out(0x388, 0x40);
        ports.Out(0x389, 0x3F);
        ports.Out(0x388, 0xA0);
        ports.Out(0x389, 0x44);
        ports.Out(0x388, 0xB0);
        ports.Out(0x389, 0x32);

        Assert.Equal(0x06, ports.In(0x388));
        Assert.Contains(Render(chip, 1_000), sample => sample != 0);
    }

    private static void KeyOnTone(Ym3812 chip, int release)
    {
        chip.Write(0x20, 0x01);
        chip.Write(0x40, 0x3F);
        chip.Write(0x23, 0x01);
        chip.Write(0x43, 0x00);
        chip.Write(0x63, 0xF0);
        chip.Write(0x83, (byte)release);
        chip.Write(0xA0, 0x44);
        chip.Write(0xB0, 0x32);
    }

    private static short[] Render(Ym3812 chip, int count)
    {
        var samples = new short[count];
        for (var index = 0; index < count; index++)
        {
            samples[index] = chip.Generate();
        }

        return samples;
    }
}
