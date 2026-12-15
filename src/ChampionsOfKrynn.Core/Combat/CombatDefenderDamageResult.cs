namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// The damage left after the defender's condition-5 effects
/// (cbtacts.pas:280 CalcWeaponDamage), and whether
/// Protection From Normal Missiles avoided the missile
/// (effhndlr.pas:1206-1218 AvoidMissile).
/// </summary>
public readonly record struct CombatDefenderDamageResult(
    int Damage,
    bool MissileAvoided);
