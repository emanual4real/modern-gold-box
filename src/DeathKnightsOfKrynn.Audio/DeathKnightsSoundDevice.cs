using ModernGoldBox.Emulation.Audio.Effects;

namespace DeathKnightsOfKrynn.Audio;

/// <summary>The sound device setting (sound.device in appsettings.json, or --sound-device) as the effects driver sees it.</summary>
public static class DeathKnightsSoundDevice
{
    /// <summary>
    /// sounddrv.pas:46-74 (DKK): the effects play on the Tandy voices when the sound mode is Tandy, nowhere when it is Off, and on the
    /// PC speaker for every other card. A value that names none of the cards is refused.
    /// </summary>
    // The music cards (AdLib, CMS, Roland) play their effects on the PC speaker too, as the source does; see ParseMusic for the music.
    public static SoundMode Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Trim().ToLowerInvariant() switch
        {
            "off" => SoundMode.Off,
            "tandy" => SoundMode.Tandy,
            "pcspeaker" or "speaker" or "adlib" or "cms" or "roland" => SoundMode.PcSpeaker,
            _ => throw new ArgumentException($"Unknown sound device '{value}'. Use one of: PcSpeaker, Tandy, AdLib, Cms, Roland, Off."),
        };
    }

    /// <summary>
    /// The card the music driver plays on, or null for no music. The original driver finds its card by probing the
    /// machine (see <see cref="DeathKnightsMusicDriver"/>), so the setting chooses the card the probes find. The
    /// effects' device is <see cref="Parse"/>'s.
    /// </summary>
    // PORT DEFECT: MUSIC.DAX holds drivers for AdLib, CMS, Tandy and the PC speaker only (the strings "adlib", "cms",
    // "innov", "covox", "tsnd" and "psnd"; Innovation and Covox are not offered). Roland has no driver in DKK, so a
    // machine with a Roland card and nothing else falls to the PC speaker, as here.
    public static DeathKnightsMusicCard? ParseMusic(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Trim().ToLowerInvariant() switch
        {
            "off" => null,
            "tandy" => DeathKnightsMusicCard.Tandy,
            "adlib" => DeathKnightsMusicCard.AdLib,
            "cms" => DeathKnightsMusicCard.Cms,
            "pcspeaker" or "speaker" or "roland" => DeathKnightsMusicCard.PcSpeaker,
            _ => throw new ArgumentException($"Unknown sound device '{value}'. Use one of: PcSpeaker, Tandy, AdLib, Cms, Roland, Off."),
        };
    }
}
