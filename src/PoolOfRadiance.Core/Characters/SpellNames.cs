namespace PoolOfRadiance.Core.Characters;

/// <summary>POOLVARS.PAS, SpellNames (DS:2912) and SpellLevelNames: the words of the spell lists.</summary>
public static class SpellNames
{
    /// <summary>Indexed by spell number 1..56; entry 0 is empty.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        "", "Bless", "Curse", "Cure Light Wounds", "Cause Light Wounds", "Detect Magic", "Protection From Evil",
        "Protection from Good", "Resist Cold", "Burning Hands", "Charm Person", "Detect Magic", "Enlarge", "Reduce",
        "Friends", "Magic Missile", "Protection From Evil", "Protection From Good", "Read Magic", "Shield",
        "Shocking Grasp", "Sleep", "Find Traps", "Hold Person", "Resist Fire", "Silence, 15' Radius", "Slow Poison",
        "Snake Charm", "Spiritual Hammer", "Detect Invisibility", "Invisibility", "Knock", "Mirror Image",
        "Ray of Enfeeblement", "Stinking Cloud", "Strength", "Animate Dead", "Cure Blindness", "Cause Blindness",
        "Cure Disease", "Cause Disease", "Dispel Magic", "Prayer", "Remove Curse", "Bestow Curse", "Blink",
        "Dispel Magic", "Fireball", "Haste", "Hold Person", "Invisibility, 10' Radius", "Lightning Bolt",
        "Protection From Evil, 10' Radius", "Protection From Good, 10' Radius", "Protection From Normal Missiles",
        "Slow", "Restoration"
    ];

    /// <summary>The list heading of spell level 1..3.</summary>
    public static string LevelHeading(int level) => level switch
    {
        1 => "1st Level",
        2 => "2nd Level",
        3 => "3rd Level",
        _ => "",
    };
}
