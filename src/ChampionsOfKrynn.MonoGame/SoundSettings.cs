namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// Stands in for the sound line of KRYNN.CFG (gameboot.pas:194-201), which the original asks for at first start.
/// </summary>
public sealed class SoundSettings
{
    /// <summary>
    /// The sound card, as a <see cref="SoundCard"/> name: Cms, AdLib, Tandy, PcSpeaker or Off. Omitted means AdLib. The
    /// equivalent command-line option is --sound-device.
    /// </summary>
    public string? Device { get; init; }
}
