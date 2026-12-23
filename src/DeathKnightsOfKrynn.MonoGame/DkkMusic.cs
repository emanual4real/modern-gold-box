using DeathKnightsOfKrynn.Audio;
using Microsoft.Xna.Framework.Audio;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>
/// The music driver's output (music.pas, musdrv.pas): the original driver from MUSIC.DAX entry 0 playing a music block
/// through <see cref="DeathKnightsMusicPlayer"/>, streamed to a MonoGame dynamic sound.
/// </summary>
public sealed class DkkMusic : IDisposable
{
    private const int SampleRate = 44_100;
    private const int BufferSamples = 2_048;
    private const int QueuedBuffers = 3;

    private readonly DeathKnightsMusicCard card;
    private readonly byte[] driver;
    private readonly Func<byte, byte[]?> loadBank;
    private readonly DynamicSoundEffectInstance output;
    private readonly short[] samples = new short[BufferSamples];
    private readonly byte[] bytes = new byte[BufferSamples * sizeof(short)];
    private DeathKnightsMusicPlayer? player;

    /// <param name="card">The card the driver finds.</param>
    /// <param name="driver">The driver image, MUSIC.DAX entry 0 (music.pas:LoadDriverCode).</param>
    /// <param name="loadBank">A music block of MUSIC.DAX by entry (music.pas:LoadMusicBank), or null when it is missing.</param>
    public DkkMusic(DeathKnightsMusicCard card, byte[] driver, Func<byte, byte[]?> loadBank)
    {
        this.card = card;
        this.driver = driver ?? throw new ArgumentNullException(nameof(driver));
        this.loadBank = loadBank ?? throw new ArgumentNullException(nameof(loadBank));
        output = new DynamicSoundEffectInstance(SampleRate, AudioChannels.Mono);
        output.BufferNeeded += (_, _) => Fill();
    }

    /// <summary>musdrv.pas:StartDriver: installs the driver with a music block (music.pas:LoadMusicBank).</summary>
    // Unimplemented: LoadMusicBank's missing block is not reported in the source (music.pas:LoadMusicBank) and leaves the
    // buffer cleared; here a missing block installs nothing, and StartPlayback then plays nothing.
    public void StartDriver(byte bank)
    {
        StopHook();
        var score = loadBank(bank);
        if (score is null || score.Length == 0)
        {
            return;
        }

        player = new DeathKnightsMusicPlayer(driver, score, card, SampleRate);
    }

    /// <summary>musdrv.pas:StartPlayback(0): the installed driver starts its song.</summary>
    public void StartPlayback()
    {
        if (player is null)
        {
            return;
        }

        player.Start();
        Fill();
        output.Play();
    }

    /// <summary>musdrv.pas:StopHook.</summary>
    public void StopHook()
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
        StopHook();
        output.Dispose();
    }

    private void Fill()
    {
        while (player is { } current && output.PendingBufferCount < QueuedBuffers)
        {
            current.Render(samples);
            Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
            output.SubmitBuffer(bytes);
        }
    }
}
