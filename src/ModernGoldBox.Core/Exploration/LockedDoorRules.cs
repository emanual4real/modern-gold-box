namespace ModernGoldBox.Core.Exploration;

/// <summary>What the menu before a locked door offers.</summary>
public readonly record struct DoorOptions(bool Bash, bool Pick, bool Knock);

/// <summary>What a try at bashing a door came to.</summary>
/// <param name="Opener">The place of the member who forced it, or null.</param>
/// <param name="Rolls">The dice thrown, one for each member who had a chance below certainty.</param>
/// <param name="ClearsBash">A member too weak for a held door was tried, so Bash is not offered at it again.</param>
public sealed record BashAttempt(int? Opener, IReadOnlyList<int> Rolls, bool ClearsBash);

/// <summary>A try at picking a lock: the place of the member who did it, or null, and the dice thrown.</summary>
public sealed record PickAttempt(int? Opener, IReadOnlyList<int> Rolls);

/// <summary>
/// Bash, Pick and the door menu's words (CoK explore.pas:BashDoor, PickLock and ResolveMovement, lines 100-150 and
/// 480-520; PoR OVL14.PAS:DoBash, DoPick and DoWildernessMenu). Death Knights of Krynn has no locked-door menu.
/// </summary>
public static class LockedDoorRules
{
    /// <summary>The menu's words when only Exit is left; the door then counts as a wall.</summary>
    public const string ExitOnlyMenuText = " Exit";

    /// <summary>'Bash', ' Pick', ' Knock' for each open choice, then ' Exit'. With no Bash the text starts with a space.</summary>
    public static string MenuText(DoorOptions options) =>
        (options.Bash ? "Bash" : string.Empty) + (options.Pick ? " Pick" : string.Empty) +
        (options.Knock ? " Knock" : string.Empty) + ExitOnlyMenuText;

    /// <summary>The party's members try in turn to force the door, by strength.</summary>
    /// <param name="held">A held door (barrier type 3), which only great strength forces.</param>
    // DECIDED (user, 2026-12-29): PoR OVL14.PAS:120-145 (DoBash) gives Strength 19 and more no chance at a plain locked
    // door; Pool of Radiance uses CoK's table, which has one.
    public static BashAttempt Bash(IReadOnlyList<(byte Strength, byte Exceptional)> members, bool held, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(random);
        var rolls = new List<int>(members.Count);
        var clearsBash = false;
        for (var index = 0; index < members.Count; index++)
        {
            var (strength, exceptional) = members[index];
            var chance = held ? HeldChance(strength, exceptional) : PlainChance(strength, exceptional);
            if (chance is not var (sides, maximum))
            {
                // A member too weak for a held door ends Bash for this door; a plain door has no such rule.
                clearsBash |= held;
                continue;
            }
            if (sides == 0)
            {
                return new(index, rolls, clearsBash);
            }
            var roll = random.Next(1, sides);
            rolls.Add(roll);
            if (roll <= maximum)
            {
                return new(index, rolls, clearsBash);
            }
        }
        return new(null, rolls, clearsBash);
    }

    /// <summary>Each member rolls 1d100 against its open locks skill; one who is not up does not count.</summary>
    public static PickAttempt Pick(IReadOnlyList<(int OpenLocks, bool Okay)> members, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(random);
        var rolls = new List<int>(members.Count);
        for (var index = 0; index < members.Count; index++)
        {
            var roll = random.Next(1, 100);
            rolls.Add(roll);
            if (roll <= members[index].OpenLocks && members[index].Okay)
            {
                return new(index, rolls);
            }
        }
        return new(null, rolls);
    }

    private static (int Sides, int Maximum)? HeldChance(byte strength, byte exceptional) => strength switch
    {
        18 when exceptional is >= 91 and <= 99 => (6, 1),
        18 when exceptional == 100 => (6, 2),
        19 or 20 => (6, 3),
        21 or 22 => (6, 4),
        23 => (6, 5),
        24 => (8, 7),
        25 => (0, 0),
        _ => null,
    };

    private static (int Sides, int Maximum)? PlainChance(byte strength, byte exceptional) => strength switch
    {
        >= 3 and <= 7 => (6, 1),
        >= 8 and <= 15 => (6, 2),
        16 or 17 => (6, 3),
        18 when exceptional <= 50 => (6, 3),
        18 when exceptional <= 99 => (6, 4),
        18 when exceptional == 100 => (6, 5),
        19 or 20 => (8, 7),
        21 => (10, 9),
        22 or 23 => (12, 11),
        24 => (20, 19),
        25 => (0, 0),
        _ => null,
    };
}
