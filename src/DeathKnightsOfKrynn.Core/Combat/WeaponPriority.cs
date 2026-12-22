using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>combatai.pas (DKK): CalcWeaponPriority, lines 583-601.</summary>
public static class WeaponPriority
{
    private const byte HolyWater = 54;
    private const byte JavelinOfLightning = 83;
    private const byte AlignedWeapon = 0x84;

    /// <summary>
    /// Scores a weapon for the AI's choice of what to wield: the product of its damage dice, 8 per plus, 2 per damage
    /// bonus, 2 per extra shot of a launcher and 3 when it takes at most one hand. Holy water scores 8 against an
    /// undead target. It scores 0 when it would need more than 3 hands, when it is aligned to another alignment, for
    /// the Javelin of Lightning, and when it is cursed.
    /// </summary>
    /// <param name="wielder">The creature that would wield the weapon.</param>
    /// <param name="item">The weapon.</param>
    /// <param name="target">The creature the wielder is after, or null.</param>
    // The score is a Byte and the source's arithmetic has range checks off, so every step wraps at 256.
    public static byte Calculate(BaseItemTable table, DeathKnightsCharacter wielder, Item item, DeathKnightsCharacter? target)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(wielder);
        ArgumentNullException.ThrowIfNull(item);
        var info = table[item.Type];
        unchecked
        {
            var score = (byte)(info.DamageDice * info.DamageRolls);
            if (item.Plus > 0)
            {
                score = (byte)(score + item.Plus * 8);
            }

            if (info.SignedDamageModifier > 0)
            {
                score = (byte)(score + info.SignedDamageModifier * 2);
            }

            if (item.Type == HolyWater && target is not null && target.Combat.LevelUndead > 0)
            {
                score = 8;
            }

            if (info.IsLauncher)
            {
                // (rateOfFire - 1) * 2: the subtraction is made on integers, so a rate of 0 takes 2 away.
                score = (byte)(score + (info.RateOfFire - 1) * 2);
            }

            if (info.Hands <= 1)
            {
                score += 3;
            }

            if (info.Hands + wielder.Combat.HandsEquipped > 3)
            {
                score = 0;
            }

            if (item.Special == AlignedWeapon && (item.Effect & 0x0F) != (byte)wielder.Identity.Alignment)
            {
                score = 0;
            }

            if (item.Effect == JavelinOfLightning || item.Cursed)
            {
                score = 0;
            }

            return score;
        }
    }
}
