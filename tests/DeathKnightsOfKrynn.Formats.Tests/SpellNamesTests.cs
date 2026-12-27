using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class SpellNamesTests
{
    // gdconsts.pas:spellNames (1631), array[1..114].
    private static readonly string[] Source =
    [
        "Bless", "Barkskin", "Cure Light Wounds", "Charm Person/Mammal", "Detect Magic", "Protection From Evil",
        "Ressurection", "Resist Cold", "Burning Hands", "Charm Person", "Detect Magic", "Enlarge", "Reduce", "Friends",
        "Magic Missile", "Protection From Evil", "Restoration", "Read Magic", "Shield", "Shocking Grasp", "Sleep",
        "Find Traps", "Hold Person", "Resist Fire", "Silence, 15' Radius", "Slow Poison", "Snake Charm",
        "Spiritual Hammer", "Detect Invisibility", "Invisibility", "Knock", "Mirror Image", "Ray of Enfeeblement",
        "Stinking Cloud", "Strength", "", "Cure Blindness", "Cause Blindness", "Cure Disease", "Harm", "Dispel Magic",
        "Prayer", "Remove Curse", "Bestow Curse", "Blink", "Dispel Magic", "Fireball", "Haste", "Hold Person",
        "Invisibility, 10' Radius", "Lightning Bolt", "Protection From Evil, 10' Radius", "Heal",
        "Protection From Normal Missiles", "Slow", "Death Spell", "", "Cure Serious Wounds", "", "Disentegrate", "", "",
        "Globe Of Invulnerability", "", "", "Stone to Flesh", "Neutralize Poison", "Poison",
        "Protection Evil, 10' Radius", "Sticks to Snakes", "Cure Critical Wounds", "Flesh to Stone", "Dispel Evil",
        "Flame Strike", "Raise Dead", "Slay Living", "Detect Magic", "Entangle", "Faerie Fire",
        "Invisibility to Animals", "Charm Monsters", "Confusion", "Dimension Door", "Fear", "Fire Shield", "Fumble",
        "Ice Storm", "Minor Globe Of Invulnerability", "Remove Curse", "Iron Skin", "Cloud Kill", "Cone of Cold",
        "Feeblemind", "Hold Monsters", "", "", "", "Fire Touch", "", "Bestow Curse", "Protection From Evil 10' Radius",
        "Silence 15' radius", "Detect Magic", "Remove Curse", "Bless", "Charm Person", "Burning Hands",
        "Delay Blast Fireball", "Mass Invisibility", "Power Word Stun", "Mass Charm", "Mind Blank",
        "Otto's Irresitable Dance", "Power Word Blind",
    ];

    [Fact]
    public void EveryIdHasItsSourceName() =>
        Assert.Equal(Source, Enumerable.Range(1, 114).Select(id => SpellNames.Get((byte)id)));
}
