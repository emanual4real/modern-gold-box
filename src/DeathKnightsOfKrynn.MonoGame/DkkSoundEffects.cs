using DeathKnightsOfKrynn.Audio;
using DeathKnightsOfKrynn.Core.Audio;
using Microsoft.Xna.Framework.Audio;
using ModernGoldBox.Emulation.Audio.Effects;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>
/// sounddrv.pas:SoundCommand (46-74): the effects the game plays, rendered by the driver's scripts and played as they are sent. A sound
/// replaces the one before it, as the driver's voices do.
/// </summary>
public sealed class DkkSoundEffects : IDisposable
{
    private readonly SoundDriverPlayer player;
    private readonly DynamicSoundEffectInstance output;
    private readonly SoundMode mode;

    public DkkSoundEffects(SoundMode mode)
    {
        this.mode = mode;
        player = DeathKnightsSoundDriver.CreatePlayer(mode);
        output = new DynamicSoundEffectInstance(player.SampleRate, AudioChannels.Mono);
    }

    /// <summary>SoundDrv.SoundCommand: the command of gdconsts.pas, played at once; a sound is eight seconds at most.</summary>
    public void Send(ushort command)
    {
        if (mode == SoundMode.Off)
        {
            return;
        }
        switch (command)
        {
            case SoundCommands.Silence:
            case SoundCommands.Reset:
                output.Stop();
                player.Silence();
                return;
            case SoundCommands.Enable:
                player.SetOutputEnabled(true);
                return;
            case >= DeathKnightsSoundDriver.FirstSoundCommand and <= DeathKnightsSoundDriver.LastSoundCommand:
                output.Stop();
                player.Program(command - 1);
                var pcm = player.RenderSeconds(8);
                if (pcm.Length > 0)
                {
                    output.SubmitBuffer(pcm);
                    output.Play();
                }
                return;
        }
    }

    public void Dispose()
    {
        output.Stop();
        output.Dispose();
    }
}
