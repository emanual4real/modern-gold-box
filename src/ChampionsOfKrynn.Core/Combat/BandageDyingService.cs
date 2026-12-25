using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public static class BandageDyingService
{
    public static BandageDyingResult Process(
        IEnumerable<CombatantState> combatants,
        bool applyBandage)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        var found = false;
        Character? bandaged = null;
        foreach (var combatant in combatants)
        {
            if (!combatant.IsPartyMember ||
                combatant.Side != CombatSide.Player ||
                combatant.Character.Status != CreatureStatus.Dying)
            {
                continue;
            }

            found = true;
            if (!applyBandage)
            {
                continue;
            }

            combatant.Character.Status = CreatureStatus.Unconscious;
            combatant.DyingTurns = 0;
            bandaged = combatant.Character;
            applyBandage = false;
        }

        return new(found, bandaged);
    }
}
