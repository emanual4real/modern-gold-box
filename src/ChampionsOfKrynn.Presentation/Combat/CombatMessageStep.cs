using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// One combat side-panel message (charhlp.pas:PrintCreatureMessage, lines
/// 973-994): the creature's name on panel row 10 and the message below it,
/// held for <paramref name="Seconds"/>. <paramref name="ItemLine"/> is the
/// item name printed after "Item:" on row 23 while an item is used, and
/// <paramref name="EffectAnimation"/> plays the icon-slot 22 flash over the
/// creature (PrintNameStringAnim, lines 1245-1288).
/// </summary>
public sealed record CombatMessageStep(
    CharacterId Creature,
    string Message,
    double Seconds,
    string? ItemLine = null,
    bool EffectAnimation = false);
