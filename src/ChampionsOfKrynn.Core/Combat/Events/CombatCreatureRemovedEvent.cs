using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// fxengine.pas:658-677 PutOutOfPlayWithStatus: the view is centred on the
/// creature (DisplayMapViewCentered, delta 3), <paramref name="Text"/> is
/// printed with PrintCreatureMessage's pause and clear while the icon is
/// still drawn, and the icon is then erased without a skull flash. Callers:
/// "Got Away" (cbtacts.pas:550), "is turned" (cbtacts.pas:711) and
/// "Surrenders" (combatai.pas:701).
/// </summary>
public sealed record CombatCreatureRemovedEvent(
    CharacterId Creature,
    string Text) : CombatEvent;
