namespace ModernGoldBox.Emulation.Audio.Cms;

/// <summary>
/// One Philips SAA1099: six square-wave channels with stereo four-bit amplitudes, two noise generators and two
/// envelope generators, programmed through an address register and a data register.
/// </summary>
/// <remarks>
/// <para>
/// Registers: 00h-05h channel amplitudes (left in bits 0-3, right in bits 4-7); 08h-0Dh channel frequencies;
/// 10h-12h octaves (two channels each, bits 0-2 and 4-6); 14h tone enables and 15h noise enables (bits 0-5);
/// 16h noise settings (generator 0 in bits 0-1, generator 1 in bits 4-5); 18h-19h envelope generators; 1Ch bit 0
/// sound enable and bit 1 reset.
/// </para>
/// <para>
/// A channel with frequency N and octave O sounds clock × 2^O / (512 × (511 − N)) Hz, so it flips every
/// (511 − N) × 2^(8 − O) clocks. Noise generator 0 feeds channels 0-2 and generator 1 channels 3-5; each shifts an
/// 18-bit register every 256, 512 or 1,024 clocks, or on every flip of channel 0 or 3. Envelope generator 0 shapes
/// channels 0-2 and generator 1 channels 3-5, stepping on every flip of channel 1 or 4, or on each write of
/// address 18h or 19h when set to the external clock.
/// </para>
/// <para>
/// The datasheet leaves several details open, and those follow MAME's SAA1099 model (saa1099.cpp, by Juergen
/// Buchmueller and Manuel Abadia): a noise bit adds minus half the channel's amplitude, the envelope runs steps
/// 0-63 and then repeats 32-63, the noise polynomial is x^18 + x^11 + x, and a 1Ch write with bit 1 set restarts
/// every channel low.
/// </para>
/// </remarks>
internal sealed class Saa1099
{
    private static readonly byte[][] Envelopes = BuildEnvelopes();

    private readonly int[] amplitudeLeft = new int[6];
    private readonly int[] amplitudeRight = new int[6];
    private readonly int[] frequency = new int[6];
    private readonly int[] octave = new int[6];
    private readonly bool[] toneEnabled = new bool[6];
    private readonly bool[] noiseEnabled = new bool[6];
    private readonly bool[] high = new bool[6];
    private readonly int[] toneCounter = new int[6];
    private readonly int[] envelopeLeft = [16, 16, 16, 16, 16, 16];
    private readonly int[] envelopeRight = [16, 16, 16, 16, 16, 16];

    private readonly int[] noiseMode = new int[2];
    private readonly int[] noiseCounter = new int[2];
    private readonly int[] noise = [0x3FFFF, 0x3FFFF];

    private readonly byte[] envelopeControl = new byte[2];
    private readonly int[] envelopeStep = new int[2];

    private int selected;
    private bool soundEnabled;
    private bool reset;

    public void WriteAddress(byte value)
    {
        selected = value & 0x1F;
        if (selected is 0x18 or 0x19)
        {
            for (var generator = 0; generator < 2; generator++)
            {
                if ((envelopeControl[generator] & 0x20) != 0)
                {
                    ClockEnvelope(generator);
                }
            }
        }
    }

    public void WriteData(byte value)
    {
        switch (selected)
        {
            case <= 0x05:
                amplitudeLeft[selected] = value & 0x0F;
                amplitudeRight[selected] = value >> 4;
                break;
            case >= 0x08 and <= 0x0D:
                frequency[selected - 0x08] = value;
                break;
            case >= 0x10 and <= 0x12:
                var pair = (selected - 0x10) * 2;
                octave[pair] = value & 0x07;
                octave[pair + 1] = (value >> 4) & 0x07;
                break;
            case 0x14:
                for (var channel = 0; channel < 6; channel++)
                {
                    toneEnabled[channel] = (value & (1 << channel)) != 0;
                }
                break;
            case 0x15:
                for (var channel = 0; channel < 6; channel++)
                {
                    noiseEnabled[channel] = (value & (1 << channel)) != 0;
                }
                break;
            case 0x16:
                noiseMode[0] = value & 0x03;
                noiseMode[1] = (value >> 4) & 0x03;
                break;
            case 0x18 or 0x19:
                var envelope = selected - 0x18;
                envelopeControl[envelope] = value;
                envelopeStep[envelope] = 0;
                // MAME leaves a disabled envelope's old levels until its next
                // clock; here they go back to full at once.
                if ((value & 0x80) == 0)
                {
                    SetEnvelope(envelope, 16, 16);
                }
                break;
            case 0x1C:
                soundEnabled = (value & 0x01) != 0;
                reset = (value & 0x02) != 0;
                if (reset)
                {
                    Array.Clear(high);
                    Array.Clear(toneCounter);
                }
                break;
        }
    }

