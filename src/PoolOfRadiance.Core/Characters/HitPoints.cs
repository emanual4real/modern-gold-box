using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;

namespace PoolOfRadiance.Core.Characters;

/// <summary>Hit point rules of OVL16.PAS, with the Krynn games' rolls and Constitution bonus (<see cref="HitDieRules"/>).</summary>
public static class HitPoints
{
    /// <summary>
    /// OVL16.PAS:1985-2005, ConstitutionHitPointAdjustment: the bonus as the floor and ceiling of Modify Character count
    /// it, for a character at level 1.
    /// </summary>
    // DECIDED (user, 2026-12-27): once per hit die, as the Krynn games' roll counts it, so a ranger's two dice take it
    // twice; the source counts it once per class.
    public static int ConstitutionAdjustment(PoolCharacter character)
    {
        var total = 0;
        for (var index = 0; index < PoolCharacter.ClassCount; index++)
        {
            if (character.ClassLevels[index] > 0)
            {
                total += ClassTables.HitDiceCount[index] * ConstitutionBonus(character, (CharacterClass)index);
            }
        }
        return total;
    }

    public static bool IsFighting(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Level(CharacterClass.Fighter) > 0 || character.Level(CharacterClass.Paladin) > 0 ||
            character.Level(CharacterClass.Ranger) > 0;
    }

    /// <summary>OVL16.PAS, MinHitPoints: the levels and the adjustment, shared over the classes, at least 1.</summary>
    public static int Minimum(PoolCharacter character)
    {
        var (dice, classes) = Total(character, _ => 1);
        return HitPointMinimumRules.Minimum(dice, classes, ConstitutionAdjustment(character));
    }

    /// <summary>OVL16.PAS, MaxHitPoints: the whole dice and the adjustment, shared over the classes, at least 1.</summary>
    public static int Maximum(PoolCharacter character)
    {
        var (points, classes) = Total(character, index => ClassTables.HitDieSides[index]);
        return classes == 0 ? 1 : Math.Clamp((points + ConstitutionAdjustment(character)) / classes, 1, byte.MaxValue);
    }

    // A ranger and a monk count one die more.
    private static (int Total, int Classes) Total(PoolCharacter character, Func<int, int> perDie)
    {
        ArgumentNullException.ThrowIfNull(character);
        var total = 0;
        var classes = 0;
        for (var index = 0; index < PoolCharacter.ClassCount; index++)
        {
            var level = character.ClassLevels[index];
            if (level > 0)
            {
                var extra = (CharacterClass)index is CharacterClass.Ranger or CharacterClass.Monk ? 1 : 0;
                total += (level + extra) * perDie(index);
                classes++;
            }
        }
        return (total, classes);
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
