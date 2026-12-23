using Krynn.Core.Characters;
using Krynn.Core.Deities;
namespace ChampionsOfKrynn.Core.Characters;

public static class CharacterCreationAlignmentRules
{
    // PORT DEFECT: user override (2026-12-23). CoK's classAlignMask (gdconsts.pas:1035-1036) gives Thief, Cleric/Thief, Fighter/Thief,
    // Fighter/Mage/Thief and Mage/Thief $0E, which leaves out Chaotic Neutral; both games now use DKK's table (classAlignments,
    // DKK gdconsts.pas:2166-2167), which allows it.
    private static readonly IReadOnlyList<byte> ClassMasks = KrynnNames.ClassAlignmentMask;

    private static readonly sbyte[] Choices = [0, 1, 3, 4, 6, 7];

    public static IReadOnlyList<sbyte> For(
        CharacterClass characterClass,
        sbyte deity)
    {
        var index = (int)characterClass;
        if ((uint)index >= ClassMasks.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(characterClass));
        }

        if (deity is < 0 or > 7)
        {
            throw new ArgumentOutOfRangeException(nameof(deity));
        }

        var deityMask = (int)DeityRules.AlignmentMask(deity);
        var mask = ClassMasks[index] & deityMask;
        return Choices.Where((_, slot) => (mask & (1 << slot)) != 0).ToArray();
    }
}
