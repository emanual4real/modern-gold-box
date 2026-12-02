namespace ChampionsOfKrynn.Core.Characters;

public static class CharacterCreationAlignmentRules
{
    private static readonly byte[] ClassMasks =
    [
        0x3F, 0x3F, 0x3F, 0x01, 0x15, 0x3F, 0x0E, 0x01, 0x3F,
        0x3F, 0x15, 0x3F, 0x0E, 0x3F, 0x0E, 0x0E, 0x0E,
    ];

    private static readonly sbyte[] Choices = [0, 1, 3, 4, 6, 7];

    public static IReadOnlyList<sbyte> For(
        CharacterClass characterClass,
        sbyte deity)
    {
        var index = (int)characterClass;
        if ((uint)index >= ClassMasks.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(characterClass));
        }

        if (deity is < 0 or > 7)
        {
            throw new ArgumentOutOfRangeException(nameof(deity));
        }

        var deityMask = deity switch
        {
            0 => 0xFF,
            <= 4 => 0x15,
            _ => 0x2E,
        };
        var mask = ClassMasks[index] & deityMask;
        return Choices.Where((_, slot) => (mask & (1 << slot)) != 0).ToArray();
    }
}
