using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class PostCombatLootSessionTests
{
    [Fact]
    public void TransfersMoneyToTheCurrentPartyMember()
    {
        // LootTakeMenu delegates to Money.TakeMoneyMenu, postcbt.pas:406-438.
        var hero = CreateCharacter(1);
        var other = CreateCharacter(2);
        var session = new PostCombatLootSession(
            new Party([hero, other]),
            new(
                Money.Empty with { Silver = 10 },
                []));

        var result = session.TakeMoney(
            CoinType.Silver,
            50);

        Assert.True(result.Succeeded);
        Assert.Equal(10, result.Amount);
        Assert.Equal(10, hero.Money.Silver);
        Assert.Equal(0, other.Money.Silver);
        Assert.Equal(0, session.Money.Silver);
        Assert.False(session.HasTreasure);
    }

    [Fact]
    public void TakesAnUnequippedCopyAndRemovesTheTreasureItem()
    {
        // LootTakeItemMenu, postcbt.pas:362-400.
        var hero = CreateCharacter(1);
        var lootItem = new Item(
            new(7),
            "Hoopak",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Weight = 2,
        };
        var session = new PostCombatLootSession(
            new Party([hero]),
            new(Money.Empty, [lootItem]),
            new BaseItemCatalog([]));

        Assert.False(lootItem.Equipped);
        Assert.True(session.TakeItem(0));

        var copy = Assert.Single(hero.Inventory);
        Assert.NotSame(lootItem, copy);
        Assert.False(copy.Equipped);
        Assert.Empty(session.Items);
        Assert.False(session.HasTreasure);
    }

    [Fact]
    public void ItemTransferRequiresCatalogBackedCarryValidation()
    {
        var hero = CreateCharacter(1);
        var item = new Item(
            new(7),
            "Hoopak",
            new(1),
            new StandardItemData(0, new(0), 0));
        var session = new PostCombatLootSession(
            new Party([hero]),
            new(Money.Empty, [item]));

        Assert.False(session.TakeItem(0));
        Assert.Empty(hero.Inventory);
        Assert.Single(session.Items);
    }

    [Fact]
    public void DetectMagicConsumesSpellAndMarksMagicalLoot()
    {
        // LootMenu, postcbt.pas:469-494; PrintItemString, charhlp.pas:475-485.
        var hero = CreateCharacter(1);
        hero.Spells.SetMemorized(0, new(5));
        var item = new Item(
            new(7),
            "Magic sword",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Plus = 1,
        };
        var session = new PostCombatLootSession(
            new Party([hero]),
            new(Money.Empty, [item]),
            random: new FixedRandom());

        Assert.True(session.CanDetectMagic);
        Assert.True(session.DetectMagic());

        Assert.Null(hero.Spells.Memorized[0]);
        Assert.True(hero.HasEffect(KnownEffectIds.DetectMagic));
        Assert.Equal("* ", session.ItemPrefix(item));
        Assert.False(session.CanDetectMagic);
    }

    private static Character CreateCharacter(int id) =>
        new(
            new(
                new(id),
                $"Hero {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