    /// <summary>Advances the chip by a number of master clocks.</summary>
    public void Step(int clocks)
    {
        // A set reset bit holds every channel.
        if (reset)
        {
            return;
        }

        for (var channel = 0; channel < 6; channel++)
        {
            toneCounter[channel] -= clocks;
            while (toneCounter[channel] <= 0)
            {
                toneCounter[channel] += (511 - frequency[channel]) << (8 - octave[channel]);
                high[channel] = !high[channel];
                if (channel is 1 or 4 && (envelopeControl[channel / 3] & 0x20) == 0)
                {
                    ClockEnvelope(channel / 3);
                }
                if (channel is 0 or 3 && noiseMode[channel / 3] == 3)
                {
                    ShiftNoise(channel / 3);
                }
            }
        }

        for (var generator = 0; generator < 2; generator++)
        {
            if (noiseMode[generator] == 3)
            {
                continue;
            }
            noiseCounter[generator] -= clocks;
            while (noiseCounter[generator] <= 0)
            {
                noiseCounter[generator] += 256 << noiseMode[generator];
                ShiftNoise(generator);
            }
        }
    }

    /// <summary>The chip's output now, left plus right, where one channel at full amplitude is 15/16.</summary>
    public double Output()
    {
        if (!soundEnabled)
        {
            return 0;
        }

        var sum = 0.0;
        for (var channel = 0; channel < 6; channel++)
        {
            var left = amplitudeLeft[channel] * envelopeLeft[channel] / 256.0;
            var right = amplitudeRight[channel] * envelopeRight[channel] / 256.0;
            if (noiseEnabled[channel] && (noise[channel / 3] & 1) != 0)
            {
                sum -= (left + right) / 2;
            }
            if (toneEnabled[channel] && high[channel])
            {
                sum += left + right;
            }
        }

        return sum;
    }

    private void ShiftNoise(int generator)
    {
        var value = noise[generator];
        var feedback = ((value & 0x20000) == 0) != ((value & 0x00400) == 0);
        noise[generator] = ((value << 1) | (feedback ? 1 : 0)) & 0x3FFFF;
    }

    private void ClockEnvelope(int generator)
    {
        var control = envelopeControl[generator];
        if ((control & 0x80) == 0)
        {
            SetEnvelope(generator, 16, 16);
            return;
        }

        // Steps 0-63, then 32-63 again.
        var step = envelopeStep[generator] = ((envelopeStep[generator] + 1) & 0x3F) | (envelopeStep[generator] & 0x20);
        var level = Envelopes[(control >> 1) & 0x07][step];
        // Bit 4 selects three-bit resolution.
        var mask = (control & 0x10) != 0 ? 0x0E : 0x0F;
        // Bit 0 inverts the right channel's envelope.
        var right = (control & 0x01) != 0 ? 15 - level : level;
        SetEnvelope(generator, level & mask, right & mask);
    }

    private void SetEnvelope(int generator, int left, int right)
    {
        for (var channel = generator * 3; channel < (generator * 3) + 3; channel++)
        {
            envelopeLeft[channel] = left;
            envelopeRight[channel] = right;
        }
    }

    private static byte[][] BuildEnvelopes()
    {
        var up = Enumerable.Range(0, 16).Select(level => (byte)level).ToArray();
        var down = up.Reverse().ToArray();
        var silence = new byte[16];
        var full = Enumerable.Repeat((byte)15, 16).ToArray();
        byte[] Join(params byte[][] parts) => parts.SelectMany(part => part).ToArray();
        return
        [
            Join(silence, silence, silence, silence),
            Join(full, full, full, full),
            Join(down, silence, silence, silence),
            Join(down, down, down, down),
            Join(up, down, silence, silence),
            Join(up, down, up, down),
            Join(up, silence, silence, silence),
            Join(up, up, up, up),
        ];
    }
}
