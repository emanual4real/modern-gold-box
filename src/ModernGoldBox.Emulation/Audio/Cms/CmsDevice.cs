namespace ModernGoldBox.Emulation.Audio.Cms;

/// <summary>
/// The Creative Music System, sold later as the Game Blaster: two SAA1099 chips, twelve channels. At base port
/// 220h, 220h and 221h are the first chip's data and address registers and 222h and 223h the second chip's.
/// </summary>
/// <remarks>
/// The card clocks both chips at 7,159,090 Hz, half the PC's 14.31818 MHz crystal. Each output sample averages the
/// chips' output over the sample period, stepping them 32 clocks at a time, and a one-pole high-pass filter at about
/// 20 Hz then removes the constant part. The card is stereo; its left and right outputs are summed to mono here.
/// </remarks>
public sealed class CmsDevice : IMusicDevice
{
    public const ushort DefaultBasePort = 0x220;

    /// <summary>The chips' clock, half of the 14.31818 MHz crystal.</summary>
    public const double ClockHertz = 7_159_090;

    /// <summary>One channel at full amplitude on both sides swings this much from silence.</summary>
    public const double DefaultChannelAmplitude = 6_000;

    private const int StepClocks = 32;
    private const double HighPassHertz = 20;

    private readonly Saa1099[] chips = [new(), new()];
    private readonly ushort basePort;
    private readonly double stepsPerSample;
    private readonly double channelAmplitude;
    private readonly double highPass;
    private double stepPosition;
    private double previousInput;
    private double previousOutput;

    public CmsDevice(
        int sampleRate,
        ushort basePort = DefaultBasePort,
        double channelAmplitude = DefaultChannelAmplitude)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        SampleRate = sampleRate;
        this.basePort = basePort;
        this.channelAmplitude = channelAmplitude;
        stepsPerSample = ClockHertz / StepClocks / sampleRate;
        highPass = 1 - (2 * Math.PI * HighPassHertz / sampleRate);
    }

    public double SampleRate { get; }

    /// <summary>
    /// The chips are write-only. Unimplemented: the Game Blaster's detection latch at base + 6 and base + 0Ah, and
    /// the CMS's ID ports; the game's driver never reads.
    /// </summary>
    public byte In(ushort port) => 0xFF;

    public void Out(ushort port, byte value)
    {
        var offset = port - basePort;
        if (offset is < 0 or > 3)
        {
            return;
        }

        var chip = chips[offset >> 1];
        if ((offset & 1) != 0)
        {
            chip.WriteAddress(value);
        }
        else
        {
            chip.WriteData(value);
        }
    }

    public short Generate()
    {
        var sum = 0.0;
        var remaining = stepsPerSample;
        while (remaining > 0)
        {
            var take = Math.Min(remaining, 1 - stepPosition);
            sum += (chips[0].Output() + chips[1].Output()) * take;
            stepPosition += take;
            remaining -= take;
            if (stepPosition >= 1)
            {
                stepPosition = 0;
                chips[0].Step(StepClocks);
                chips[1].Step(StepClocks);
            }
        }

        // Output() counts left plus right, so halve it for the mono mix.
        var input = sum / stepsPerSample / 2 * channelAmplitude;
        var output = input - previousInput + (highPass * previousOutput);
        previousInput = input;
        previousOutput = output;
        return (short)Math.Clamp(Math.Round(output), short.MinValue, short.MaxValue);
    }
}
