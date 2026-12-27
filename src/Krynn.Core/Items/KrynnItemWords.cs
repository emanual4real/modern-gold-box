namespace Krynn.Core.Items;

/// <summary>
/// The words an item's three name ids pick (CoK gdconsts.pas:nameParts, 403, ids 1..123; DKK gdconsts.pas:itemNameParts, 1292, ids
/// 1..125). The games share the words of ids 1..123 except 75, 76 and 96, which are blank here; each game puts in its own with
/// <see cref="ForGame"/>.
/// </summary>
public static class KrynnItemWords
{
    /// <summary>The plural rule of both Krynn games' item names.</summary>
    public static ModernGoldBox.Core.Items.ItemNamePlurals Plurals { get; } = new(55, 93, [30, 5, 12]);

    private static readonly string[] Shared =
    [
        "Battle Axe", "Hand Axe", "Club", "Dagger", "Dart", "Hammer", "Javelin", "Mace", "Morning Star",
        "Military Pick", "Awl Pike", "Quarrel", "Scimitar", "Spear", "Quarter Staff", "Bastard Sword", "Broad Sword",
        "Long Sword", "Short Sword", "Two-Handed Sword", "Trident", "Composite Long Bow", "Composite Short Bow",
        "Long Bow", "Short Bow", "Fine", "Light Crossbow", "Sling", "Staff", "Arrow", "Leather", "Ring", "Scale",
        "Chain", "Banded", "Plate", "Shield", "Cler", "Scroll", "MU Scroll", "Helm", "Belt", "Robe", "Cloak", "Boots",
        "Ring", "Mail", "Armor", "Of Prot", "Bracers", "Wand", "Amulet", "Potion", "Holy Water", "Ruby", "Boulder",
        "Dragon Breath", "Displacement", "Bag", "Drow", "Elven Chain", "Ice Storm", "Saphire", "Emerald", "Wizardry",
        "Hornet's Nest", "Hoopak", "Solamnic Plate", "Dragonlance", "Flail", "Halberd", "Gauntlets", "Periapt",
        "Proof vs Poison", "", "", "Disruption", "Ogre Power", "Girdle", "Giant Strength", "Mirror", "Necklace",
        "Dragon", "vs Reptiles", "Frost Brand", "Berserker", "Diamond", "Lightning", "Fireballs", "of", "Vulnerability",
        "Speed", "Silver", "Extra", "Healing", "", "Fear", "Magic Missiles", "Missiles", "1 Spell", "2 Spells",
        "3 Spell", "Paralyzation", "Invisibility", "Footman's", "AC 10", "AC 6", "AC 4", "AC 3", "AC 2", "+1", "+2",
        "+3", "+4", "+5", "-1", "-2", "-3", "White", "Red", "Spiritual", "Gem", "Jewelry",
    ];

    /// <summary>A game's word list: element 0 is id 1.</summary>
    /// <param name="id75">The word of id 75.</param>
    /// <param name="id76">The word of id 76.</param>
    /// <param name="id96">The word of id 96.</param>
    /// <param name="more">The words the game adds from id 124 on.</param>
    public static IReadOnlyList<string> ForGame(string id75, string id76, string id96, params string[] more)
    {
        ArgumentNullException.ThrowIfNull(more);
        string[] words = [.. Shared, .. more];
        words[75 - 1] = id75;
        words[76 - 1] = id76;
        words[96 - 1] = id96;
        return words;
    }
}
