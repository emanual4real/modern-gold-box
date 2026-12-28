using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Town;

namespace PoolOfRadiance.Core.Tests;

// Expectations come from OVL06.PAS:28-182, OVL19.PAS:818-945, OVL21.PAS:96-131 and 762-1000 and OVL04.PAS. Paying from the
// character and then the pool, and joining bought stacks, are the user's decisions of 2026-12-28.
public sealed class PoolTownTests
{
    private const int Platinum = (int)CoinKind.Platinum, Gold = (int)CoinKind.Gold;

    private static Item Thing(ushort value, byte quantity = 0, ushort weight = 1, bool cursed = false) =>
        new("", 1, [36, 0, 0], 0, 0, false, 0, cursed, weight, quantity, value, 0, 0, 0, null);

    private static PoolCharacter Member(ushort gold)
    {
        var character = new PoolCharacter { MaximumHitPoints = 40, CurrentHitPoints = 1 };
        character.Abilities[(int)Ability.Strength] = 10;
        character.Coins[Gold] = gold;
        return character;
    }

    [Fact]
    public void APurchaseTakesTheCharactersMoneyThenThePoolsAndChangesItIntoFewCoins()
    {
        var character = Member(gold: 7);
        var pool = new PoolTreasure();
        pool.Money[Gold] = 20;

        var result = PoolShopRules.Buy(character, pool, Thing(value: 14));

        Assert.Equal(PoolBuyResult.Bought, result);
        Assert.Equal((0, 0), (character.Coins[Platinum], character.Coins[Gold]));
        Assert.Equal((2L, 3L), (pool.Money[Platinum], pool.Money[Gold]));
        Assert.Single(character.Items);
    }

    [Fact]
    public void AnItemOfNoValueCostsAGoldPieceAndThePoolKeepsItsCoinsWhenNotNeeded()
    {
        var character = Member(gold: 12);
        var pool = new PoolTreasure();
        pool.Money[Gold] = 9;

        PoolShopRules.Buy(character, pool, Thing(value: 0));

        Assert.Equal((2, 1, 9L), (character.Coins[Platinum], character.Coins[Gold], pool.Money[Gold]));
    }

    [Fact]
    public void NothingIsPaidForWhatIsTooDearOrTooHeavy()
    {
        var character = Member(gold: 100);

        Assert.Equal(PoolBuyResult.NotEnoughMoney, PoolShopRules.Buy(character, new(), Thing(value: 101)));
        Assert.Equal(PoolBuyResult.Overloaded, PoolShopRules.Buy(character, new(), Thing(value: 1, weight: 30000)));
        Assert.Equal((100, 0), (character.Coins[Gold], character.Items.Count));
    }

    [Fact]
    public void ABoughtStackJoinsTheOneCarried()
    {
        var character = Member(gold: 100);
        var arrows = Thing(value: 2, quantity: 10);

        PoolShopRules.Buy(character, new(), arrows);
        PoolShopRules.Buy(character, new(), arrows);

        Assert.Equal((byte)20, Assert.Single(character.Items).Quantity);
        Assert.Equal(10, arrows.Quantity);
    }

    [Fact]
    public void AStackSellsForTwentyToTheValueAndIsPaidInPlatinumAndGold()
    {
        var character = Member(gold: 0);
        var price = ItemServiceRules.SalePrice(value: 30, quantity: 10, unitsPerValue: 20);

        PoolShopRules.Sell(character, new(), price);

        Assert.Equal((7, 1, 2), (price, character.Coins[Platinum], character.Coins[Gold]));
    }

    // OVL21.PAS:800-830: a gem on 26..50 is worth 50 gp; a kept one is an item, a sold one platinum, less the odd gold.
    [Fact]
    public void AGemIsAppraisedThenKeptOrSold()
    {
        var character = Member(gold: 0);
        character.Coins[(int)CoinKind.Gems] = 2;

        var value = PoolShopRules.Appraise(character, gem: true, new Always(50));
        PoolShopRules.Resolve(character, new(), gem: true, value, keep: true);
        PoolShopRules.Resolve(character, new(), gem: true, 54, keep: false);

        Assert.Equal((50, 1, 10), (value, character.Coins[(int)CoinKind.Gems], character.Coins[Platinum]));
        var stone = Assert.Single(character.Items);
        Assert.Equal((50, "Gem"), (stone.Value, PoolItemNames.Build(stone, readiedColumn: false, detectMagic: false).Trim()));
    }

    [Fact]
    public void ATempleAsksBeforeACureThatIsNotNeeded()
    {
        var character = Member(gold: 0);

        Assert.Equal("is not blind.", PoolTempleRules.NotNeeded(character, PoolCure.Blindness));
        Assert.Null(PoolTempleRules.NotNeeded(character, PoolCure.LightWounds));

        character.Effects.Add(new Effect(0x21, 0, 0, 0));

        Assert.Null(PoolTempleRules.NotNeeded(character, PoolCure.Blindness));
        PoolTempleRules.Apply(character, PoolCure.Blindness, new Always(1));
        Assert.Empty(character.Effects);
    }

    // OVL04.PAS:CureWounds: 3d8+3; OVL24.PAS:739: not for one with mummy rot.
    [Fact]
    public void WoundsAreCuredUnlessTheMummysRotIsOnTheCharacter()
    {
        var character = Member(gold: 0);

        PoolTempleRules.Apply(character, PoolCure.CriticalWounds, new Always(8));
        Assert.Equal(28, character.CurrentHitPoints);

        character.Effects.Add(new Effect(0x32, 0, 0, 0));
        PoolTempleRules.Apply(character, PoolCure.LightWounds, new Always(8));
        Assert.Equal(28, character.CurrentHitPoints);
    }

    [Fact]
    public void RemoveCurseFreesOneCursedItem()
    {
        var character = Member(gold: 0);
        character.Items.AddRange([Thing(1, cursed: true), Thing(1, cursed: true)]);

        var message = PoolTempleRules.Apply(character, PoolCure.Curse, new Always(1));

        Assert.Equal("'s item is un-cursed", message);
        Assert.Equal([false, true], character.Items.Select(item => item.Cursed));
    }

    private sealed class Always(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => Math.Min(value, maximumInclusive);
    }
}
