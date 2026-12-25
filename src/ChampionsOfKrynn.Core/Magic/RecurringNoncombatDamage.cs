using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

internal static class RecurringNoncombatDamage
{
    public static int Apply(Character character)
    {
        if (character.CurrentHitPoints <= 1 ||
            character.HasEffect(KnownEffectIds.CancelDamage) ||
            !character.InPlay)
        {
            return 0;
        }

        if (character.Status is CreatureStatus.Okay or CreatureStatus.Animated)
            character.CurrentHitPoints--;
        else
        {
            character.CurrentHitPoints = 0;
            character.InPlay = false;
        }

        return 1;
    }
}
