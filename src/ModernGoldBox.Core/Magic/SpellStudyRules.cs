namespace ModernGoldBox.Core.Magic;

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
/// The camp's memorizing and scribing rules that every game shares (CoK and DKK camp.pas; PoR OVL15.PAS:204-500): who may,
/// the order of the memorized list and why a scroll spell cannot be scribed. Each game keeps its own spell and scroll storage
/// and spell table.
/// </summary>
public static class SpellStudyRules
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
