namespace ChampionsOfKrynn.Core.Combat;

using ChampionsOfKrynn.Core.Items;

public sealed record CombatWeaponProfile(
    byte HalfAttackRate,
    byte DamageDice,
    byte DamageSides,
    sbyte DamageModifier = 0,
    bool BackstabCapable = false,
    byte Range = 0,
    bool Ranged = false,
    bool ConsumesAmmunition = false,
    byte LargeDamageDice = 0,
    byte LargeDamageSides = 0,
    sbyte LargeDamageModifier = 0,
    bool Throwable = false,
    byte DefenseFlags = 0,
    sbyte Plus = 0,
    ItemTypeId? ItemType = null)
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
        if (LargeDamageDice > 0 &&
            LargeDamageSides < 2)
        {
            throw new ArgumentException(
                "A large-target damage profile requires at least two sides.",
                nameof(LargeDamageSides));
        }
    }

    public CombatAttackProfile ToAttackProfile(byte attacks) =>
        new(attacks, DamageDice, DamageSides, DamageModifier);
}
