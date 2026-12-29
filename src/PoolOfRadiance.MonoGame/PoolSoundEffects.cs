using ModernGoldBox.Emulation.Audio.Effects;
using ModernGoldBox.MonoGame;
using PoolOfRadiance.Audio;
using PoolOfRadiance.Core;

namespace PoolOfRadiance.MonoGame;

/// <summary>
/// RES03.PAS:PlaySound: the game's sounds on the shared <see cref="SoundEffectsOutput"/>, a tenth of a second long in
/// normal play and for the length of an animation in a fight (<see cref="PoolSounds.Held"/>).
/// </summary>
// PORT DEFECT: RES03.PAS:110-116 makes the game wait while a brief sound plays; here the game goes on.
public sealed class PoolSoundEffects : IDisposable
{
    private readonly SoundEffectsOutput? output;
    private bool paused;

    public PoolSoundEffects(SoundMode mode)
    {
        if (mode != SoundMode.Off)
        {
            output = new(PoolSoundDriver.CreatePlayer(mode), PoolSoundDriver.Commands);
        }
    }

    /// <summary>A sound of the area.</summary>
    public void Play(ushort command) => Send(command, inFight: false);

    /// <summary>A sound of a fight.</summary>
    public void PlayInFight(ushort command) => Send(command, inFight: true);

    /// <summary>Ctrl-S (RES04.PAS:44-66).</summary>
    public void TogglePause()
    {
        paused = !paused;
        output?.SendSoundCommand(PoolSounds.Quiet);
    }

    public void Dispose() => output?.Dispose();

    private void Send(ushort command, bool inFight)
    {
        if (output is null || paused)
        {
            return;
        }
        if (PoolSoundDriver.Commands.IsSound(command))
        {
            output.Play(
                command, PoolSounds.Held(command, inFight) ? SoundEffectsOutput.SoundSeconds : PoolSounds.BriefSeconds);
        }
        else
        {
            output.SendSoundCommand(command);
        }
    }
}
