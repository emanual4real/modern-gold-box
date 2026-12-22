using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>cbtacts.pas (DKK): RecalcAttacksLeft, lines 565-598.</summary>
public static class AttackRates
{
    /// <summary>
    /// Works out the attacks a creature has left for the round: its attack rate, or a ranged weapon's rate of fire
    /// (at least 2), run through the MOVE_ATTACK_RATE effects and halved (<see cref="RoundStart.AttacksFromRate"/>),
    /// and for a launcher no more than the ammunition it holds. A creature that has attacked keeps the lower of the
    /// new count and what it had.
    /// </summary>
    /// <param name="adjustMoveAttackRate">Runs the MOVE_ATTACK_RATE effects of the creature on the rate.</param>
    public static void RecalcAttacksLeft(
        RoundCreature creature,
        BaseItemTable table,
        int roundNumber,
        Func<RoundCreature, byte, byte> adjustMoveAttackRate)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(adjustMoveAttackRate);
        var character = creature.Character;
        var previous = creature.AttacksLeft1;
        // The source first sets attacksLeft[1] to the attack rate (cbtacts.pas:574), which the effects can see.
        creature.AttacksLeft1 = character.Combat.AttackRate;
        var ranged = false;
        Characters.Item? weapon = null;
        byte rate;
        if (RangedWeapons.HasRangedWeapon(character, table) &&
            RangedWeapons.FindDamagingRangedWeapon(character, table, out weapon))
        {
            ranged = true;
            var held = EquippedSlots.Of(character, table)[0]!;
            rate = table[held.Type].RateOfFire;
            if (rate < 2)
            {
                rate = 2;
            }
        }
        else
        {
            rate = character.Combat.AttackRate;
        }

        var attacks = RoundStart.AttacksFromRate(adjustMoveAttackRate(creature, rate), roundNumber);
        if (ranged && weapon is not null)
        {
            // Never less than one shot, and never more than the ammunition held.
            var ammoLimit = (byte)1;
            if (weapon.Quantity > ammoLimit)
            {
                ammoLimit = weapon.Quantity;
            }

            if (ammoLimit < attacks && weapon.Quantity > 0)
            {
                attacks = ammoLimit;
            }
        }

        creature.AttacksLeft1 = !creature.Attacked || attacks < previous ? attacks : previous;
    }
}
