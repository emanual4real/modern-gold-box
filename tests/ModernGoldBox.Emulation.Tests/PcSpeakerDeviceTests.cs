using ModernGoldBox.Emulation.Audio.Speaker;

namespace ModernGoldBox.Emulation.Tests;

/// <summary>
/// The speaker as the music drivers program it: control word B6h (channel 2, low then high byte, mode 3), the count
/// at port 42h, and port 61h bits 0 (gate) and 1 (speaker on). A mode 3 count n gives 1,193,182 / n Hz.
/// </summary>
public sealed class PcSpeakerDeviceTests
{
    private const int Rate = 44_100;

    [Fact]
    public void SpeakerOffIsSilent()
    {
        var speaker = new PcSpeakerDevice(Rate);
        Program(speaker, 2_712);

        Assert.All(Render(speaker, 4_000), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void Count2712SoundsAt440Hertz()
    {
        var speaker = new PcSpeakerDevice(Rate);
        Program(speaker, 2_712);
        speaker.Out(0x61, 0x03);

        var samples = Render(speaker, Rate);
        var crossings = 0;
        for (var index = Rate / 10; index < samples.Length; index++)
        {
            if (samples[index - 1] < 0 && samples[index] >= 0)
            {
                crossings++;
            }
        }

        // 1,193,182 / 2,712 = 440.0 Hz, counted over the last 0.9 s.
        Assert.InRange(crossings, 394, 398);
    }

    [Fact]
    public void CountOneIsAnInaudibleRest()
    {
        // The speaker driver loads a count of 1 for silence (MIDI.DAX block 5, offset 3FCh).
        var speaker = new PcSpeakerDevice(Rate);
        Program(speaker, 1);
        speaker.Out(0x61, 0x03);
        Render(speaker, Rate / 2);

        // A 1.19 MHz tone averaged over 27-clock sample windows leaves a residue below -50 dB of the ±10,000 tone.
        Assert.All(Render(speaker, 1_000), sample => Assert.InRange(sample, -50, 50));
    }

    [Fact]
    public void PortSixtyOneReadsBackItsLowBits()
    {
        var speaker = new PcSpeakerDevice(Rate);

        speaker.Out(0x61, 0x4E);

        Assert.Equal(0x0E, speaker.In(0x61) & 0x0F);
    }

    [Fact]
    public void ChannelZeroControlWordsAreIgnored()
    {
        var speaker = new PcSpeakerDevice(Rate);
        Program(speaker, 2_712);
        speaker.Out(0x43, 0x36);
        speaker.Out(0x61, 0x03);

        Assert.Contains(Render(speaker, 1_000), sample => sample < -1_000);
    }

    private static void Program(PcSpeakerDevice speaker, int count)
    {
        speaker.Out(0x43, 0xB6);
        speaker.Out(0x42, (byte)count);
        speaker.Out(0x42, (byte)(count >> 8));
    }

    private static short[] Render(PcSpeakerDevice speaker, int count)
    {
        var samples = new short[count];
        for (var index = 0; index < count; index++)
        {
            samples[index] = speaker.Generate();
        }

        return samples;
    }
}
