using ModernGoldBox.Emulation.Audio;
using ModernGoldBox.Emulation.Audio.Cms;
using ModernGoldBox.Emulation.Audio.Opl;
using ModernGoldBox.Emulation.Audio.Speaker;
using ModernGoldBox.Emulation.Audio.Tandy;

namespace DeathKnightsOfKrynn.Audio;

/// <summary>
/// One installed music driver: the resident driver in <see cref="DeathKnightsMusicDriver"/> programming a card device,
/// rendered to mono 16-bit samples. The constructor is MusDrv.StartDriver (code 0), <see cref="Start"/> is
/// MusDrv.StartPlayback(0) (code 1) and <see cref="Stop"/> is MusDrv.StopHook (code 3). Safe to call from a game thread
/// and an audio thread.
/// </summary>
public sealed class DeathKnightsMusicPlayer
{
    private readonly object gate = new();
    private readonly DeathKnightsMusicDriver driver;
    private readonly MusicRenderer renderer;
    private bool stopped;

    public DeathKnightsMusicPlayer(ReadOnlySpan<byte> driverImage, ReadOnlySpan<byte> score, DeathKnightsMusicCard card, int outputSampleRate)
    {
        var device = CreateDevice(card, outputSampleRate);
        driver = new DeathKnightsMusicDriver(driverImage, score, card, device);
        renderer = new MusicRenderer(device, DeathKnightsMusicDriver.TicksPerSecond, driver.Tick, outputSampleRate);
        OutputSampleRate = outputSampleRate;
    }

    public int OutputSampleRate { get; }

    public DeathKnightsMusicDriver Driver => driver;

    /// <summary>MusDrv.StartPlayback(0): the driver starts song 0, again if it was playing.</summary>
    public void Start()
    {
        lock (gate)
        {
            if (!stopped)
            {
                driver.Start();
            }
        }
    }

    /// <summary>MusDrv.StopHook: the driver silences its card and unhooks the timer. Rendering then gives silence.</summary>
    public void Stop()
    {
        lock (gate)
        {
            if (stopped)
            {
                return;
            }

            driver.Stop();
            stopped = true;
        }
    }

    /// <summary>Fills the buffer with mono 16-bit samples at <see cref="OutputSampleRate"/>.</summary>
    public void Render(Span<short> destination)
    {
        lock (gate)
        {
            if (stopped)
            {
                destination.Clear();
                return;
            }

            renderer.Render(destination);
        }
    }

    private static IMusicDevice CreateDevice(DeathKnightsMusicCard card, int sampleRate) => card switch
    {
        DeathKnightsMusicCard.AdLib => new AdLibDevice(),
        DeathKnightsMusicCard.Cms => new CmsDevice(sampleRate),
        DeathKnightsMusicCard.Tandy => new TandySoundDevice(sampleRate),
        DeathKnightsMusicCard.PcSpeaker => new PcSpeakerDevice(sampleRate),
        _ => throw new ArgumentOutOfRangeException(nameof(card), card, "Unknown music card."),
    };
}
