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
    private readonly ResidentSoundDriver driver;
    private readonly MusicRenderer renderer;

    public MusicDriverPlayer(ReadOnlySpan<byte> driverImage, IMusicDevice device, int outputSampleRate)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputSampleRate);
        driver = new ResidentSoundDriver(driverImage, device);
        renderer = new MusicRenderer(device, ResidentSoundDriver.TicksPerSecond, driver.Tick, outputSampleRate);
        OutputSampleRate = outputSampleRate;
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
            renderer.Render(destination);
        }
    }
}
