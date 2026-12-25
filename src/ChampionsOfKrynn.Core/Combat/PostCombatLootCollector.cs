using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public static class PostCombatLootCollector
{
    public static PostCombatLoot CollectFor(
        PostCombatResolution resolution,
        IEnumerable<CombatantState> combatants,
        bool suppressItems = false)
    {
        ArgumentNullException.ThrowIfNull(resolution);
        return resolution.Outcome == CombatOutcome.PlayerVictory
            ? Collect(combatants, suppressItems)
            : new(Money.Empty, []);
    }

    public static PostCombatLoot Collect(
        IEnumerable<CombatantState> combatants,
        bool suppressItems = false)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        var silver = 0L;
        var copper = 0L;
        var bronze = 0L;
        var platinum = 0L;
        var steel = 0L;
        var gems = 0L;
        var jewelry = 0L;
        var items = new List<Item>();
        foreach (var combatant in combatants)
        {
            var character = combatant.Character;
            if (!IsDefeatedEnemy(combatant))
            {
                continue;
            }

            if (!combatant.IsPartyMember)
            {
                var money = character.Money;
                silver = checked(silver + money.Silver);
                copper = checked(copper + money.Copper);
                bronze = checked(bronze + money.Bronze);
                platinum = checked(platinum + money.Platinum);
                steel = checked(steel + money.Steel);
                gems = checked(gems + money.Gems);
                jewelry = checked(jewelry + money.Jewelry);
            }

            if (suppressItems)
            {
                continue;
            }

            foreach (var item in character.Inventory)
            {
                items.Insert(
                    0,
                    item.Copy(
                        item.Id,
                        item.Quantity,
                        equipped: false));
            }
        }

        return new(
            new(
                silver,
                copper,
                bronze,
                platinum,
                steel,
                gems,
                jewelry),
            items.ToArray());
    }

    private static bool IsDefeatedEnemy(
        CombatantState combatant) =>
        (combatant.Side == CombatSide.Enemy ||
         combatant.Character.Runtime.Hostile == 1) &&
        combatant.Character.Status is not
            (CreatureStatus.Okay or CreatureStatus.Running);
}
