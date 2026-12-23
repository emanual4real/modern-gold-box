namespace ModernGoldBox.Emulation.Audio;

/// <summary>
/// Turns an <see cref="IMusicDevice"/> into mono 16-bit samples at an output rate, calling a driver's tick at a fixed
/// rate measured in device samples. Not thread-safe: the owner locks around it.
/// </summary>
public sealed class MusicRenderer
{
    private readonly IMusicDevice device;
    private readonly Action tick;
    private readonly double deviceSamplesPerTick;
    private readonly double deviceSamplesPerOutputSample;
    private double tickAccumulator;
    private double sourcePosition = 1.0;
    private short previous;
    private short current;

    public MusicRenderer(IMusicDevice device, double ticksPerSecond, Action tick, int outputSampleRate)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(tick);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerSecond);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputSampleRate);
        this.device = device;
        this.tick = tick;
        OutputSampleRate = outputSampleRate;
        deviceSamplesPerTick = device.SampleRate / ticksPerSecond;
        deviceSamplesPerOutputSample = device.SampleRate / outputSampleRate;
    }

    public int OutputSampleRate { get; }

    /// <summary>Fills the buffer with mono 16-bit samples at <see cref="OutputSampleRate"/>.</summary>
    public void Render(Span<short> destination)
    {
        for (var index = 0; index < destination.Length; index++)
        {
            while (sourcePosition >= 1.0)
            {
                previous = current;
                current = NextDeviceSample();
                sourcePosition -= 1.0;
            }

            destination[index] = (short)Math.Round(previous + ((current - previous) * sourcePosition));
            sourcePosition += deviceSamplesPerOutputSample;
        }
    }

    private short NextDeviceSample()
    {
        tickAccumulator += 1.0;
        if (tickAccumulator >= deviceSamplesPerTick)
        {
            tickAccumulator -= deviceSamplesPerTick;
            tick();
        }

        return device.Generate();
    }
}
