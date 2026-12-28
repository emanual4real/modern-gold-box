using Krynn.Core.Deities;
using ModernGoldBox.Core.Magic;

namespace Krynn.Core.Magic;

/// <summary>
/// What the Krynn games add to <see cref="SpellStudyRules"/> at camp: the deity's gift spells and the robe's bonus spells.
/// </summary>
public static class CampSpellRules
{
    /// <summary>
    /// camp.pas SpellSlotsRemaining, the special list: the deity's allowance of gifts (none without cleric levels) less the gift
    /// spells (101 to 107) memorized or waiting.
    /// </summary>
    /// <returns>Negative when more gifts are memorized than allowed; the source's byte wraps.</returns>
    public static int SpecialSlotsRemaining(bool hasClericLevels, sbyte deity, IEnumerable<int> memorized)
    {
        ArgumentNullException.ThrowIfNull(memorized);
        return (hasClericLevels ? DeityRules.SpecialListAllowance(deity) : 0) - memorized.Count(spell => spell is >= 101 and <= 107);
    }

    /// <summary>
    /// camp.pas DisplaySpellSlots: the robe's moon gives a magic-user bonus spells; those already memorized past a level's slots
    /// use them up.
    /// </summary>
    /// <param name="bonus">The moon's bonus.</param>
    /// <param name="highestLevel">The game's highest spell level.</param>
    /// <param name="slotsAndUsed">A level's magic-user slots and the spells memorized or waiting in them.</param>
    public static int RemainingBonusSpells(int bonus, int highestLevel, Func<int, (int Slots, int Used)> slotsAndUsed)
    {
        ArgumentNullException.ThrowIfNull(slotsAndUsed);
        for (var level = 1; level <= highestLevel && bonus > 0; level++)
        {
            var (slots, used) = slotsAndUsed(level);
            bonus = Math.Max(0, bonus - Math.Max(0, used - slots));
        }

        return bonus;
    }
}
