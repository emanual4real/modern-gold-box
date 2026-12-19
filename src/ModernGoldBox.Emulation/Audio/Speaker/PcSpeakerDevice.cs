namespace ModernGoldBox.Emulation.Audio.Speaker;

/// <summary>
/// The PC speaker as the music drivers and the sound-effect player drive it: PIT channel 2 (control port 43h, count port 42h) and the speaker
/// bits of port 61h. Bit 0 gates the counter and bit 1 connects its output to the speaker.
/// </summary>
/// <remarks>
/// Each output sample is the fraction of the sample period the speaker line is high, so tones above the output's
/// Nyquist rate average out instead of aliasing; the speaker drivers use a count of 1 as an inaudible rest. A
/// one-pole high-pass filter at about 20 Hz then removes the constant part of the signal, as the speaker cone does.
/// Only mode 3 (square wave) produces a tone; in any other mode the counter output is treated as staying high.
/// A new count takes effect at once rather than at the end of the current half-cycle.
/// </remarks>
public sealed class PcSpeakerDevice : IMusicDevice
{
    public const ushort CounterPort = 0x42;
    public const ushort ControlPort = 0x43;
    public const ushort SpeakerPort = 0x61;

    /// <summary>Peak-to-peak output is this value, so a square wave swings about ±10,000 as the game's effects do.</summary>
    public const double DefaultAmplitude = 20_000;

    private const double PitClockHertz = ResidentSoundDriver.PitClockHertz;
    private const double HighPassHertz = 20;

    private readonly double clocksPerSample;
    private readonly double amplitude;
    private readonly double highPass;

    private byte speakerBits;
    private int accessMode = 3;
    private int counterMode = 3;
    private bool expectHighByte;
    private int pendingLowByte;
    private bool counting;
    private int period = 0x10000;
    private double phase;
    private double previousInput;
    private double previousOutput;

    public PcSpeakerDevice(int sampleRate, double amplitude = DefaultAmplitude)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        SampleRate = sampleRate;
        this.amplitude = amplitude;
        clocksPerSample = PitClockHertz / sampleRate;
        highPass = 1 - (2 * Math.PI * HighPassHertz / sampleRate);
    }

    public double SampleRate { get; }

    public byte In(ushort port) =>
        port == SpeakerPort
            ? (byte)((speakerBits & 0x0F) | (OutputHigh ? 0x20 : 0x00))
            : (byte)0xFF;

    public void Out(ushort port, byte value)
    {
        switch (port)
        {
            case ControlPort:
                WriteControl(value);
                return;
            case CounterPort:
                WriteCount(value);
                return;
            case SpeakerPort:
                if ((value & 0x01) != 0 && (speakerBits & 0x01) == 0)
                {
                    // A rising gate restarts the count in mode 3.
                    phase = 0;
                }

                speakerBits = value;
                return;
        }
    }

    public short Generate()
    {
        double input;
        if ((speakerBits & 0x02) == 0)
        {
            input = 0;
        }
        else if (!Toggling)
        {
            input = 1;
        }
        else
        {
            input = HighTime(phase + clocksPerSample) - HighTime(phase);
            input /= clocksPerSample;
            phase = (phase + clocksPerSample) % period;
        }

        var output = input - previousInput + (highPass * previousOutput);
        previousInput = input;
        previousOutput = output;
        return (short)Math.Clamp(Math.Round(output * amplitude), short.MinValue, short.MaxValue);
    }

    private bool Toggling => counting && counterMode == 3 && (speakerBits & 0x01) != 0;

    private bool OutputHigh => !Toggling || phase < period / 2.0;

    private void WriteControl(byte value)
    {
        // Unimplemented: channels 0 and 1, and the latch, read-back and BCD forms of the control word. The speaker
        // drivers program only channel 2, in binary.
        if (value >> 6 != 2)
        {
            return;
        }

        var access = (value >> 4) & 0x03;
        if (access == 0)
        {
            return;
        }

        accessMode = access;
        counterMode = (value >> 1) & 0x07;
        if (counterMode >= 6)
        {
            counterMode -= 4;
        }

        expectHighByte = false;
        counting = false;
        phase = 0;
    }

    private void WriteCount(byte value)
    {
        int count;
        switch (accessMode)
        {
            case 1:
                count = value;
                break;
            case 2:
                count = value << 8;
                break;
            default:
                if (!expectHighByte)
                {
                    pendingLowByte = value;
                    expectHighByte = true;
                    return;
                }

                expectHighByte = false;
                count = pendingLowByte | (value << 8);
                break;
        }

        period = count == 0 ? 0x10000 : count;
        if (!counting)
        {
            counting = true;
            phase = 0;
        }
        else
        {
            phase %= period;
        }
    }

    /// <summary>PIT clocks the output has been high from phase 0 up to position, over whole and partial cycles.</summary>
    private double HighTime(double position)
    {
        var half = period / 2.0;
        var cycles = Math.Floor(position / period);
        return (cycles * half) + Math.Min(position - (cycles * period), half);
    }
}
