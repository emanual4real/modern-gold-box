using ModernGoldBox.Core.Characters;

namespace Krynn.Core.Characters;

/// <summary>
/// The Krynn games' training rules (CoK and DKK chargen.pas:TrainingMenu): <see cref="LevelTrainingRules"/> with their
/// class bits, their own trim of the experience and their level caps by race.
/// </summary>
public static class TrainingRules
{
    private const int Classes = 8;

    /// <summary>chargen.pas:CanLevelUp and TrainingMenu: whether a class in <paramref name="classMask"/> can gain a level.</summary>
    public static bool HasEarnedLevel(
        IReadOnlyList<sbyte> levels, int experience, byte classMask, Func<int, int, bool> capped, Func<int, int, int> nextLevel) =>
        LevelTrainingRules.HasEarnedLevel(
            levels, experience, classMask, KrynnClassTables.TrainingClassBits, capped, nextLevel);

    /// <summary>CoK chargen.pas:1700-1760, DKK chargen.pas:1668-1730: the classes ready to train and the experience to keep.</summary>
    // SOURCE DEFECT: CoK chargen.pas:1737-1752, DKK chargen.pas:1704-1721 choose the experience to keep from the level of the
    // last class held, not from that of each class; kept as it is.
    public static TrainingReadiness Find(
        IReadOnlyList<sbyte> levels, int experience, bool free, Func<int, int, bool> capped, Func<int, int, int> nextLevel)
    {
        var found = LevelTrainingRules.Find(
            levels, experience, free, KrynnClassTables.TrainingClassBits, capped, nextLevel);
        var last = Enumerable.Range(0, Classes).Where(index => levels[index] > 0).DefaultIfEmpty(-1).Last();
        if (found.Ready != 0 && last >= 0 && nextLevel(last, levels[last]) > 0)
        {
            found = found with
            {
                Trim = LevelTrainingRules.Trimmed(found.Trim, nextLevel(last, levels[last] + 1), found.Experience),
            };
        }

        return found;
    }

    /// <summary>
    /// The classes a training advances. Cleric and Druid share a mask bit, as do Paladin and Knight, so a class advances only
    /// when the character already has it.
    /// </summary>
    public static IReadOnlyList<int> AdvancingClasses(IReadOnlyList<sbyte> levels, byte classMask) =>
        LevelTrainingRules.AdvancingClasses(levels, classMask, KrynnClassTables.TrainingClassBits);

    /// <summary>DKK's level caps by race. A race outside the table (a monster) is capped.</summary>
    public static bool RacialCapReached(Race race, int classIndex, int level) =>
        (int)race < 0 || (int)race >= KrynnClassTables.RacialLevelCaps.Length
        || KrynnClassTables.RacialLevelCaps[(int)race][classIndex] <= level;
}
