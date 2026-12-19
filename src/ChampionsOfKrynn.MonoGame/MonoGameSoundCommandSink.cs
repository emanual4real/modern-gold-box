using ModernGoldBox.Emulation.Audio.Effects;
using Microsoft.Xna.Framework.Audio;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameSoundCommandSink :
    ISoundCommandSink,
    IDisposable
{
    private readonly SoundDriverPlayer player;
    private readonly DynamicSoundEffectInstance output;

    public MonoGameSoundCommandSink(
        SoundDriverPlayer player)
    {
        this.player =
            player ?? throw new ArgumentNullException(nameof(player));
        output = new(
            player.SampleRate,
            AudioChannels.Mono);
    }

    public void SendSoundCommand(ushort commandId)
    {
        switch (commandId)
        {
            case 0 or 255:
                output.Stop();
                player.Silence();
                return;
            case 1:
                player.SetOutputEnabled(true);
                return;
            case >= 2 and <= 12:
                output.Stop();
                player.Program(commandId - 1);
                var pcm = player.RenderSeconds(8);
                if (pcm.Length == 0)
                {
                    return;
                }
                output.SubmitBuffer(pcm);
                output.Play();
                return;
            case 15:
                return;
            default:
                return;
        }
    }

    public void Dispose()
    {
        output.Stop();
        output.Dispose();
    }
}
