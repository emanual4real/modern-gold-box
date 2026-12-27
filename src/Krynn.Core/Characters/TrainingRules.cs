namespace Krynn.Core.Characters;

/// <summary>What a visit to a trainer finds.</summary>
/// <param name="Held">The mask of the classes held.</param>
/// <param name="Ready">The mask of the classes with the experience for their next level.</param>
/// <param name="Experience">The experience, raised to what the next levels need when training is free.</param>
/// <param name="Trim">What the experience is lowered to so a character gains one level at a time; 0 to leave it.</param>
public readonly record struct TrainingReadiness(byte Held, byte Ready, int Experience, int Trim);

/// <summary>
/// The training rules of CoK and DKK chargen.pas:TrainingMenu. Each game gives its own experience table as <c>nextLevel</c>
/// (class index and level held, to the experience the next level needs; 0 or less where there is none) and its level limits as
/// <c>capped</c>.
/// </summary>
public static class TrainingRules
{
    private const int Classes = 8;

    /// <summary>chargen.pas:CanLevelUp and TrainingMenu: whether a class in <paramref name="classMask"/> can gain a level.</summary>
    public static bool HasEarnedLevel(
        IReadOnlyList<sbyte> levels, int experience, byte classMask, Func<int, int, bool> capped, Func<int, int, int> nextLevel)
    {
        for (var index = 0; index < Classes; index++)
        {
            int level = levels[index];
            if (level <= 0 || (KrynnClassTables.TrainingClassBits[index] & classMask) == 0 || capped(index, level))
            {
                continue;
            }

            var required = nextLevel(index, level);
            if (required > 0 && experience >= required)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>CoK chargen.pas:1700-1760, DKK chargen.pas:1668-1730: the classes ready to train and the experience to keep.</summary>
    // SOURCE DEFECT: CoK chargen.pas:1737-1752, DKK chargen.pas:1704-1721 choose the experience to keep from the level of the
    // last class held, not from that of each class; kept as it is.
    public static TrainingReadiness Find(
        IReadOnlyList<sbyte> levels, int experience, bool free, Func<int, int, bool> capped, Func<int, int, int> nextLevel)
    {
        byte held = 0;
        byte ready = 0;
        var trim = 0;
        var lastClass = 0;
        var lastLevel = 0;
        for (var index = 0; index < Classes; index++)
        {
            int level = levels[index];
            if (level <= 0)
            {
                continue;
            }

            held |= KrynnClassTables.TrainingClassBits[index];
            lastClass = index;
            lastLevel = level;
            if (capped(index, level))
            {
                continue;
            }

            var required = nextLevel(index, level);
            if (required <= 0)
            {
                continue;
            }

            if (free && required > experience)
            {
                experience = required;
            }

            if (required > experience)
            {
                continue;
            }

            ready |= KrynnClassTables.TrainingClassBits[index];
            trim = Trimmed(trim, nextLevel(index, level + 1), experience);
        }

        if (ready != 0 && nextLevel(lastClass, lastLevel) > 0)
        {
            trim = Trimmed(trim, nextLevel(lastClass, lastLevel + 1), experience);
        }

        return new(held, ready, experience, trim);
    }

    // Experience is trimmed only once it has reached the need of the level after next; it is never raised.
    private static int Trimmed(int trim, int following, int experience) =>
        following > 0 && experience >= following && following > trim ? following - 1 : trim;

    /// <summary>
    /// The classes a training advances. Cleric and Druid share a mask bit, as do Paladin and Knight, so a class advances only
    /// when the character already has it.
    /// </summary>
    public static IReadOnlyList<int> AdvancingClasses(IReadOnlyList<sbyte> levels, byte classMask) =>
        [.. Enumerable.Range(0, Classes).Where(index => levels[index] > 0 && (KrynnClassTables.TrainingClassBits[index] & classMask) != 0)];

    /// <summary>DKK's level caps by race. A race outside the table (a monster) is capped.</summary>
    public static bool RacialCapReached(Race race, int classIndex, int level) =>
        (int)race < 0 || (int)race >= KrynnClassTables.RacialLevelCaps.Length
        || KrynnClassTables.RacialLevelCaps[(int)race][classIndex] <= level;
}
