namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatWeaponProfile(
    byte HalfAttackRate,
    byte DamageDice,
    byte DamageSides,
    sbyte DamageModifier = 0,
    bool BackstabCapable = false)
{
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfZero(HalfAttackRate);
        ArgumentOutOfRangeException.ThrowIfZero(DamageDice);
        ArgumentOutOfRangeException.ThrowIfLessThan(DamageSides, 2);
    }

    public CombatAttackProfile ToAttackProfile(byte attacks) =>
        new(attacks, DamageDice, DamageSides, DamageModifier);
}
