using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// Thrown copies in the treasure: appended after the other treasure
/// (cbtacts.pas:930-946; eclvm.pas:1080-1090 and postcbt.pas:75-92 put the
/// rest at the head), and counted for experience only up to prevTreasure
/// (postcbt.pas:100-105).
/// </summary>
public sealed class PostCombatLootThrownTreasureTests
{
    [Fact]
    public void ThrownCopiesFollowTheOtherTreasure()
    {
        var loot = new PostCombatLoot(Money.Empty, [Item(1, 1)]);

        var merged = PostCombatLoot.AppendThrown(
            loot,
            [Item(2, 2), Item(3, 3)]);

        Assert.Equal(
            [new ItemId(1), new ItemId(2), new ItemId(3)],
            merged.Items.Select(item => item.Id));
        Assert.Equal(2, merged.ThrownCount);
    }

    // SOURCE DEFECT: the walk stops at the last thrown copy only.
    [Fact]
    public void ExperienceSkipsOnlyTheLastThrownCopy()
    {
        var merged = PostCombatLoot.AppendThrown(
            new PostCombatLoot(Money.Empty, [Item(1, 1)]),
            [Item(2, 2), Item(3, 3)]);

        Assert.Equal(
            [new ItemId(1), new ItemId(2)],
            merged.ExperienceItems.Select(item => item.Id));
    }

    [Fact]
    public void WithoutThrowsEveryItemCounts()
    {
        var loot = PostCombatLoot.AppendThrown(
            new PostCombatLoot(Money.Empty, [Item(1, 1)]),
            []);

        Assert.Equal(0, loot.ThrownCount);
        Assert.Same(loot.Items, loot.ExperienceItems);
    }

    private static Item Item(int id, sbyte plus) =>
        new(
            new(id),
            $"Item {id}",
            new(3),
            new StandardItemData(0, new EffectId(0).ChampionsNumber, 0))
        {
            Plus = plus,
        };
}
