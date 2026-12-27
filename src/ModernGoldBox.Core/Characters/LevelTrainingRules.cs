namespace ModernGoldBox.Core.Characters;

/// <summary>What a visit to a trainer finds.</summary>
/// <param name="Held">The mask of the classes held.</param>
/// <param name="Ready">The mask of the classes with the experience for their next level.</param>
/// <param name="Experience">The experience, raised to what the next levels need when training is free.</param>
/// <param name="Trim">What the experience is lowered to so a character gains one level at a time; 0 to leave it.</param>
public readonly record struct TrainingReadiness(byte Held, byte Ready, int Experience, int Trim);

/// <summary>
/// The training rules of CoK and DKK chargen.pas:TrainingMenu and PoR OVL16.PAS:1198-1340. Each game gives the trainer's
/// mask bit of each class, its experience table as <c>nextLevel</c> (class index and level held, to the experience the
/// next level needs; 0 or less where there is none) and its level limits as <c>capped</c>.
/// </summary>
public static class LevelTrainingRules
{
    private const int Classes = 8;

    /// <summary>Whether a class in <paramref name="classMask"/> can gain a level.</summary>
    public static bool HasEarnedLevel<TLevel>(
        IReadOnlyList<TLevel> levels, int experience, byte classMask, IReadOnlyList<byte> classBits,
        Func<int, int, bool> capped, Func<int, int, int> nextLevel)
        where TLevel : IConvertible
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(classBits);
        for (var index = 0; index < Classes; index++)
        {
            var level = levels[index].ToInt32(null);
            if (level <= 0 || (classBits[index] & classMask) == 0 || capped(index, level))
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

    /// <summary>The classes ready to train and the experience to keep.</summary>
    public static TrainingReadiness Find<TLevel>(
        IReadOnlyList<TLevel> levels, int experience, bool free, IReadOnlyList<byte> classBits,
        Func<int, int, bool> capped, Func<int, int, int> nextLevel)
        where TLevel : IConvertible
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(classBits);
        byte held = 0;
        byte ready = 0;
        var trim = 0;
        for (var index = 0; index < Classes; index++)
        {
            var level = levels[index].ToInt32(null);
            if (level <= 0)
            {
                continue;
            }

            held |= classBits[index];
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

            ready |= classBits[index];
            trim = Trimmed(trim, nextLevel(index, level + 1), experience);
        }

        return new(held, ready, experience, trim);
    }

    /// <summary>
    /// The experience to keep after one more class's level after next: it is trimmed only once it has reached that
    /// level's need, and is never raised.
    /// </summary>
    public static int Trimmed(int trim, int following, int experience) =>
        following > 0 && experience >= following && following > trim ? following - 1 : trim;

    /// <summary>
    /// The classes a training advances. Classes may share a mask bit, so a class advances only when the character
    /// already has it.
    /// </summary>
    public static IReadOnlyList<int> AdvancingClasses<TLevel>(
        IReadOnlyList<TLevel> levels, byte classMask, IReadOnlyList<byte> classBits)
        where TLevel : IConvertible
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(classBits);
        return [.. Enumerable.Range(0, Classes)
            .Where(index => levels[index].ToInt32(null) > 0 && (classBits[index] & classMask) != 0)];
    }
}
