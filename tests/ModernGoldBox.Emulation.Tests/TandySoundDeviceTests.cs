using ModernGoldBox.Emulation.Audio.Tandy;

namespace ModernGoldBox.Emulation.Tests;

/// <summary>
/// The SN76496 as the Tandy drivers program it at port C0h: a latch byte (bit 7 set) with the register in bits 6-4 and
/// four data bits, then for a tone count a data byte with its upper six bits. A count N sounds 3,579,545 / (32 N) Hz.
/// </summary>
public sealed class TandySoundDeviceTests
{
    private const int Rate = 44_100;

    [Fact]
    public void PowerOnIsSilent()
    {
        var chip = new TandySoundDevice(Rate);

        Assert.All(Render(chip, 2_000), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void Count254SoundsAt440Hertz()
    {
        var chip = new TandySoundDevice(Rate);
        Tone(chip, channel: 0, count: 254, attenuation: 0);

        var samples = Render(chip, Rate);
        var crossings = 0;
        for (var index = Rate / 10; index < samples.Length; index++)
        {
            if (samples[index - 1] < 0 && samples[index] >= 0)
            {
                crossings++;
            }
        }

        // 3,579,545 / (32 × 254) = 440.4 Hz, counted over the last 0.9 s.
        Assert.InRange(crossings, 394, 398);
    }

    [Fact]
    public void EachAttenuationStepIsTwoDecibels()
    {
        var loud = new TandySoundDevice(Rate);
        Tone(loud, channel: 1, count: 254, attenuation: 0);
        var quiet = new TandySoundDevice(Rate);
        Tone(quiet, channel: 1, count: 254, attenuation: 1);

        var ratio = Rms(Render(quiet, Rate)[(Rate / 2)..]) / Rms(Render(loud, Rate)[(Rate / 2)..]);

        Assert.InRange(ratio, 0.79, 0.80);
    }

    [Fact]
    public void AttenuationFifteenIsOff()
    {
        var chip = new TandySoundDevice(Rate);
        Tone(chip, channel: 2, count: 254, attenuation: 15);

        Assert.All(Render(chip, 2_000), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void ADataByteAfterAToneLatchSetsTheCountsUpperSixBits()
    {
        var chip = new TandySoundDevice(Rate);
        chip.Out(TandySoundDevice.Port, 0x90);
        // Latch tone 0 with low bits 0Ch, then the data byte 0Fh: (0Fh << 4) | 0Ch = 0FCh, 252.
        chip.Out(TandySoundDevice.Port, 0x8C);
        chip.Out(TandySoundDevice.Port, 0x0F);

        var samples = Render(chip, Rate);
        var crossings = 0;
        for (var index = Rate / 10; index < samples.Length; index++)
        {
            if (samples[index - 1] < 0 && samples[index] >= 0)
            {
                crossings++;
            }
        }

        // 3,579,545 / (32 × 252) = 443.9 Hz, counted over the last 0.9 s.
        Assert.InRange(crossings, 397, 402);
    }

    [Fact]
    public void ADataByteAfterAnAttenuationLatchSetsTheAttenuation()
    {
        var chip = new TandySoundDevice(Rate);
        Tone(chip, channel: 0, count: 254, attenuation: 0);
        chip.Out(TandySoundDevice.Port, 0x0F);
        Render(chip, Rate / 2);

        Assert.All(Render(chip, 1_000), sample => Assert.InRange(sample, -50, 50));
    }

    [Fact]
    public void WhiteNoiseSoundsAndRepeatsFromItsRestart()
    {
        var first = new TandySoundDevice(Rate);
        var second = new TandySoundDevice(Rate);
        foreach (var chip in new[] { first, second })
        {
            chip.Out(TandySoundDevice.Port, 0xE4);
            chip.Out(TandySoundDevice.Port, 0xF0);
        }

        var samples = Render(first, 4_000);

        Assert.Contains(samples, sample => Math.Abs((int)sample) > 1_000);
        Assert.Equal(samples, Render(second, 4_000));
    }

    // MAME sn76496.cpp, NCR 8496: the shift register restarts only when the noise type changes. The drivers write the register on
    // every tick, and the noise goes on through it.
    [Fact]
    public void RewritingTheSameNoiseTypeDoesNotRestartTheNoise()
    {
        var chip = new TandySoundDevice(Rate);
        chip.Out(TandySoundDevice.Port, 0xE6);
        chip.Out(TandySoundDevice.Port, 0xF0);
        var samples = new short[Rate / 10];
        for (var index = 0; index < samples.Length; index++)
        {
            // About 237 writes a second.
            if (index % 186 == 0)
            {
                chip.Out(TandySoundDevice.Port, 0xE6);
            }
            samples[index] = chip.Generate();
        }

        Assert.True(Rms(samples[(Rate / 20)..]) > 1_000);
    }

    [Fact]
    public void OtherPortsAreIgnored()
    {
        var chip = new TandySoundDevice(Rate);
        chip.Out(0x61, 0x90);
        chip.Out(0x388, 0x90);

        Assert.All(Render(chip, 2_000), sample => Assert.Equal(0, sample));
        Assert.Equal(0xFF, chip.In(TandySoundDevice.Port));
    }

    private static void Tone(TandySoundDevice chip, int channel, int count, int attenuation)
    {
        chip.Out(TandySoundDevice.Port, (byte)(0x80 | (channel << 5) | (count & 0x0F)));
        chip.Out(TandySoundDevice.Port, (byte)(count >> 4));
        chip.Out(TandySoundDevice.Port, (byte)(0x90 | (channel << 5) | attenuation));
    }

    private static short[] Render(TandySoundDevice chip, int count)
    {
        var samples = new short[count];
        for (var index = 0; index < count; index++)
        {
            samples[index] = chip.Generate();
        }

        return samples;
    }

    private static double Rms(short[] samples) =>
        Math.Sqrt(samples.Average(sample => (double)sample * sample));
}
