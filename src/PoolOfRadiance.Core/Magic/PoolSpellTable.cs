namespace PoolOfRadiance.Core.Magic;

/// <summary>A row of Pool of Radiance's spell table (POOLVARS.PAS, TSpellEntry), its bytes in order.</summary>
/// <param name="Class">0 cleric, 1 magic-user, 2 an item's or a monster's.</param>
/// <param name="Range">The reach, with <paramref name="RangePerLevel"/> per caster level; 255 touches, with a roll to hit.</param>
/// <param name="Duration">The effect's duration, with <paramref name="DurationPerLevel"/> per caster level.</param>
/// <param name="Targeting">How a fight picks the targets.</param>
/// <param name="CampTarget">Outside a fight: 0 combat only, 1 the caster, 2 a member, 4 the party.</param>
/// <param name="SaveEffect">What a save does: 0 none, 1 negates, 2 halves.</param>
/// <param name="SaveKind">The saving throw.</param>
/// <param name="Effect">Pool of Radiance's number of the effect left on a target.</param>
/// <param name="UsedIn">0 the camp, 1 a fight, 2 both.</param>
/// <param name="CastingTime">A third of it delays the cast in a fight.</param>
/// <param name="Priority">How readily the computer picks it.</param>
/// <param name="Offensive">0 for a spell the computer casts on itself.</param>
/// <param name="FriendlyRadius">The radius the computer keeps its own side out of.</param>
public readonly record struct PoolSpellRow(
    byte Class, byte Level, byte Range, byte RangePerLevel, byte Duration, byte DurationPerLevel, byte Targeting,
    byte CampTarget, byte SaveEffect, byte SaveKind, byte Effect, byte UsedIn, byte CastingTime, byte Priority,
    byte Offensive, byte FriendlyRadius);

