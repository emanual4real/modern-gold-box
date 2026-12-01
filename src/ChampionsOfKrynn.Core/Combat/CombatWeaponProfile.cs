namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatWeaponProfile(
    byte HalfAttackRate,
    byte DamageDice,
    byte DamageSides,
    sbyte DamageModifier = 0,
    bool BackstabCapable = false,
    byte Range = 0,
    bool Ranged = false,
    bool ConsumesAmmunition = false)
{
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfZero(HalfAttackRate);
        ArgumentOutOfRangeException.ThrowIfZero(DamageDice);
        ArgumentOutOfRangeException.ThrowIfLessThan(DamageSides, 2);
        if (Ranged && Range == 0)
        {
            throw new ArgumentException("A ranged weapon requires a positive range.", nameof(Range));
        }
    }

    public CombatAttackProfile ToAttackProfile(byte attacks) =>
        new(attacks, DamageDice, DamageSides, DamageModifier);
}
