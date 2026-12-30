using ModernGoldBox.Emulation.Audio.Effects;

namespace PoolOfRadiance.Audio;

/// <summary>Pool of Radiance's sound driver (RES03.PAS and RES03.ASM), played by the shared script player.</summary>
/// <remarks>
/// The shared player is the same engine: its port writes match the decompilation's recorded trace of the original
/// (tests/sessions/golden/sound-driver) tick for tick, for the tunes the game plays, on both devices.
/// </remarks>
public static class PoolSoundDriver
{
    /// <summary>
    /// RES03.PAS:PlaySound (84-116): 0 and 255 silence the voices, 1 turns the output on, and any other number n plays
    /// tune n - 1 of the driver's twenty.
    /// </summary>
    public static readonly SoundCommandMap Commands = new([0, 255], [1], FirstSound: 2, LastSound: 21);

    public static readonly SoundEffectsDriver Driver = new(
        new(
            PoolSoundDriverData.Image,
            PoolSoundDriverData.SpeakerTableOffset,
            PoolSoundDriverData.TandyTableOffset,
            PoolSoundDriverData.SpeakerFrequencyTableOffset,
            PoolSoundDriverData.TandyFrequencyTableOffset),
        Commands);

    public static SoundDriverPlayer CreatePlayer(SoundMode mode, int sampleRate = 44_100) =>
        Driver.CreatePlayer(mode, sampleRate);
}
