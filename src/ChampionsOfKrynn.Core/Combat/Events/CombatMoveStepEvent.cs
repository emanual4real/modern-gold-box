using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtacts.pas:391-430 CombatMoveCreature: the mover's icon is erased from
/// <paramref name="From"/> (UpdateCombatMapTile, line 420), the creature is
/// placed on <paramref name="To"/> and the grid rebuilt (lines 421-423),
/// and the view scrolls to it (line 425). The step sound follows as a
/// <see cref="CombatSoundEvent"/> with <see cref="CombatSoundCue.Step"/>
/// (line 431), then any guard attacks (line 432).
/// </summary>
/// <remarks>
/// It comes after the attacks of opportunity of the same step
/// (combat.pas:484-488, combatai.pas:448-453) and is absent when one of
/// them takes the mover out of play.
/// </remarks>
public sealed record CombatMoveStepEvent(
    CharacterId Creature,
    CombatPosition From,
    CombatPosition To) : CombatEvent;
