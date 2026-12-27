using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;

namespace PoolOfRadiance.Core.Characters;

/// <summary>Hit point rules of OVL16.PAS, with the Krynn games' rolls and Constitution bonus (<see cref="HitDieRules"/>).</summary>
public static class HitPoints
{
    /// <summary>
    /// OVL16.PAS:1985-2005, ConstitutionHitPointAdjustment: the bonus once per class with a level, as the floor and
    /// ceiling of Modify Character count it.
    /// </summary>
    public static int ConstitutionAdjustment(PoolCharacter character)
    {
        var total = 0;
        for (var index = 0; index < PoolCharacter.ClassCount; index++)
        {
            if (character.ClassLevels[index] > 0)
            {
                total += ConstitutionBonus(character, (CharacterClass)index);
            }
        }
        return total;
    }

    // DECIDED (user, 2026-12-27): every fighting class gets the higher bonus, as in the Krynn games. OVL16.PAS:1996-2001
    // give it only to class combination 2, a single-class fighter, so a paladin, ranger or multi-class fighter had none.
    private static sbyte ConstitutionBonus(PoolCharacter character, CharacterClass which) =>
        HitDieRules.ConstitutionBonus(
            character.Score(Ability.Constitution),
            which is CharacterClass.Fighter or CharacterClass.Paladin or CharacterClass.Ranger);

    /// <summary>
    /// OVL16.PAS:2103-2119, RollHitPoints: the hit dice of each class in <paramref name="classMask"/> that has a level,
    /// and the Constitution bonus of those dice, each shared among <paramref name="divisor"/> classes.
    /// </summary>
    /// <returns>The hit points rolled (at least 1) and the Constitution bonus, which may be negative.</returns>
    // DECIDED (user, 2026-12-27): the Krynn games' roll. The dice are rolled twice and the better kept, a class above
    // level 1 rolls one die, and the bonus counts once per die. The source rolls the class's full dice once at every
    // level, raises a first-level roll to two thirds of the die's sides (lines 2112-2115), and adds the bonus once per
    // class (lines 877-888).
    public static (int Rolled, int Bonus) Roll(PoolCharacter character, byte classMask, int divisor, DiceRoller dice)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(divisor);
        var total = 0;
        var bonus = 0;
        for (var index = 0; index < PoolCharacter.ClassCount; index++)
        {
            var level = character.ClassLevels[index];
            if (level == 0 || (ClassTables.TrainingClassBits[index] & classMask) == 0)
            {
                continue;
            }
            var count = level > 1 ? (byte)1 : ClassTables.HitDiceCount[index];
            total += HitDieRules.BetterOfTwo(
                count, ClassTables.HitDieSides[index], (number, sides) => dice.Roll(number, sides));
            bonus += count * ConstitutionBonus(character, (CharacterClass)index);
        }
        return (Math.Max(1, total / divisor), bonus / divisor);
    }
}
