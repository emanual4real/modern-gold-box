using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// What an effect handler printed or played outside combat, in order.
/// <list type="bullet">
/// <item><see cref="CreatureMessageKind.Creature"/>:
/// CharHlp.PrintCreatureMessage (charhlp.pas:973-994): the creature's name
/// and the text under it in the message window, then a TextRend.PauseOnly
/// of game delay x 100 ms (textrend.pas:514-517).</item>
/// <item><see cref="CreatureMessageKind.BottomLine"/>:
/// CharHlp.PrintBottomLine (charhlp.pas:965-971): the text in light green
/// on row 24, a PauseOnly, then the row is cleared. <see cref="Character"/>
/// is the creature whose handler printed it; no name is shown.</item>
/// <item><see cref="CreatureMessageKind.Sound"/>: SoundDrv.SoundCommand
/// with <see cref="Sound"/>, then a PauseOnly; the message window keeps the
/// last creature message (CbtMap.CreatureDowned outside combat,
/// cbtmap.pas:529-531).</item>
/// <item><see cref="CreatureMessageKind.Prompt"/>: TextRend.PrintAndPause
/// (textrend.pas:506-512): row 24 cleared, the text in
/// <see cref="Foreground"/> on <see cref="Background"/> from column 0, a
/// PauseOnly, then the row is cleared. It names no creature.</item>
/// </list>
/// <see cref="InPlay"/> is whether the creature was in play when the text
/// was printed, which picks the name colour (charhlp.pas:DisplayCreatureName).
/// </summary>
public sealed record CreatureMessage(
    CharacterId Character,
    string Text,
    bool InPlay,
    CreatureMessageKind Kind = CreatureMessageKind.Creature,
    ushort Sound = 0,
    byte Foreground = 0,
    byte Background = 0)
{
    public static CreatureMessage BottomLine(
        CharacterId character,
        string text) =>
        new(character, text, false, CreatureMessageKind.BottomLine);

    public static CreatureMessage SoundCommand(
        CharacterId character,
        ushort sound) =>
        new(character, string.Empty, false, CreatureMessageKind.Sound, sound);

    public static CreatureMessage PrintAndPause(
        string text,
        byte foreground,
        byte background) =>
        new(
            default,
            text,
            false,
            CreatureMessageKind.Prompt,
            Foreground: foreground,
            Background: background);
}

public enum CreatureMessageKind
{
    Creature,
    BottomLine,
    Sound,
    Prompt,
}
