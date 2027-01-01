using DeathKnightsOfKrynn.Audio;
using ModernGoldBox.Emulation.Audio.Effects;
using ModernGoldBox.MonoGame;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>
/// sounddrv.pas:SoundCommand (46-74): the effects the game plays, rendered by the driver's scripts and played as they are sent. A sound
/// replaces the one before it, as the driver's voices do. The playing is the shared <see cref="SoundEffectsOutput"/>.
/// </summary>
public sealed class DkkSoundEffects : IEffectsOutput, IDisposable
{
    private readonly SoundEffectsOutput output;
    private readonly SoundMode mode;

    public DkkSoundEffects(SoundMode mode)
    {
        this.mode = mode;
        output = new(DeathKnightsSoundDriver.CreatePlayer(mode), DeathKnightsSoundDriver.Commands);
    }

    /// <summary>SoundDrv.SoundCommand: the command of gdconsts.pas, played at once; a sound is eight seconds at most.</summary>
    public void Send(ushort command)
    {
        if (mode != SoundMode.Off)
        {
            output.SendSoundCommand(command);
        }
    }

    public void Dispose() => output.Dispose();
}
