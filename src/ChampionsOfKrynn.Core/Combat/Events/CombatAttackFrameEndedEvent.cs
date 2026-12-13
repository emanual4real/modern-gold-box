using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtacts.pas:955-958 MakeAttack: after its swings the attacker is
/// redrawn in its normal frame.
/// </summary>
public sealed record CombatAttackFrameEndedEvent(CharacterId Attacker) : CombatEvent;
