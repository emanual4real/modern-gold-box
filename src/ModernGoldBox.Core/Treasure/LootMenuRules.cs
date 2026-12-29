namespace ModernGoldBox.Core.Treasure;

/// <summary>The words of the treasure menu, in the order the games list them.</summary>
public enum LootChoice : byte
{
    View,
    Take,
    Pool,
    Share,
    Detect,
    Exit,
}

/// <summary>postcbt.pas:LootMenu (CoK 443-517, DKK 402-480) and PoR's OVL05.PAS:493-525: what the treasure menu offers.</summary>
public static class LootMenuRules
{
    /// <summary>The Detect Magic spells by their source number: cleric, mage, druid and gift.</summary>
    public static IReadOnlyList<byte> DetectMagicSpells { get; } = [5, 11, 77, 103];

    /// <summary>
    /// The first Detect Magic the current character has memorized, or null for none or a character out of play. A spell still
    /// waiting on a rest has the high bit set in the source, so it matches none of the numbers.
    /// </summary>
    public static byte? DetectSpell(IEnumerable<(byte Spell, bool Pending)> memorized, bool inPlay)
    {
        ArgumentNullException.ThrowIfNull(memorized);
        if (!inPlay)
        {
            return null;
        }

        foreach (var (spell, pending) in memorized)
        {
            if (!pending && DetectMagicSpells.Contains(spell))
            {
                return spell;
            }
        }

        return null;
    }

    /// <summary>Take while there is treasure, Share while there is money, Detect while there are items and a spell for it.</summary>
    public static bool Offers(LootChoice choice, bool money, bool items, bool canDetect) => choice switch
    {
        LootChoice.Take => money || items,
        LootChoice.Share => money,
        LootChoice.Detect => items && canDetect,
        _ => true,
    };
}
