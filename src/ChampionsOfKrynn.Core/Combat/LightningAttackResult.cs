namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// One magic.pas:1807-1826 LightningAttackAt: the blocked flag it hands
/// back and, when a creature was struck, the creature that took the damage,
/// whether it saved, and the hit points lost. <see cref="Reflected"/> is
/// set when EffReflectSpell turned the damage onto the caster, who is then
/// <see cref="Target"/>.
/// </summary>
public sealed record LightningAttackResult(
    bool Blocked,
    CombatantState? Target,
    int Damage,
    bool Saved = false,
    bool Reflected = false);
