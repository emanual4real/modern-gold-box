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
            output.Stop();
            player.Program(commandId - 1);
            var pcm = player.RenderSeconds(SoundSeconds);
            if (pcm.Length > 0)
            {
                output.SubmitBuffer(pcm);
                output.Play();
            }
        }
    }

    public void Dispose()
    {
        output.Stop();
        output.Dispose();
    }
}
