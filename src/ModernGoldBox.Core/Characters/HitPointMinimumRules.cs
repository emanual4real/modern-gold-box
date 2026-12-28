namespace ModernGoldBox.Core.Characters;

/// <summary>
/// The fewest hit points Modify Character allows (CoK and DKK chargen.pas:HpMinimum, PoR OVL16.PAS:MinHitPoints): one a
/// hit die and the Constitution adjustment, shared over the classes.
/// </summary>
public static class HitPointMinimumRules
{
    /// <param name="dice">The levels of the classes added up, with the extra die of a class that starts with two.</param>
    /// <param name="classCount">The classes with a level.</param>
    /// <param name="adjustment">The classes' Constitution adjustments added up.</param>
    /// <returns>At least 1, also for no class and for a penalty as large as the dice.</returns>
    public static byte Minimum(int dice, int classCount, int adjustment) =>
        classCount == 0 ? (byte)1 : (byte)Math.Clamp((dice + adjustment) / classCount, 1, byte.MaxValue);
}
