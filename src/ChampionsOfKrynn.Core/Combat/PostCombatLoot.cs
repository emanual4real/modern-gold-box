using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record PostCombatLoot(
    Money Money,
    IReadOnlyList<Item> Items)
{
    /// <summary>
    /// Copies of thrown weapons used up in the battle, which MakeAttack
    /// appended to the treasure list (cbtacts.pas:930-946), counted from
    /// the end of <see cref="Items"/>.
    /// </summary>
    public int ThrownCount { get; init; }

    /// <summary>
    /// The thrown copies joined to the treasure: they sit after every
    /// other treasure item, since the treasure the zone gave and the
    /// defeated hostiles' items are put at the head of the list
    /// (eclvm.pas:1080-1090, postcbt.pas:75-92). The source keeps them only
    /// when the party neither fled nor was destroyed (postcbt.pas:660-683);
    /// the caller decides that.
    /// </summary>
    public static PostCombatLoot AppendThrown(
        PostCombatLoot loot,
        IReadOnlyList<Item> thrown)
    {
        ArgumentNullException.ThrowIfNull(loot);
        ArgumentNullException.ThrowIfNull(thrown);
        return thrown.Count == 0
            ? loot
            : loot with
            {
                Items = [.. loot.Items, .. thrown],
                ThrownCount = checked(loot.ThrownCount + thrown.Count),
            };
    }

    /// <summary>
    /// The items DetermineLootExp counts at 400 per plus: postcbt.pas:100-105
    /// walks the treasure list from its head up to prevTreasure, the last
    /// thrown copy (cbtacts.pas:946), and stops there.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: the walk stops only at the last thrown copy, so when
    /// more than one weapon was thrown away the earlier copies earn
    /// experience for their pluses and the last one does not.
    /// </remarks>
    public IReadOnlyList<Item> ExperienceItems =>
        ThrownCount == 0
            ? Items
            : Items.Take(Items.Count - 1).ToArray();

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
