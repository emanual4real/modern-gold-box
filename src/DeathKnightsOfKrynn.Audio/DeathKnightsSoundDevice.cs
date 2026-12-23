using ModernGoldBox.Emulation.Audio.Effects;

namespace DeathKnightsOfKrynn.Audio;

/// <summary>The sound device setting (sound.device in appsettings.json, or --sound-device) as the effects driver sees it.</summary>
public static class DeathKnightsSoundDevice
{
    /// <summary>
    /// sounddrv.pas:46-74 (DKK): the effects play on the Tandy voices when the sound mode is Tandy, nowhere when it is Off, and on the
    /// PC speaker for every other card. A value that names none of the cards is refused.
    /// </summary>
    // PORT DEFECT: DKK's music cards (AdLib, CMS, Roland) also play music, which is not ported; their effects are the PC speaker's, as the source's.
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
}
