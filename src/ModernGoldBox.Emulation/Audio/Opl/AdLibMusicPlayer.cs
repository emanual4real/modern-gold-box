namespace ModernGoldBox.Emulation.Audio.Opl;

/// <summary>
/// Plays a score through an original AdLib music driver: the driver runs in <see cref="ResidentSoundDriver"/> and
/// writes a <see cref="Ym3812"/>, which is resampled to the output rate. The driver is ticked at the SndLoad timer
/// rate, measured in chip samples. Safe to call from a game thread and an audio thread.
/// </summary>
public sealed class AdLibMusicPlayer
{
    /// <summary>The slot the introduction loads its score into (intro.pas:103-104).</summary>
    public const byte ScoreSlot = 2;

    private readonly object gate = new();
    private readonly Ym3812 chip;
    private readonly ResidentSoundDriver driver;
    private readonly double chipSamplesPerTick;
    private readonly double chipSamplesPerOutputSample;
    private double tickAccumulator;
    private double sourcePosition = 1.0;
    private short previous;
    private short current;

    public AdLibMusicPlayer(ReadOnlySpan<byte> driverImage, int outputSampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputSampleRate);
        chip = new Ym3812();
        driver = new ResidentSoundDriver(driverImage, new AdLibPortBus(chip));
        OutputSampleRate = outputSampleRate;
        chipSamplesPerTick = chip.SampleRate / ResidentSoundDriver.TicksPerSecond;
        chipSamplesPerOutputSample = chip.SampleRate / outputSampleRate;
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
                    current = NextChipSample();
                    sourcePosition -= 1.0;
                }

                destination[index] = (short)Math.Round(previous + ((current - previous) * sourcePosition));
                sourcePosition += chipSamplesPerOutputSample;
            }
        }
    }

    private short NextChipSample()
    {
        tickAccumulator += 1.0;
        if (tickAccumulator >= chipSamplesPerTick)
        {
            tickAccumulator -= chipSamplesPerTick;
            driver.Tick();
        }

        return chip.Generate();
    }
}
