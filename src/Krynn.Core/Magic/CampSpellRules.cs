using Krynn.Core.Deities;

namespace Krynn.Core.Magic;

/// <summary>camp.pas CanDoSpellActivity's activity numbers.</summary>
public enum SpellActivity : byte
{
    Cast = 1,
    Memorize = 2,
    Scribe = 3,
}

/// <summary>What marking a spell for scribing did (camp.pas CampScribeMenu).</summary>
public enum ScribeResult
{
    AlreadyKnown,
    AlreadyScribing,
    CannotScribe,
    Marked,

    /// <summary>The character may scribe it, but no item holds the spell: nothing happens and nothing is said.</summary>
    NotOnAnItem,
}

/// <summary>
/// The camp's memorizing and scribing rules, the same in camp.pas of CoK and DKK: who may, the free slots, the robe's bonus
/// spells, the order of the memorized list and why a scroll spell cannot be scribed. Each game keeps its own spell and scroll
/// storage and spell table.
/// </summary>
public static class CampSpellRules
{
    public const string AlreadyKnows = "you already know that spell";
    public const string AlreadyScribing = "you are already scribing that spell";
    public const string CannotScribe = "you can not scribe that spell";

    /// <summary>
    /// camp.pas CanDoSpellActivity: an anti-magic area blocks casting; an animated or downed character can do none of the three.
    /// </summary>
    /// <returns>The message for the character, or null when it may.</returns>
    // DECIDED (user, 2026-12-26): DKK uses CoK's full messages. DKK gdconsts.pas:1097, 1099 and 1105 declare the strings too
    // short or misspell them: "cannot cast spells in this are", "is in no condition t" and "scribe any scolls".
    public static string? ActivityRefusal(SpellActivity activity, bool antiMagic, bool animated, bool inPlay)
    {
        if (activity == SpellActivity.Cast && antiMagic)
        {
            return "cannot cast spells in this area";
        }

        if (!animated && inPlay)
        {
            return null;
        }

        return "is in no condition to " + activity switch
        {
            SpellActivity.Cast => "cast any spells",
            SpellActivity.Memorize => "memorize spells",
            SpellActivity.Scribe => "scribe any scrolls",
            _ => throw new ArgumentOutOfRangeException(nameof(activity)),
        };
    }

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

    /// <summary>
    /// camp.pas SortMemorizedSpells: the source's selection sort of the memorized slots by spell id, pending or not; an empty slot
    /// is id 0 and sorts first.
    /// </summary>
    public static void SortMemorized<T>(IList<T> slots, Func<T, int> spell)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(spell);
        for (var left = 0; left < slots.Count - 1; left++)
        {
            for (var right = left; right < slots.Count; right++)
            {
                if (spell(slots[left]) > spell(slots[right]))
                {
                    (slots[left], slots[right]) = (slots[right], slots[left]);
                }
            }
        }
    }

    /// <summary>
    /// camp.pas CampScribeMenu's refusals, in the source's order: a known spell, one already marked on a scroll, or no slot of its
    /// class and level.
    /// </summary>
    /// <returns>Why the spell cannot be scribed, or null when a scroll may be marked.</returns>
    public static ScribeResult? ScribeRefusal(bool known, Func<bool> alreadyScribing, Func<bool> hasSlot)
    {
        ArgumentNullException.ThrowIfNull(alreadyScribing);
        ArgumentNullException.ThrowIfNull(hasSlot);
        return known ? ScribeResult.AlreadyKnown
            : alreadyScribing() ? ScribeResult.AlreadyScribing
            : hasSlot() ? null
            : ScribeResult.CannotScribe;
    }
}
