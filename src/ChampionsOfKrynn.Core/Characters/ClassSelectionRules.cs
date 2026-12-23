using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Core.Characters;

public static class ClassSelectionRules
{
    public const byte NoClass = 17;

    public static byte FirstEarlierClass(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return FirstPositive(
            character,
            character.Progression.EarlierClassLevels);
    }

    public static byte FirstCurrentClass(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return FirstPositive(
            character,
            character.Progression.ClassLevels);
    }

    public static sbyte CurrentDualClassLevel(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (character.Identity.Race != Race.Human)
        {
            return 0;
        }

        var index = FirstCurrentClass(character);
        return index == NoClass
            ? (sbyte)0
            : character.Progression.ClassLevels[index];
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
