namespace DeathKnightsOfKrynn.Core.Magic;

/// <summary>
/// One row of GDConsts.spellTable (types.pas:295-326, TSpell): the spell's caster class and level, range, duration, targeting,
/// saving throw, installed effect, casting time and AI priority.
/// </summary>
public readonly record struct SpellInfo(
    sbyte CastClass, sbyte Level, byte Range, byte RangePerLevel, byte Duration, byte DurationPerLevel, byte Targeting,
    byte CampTarget, byte SaveEffect, byte SaveType, byte EffectId, byte CombatOk, byte CastingTime, byte AiPriority,
    byte Hostile, byte HostileTail);

/// <summary>
/// GDConsts.spellTable (gdconsts.pas:1656-2200), by spell id 1..114. Generated from the Pascal; do not reorder.
/// </summary>
public static class SpellTable
{
    public const int Count = 114;

    /// <summary>The row for a spell id (1..114); null for 0 or an id past the table.</summary>
    public static SpellInfo? Get(byte spell) => spell is >= 1 and <= Count ? Rows[spell - 1] : null;

    private static readonly SpellInfo[] Rows =
    [
        new(0, 1, 6, 0, 6, 0, 10, 3, 0, 4, 1, 2, 10, 1, 0, 0), // 1 Bless
        new(1, 2, 0, 0, 4, 1, 4, 2, 0, 4, 48, 2, 3, 1, 0, 0), // 2 Barkskin
        new(0, 1, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 5, 1, 0, 0), // 3 Cure Light Wounds
        new(1, 2, 8, 0, 60, 0, 4, 0, 1, 4, 11, 1, 4, 2, 1, 0), // 4 Charm Person/Mammal
        new(0, 1, 3, 0, 10, 0, 0, 1, 0, 4, 5, 2, 1, 0, 0, 0), // 5 Detect Magic
        new(0, 1, 0, 0, 0, 3, 4, 2, 0, 4, 8, 2, 4, 1, 0, 0), // 6 Protection From Evil
        new(0, 7, 0, 0, 0, 0, 0, 2, 0, 4, 0, 0, 10, 0, 0, 0), // 7 Ressurection
        new(0, 1, 0, 0, 0, 10, 4, 2, 0, 4, 10, 2, 10, 0, 0, 0), // 8 Resist Cold
        new(3, 1, 0, 0, 0, 0, 4, 0, 0, 4, 0, 1, 1, 1, 1, 0), // 9 Burning Hands
        new(3, 1, 12, 0, 60, 60, 4, 0, 1, 4, 11, 1, 1, 4, 1, 0), // 10 Charm Person
        new(3, 1, 0, 0, 0, 2, 0, 1, 0, 4, 5, 2, 1, 0, 0, 0), // 11 Detect Magic
        new(3, 1, 0, 2, 0, 10, 4, 2, 0, 4, 12, 2, 1, 0, 0, 0), // 12 Enlarge
        new(3, 1, 0, 2, 0, 10, 4, 2, 1, 4, 13, 2, 1, 0, 1, 0), // 13 Reduce
        new(3, 1, 0, 0, 0, 1, 0, 1, 0, 4, 14, 0, 1, 0, 0, 0), // 14 Friends
        new(3, 1, 6, 4, 0, 0, 4, 0, 0, 4, 0, 1, 1, 6, 1, 0), // 15 Magic Missile
        new(3, 1, 0, 0, 0, 2, 4, 2, 0, 4, 8, 2, 1, 1, 0, 0), // 16 Protection From Evil
        new(0, 7, 0, 0, 0, 0, 0, 2, 1, 4, 0, 0, 1, 0, 0, 0), // 17 Restoration
        new(3, 1, 0, 0, 0, 2, 0, 1, 0, 4, 16, 0, 10, 0, 0, 0), // 18 Read Magic
        new(3, 1, 0, 0, 0, 5, 0, 1, 0, 4, 17, 2, 1, 1, 0, 0), // 19 Shield
        new(3, 1, 255, 0, 0, 0, 4, 0, 0, 4, 0, 1, 1, 1, 1, 0), // 20 Shocking Grasp
        new(3, 1, 3, 4, 0, 5, 9, 0, 0, 4, 53, 1, 1, 3, 1, 1), // 21 Sleep
        new(0, 2, 0, 0, 30, 0, 0, 1, 0, 4, 19, 0, 5, 0, 0, 0), // 22 Find Traps
        new(0, 2, 6, 0, 4, 1, 6, 0, 1, 4, 52, 1, 5, 5, 1, 0), // 23 Hold Person
        new(0, 2, 0, 0, 0, 10, 4, 2, 0, 4, 20, 2, 5, 0, 0, 0), // 24 Resist Fire
        new(0, 2, 12, 0, 0, 2, 31, 0, 1, 4, 21, 1, 5, 1, 1, 1), // 25 Silence, 15' Radius
        new(0, 2, 0, 0, 0, 60, 4, 2, 0, 4, 22, 0, 1, 0, 0, 0), // 26 Slow Poison
        new(0, 2, 3, 0, 0, 0, 0xF0, 0, 0, 4, 51, 1, 5, 0, 1, 0), // 27 Snake Charm
        new(0, 2, 3, 0, 0, 1, 0, 1, 0, 4, 23, 2, 5, 1, 0, 0), // 28 Spiritual Hammer
        new(3, 2, 0, 4, 0, 5, 0, 1, 0, 4, 24, 2, 2, 0, 0, 0), // 29 Detect Invisibility
        new(3, 2, 0, 0, 0, 0, 4, 2, 0, 4, 25, 2, 2, 3, 0, 0), // 30 Invisibility
        new(3, 2, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 1, 0, 0, 0), // 31 Knock
        new(3, 2, 0, 0, 0, 2, 0, 1, 0, 4, 28, 2, 2, 2, 0, 0), // 32 Mirror Image
        new(3, 2, 1, 1, 0, 1, 4, 0, 1, 4, 29, 1, 2, 1, 1, 0), // 33 Ray of Enfeeblement
        new(3, 2, 3, 0, 0, 1, 9, 0, 3, 0, 30, 1, 2, 4, 1, 1), // 34 Stinking Cloud
        new(3, 2, 0, 0, 0, 60, 0, 2, 0, 4, 38, 0, 10, 0, 0, 0), // 35 Strength
        new(4, 7, 1, 0, 0, 0, 8, 3, 1, 4, 0, 2, 0, 5, 1, 0), // 36 (no name)
        new(0, 3, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 10, 1, 0, 0), // 37 Cure Blindness
        new(0, 3, 255, 0, 0, 0, 4, 0, 1, 4, 33, 1, 10, 2, 1, 0), // 38 Cause Blindness
        new(0, 3, 0, 0, 0, 0, 0, 2, 0, 4, 0, 0, 100, 0, 0, 0), // 39 Cure Disease
        new(0, 6, 0, 0, 0, 0, 4, 0, 0, 4, 0, 1, 10, 6, 1, 0), // 40 Harm
        new(0, 3, 6, 0, 0, 0, 9, 2, 0, 4, 0, 2, 4, 0, 1, 1), // 41 Dispel Magic
        new(0, 3, 0, 0, 0, 1, 0, 3, 0, 4, 49, 2, 6, 3, 0, 0), // 42 Prayer
        new(0, 3, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 6, 0, 0, 0), // 43 Remove Curse
        new(0, 3, 255, 0, 0, 10, 4, 0, 1, 4, 36, 1, 6, 2, 1, 0), // 44 Bestow Curse
        new(3, 3, 0, 0, 0, 1, 0, 1, 0, 4, 37, 2, 1, 3, 0, 0), // 45 Blink
        new(3, 3, 12, 0, 0, 1, 9, 2, 0, 4, 0, 2, 3, 0, 1, 1), // 46 Dispel Magic
        new(3, 3, 10, 1, 0, 0, 11, 0, 2, 4, 0, 1, 3, 7, 1, 3), // 47 Fireball
        new(3, 3, 6, 0, 3, 1, 10, 3, 0, 4, 39, 2, 3, 5, 0, 0), // 48 Haste
        new(3, 3, 12, 0, 0, 2, 7, 0, 1, 4, 52, 1, 3, 5, 1, 0), // 49 Hold Person
        new(3, 3, 0, 0, 0, 0, 9, 3, 0, 4, 25, 2, 3, 1, 0, 0), // 50 Invisibility, 10' Radius
        new(3, 3, 4, 1, 0, 0, 8, 0, 2, 4, 0, 1, 3, 5, 1, 0), // 51 Lightning Bolt
        new(3, 3, 0, 0, 0, 2, 4, 2, 0, 4, 45, 2, 3, 1, 0, 0), // 52 Protection From Evil, 10' Radius
        new(0, 6, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 10, 1, 0, 0), // 53 Heal
        new(3, 3, 0, 0, 0, 10, 4, 2, 0, 4, 41, 2, 3, 1, 0, 0), // 54 Protection From Normal Missiles
        new(3, 3, 9, 1, 3, 1, 10, 0, 0, 4, 42, 1, 3, 3, 1, 0), // 55 Slow
        new(3, 6, 0, 4, 0, 0, 4, 0, 0, 4, 0, 1, 5, 3, 1, 0), // 56 Death Spell
        new(4, 6, 0, 0, 0, 0, 0, 1, 0, 4, 39, 2, 0, 2, 0, 0), // 57 (no name)
        new(0, 4, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 7, 1, 0, 0), // 58 Cure Serious Wounds
        new(4, 6, 0, 0, 0, 0, 0, 1, 0, 4, 38, 2, 0, 1, 0, 0), // 59 (no name)
        new(3, 6, 0, 2, 0, 0, 4, 0, 1, 4, 0, 1, 6, 6, 1, 0), // 60 Disentegrate
        new(4, 6, 6, 0, 0, 0, 4, 0, 1, 0, 52, 1, 0, 5, 1, 0), // 61 (no name)
        new(4, 6, 0, 0, 0, 0, 0, 1, 0, 4, 39, 2, 0, 1, 0, 0), // 62 (no name)
        new(3, 6, 0, 0, 0, 1, 0, 1, 0, 4, 59, 2, 1, 4, 0, 0), // 63 Globe Of Invulnerability
        new(4, 6, 7, 0, 0, 0, 11, 0, 2, 4, 0, 1, 0, 6, 1, 3), // 64 (no name)
        new(4, 6, 12, 0, 0, 0, 4, 0, 0, 4, 0, 1, 0, 5, 1, 0), // 65 (no name)
        new(3, 6, 0, 4, 0, 0, 4, 2, 0, 4, 0, 2, 6, 1, 0, 0), // 66 Stone to Flesh
        new(0, 4, 0, 0, 0, 0, 0, 2, 0, 4, 0, 0, 7, 0, 0, 0), // 67 Neutralize Poison
        new(0, 4, 0, 0, 0, 0, 4, 0, 1, 0, 0, 1, 7, 5, 1, 0), // 68 Poison
        new(0, 4, 3, 0, 0, 10, 4, 2, 0, 4, 45, 2, 7, 1, 0, 0), // 69 Protection Evil, 10' Radius
        new(0, 4, 3, 0, 0, 2, 4, 0, 0, 4, 3, 1, 7, 2, 1, 0), // 70 Sticks to Snakes
        new(0, 5, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 8, 1, 0, 0), // 71 Cure Critical Wounds
        new(3, 6, 0, 4, 0, 0, 4, 0, 1, 4, 0, 1, 6, 5, 1, 0), // 72 Flesh to Stone
        new(0, 5, 0, 0, 0, 1, 0, 0, 0, 4, 34, 1, 8, 0, 0, 0), // 73 Dispel Evil
        new(0, 5, 6, 0, 0, 0, 4, 0, 2, 4, 0, 1, 8, 5, 1, 0), // 74 Flame Strike
        new(0, 5, 0, 0, 0, 0, 0, 2, 0, 4, 0, 0, 10, 0, 0, 0), // 75 Raise Dead
        new(0, 5, 3, 0, 0, 0, 4, 0, 1, 4, 0, 1, 10, 6, 1, 0), // 76 Slay Living
        new(1, 1, 3, 0, 12, 0, 0, 1, 0, 4, 5, 2, 3, 0, 0, 0), // 77 Detect Magic
        new(1, 1, 8, 0, 10, 0, 11, 0, 1, 4, 0, 1, 3, 2, 1, 0), // 78 Entangle
        // DECIDED (user, 2026-12-25): DQK's effects for 79 (13, magically highlighted) and 80 (153, invisible to animals);
        // gdconsts.pas gives 7, which replaces the target's attacks, and 69, a paralyzing touch.
        new(1, 1, 8, 0, 0, 4, 5, 0, 1, 4, 13, 1, 3, 1, 1, 0), // 79 Faerie Fire
        new(1, 1, 255, 0, 10, 1, 4, 2, 0, 4, 153, 2, 4, 0, 1, 0), // 80 Invisibility to Animals
        new(3, 4, 6, 0, 0, 0, 5, 0, 1, 4, 11, 1, 4, 6, 1, 0), // 81 Charm Monsters
        new(3, 4, 12, 0, 2, 1, 11, 0, 1, 4, 35, 1, 4, 5, 1, 0), // 82 Confusion
        new(3, 4, 0, 3, 0, 0, 8, 0, 0, 4, 0, 1, 1, 0, 1, 0), // 83 Dimension Door
        new(3, 4, 6, 0, 0, 1, 8, 0, 1, 4, 111, 1, 4, 5, 1, 0), // 84 Fear
        new(3, 4, 0, 0, 2, 1, 0, 1, 0, 4, 0, 2, 4, 4, 0, 0), // 85 Fire Shield
        new(3, 4, 0, 1, 0, 1, 4, 0, 1, 4, 27, 1, 4, 2, 1, 0), // 86 Fumble
        new(3, 4, 0, 1, 0, 0, 10, 0, 0, 4, 0, 1, 4, 5, 1, 0), // 87 Ice Storm
        new(3, 4, 0, 1, 0, 1, 0, 1, 0, 4, 63, 2, 4, 5, 0, 0), // 88 Minor Globe Of Invulnerability
        new(3, 4, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 4, 0, 0, 0), // 89 Remove Curse
        new(3, 5, 0, 0, 0, 1, 0, 1, 0, 4, 60, 2, 5, 3, 0, 0), // 90 Iron Skin
        new(3, 5, 2, 0, 0, 1, 9, 0, 0, 4, 0, 2, 5, 1, 1, 0), // 91 Cloud Kill
        new(3, 5, 6, 0, 0, 0, 8, 0, 2, 4, 0, 1, 5, 4, 1, 0), // 92 Cone of Cold
        // DECIDED (user, 2026-12-24, MG-9): Feeblemind (61); gdconsts.pas gives 68, which drains two levels.
        new(3, 5, 16, 0, 0, 0, 4, 0, 1, 4, 61, 1, 5, 2, 1, 0), // 93 Feeblemind
        new(3, 5, 0, 1, 0, 1, 7, 0, 1, 4, 52, 1, 5, 6, 1, 0), // 94 Hold Monsters
        new(4, 6, 0, 0, 0, 1, 0, 1, 0, 4, 73, 2, 10, 0, 0, 0), // 95 (no name)
        new(4, 6, 0, 0, 0, 10, 0, 1, 0, 4, 97, 2, 10, 0, 0, 0), // 96 (no name)
        new(4, 6, 0, 0, 6, 0, 0, 1, 0, 4, 25, 2, 0, 0, 0, 0), // 97 (no name)
        new(3, 5, 0, 0, 0, 1, 4, 2, 0, 4, 74, 2, 6, 4, 0, 0), // 98 Fire Touch
        new(4, 6, 0, 0, 0, 0, 0, 1, 0, 4, 0, 2, 0, 0, 0, 0), // 99 (no name)
        // DECIDED (user, 2026-12-26): gdconsts.pas:1964-1966 (DKK) gives the mage's Bestow Curse (100) effect id 0, range 0 and 10 a
        // level, so it curses no one. The port uses DQK's row (spelltab.c:273): it curses (36), at range 3, for 3 a caster level.
        new(3, 4, 3, 0, 0, 3, 4, 0, 1, 4, 36, 1, 4, 3, 1, 0), // 100 Bestow Curse
        new(2, 0, 0, 0, 0, 2, 4, 2, 0, 4, 45, 2, 3, 1, 0, 0), // 101 Protection From Evil 10' Radius
        new(2, 0, 12, 0, 0, 2, 31, 0, 1, 4, 21, 1, 5, 1, 1, 1), // 102 Silence 15' radius
        new(2, 0, 0, 0, 10, 0, 0, 1, 0, 4, 5, 2, 0, 0, 0, 0), // 103 Detect Magic
        new(2, 0, 0, 0, 0, 0, 4, 2, 0, 4, 2, 2, 6, 0, 0, 0), // 104 Remove Curse
        new(2, 0, 6, 0, 6, 0, 10, 3, 0, 4, 1, 2, 10, 1, 0, 0), // 105 Bless
        new(2, 0, 12, 0, 0, 0, 4, 0, 1, 4, 11, 1, 1, 5, 1, 0), // 106 Charm Person
        new(2, 0, 0, 0, 0, 0, 4, 0, 0, 4, 0, 1, 1, 1, 1, 0), // 107 Burning Hands
        new(3, 7, 10, 4, 0, 0, 11, 0, 2, 4, 0, 1, 1, 9, 1, 0), // 108 Delay Blast Fireball
        new(3, 7, 0, 4, 0, 0, 10, 3, 0, 4, 25, 2, 7, 3, 0, 0), // 109 Mass Invisibility
        new(3, 7, 0, 2, 0, 0, 4, 0, 0, 4, 6, 1, 1, 5, 1, 0), // 110 Power Word Stun
        new(3, 8, 0, 1, 0, 0, 10, 0, 1, 4, 10, 1, 8, 6, 1, 0), // 111 Mass Charm
        new(3, 8, 3, 0, 0, 0, 4, 2, 0, 4, 58, 2, 1, 0, 0, 0), // 112 Mind Blank
        new(3, 8, 255, 0, 0, 0, 4, 0, 0, 4, 57, 1, 5, 5, 1, 0), // 113 Otto's Irresitable Dance
        new(3, 8, 0, 1, 0, 0, 10, 0, 0, 4, 0, 1, 1, 3, 1, 0), // 114 Power Word Blind
    ];
}
