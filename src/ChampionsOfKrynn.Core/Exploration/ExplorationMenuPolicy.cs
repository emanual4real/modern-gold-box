using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Exploration;

public static class ExplorationMenuPolicy
{
    public static bool CanCast(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Status == CreatureStatus.Okay;
    }
}
