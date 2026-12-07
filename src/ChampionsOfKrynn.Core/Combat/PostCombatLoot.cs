using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record PostCombatLoot(
    Money Money,
    IReadOnlyList<Item> Items)
{
    public static PostCombatLoot Merge(
        PostCombatLoot combatLoot,
        PostCombatLoot pending)
    {
        ArgumentNullException.ThrowIfNull(combatLoot);
        ArgumentNullException.ThrowIfNull(pending);
        var left = combatLoot.Money;
        var right = pending.Money;
        return new(
            new(
                checked(left.Silver + right.Silver),
                checked(left.Copper + right.Copper),
                checked(left.Bronze + right.Bronze),
                checked(left.Platinum + right.Platinum),
                checked(left.Steel + right.Steel),
                checked(left.Gems + right.Gems),
                checked(left.Jewelry + right.Jewelry)),
            combatLoot.Items
                .Concat(pending.Items)
                .ToArray());
    }
}
