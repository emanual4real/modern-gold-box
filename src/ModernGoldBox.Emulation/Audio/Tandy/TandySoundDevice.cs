namespace ModernGoldBox.Emulation.Audio.Tandy;

/// <summary>
/// The Tandy 1000's sound chip, a Texas Instruments SN76496, at port C0h: three square-wave tone channels and a noise
/// channel, each with a four-bit attenuation in 2 dB steps.
/// </summary>
/// <remarks>
/// <para>
/// The chip runs from the 3,579,545 Hz colour-burst clock divided by 16. A tone channel's 10-bit count N flips its
/// output every N of those steps, giving 3,579,545 / (32 N) Hz. The noise channel shifts a linear-feedback register
/// every 32, 64 or 128 steps, or each full cycle of tone channel 3, and sounds its low bit.
/// </para>
/// <para>
/// A write with bit 7 set latches a register (bits 6-4: channel × 2, plus 1 for attenuation) and sets its low four
/// bits; a write with bit 7 clear sets bits 4-9 of a latched tone count, or the low four bits of a latched
/// attenuation or noise register. A noise register write restarts the shift register only when it changes between
/// periodic and white noise, as on the NCR 8496 and PSSJ-3 of later Tandy 1000s (MAME sn76496.cpp, "ncr style") and
/// so in DOSBox. The SN76496 restarts it on every write, and the drivers here write it on every tick, which would
/// silence their noise after a click.
/// </para>
/// <para>
/// Each output sample averages the chip's output over the sample period, so tones above the output's Nyquist rate do
/// not alias, then a one-pole high-pass filter at about 20 Hz removes the constant part of the signal, as the
/// coupling capacitor between the chip and the amplifier does. The noise register's length and taps, and a count of 0
/// meaning 1024, follow MAME's SN76496 model (sn76496.cpp: feedback mask 10000h, taps 04h and 08h) rather than a
/// measurement of a Tandy 1000.
/// </para>
/// </remarks>
public sealed class TandySoundDevice : IMusicDevice
{
    public const ushort Port = 0xC0;

    /// <summary>The colour-burst clock the Tandy 1000 feeds the chip.</summary>
    public const double ClockHertz = 3_579_545;

    /// <summary>The rate of the chip's internal counter steps, the clock over 16.</summary>
    public const double StepHertz = ClockHertz / 16;

    /// <summary>
    /// One channel at full volume swings this much from silence; after the high-pass filter a square wave swings about
    /// half of it either side of zero. Four channels at full volume, in phase, stay inside 16 bits.
    /// </summary>
    public const double DefaultChannelAmplitude = 8_000;

    private const int FeedbackMask = 0x10000;
    private const int WhiteNoiseTap1 = 0x04;
    private const int WhiteNoiseTap2 = 0x08;
    private const double HighPassHertz = 20;

    private readonly double stepsPerSample;
    private readonly double highPass;
    private readonly double[] volumes = new double[16];

    private readonly int[] registers = new int[8];
    private readonly int[] counters = new int[4];
    private readonly bool[] outputs = new bool[4];
    private int latched;
    private int shiftRegister = FeedbackMask;
    private bool toneThreeWasHigh;
    private double stepPosition;
    private double previousInput;
    private double previousOutput;

    public TandySoundDevice(int sampleRate, double channelAmplitude = DefaultChannelAmplitude)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        SampleRate = sampleRate;
        stepsPerSample = StepHertz / sampleRate;
        highPass = 1 - (2 * Math.PI * HighPassHertz / sampleRate);

        // 2 dB per attenuation step; 15 is off.
        var level = channelAmplitude;
        for (var index = 0; index < 15; index++)
        {
            volumes[index] = level;
            level /= Math.Pow(10, 2.0 / 20);
        }

        volumes[15] = 0;

        // Power-on state: every channel attenuated fully.
        registers[1] = registers[3] = registers[5] = registers[7] = 0x0F;
        outputs[3] = (shiftRegister & 1) != 0;
    }

    public double SampleRate { get; }

    /// <summary>The chip is write-only.</summary>
    public byte In(ushort port) => 0xFF;

    public void Out(ushort port, byte value)
    {
        if (port != Port)
        {
            return;
        }

        var white = (registers[6] & 0x04) != 0;
        int register;
        if ((value & 0x80) != 0)
        {
            register = (value >> 4) & 0x07;
            latched = register;
            registers[register] = (registers[register] & 0x3F0) | (value & 0x0F);
        }
        else
        {
            register = latched;
            registers[register] = register is 0 or 2 or 4
                ? (registers[register] & 0x0F) | ((value & 0x3F) << 4)
                : (registers[register] & 0x3F0) | (value & 0x0F);
        }

        if (register == 6 && white != ((registers[6] & 0x04) != 0))
        {
            shiftRegister = FeedbackMask;
            outputs[3] = (shiftRegister & 1) != 0;
            counters[3] = NoisePeriod;
        }
    }

    public short Generate()
    {
        var sum = 0.0;
        var remaining = stepsPerSample;
        while (remaining > 0)
        {
            var take = Math.Min(remaining, 1 - stepPosition);
            sum += Mix() * take;
            stepPosition += take;
            remaining -= take;
            if (stepPosition >= 1)
            {
                stepPosition = 0;
                Step();
            }
        }

        var input = sum / stepsPerSample;
        var output = input - previousInput + (highPass * previousOutput);
        previousInput = input;
        previousOutput = output;
        return (short)Math.Clamp(Math.Round(output), short.MinValue, short.MaxValue);
    }

    private int NoisePeriod => (registers[6] & 0x03) switch
    {
        0 => 32,
        1 => 64,
        2 => 128,
        // Rate 3 follows tone channel 3: one shift per full cycle of its square wave.
        _ => 0,
    };

    private double Mix()
    {
        var sum = 0.0;
        for (var channel = 0; channel < 4; channel++)
        {
            if (outputs[channel])
            {
                sum += volumes[registers[(channel * 2) + 1] & 0x0F];
            }
        }

        return sum;
    }

    private void Step()
    {
        for (var channel = 0; channel < 3; channel++)
        {
            if (--counters[channel] > 0)
            {
                continue;
            }

            var count = registers[channel * 2] & 0x3FF;
            counters[channel] = count == 0 ? 0x400 : count;
            outputs[channel] = !outputs[channel];
        }

        var toneThreeHigh = outputs[2];
        if ((registers[6] & 0x03) == 3)
        {
            if (toneThreeHigh && !toneThreeWasHigh)
            {
                ShiftNoise();
            }
        }
        else if (--counters[3] <= 0)
        {
            counters[3] = NoisePeriod;
            ShiftNoise();
        }

        toneThreeWasHigh = toneThreeHigh;
    }

    private void ShiftNoise()
    {
        // Bit 2 of the noise register picks white noise (both taps) or periodic noise (the first tap only).
        var white = (registers[6] & 0x04) != 0;
        var feedback = ((shiftRegister & WhiteNoiseTap1) != 0) ^ (white && (shiftRegister & WhiteNoiseTap2) != 0);
        shiftRegister >>= 1;
        if (feedback)
        {
            shiftRegister |= FeedbackMask;
        }

        outputs[3] = (shiftRegister & 1) != 0;
    }
}
