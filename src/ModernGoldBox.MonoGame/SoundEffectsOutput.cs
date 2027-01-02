using Microsoft.Xna.Framework.Audio;
using ModernGoldBox.Emulation.Audio.Effects;

namespace ModernGoldBox.MonoGame;

/// <summary>
/// Plays a game's sound effects: each sound command is rendered by the driver's scripts and played as it is sent, and a
/// sound replaces the one before it, as the driver's voices do. The command numbers come from the game's
/// <see cref="SoundCommandMap"/>.
/// </summary>
public sealed class SoundEffectsOutput : ISoundCommandSink, IDisposable
{
    /// <summary>A sound is rendered for eight seconds at most.</summary>
    public const int SoundSeconds = 8;

    private readonly SoundDriverPlayer player;
    private readonly SoundCommandMap commands;
    private readonly DynamicSoundEffectInstance output;

    public SoundEffectsOutput(SoundDriverPlayer player, SoundCommandMap commands)
    {
        this.player = player ?? throw new ArgumentNullException(nameof(player));
        this.commands = commands ?? throw new ArgumentNullException(nameof(commands));
        output = new(player.SampleRate, AudioChannels.Mono);
    }

    public void SendSoundCommand(ushort commandId)
    {
        if (commands.IsSilence(commandId))
        {
            output.Stop();
            player.Silence();
        }
        else if (commands.IsEnable(commandId))
        {
            player.SetOutputEnabled(true);
        }
        else if (commands.IsSound(commandId))
        {
            Play(commandId, SoundSeconds);
        }
    }

    /// <summary>Plays a sound command's tune, cut off after <paramref name="seconds"/>.</summary>
    public void Play(ushort commandId, double seconds)
    {
        if (!commands.IsSound(commandId))
        {
            throw new ArgumentOutOfRangeException(nameof(commandId), commandId, "Not a sound of this driver.");
        }
        output.Stop();
        player.Program(commandId - 1);
        var pcm = player.RenderSeconds(seconds);
        if (seconds < SoundSeconds)
        {
            // The cut voices do not carry into the next sound.
            player.Silence();
        }
        if (pcm.Length > 0)
        {
            output.SubmitBuffer(pcm);
            output.Play();
        }
    }

    public void Dispose()
    {
        // A game that has closed has already disposed its sounds, and a disposed instance cannot be stopped.
        if (!output.IsDisposed)
        {
            output.Stop();
            output.Dispose();
        }
    }
}
