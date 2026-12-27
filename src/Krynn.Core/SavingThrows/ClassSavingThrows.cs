using Krynn.Core.Characters;

namespace Krynn.Core.SavingThrows;

/// <summary>classcal.pas:RecalcSaves (CoK 258-305, DKK 217-260): a character's five saving throws from their classes.</summary>
public static class ClassSavingThrows
{
    public const int Count = 5;

    /// <param name="table">The game's saves by class, level (from 1) and save.</param>
    /// <param name="classLevels">The level in each of the eight classes.</param>
    /// <param name="hasBonusItem">An equipped item with effect 6, which gives any race the dwarves' and kender's bonus.</param>
    /// <returns>Each save: the lowest of the classes' rows (20 with no class), plus Constitution's bonus to the first.</returns>
    public static byte[] Calculate(
        byte[][][] table,
        IReadOnlyList<sbyte> classLevels,
        Race race,
        int constitution,
        bool hasBonusItem)
    {
        var saves = new byte[Count];
        for (var save = 0; save < Count; save++)
        {
            saves[save] = 20;
            for (var cls = 0; cls < table.Length; cls++)
            {
                if (classLevels[cls] > 0 && classLevels[cls] <= table[cls].Length)
                {
                    saves[save] = Math.Min(saves[save], table[cls][classLevels[cls] - 1][save]);
                }
            }
        }

        if (race is Race.MountainDwarf or Race.Kender or Race.HillDwarf || hasBonusItem)
        {
            saves[0] += (byte)(constitution switch
            {
                >= 4 and <= 6 => 1,
                >= 7 and <= 10 => 2,
                >= 11 and <= 13 => 3,
                >= 14 and <= 17 => 4,
                18 => 5,
                _ => 0,
            });
        }

        saves[0] += (byte)(constitution switch
        {
            19 or 20 => 1,
            21 or 22 => 2,
            23 or 24 => 3,
            25 => 4,
            _ => 0,
        });
        return saves;
    }
}
