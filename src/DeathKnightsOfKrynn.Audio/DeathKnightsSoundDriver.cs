using ModernGoldBox.Emulation.Audio.Effects;

namespace DeathKnightsOfKrynn.Audio;

/// <summary>
/// Death Knights of Krynn's sound effects (sounddrv.pas, sounddrv.asm): the PC speaker or Tandy voices, played by the shared
/// <see cref="SoundDriverPlayer"/>. The driver is the one of Champions of Krynn with its own scripts, linked 0EFh bytes into its segment.
/// </summary>
public static class DeathKnightsSoundDriver
{
    /// <summary>sounddrv.pas:SoundCommand (46-74): 255 silences the voices and removes the driver.</summary>
    public const ushort Stop = 255;

    /// <summary>The first and last command that starts a sound (sounddrv.pas:67): the sound is the command less one.</summary>
    public const ushort FirstSoundCommand = 2;

    public const ushort LastSoundCommand = 14;

    /// <summary>The commands the game sends (gdconsts.pas:1422-1448): 1 or 255 silence the voices, 0 lets the driver sound.</summary>
    public static readonly SoundCommandMap Commands = new([1, Stop], [0], FirstSoundCommand, LastSoundCommand);

    public static readonly SoundEffectsDriver Driver = new(
        new(
            DeathKnightsSoundDriverData.Image,
            DeathKnightsSoundDriverData.SpeakerTableOffset,
            DeathKnightsSoundDriverData.TandyTableOffset,
            DeathKnightsSoundDriverData.SpeakerFrequencyTableOffset,
            DeathKnightsSoundDriverData.TandyFrequencyTableOffset,
            DeathKnightsSoundDriverData.LinkedBase),
        Commands);

    public static SoundDriverPlayer CreatePlayer(SoundMode mode, int sampleRate = 44_100) => Driver.CreatePlayer(mode, sampleRate);
}
