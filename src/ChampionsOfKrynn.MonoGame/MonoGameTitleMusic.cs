using Microsoft.Xna.Framework.Audio;
using ModernGoldBox.Emulation.Audio.Opl;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>The title music the introduction starts and FinishIntroduction stops.</summary>
public interface ITitleMusic
{
    void Play();

    void Stop();
}

/// <summary>The AdLib driver from MIDI.DAX and the score from SOUND.DAX entry 1.</summary>
public sealed record TitleMusicData(byte[] Driver, byte[] Score);

/// <summary>
/// Streams the original AdLib driver's title music, run by <see cref="AdLibMusicPlayer"/>, to a MonoGame dynamic sound.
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
    private AdLibMusicPlayer? player;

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
    // PORT DEFECT: intro.pas:100 loads MIDI.DAX block soundMode + 1 for the KRYNN.CFG sound letter
    // (gameboot.pas:194-201); the port always plays the AdLib driver, block 3, as if the letter were 'A', and never
    // the CMS, Roland, Tandy or speaker music drivers. In-game effects use the PC speaker, which is what 'A' gives too
    // (sounddrv.pas:66-70).
    // PORT DEFECT: each Play creates a new OPL2 chip as well as reloading the driver; a real AdLib keeps its register
    // state between introductions. The driver's play routine rewrites every register it uses, so nothing audible
    // differs.
    public void Play()
    {
        Stop();
        player = new AdLibMusicPlayer(data.Driver, SampleRate);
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