/// <summary>The spell table of DS:31FA, spells 0 to 67.</summary>
public static class PoolSpellTable
{
    private static readonly PoolSpellRow[] Rows =
    [
        new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        new(0, 1, 6, 0, 6, 0, 10, 4, 0, 4, 1, 2, 10, 2, 0, 0),
        new(0, 1, 6, 0, 6, 0, 10, 0, 0, 4, 2, 1, 10, 3, 1, 0),
        new(0, 1, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 5, 1, 0, 0),
        new(0, 1, 255, 0, 0, 0, 4, 0, 0, 4, 0, 1, 5, 2, 1, 0),
        new(0, 1, 3, 0, 10, 0, 0, 1, 0, 4, 5, 2, 1, 0, 0, 0),
        new(0, 1, 0, 0, 0, 3, 4, 2, 0, 4, 8, 2, 4, 1, 0, 0),
        new(0, 1, 0, 0, 0, 3, 4, 2, 0, 4, 9, 2, 4, 2, 0, 0),
        new(0, 1, 0, 0, 0, 10, 4, 2, 0, 4, 10, 2, 10, 0, 0, 0),
        new(1, 1, 0, 0, 0, 0, 4, 0, 0, 4, 0, 1, 1, 4, 1, 0),
        new(1, 1, 12, 0, 0, 0, 4, 0, 1, 4, 11, 1, 1, 6, 1, 0),
        new(1, 1, 0, 0, 0, 2, 0, 1, 0, 4, 5, 2, 1, 0, 0, 0),
        new(1, 1, 0, 2, 0, 10, 4, 2, 0, 4, 12, 2, 1, 0, 0, 0),
        new(1, 1, 0, 2, 0, 10, 4, 2, 1, 4, 13, 2, 1, 0, 1, 0),
        new(1, 1, 0, 0, 0, 1, 0, 1, 0, 4, 14, 0, 1, 0, 0, 0),
        new(1, 1, 6, 4, 0, 0, 4, 0, 0, 4, 0, 1, 1, 6, 1, 0),
        new(1, 1, 0, 0, 0, 2, 4, 2, 0, 4, 8, 2, 1, 1, 0, 0),
        new(1, 1, 0, 0, 0, 2, 4, 2, 0, 4, 9, 2, 1, 2, 0, 0),
        new(1, 1, 0, 0, 0, 2, 0, 1, 0, 4, 16, 0, 10, 0, 0, 0),
        new(1, 1, 0, 0, 0, 5, 0, 1, 0, 4, 17, 2, 1, 3, 0, 0),
        new(1, 1, 255, 0, 0, 0, 4, 0, 0, 4, 0, 1, 1, 4, 1, 0),
        new(1, 1, 3, 4, 0, 5, 9, 0, 0, 4, 53, 1, 1, 7, 1, 1),
        new(0, 2, 0, 0, 30, 0, 0, 1, 0, 4, 19, 0, 5, 0, 0, 0),
        new(0, 2, 6, 0, 4, 1, 6, 0, 1, 4, 52, 1, 5, 7, 1, 0),
        new(0, 2, 0, 0, 0, 10, 4, 2, 0, 4, 20, 2, 5, 2, 0, 0),
        new(0, 2, 12, 0, 0, 2, 31, 0, 3, 4, 21, 1, 5, 4, 1, 1),
        new(0, 2, 0, 0, 0, 60, 4, 2, 0, 4, 22, 2, 1, 0, 0, 0),
        new(0, 2, 3, 0, 0, 0, 240, 0, 0, 4, 51, 1, 5, 0, 1, 0),
        new(0, 2, 3, 0, 0, 1, 0, 1, 0, 4, 23, 2, 5, 1, 0, 0),
        new(1, 2, 0, 4, 0, 5, 0, 1, 0, 4, 24, 2, 2, 1, 0, 0),
        new(1, 2, 0, 0, 0, 0, 4, 2, 0, 4, 25, 2, 2, 2, 0, 0),
        new(1, 2, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 1, 0, 0, 0),
        new(1, 2, 0, 0, 0, 2, 0, 1, 0, 4, 28, 2, 2, 3, 0, 0),
        new(1, 2, 1, 1, 0, 1, 4, 0, 1, 4, 29, 1, 2, 2, 1, 0),
        new(1, 2, 3, 0, 0, 1, 9, 0, 3, 0, 30, 1, 2, 7, 1, 1),
        new(1, 2, 0, 0, 0, 60, 0, 2, 0, 4, 38, 0, 10, 0, 0, 0),
        new(0, 3, 1, 0, 0, 0, 240, 4, 0, 4, 32, 2, 10, 2, 0, 0),
        new(0, 3, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 10, 0, 0, 0),
        new(0, 3, 255, 0, 0, 0, 4, 0, 1, 4, 33, 1, 10, 3, 1, 0),
        new(0, 3, 0, 0, 0, 0, 0, 2, 0, 4, 0, 0, 100, 0, 0, 0),
        new(0, 3, 255, 0, 0, 0, 4, 0, 1, 4, 34, 1, 100, 4, 1, 0),
        new(0, 3, 6, 0, 0, 0, 9, 2, 0, 4, 0, 2, 4, 5, 1, 1),
        new(0, 3, 0, 0, 0, 1, 0, 1, 0, 4, 49, 2, 6, 6, 0, 0),
        new(0, 3, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 6, 0, 0, 0),
        new(0, 3, 255, 0, 0, 10, 4, 0, 1, 4, 36, 1, 6, 4, 1, 0),
        new(1, 3, 0, 0, 0, 1, 0, 1, 0, 4, 37, 1, 1, 2, 0, 0),
        new(1, 3, 12, 0, 0, 1, 9, 2, 0, 4, 0, 2, 3, 2, 1, 1),
        new(1, 3, 10, 1, 0, 0, 11, 0, 2, 4, 0, 1, 3, 7, 1, 3),
        new(1, 3, 6, 0, 3, 1, 10, 4, 0, 4, 39, 2, 3, 3, 0, 0),
        new(1, 3, 12, 0, 0, 2, 7, 0, 1, 4, 52, 1, 3, 6, 1, 0),
        new(1, 3, 0, 0, 0, 0, 9, 4, 0, 4, 25, 2, 3, 1, 0, 0),
        new(1, 3, 4, 1, 0, 0, 8, 0, 2, 4, 0, 1, 3, 7, 1, 0),
        new(1, 3, 0, 0, 0, 2, 4, 2, 0, 4, 45, 2, 3, 1, 0, 0),
        new(1, 3, 0, 0, 0, 2, 4, 2, 0, 4, 46, 2, 3, 2, 0, 0),
        new(1, 3, 0, 0, 0, 10, 4, 2, 0, 4, 41, 2, 3, 3, 0, 0),
        new(1, 3, 9, 1, 3, 1, 10, 0, 0, 4, 42, 1, 3, 5, 1, 0),
        new(0, 7, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 6, 0, 0, 0),
        new(2, 6, 0, 0, 0, 0, 0, 1, 0, 4, 39, 2, 0, 3, 0, 0),
        new(2, 6, 0, 0, 0, 0, 4, 2, 0, 4, 0, 2, 0, 1, 0, 0),
        new(2, 6, 0, 0, 0, 0, 0, 1, 0, 4, 38, 2, 0, 1, 0, 0),
        new(2, 6, 4, 4, 0, 0, 4, 0, 2, 4, 0, 1, 0, 7, 1, 0),
        new(2, 6, 6, 0, 0, 0, 4, 0, 1, 0, 52, 1, 0, 7, 1, 0),
        new(2, 6, 0, 0, 0, 0, 0, 1, 0, 4, 39, 2, 0, 1, 0, 0),
        new(2, 6, 0, 0, 0, 0, 7, 4, 0, 4, 71, 2, 0, 2, 0, 0),
        new(2, 6, 7, 0, 0, 0, 11, 0, 2, 4, 0, 1, 0, 7, 1, 3),
        new(2, 6, 12, 0, 0, 0, 4, 0, 0, 4, 0, 1, 0, 6, 1, 0),
        new(2, 6, 0, 0, 0, 0, 0, 1, 0, 4, 0, 2, 0, 0, 0, 0),
        new(2, 6, 0, 0, 0, 0, 0, 1, 0, 4, 4, 0, 0, 0, 0, 0),
    ];

    /// <summary>The row of Pool of Radiance's spell number; all zero past the table.</summary>
    public static PoolSpellRow Row(byte number) => number < Rows.Length ? Rows[number] : default;
}
