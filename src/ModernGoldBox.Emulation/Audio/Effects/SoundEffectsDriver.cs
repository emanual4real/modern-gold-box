namespace ModernGoldBox.Emulation.Audio.Effects;

/// <summary>
/// Which command numbers a game sends to its SoundDrv unit mean what. The commands are game constants (CoK sends 0 or
/// 255 to silence and 1 to enable; DKK sends 1 or 255 to silence and 0 to enable), so each game gives its own map; a
/// command in the sound range plays sound <c>command - 1</c> (sounddrv.pas:SoundCommand in both).
/// </summary>
/// <param name="Silence">Commands that stop the voices.</param>
/// <param name="Enable">Commands that let the driver sound.</param>
/// <param name="FirstSound">The first command that starts a sound.</param>
/// <param name="LastSound">The last command that starts a sound.</param>
public sealed record SoundCommandMap(
    IReadOnlyList<ushort> Silence,
    IReadOnlyList<ushort> Enable,
    ushort FirstSound,
    ushort LastSound)
{
    public bool IsSilence(ushort command) => Silence.Contains(command);

    public bool IsEnable(ushort command) => Enable.Contains(command);

    public bool IsSound(ushort command) => command >= FirstSound && command <= LastSound;
}

/// <summary>
/// One game's sound effects driver: its assembled data (<see cref="SoundDriverImage"/>: the tables and scripts differ
/// per game) and its command numbers. The player that runs the scripts is the same for every game, so a new game
/// supplies only these two.
/// </summary>
public sealed class SoundEffectsDriver(SoundDriverImage image, SoundCommandMap commands)
{
    public SoundDriverImage Image { get; } = image ?? throw new ArgumentNullException(nameof(image));

    public SoundCommandMap Commands { get; } = commands ?? throw new ArgumentNullException(nameof(commands));

    public SoundDriverPlayer CreatePlayer(SoundMode mode, int sampleRate = 44_100) => new(Image, mode, sampleRate);
}
