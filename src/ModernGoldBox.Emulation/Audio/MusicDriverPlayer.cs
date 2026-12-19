namespace ModernGoldBox.Emulation.Audio;

/// <summary>
/// Plays a score through an original resident music driver from MIDI.DAX: the driver runs in
/// <see cref="ResidentSoundDriver"/> and programs an <see cref="IMusicDevice"/>, whose samples are resampled to the
/// output rate. The driver is ticked at the SndLoad timer rate, measured in device samples. Safe to call from a game
/// thread and an audio thread.
/// </summary>
public sealed class MusicDriverPlayer
{
    /// <summary>The slot the introduction loads its score into (intro.pas:103-104).</summary>
    public const byte ScoreSlot = 2;

    private readonly object gate = new();
    private readonly IMusicDevice device;
    private readonly ResidentSoundDriver driver;
    private readonly double deviceSamplesPerTick;
    private readonly double deviceSamplesPerOutputSample;
    private double tickAccumulator;
    private double sourcePosition = 1.0;
    private short previous;
    private short current;

    public MusicDriverPlayer(ReadOnlySpan<byte> driverImage, IMusicDevice device, int outputSampleRate)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputSampleRate);
        this.device = device;
        driver = new ResidentSoundDriver(driverImage, device);
        OutputSampleRate = outputSampleRate;
        deviceSamplesPerTick = device.SampleRate / ResidentSoundDriver.TicksPerSecond;
        deviceSamplesPerOutputSample = device.SampleRate / outputSampleRate;
    }

    public int OutputSampleRate { get; }

    /// <summary>LoadSound(1, 2) then PlaySound(2), as intro.pas:103-104 does with the score.</summary>
    public void Play(ReadOnlySpan<byte> score)
    {
        lock (gate)
        {
            driver.LoadSound(ScoreSlot, score);
            driver.PlaySound(ScoreSlot);
        }
    }

    /// <summary>DriverCommand then ShutdownSound, as FinishIntroduction does (intro.pas:44-47).</summary>
    public void Stop()
    {
        lock (gate)
        {
            driver.Stop();
            driver.Shutdown();
        }
    }

    /// <summary>Fills the buffer with mono 16-bit samples at <see cref="OutputSampleRate"/>.</summary>
    public void Render(Span<short> destination)
    {
        lock (gate)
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
    }

    private short NextDeviceSample()
    {
        tickAccumulator += 1.0;
        if (tickAccumulator >= deviceSamplesPerTick)
        {
            tickAccumulator -= deviceSamplesPerTick;
            driver.Tick();
        }

        return device.Generate();
    }
}
