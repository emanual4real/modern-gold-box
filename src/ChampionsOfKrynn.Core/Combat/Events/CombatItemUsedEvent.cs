using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// viewchar.pas:782-790 UseItem for an item that is not a scroll: "uses an
/// item" from row 10, "Item:" and PrintItemString's name of
/// <paramref name="Item"/> on row 23, PauseOnly, then ClearMessageWindow.
/// Row 23 stays until CastSpell clears it
/// (<see cref="CombatItemLineClearedEvent"/>, magic.pas:984).
/// </summary>
public sealed record CombatItemUsedEvent(
    CharacterId Creature,
    Item Item) : CombatEvent;
