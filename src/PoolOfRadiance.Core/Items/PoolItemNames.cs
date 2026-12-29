using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using ModernGoldBox.Core.Items;

namespace PoolOfRadiance.Core.Items;

/// <summary>The text of an item's line (RES12.PAS:417-471, FormatItemLine).</summary>
public static class PoolItemNames
{
    public const string ReadiedText = " Yes  ";
    public const string UnreadiedText = " No   ";

    // RES12.PAS:135-151: the third-part type $56, silver $B1 and the ammunition types.
    private static readonly ItemNamePlurals Plurals = new(0x56, 0xB1, [PoolInventory.Arrows, PoolInventory.Quarrels]);

    /// <summary>POOLVARS.PAS:2768, ItemNameParts (DS:10A7): the words an item's three name ids pick; 0 is no word.</summary>
    private static readonly string[] Parts =
    [
        "", "Battle Axe", "Hand Axe", "Bardiche", "Bec De Corbin", "Bill-Guisarme", "Bo Stick", "Club", "Dagger",
        "Dart", "Fauchard", "Fauchard-Fork", "Flail", "Military Fork", "Glaive", "Glaive-Guisarme", "Guisarme",
        "Guisarme-Voulge", "Halberd", "Lucern Hammer", "Hammer", "Javelin", "Jo Stick", "Mace", "Morning Star",
        "Partisan", "Military Pick", "Awl Pike", "Quarrel", "Ranseur", "Scimitar", "Spear", "Spetum", "Quarter Staff",
        "Bastard Sword", "Broad Sword", "Long Sword", "Short Sword", "Two-Handed Sword", "Trident", "Voulge",
        "Composite Long Bow", "Composite Short Bow", "Long Bow", "Short Bow", "Heavy Crossbow", "Light Crossbow",
        "Sling", "Mail", "Armor", "Leather", "Padded", "Studded", "Ring", "Scale", "Chain", "Splint", "Banded",
        "Plate", "Shield", "Woods", "Arrow", "", "", "Potion", "Scroll", "Ring", "Rod", "Stave", "Wand", "Jug",
        "Amulet", "Apparatus", "Bag", "Beaker", "Boat", "Book", "Boots", "Bowl", "Bracers", "Brazier", "Brooch",
        "Broom", "Purse", "Candle", "Carpet", "Censer", "Chime", "Cloak", "Crystal", "Cube", "Cubic", "Fortress",
        "Decanter", "Deck", "Drums", "Dust", "Eyes", "Figurine", "Flask", "Gauntlets", "Gem", "Girdle", "Helm", "Horn",
        "Horseshoes", "Incense", "Stone", "Instrument", "Javelin", "Jewel", "Ointment", "Libram", "Lyre", "Manual",
        "Mattock", "Maul", "Medallion", "Mirror", "Necklace", "Net", "Pigment", "Pearl", "Periapt", "Phylactery",
        "Pipes", "Hole", "Token", "Robe", "Rope", "Rug", "Saw", "Scarab", "Spade", "Sphere", "", "Talisman", "Tome",
        "Trident", "Grimoire", "Well", "Wings", "Vial", "Lantern", "", "Oil", "10 ft. Pole", "50 ft. Rope", "Iron",
        "Thf Prickly Tools", "Iron Rations", "Standard Rations", "Holy Symbol", "Holy Water vial", "Unholy Water vial",
        "Barding", "Dragon", "Lightning", "Saddle", "Small Raft", "Cart", "Wagon", "+1", "+2", "+3", "+4", "+5", "of",
        "", "Cloak", "Displacement", "Torches", "Oil", "Speed", "Tapestry", "Bodily Health", "Copper", "Silver",
        "Electrum", "Gold", "Platinum", "Ointment", "Keoghtum's", "Sheet", "Strength", "Healing", "Holding", "Extra",
        "Gaseous Form", "Slipperiness", "Jewelled", "Flying", "Treasure Finding", "Fear", "Disappearance", "Statuette",
        "Fungus", "Chain", "Pendant", "Broach", "Of Seeking", "-1", "-2", "-3", "Lightning Bolt", "Fire Resistance",
        "Magic Missiles", "Save", "Clerical Scroll", "Magic User Scroll", "With 1 Spell", "With 2 Spells",
        "With 3 Spells", "Protection Scroll", "Jewelry", "Fine", "Huge", "Bone", "Brass", "Key", "AC 2", "AC 6",
        "AC 4", "AC 3", "Of Protection", "Paralyzation", "Ogre Power", "Invisibility", "Missiles", "Elvenkind",
        "Rotting", "Covered", "Efreeti", "Bottle", "Missile Attractor", "Of Maglubiyet", "Secr Door & Trap Det",
        "Gd Dragon Control", "Feather Falling", "Giant Strength", "Restoring Level(s)", "Flame Tongue", "Fireballs",
        "Spiritual", "Boulder", "Diamond", "Emerald", "Opal", "Saphire", "Of Tyr", "Of Tempus", "Of Sune", "Wooden",
        "+3 vs Undead", "Pass", "Cursed"
    ];

    private const byte DetectMagicAffect = 5;

    /// <summary>RES12.PAS:435-471: somebody in the party list carries Detect Magic, which marks magic and cursed items.</summary>
    public static bool DetectsMagic(IEnumerable<PoolCharacter> party) =>
        party.Any(member => member.Effects.Any(effect => effect.Id == PoolEffectTables.Id(DetectMagicAffect)));

    /// <param name="readiedColumn">True adds the Yes/No column of the item list.</param>
    /// <param name="detectMagic">Some party member detects magic.</param>
    // SOURCE DEFECT: RES12.PAS:435-471 builds the name into the item's own name field; the port returns the text and leaves
    // the item alone.
    public static string Build(Item item, bool readiedColumn, bool detectMagic)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ItemNameRules.Build(
            readiedColumn ? item.Equipped ? ReadiedText : UnreadiedText : "",
            detectMagic && (item.Plus > 0 || item.SaveBonus > 0 || item.Cursed),
            item.Quantity, item.NameIds, item.UnidentifiedMask, item.Type, id => Parts[id], Plurals);
    }
}
