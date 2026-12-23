using Krynn.Core.Deities;
using Krynn.Core.Moons;
namespace ChampionsOfKrynn.Core.Characters;

public static class ClassSuborderRules
{
    public static byte GetIndex(
        Character character,
        int classCode)
    {
        ArgumentNullException.ThrowIfNull(character);
        return classCode switch
        {
            0 => DeityRules.ProgressionIndex(character.Identity.Deity),
            2 => 2,
            4 => 6,
            5 => RobeRules.MageProgressionRow((byte)character.Identity.RobeOrder),
            6 => 9,
            7 => character.Identity.KnightOrder switch
            {
                1 => 3,
                2 => 4,
                3 => 5,
                _ => throw new InvalidOperationException(
                    "A Knight requires an order of 1 through 3."),
            },
            _ => throw new ArgumentOutOfRangeException(
                nameof(classCode),
                "The class code has no defined sub-order."),
        };
    }
}
