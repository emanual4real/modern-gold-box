namespace DeathKnightsOfKrynn.Core.Magic;

/// <summary>GDConsts.spellNames (gdconsts.pas:1631-), by spell id 1..114, and spellLevelLabels (1282-). Generated from the Pascal; do not reorder. Some ids have no name.</summary>
public static class SpellNames
{
    /// <summary>The name of a spell id (1..114); empty for 0, an id past the table and the ids with no name.</summary>
    public static string Get(byte spell) => spell >= 1 && spell <= Names.Length ? Names[spell - 1] : "";

    /// <summary>GDConsts.spellLevelLabels, by spell level 0..9.</summary>
    public static readonly string[] LevelLabels =
        ["Special", "1st Level", "2nd Level", "3rd Level", "4th Level", "5th Level", "6th Level", "7th Level", "8th Level", "9th Level"];

    private static readonly string[] Names =
    [
        "Bless", "Barkskin", "Cure Light Wounds", "Charm Person/Mammal",
        "Detect Magic", "Protection From Evil", "Ressurection", "Resist Cold",
        "Burning Hands", "Charm Person", "Detect Magic", "Enlarge",
        "Reduce", "Friends", "Magic Missile", "Protection From Evil",
        "Restoration", "Read Magic", "Shield", "Shocking Grasp",
        "Sleep", "Find Traps", "Hold Person", "Resist Fire",
        "Silence, 15' Radius", "Slow Poison", "Snake Charm", "Spiritual Hammer",
        "Detect Invisibility", "Invisibility", "Knock", "Mirror Image",
        "Ray of Enfeeblement", "Stinking Cloud", "Strength", "",
        "Cure Blindness", "Cause Blindness", "Cure Disease", "Harm",
        "Dispel Magic", "Prayer", "Remove Curse", "Bestow Curse",
        "Blink", "Dispel Magic", "Fireball", "Haste",
        "Hold Person", "Invisibility, 10' Radius", "Lightning Bolt", "Protection From Evil, 10' Radius",
        "Heal", "Protection From Normal Missiles", "Slow", "Death Spell",
        "", "Cure Serious Wounds", "", "Disentegrate",
        "", "", "Globe Of Invulnerability", "",
        "", "Stone to Flesh", "Neutralize Poison", "Poison",
        "Protection Evil, 10' Radius", "Sticks to Snakes", "Cure Critical Wounds", "Flesh to Stone",
        "Dispel Evil", "Flame Strike", "Raise Dead", "Slay Living",
        "Detect Magic", "Entangle", "Faerie Fire", "Invisibility to Animals",
        "Charm Monsters", "Confusion", "Dimension Door", "Fear",
        "Fire Shield", "Fumble", "Ice Storm", "Minor Globe Of Invulnerability",
        "Remove Curse", "Iron Skin", "Cloud Kill", "Cone of Cold",
        "Feeblemind", "Hold Monsters", "", "",
        "", "Fire Touch", "", "Bestow Curse",
        "Protection From Evil 10' Radius", "Silence 15' radius", "Detect Magic", "Remove Curse",
        "Bless", "Charm Person", "Burning Hands", "Delay Blast Fireball",
        "Mass Invisibility", "Power Word Stun", "Mass Charm", "Mind Blank",
        "Otto's Irresitable Dance", "Power Word Blind",
    ];
}
