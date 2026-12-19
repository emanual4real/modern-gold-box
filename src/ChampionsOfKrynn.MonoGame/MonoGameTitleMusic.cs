using ChampionsOfKrynn.Audio;
using Microsoft.Xna.Framework.Audio;
using ModernGoldBox.Emulation.Audio;
using ModernGoldBox.Emulation.Audio.Cms;
using ModernGoldBox.Emulation.Audio.Opl;
using ModernGoldBox.Emulation.Audio.Speaker;
using ModernGoldBox.Emulation.Audio.Tandy;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>The title music the introduction starts and FinishIntroduction stops.</summary>
public interface ITitleMusic
{
    void Play();

    void Stop();
}

/// <summary>The card's driver from MIDI.DAX (block soundMode + 1) and the score from SOUND.DAX entry 1.</summary>
public sealed record TitleMusicData(SoundCard Card, byte[] Driver, byte[] Score);

/// <summary>
/// Streams the title music, played by the card's original driver in <see cref="MusicDriverPlayer"/>, to a MonoGame
/// dynamic sound.
/// </summary>
public sealed class MonoGameTitleMusic : ITitleMusic, IDisposable
{
    private const int SampleRate = 44_100;
    private const int BufferSamples = 2_048;
    private const int QueuedBuffers = 3;

    private readonly TitleMusicData data;
    private readonly DynamicSoundEffectInstance output;
    private readonly short[] samples = new short[BufferSamples];
    private readonly byte[] bytes = new byte[BufferSamples * sizeof(short)];
    private MusicDriverPlayer? player;

    public MonoGameTitleMusic(TitleMusicData data)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        output = new(SampleRate, AudioChannels.Mono);
        output.BufferNeeded += (_, _) => Fill();
    }

    public bool Muted
    {
        get => output.Volume == 0;
        set => output.Volume = value ? 0 : 1;
    }

    /// <summary>
    /// intro.pas:100-104: LoadMidiDriver, InstallTimer, LoadSound(1, 2) and PlaySound(2).
    /// </summary>
    // PORT DEFECT: each Play creates a new device as well as reloading the driver; real hardware keeps its state
    // between introductions. The drivers' play routines reprogram what they use, so nothing audible differs.
    public void Play()
    {
        Stop();
        player = new MusicDriverPlayer(data.Driver, CreateDevice(data.Card), SampleRate);
        player.Play(data.Score);
        Fill();
        output.Play();
    }

    /// <summary>intro.pas:44-46: DriverCommand then ShutdownSound.</summary>
    public void Stop()
    {
        if (player is null)
        {
            return;
        }

        player.Stop();
        player = null;
        output.Stop();
    }

    public void Dispose()
    {
        Stop();
        output.Dispose();
    }

    private static IMusicDevice CreateDevice(SoundCard card) => card switch
    {
        SoundCard.AdLib => new AdLibDevice(),
        SoundCard.PcSpeaker => new PcSpeakerDevice(SampleRate),
        SoundCard.Tandy => new TandySoundDevice(SampleRate),
        SoundCard.Cms => new CmsDevice(SampleRate),
        // Unimplemented: the Roland music driver (MIDI.DAX block 2).
        _ => throw new NotSupportedException($"No {card} music device is implemented."),
    };

    private void Fill()
    {
        while (player is not null && output.PendingBufferCount < QueuedBuffers)
        {
            player.Render(samples);
            Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
            output.SubmitBuffer(bytes);
        }
    }
}
