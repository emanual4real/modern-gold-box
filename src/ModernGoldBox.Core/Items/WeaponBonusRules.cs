namespace ModernGoldBox.Core.Items;

/// <summary>What the wielder brings to a weapon.</summary>
/// <param name="ToHit">The stored THAC0 (60 less the one shown) without a weapon.</param>
/// <param name="MissileAdjustment">What Dexterity adds to a missile (<c>DexterityRules.MissileAdjustment</c>).</param>
/// <param name="StrengthToHit">What Strength adds to hit, 0 for one who takes no Strength bonuses.</param>
/// <param name="StrengthDamage">What Strength adds to damage, 0 likewise.</param>
public readonly record struct WeaponUser(byte ToHit, sbyte MissileAdjustment, sbyte StrengthToHit, sbyte StrengthDamage);

/// <summary>
/// What a readied weapon makes of the chance to hit and the damage, the same in Champions of Krynn and Death Knights of
/// Krynn (charhlp.pas:WeaponAdjust, CoK 334-372, DKK 338-374) and Pool of Radiance (RES12.PAS:260-308). Sums wrap, as the
/// sources' bytes do.
/// </summary>
public static class WeaponBonusRules
{
    private const byte AddsArrows = 0x01;
    private const byte UsesDexterity = 0x02;
    private const byte UsesStrength = 0x04;
    private const byte AddsQuarrels = 0x80;

    /// <param name="flags">The weapon kind's <see cref="BaseItem.Flags"/>.</param>
    /// <param name="damageModifier">The weapon kind's damage modifier.</param>
    /// <param name="plus">The weapon's own plus.</param>
    /// <param name="user">Who holds it.</param>
    /// <param name="arrowPlus">The plus of the readied arrows, 0 for none.</param>
    /// <param name="quarrelPlus">The plus of the readied quarrels, 0 for none.</param>
    /// <param name="racialToHit">The game's bonus for the race with this kind of weapon; it does not add damage.</param>
    /// <returns>The stored THAC0 and the damage modifier.</returns>
    public static (byte ToHit, sbyte DamageModifier) Apply(
        byte flags, sbyte damageModifier, sbyte plus, in WeaponUser user, sbyte arrowPlus, sbyte quarrelPlus,
        sbyte racialToHit)
    {
        unchecked
        {
            var toHit = user.ToHit;
            var damage = damageModifier;
            if ((flags & UsesDexterity) != 0)
            {
                toHit = (byte)(toHit + user.MissileAdjustment);
            }

            if ((flags & UsesStrength) != 0)
            {
                toHit = (byte)(toHit + user.StrengthToHit);
                damage = (sbyte)(damage + user.StrengthDamage);
            }

            if ((flags & AddsQuarrels) != 0)
            {
                plus = (sbyte)(plus + quarrelPlus);
            }

            if ((flags & AddsArrows) != 0)
            {
                plus = (sbyte)(plus + arrowPlus);
            }

            return ((byte)(toHit + plus + racialToHit), (sbyte)(damage + plus));
        }
    }
}
