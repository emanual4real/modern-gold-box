using ModernGoldBox.Emulation.Audio.Effects;

namespace ChampionsOfKrynn.Audio;

/// <summary>
/// The sound cards of KRYNN.CFG's sound line, with the GDVars.soundMode value each sets (gameboot.pas:23-25 and
/// 194-201; includes/c_sound.pas).
/// </summary>
public enum SoundCard : byte
{
    Cms = 0,
    // Unimplemented: the Roland MT-32 title music (MIDI.DAX block 2, loaded by
    // sndload.pas:57-73 for intro.pas:100-104); Parse refuses this card.
    Roland = 1,
    AdLib = 2,
    Tandy = 3,
    PcSpeaker = 4,
    Off = 5,
}

public static class SoundCardExtensions
{
    /// <summary>The cards the port can play so far.</summary>
    public static readonly SoundCard[] Supported = [SoundCard.Cms, SoundCard.AdLib, SoundCard.Tandy, SoundCard.PcSpeaker, SoundCard.Off];

    /// <summary>
    /// Parses a setting value; the names are case-insensitive. Cards the port cannot play yet are refused.
    /// </summary>
    public static SoundCard Parse(string value)
    {
        if (!Enum.TryParse<SoundCard>(value, ignoreCase: true, out var card) ||
            !Enum.IsDefined(card) ||
            int.TryParse(value, out _))
        {
            throw new ArgumentException(
                $"Unknown sound device '{value}'. Use one of: {string.Join(", ", Supported)}.");
        }

        if (!Supported.Contains(card))
        {
            throw new ArgumentException(
                $"The {card} sound device is not implemented yet. Use one of: {string.Join(", ", Supported)}.");
        }

        return card;
    }

    /// <summary>
    /// The MIDI.DAX block intro.pas:101 loads, soundMode + 1 (sndload.pas:62), or null when sound is off
    /// (intro.pas:100).
    /// </summary>
    public static byte? MusicDriverBlock(this SoundCard card) =>
        card == SoundCard.Off ? null : (byte)((byte)card + 1);

    /// <summary>
    /// Where in-game effects play: on the Tandy voices in Tandy mode and on the PC speaker in every other mode
    /// (sounddrv.pas:66-70), or nowhere when sound is off (sounddrv.pas:52-74).
    /// </summary>
    public static SoundMode EffectsMode(this SoundCard card) => card switch
    {
        SoundCard.Off => SoundMode.Off,
        SoundCard.Tandy => SoundMode.Tandy,
        _ => SoundMode.PcSpeaker,
    };
}
