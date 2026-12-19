using ModernGoldBox.Emulation.Audio.Cms;

namespace ModernGoldBox.Emulation.Tests;

/// <summary>
/// The CMS card as the game's driver (MIDI.DAX block 1) programs it: an SAA1099 register number to the chip's
/// address port (221h or 223h), then its value to the data port (220h or 222h). Frequency N and octave O sound
/// 7,159,090 × 2^O / (512 × (511 − N)) Hz.
/// </summary>
public sealed class CmsDeviceTests
{
    private const int Rate = 44_100;

    [Fact]
    public void PowerOnIsSilent()
    {
        var card = new CmsDevice(Rate);

        Assert.All(Render(card, 2_000), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void Frequency3AtOctave4SoundsAt440Hertz()
    {
        var card = new CmsDevice(Rate);
        Tone(card, chip: 0, channel: 0, frequency: 3, octave: 4, amplitude: 0xFF);

        // 7,159,090 × 16 / (512 × 508) = 440.4 Hz, counted over the last 0.9 s.
        Assert.InRange(RisingCrossings(Render(card, Rate)), 394, 398);
    }

    [Fact]
    public void TheSecondChipAnswersAt222hAnd223h()
    {
        var card = new CmsDevice(Rate);
        Tone(card, chip: 1, channel: 5, frequency: 3, octave: 4, amplitude: 0xFF);

        Assert.InRange(RisingCrossings(Render(card, Rate)), 394, 398);
    }

    [Fact]
    public void ZeroAmplitudeIsSilent()
    {
        var card = new CmsDevice(Rate);
        Tone(card, chip: 0, channel: 2, frequency: 3, octave: 4, amplitude: 0x00);

        Assert.All(Render(card, 2_000), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void OneSideIsHalfAsLoudInTheMonoMix()
    {
        var both = new CmsDevice(Rate);
        Tone(both, chip: 0, channel: 0, frequency: 3, octave: 4, amplitude: 0xFF);
        var left = new CmsDevice(Rate);
        Tone(left, chip: 0, channel: 0, frequency: 3, octave: 4, amplitude: 0x0F);

        var ratio = Rms(Render(left, Rate)[(Rate / 2)..]) / Rms(Render(both, Rate)[(Rate / 2)..]);

        Assert.InRange(ratio, 0.49, 0.51);
    }

    [Fact]
    public void TheResetBitHoldsEveryChannel()
    {
        var card = new CmsDevice(Rate);
        Tone(card, chip: 0, channel: 0, frequency: 3, octave: 4, amplitude: 0xFF);
        Write(card, chip: 0, register: 0x1C, value: 0x03);
        Render(card, Rate / 2);

        Assert.All(Render(card, 1_000), sample => Assert.InRange(sample, -20, 20));
    }

    [Fact]
    public void NoiseSoundsAndRepeatsFromPowerOn()
    {
        var first = new CmsDevice(Rate);
        var second = new CmsDevice(Rate);
        foreach (var card in new[] { first, second })
        {
            Write(card, chip: 0, register: 0x1C, value: 0x01);
            Write(card, chip: 0, register: 0x00, value: 0xFF);
            Write(card, chip: 0, register: 0x16, value: 0x00);
            Write(card, chip: 0, register: 0x15, value: 0x01);
        }

        var samples = Render(first, 4_000);

        Assert.Contains(samples, sample => Math.Abs((int)sample) > 500);
        Assert.Equal(samples, Render(second, 4_000));
    }

    [Fact]
    public void AZeroEnvelopeSilencesItsThreeChannels()
    {
        var card = new CmsDevice(Rate);
        Tone(card, chip: 0, channel: 0, frequency: 3, octave: 4, amplitude: 0xFF);
        // Envelope generator 0 on, mode 0 (zero amplitude), clocked by channel 1, which runs at its power-on setting.
        Write(card, chip: 0, register: 0x18, value: 0x80);
        Render(card, Rate / 2);

        Assert.All(Render(card, 1_000), sample => Assert.InRange(sample, -20, 20));
    }

    [Fact]
    public void OtherPortsAreIgnored()
    {
        var card = new CmsDevice(Rate);
        card.Out(0x388, 0x1C);
        card.Out(0x224, 0x01);

        Assert.All(Render(card, 2_000), sample => Assert.Equal(0, sample));
        Assert.Equal(0xFF, card.In(0x221));
    }

    private static void Tone(CmsDevice card, int chip, int channel, int frequency, int octave, byte amplitude)
    {
        Write(card, chip, 0x1C, 0x01);
        Write(card, chip, (byte)channel, amplitude);
        Write(card, chip, (byte)(0x08 + channel), (byte)frequency);
        Write(card, chip, (byte)(0x10 + (channel / 2)), (byte)(channel % 2 == 0 ? octave : octave << 4));
        Write(card, chip, 0x14, (byte)(1 << channel));
    }

    private static void Write(CmsDevice card, int chip, byte register, byte value)
    {
        var data = (ushort)(CmsDevice.DefaultBasePort + (chip * 2));
        card.Out((ushort)(data + 1), register);
        card.Out(data, value);
    }

    private static short[] Render(CmsDevice card, int count)
    {
        var samples = new short[count];
        for (var index = 0; index < count; index++)
        {
            samples[index] = card.Generate();
        }

        return samples;
    }

    private static int RisingCrossings(short[] samples)
    {
        var crossings = 0;
        for (var index = Rate / 10; index < samples.Length; index++)
        {
            if (samples[index - 1] < 0 && samples[index] >= 0)
            {
                crossings++;
            }
        }

        return crossings;
    }

    private static double Rms(short[] samples) =>
        Math.Sqrt(samples.Average(sample => (double)sample * sample));
}
