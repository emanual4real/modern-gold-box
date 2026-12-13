using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtacts.pas:910-914 MakeAttack: the attacker turns toward the defender
/// in its attack frame, then Delay(100). When <paramref name="Missile"/>
/// is set the weapon's missile flies next (lines 915-919, AnimateMissile).
/// </summary>
public sealed record CombatAttackFrameEvent(
    CharacterId Attacker,
    CharacterId Defender,
    bool Missile) : CombatEvent;
