using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Core.Characters;

internal static class NoncombatHitPointRestoration
{
    public static bool Restore(Character character, int hitPoints)
    {
        if (character.Status is not (
                CreatureStatus.Okay or
                CreatureStatus.Animated or
                CreatureStatus.Unconscious or
                CreatureStatus.Dying))
        {
            return false;
        }

        var restored = unchecked((byte)(character.CurrentHitPoints + hitPoints));
        character.CurrentHitPoints = restored > character.MaximumHitPoints
            ? character.MaximumHitPoints
            : restored;

        if (!character.InPlay)
        {
            if (character.Status == CreatureStatus.Dying)
                character.Status = CreatureStatus.Unconscious;
            if (character.Status == CreatureStatus.Unconscious)
            {
                character.Status = CreatureStatus.Okay;
                character.InPlay = true;
            }
        }

        return true;
    }
}
