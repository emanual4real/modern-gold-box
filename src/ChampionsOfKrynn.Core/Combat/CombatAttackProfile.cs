namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAttackProfile(
    byte Attacks,
    byte DamageDice,
    byte DamageSides,
    sbyte DamageModifier = 0)
{
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfZero(Attacks);
        ArgumentOutOfRangeException.ThrowIfZero(DamageDice);
        ArgumentOutOfRangeException.ThrowIfLessThan(DamageSides, 2);
    }

    public CombatAttackProfile WithAttacks(byte attacks) =>
        this with { Attacks = attacks };
}
