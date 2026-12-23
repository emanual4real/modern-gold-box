using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Core.Characters;

public static class ClassSelectionRules
{
    public const byte NoClass = 17;

    public static byte FirstCurrentClass(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return FirstPositive(
            character,
            character.Progression.ClassLevels);
    }

    private static byte FirstPositive(
        Character character,
        IReadOnlyList<sbyte> levels)
    {
        if (character.Identity.Race != Race.Human)
        {
            return NoClass;
        }

        for (byte index = 0; index < 7; index++)
        {
            if (levels[index] > 0)
            {
                return index;
            }
        }

        return levels[7] > 0
            ? (byte)7
            : NoClass;
    }
}
