using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtacts.pas:910-914 MakeAttack: the attacker turns toward the defender
/// in its attack frame, then Delay(100). When <paramref name="Missile"/>
/// is set the weapon's missile flies next (lines 915-916, AnimateMissile),
/// drawn for <paramref name="MissileType"/>: the fired or thrown item, not
/// the readied launcher.
/// When <paramref name="PrimaryMissileType"/> is set, the readied primary
/// weapon (equipped[0]) is of item type 28 or 29 and a second missile of
/// that type flies after it, for any attack (lines 917-919).
/// </summary>
public sealed record CombatAttackFrameEvent(
    CharacterId Attacker,
    CharacterId Defender,
    bool Missile,
    ItemTypeId? PrimaryMissileType = null,
    ItemTypeId? MissileType = null) : CombatEvent;
