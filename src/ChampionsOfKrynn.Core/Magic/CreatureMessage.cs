using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// A message an effect handler prints outside combat with
/// CharHlp.PrintCreatureMessage (charhlp.pas:973-994): the creature's name
/// and the text under it in the message window, then a
/// TextRend.PauseOnly of game delay x 100 ms (textrend.pas:514-517).
/// <see cref="InPlay"/> is whether the creature was in play when the text
/// was printed, which picks the name colour (charhlp.pas:DisplayCreatureName).
/// </summary>
public sealed record CreatureMessage(
    CharacterId Character,
    string Text,
    bool InPlay);
