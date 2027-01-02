using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class MoneyRulesTests
{
    [Fact]
    public void ConvertsCoinTypesToSteelFromSourceValues()
    {
        var money = new Money(
            100,
            20,
            10,
            4,
            2,
            999,
            999);

        Assert.Equal(10, MoneyRules.CoinValueInSteel(money));
    }

    [Fact]
    public void ReplacesCoinCurrencyWithSteelWhileKeepingValuables()
    {
        var money = new Money(9, 8, 7, 6, 5, 4, 3);

        var replaced = MoneyRules.CoinsInSteel(money, 123);

        Assert.Equal(
            new Money(0, 0, 0, 0, 123, 4, 3),
            replaced);
    }

    [Fact]
    public void ReplacingCharacterMoneyUpdatesCoinEncumbrance()
    {
        var member = CreateCharacter(18, 0);
        member.Money = new(10, 0, 0, 0, 40, 0, 0);
        member.Runtime.Encumbrance = checked(
            (ushort)(500 + member.Money.Weight));

        MoneyRules.SetCharacterMoney(
            member,
            MoneyRules.CoinsInSteel(20));

        Assert.Equal(20, member.Money.Weight);
        Assert.Equal(520, member.Runtime.Encumbrance);
    }

    [Theory]
    [InlineData(3, 0, -350)]
    [InlineData(7, 0, -150)]
    [InlineData(12, 0, 100)]
    [InlineData(16, 0, 350)]
    [InlineData(18, 0, 750)]
    [InlineData(18, 50, 1000)]
    [InlineData(18, 51, 1250)]
    [InlineData(18, 76, 1500)]
    [InlineData(18, 91, 2000)]
    [InlineData(18, 100, 3000)]
    [InlineData(25, 0, 15000)]
    public void WeightAllowanceUsesTranslatedStrengthTable(
        byte strength,
        byte exceptional,
        int expected)
    {
        var member = CreateCharacter(strength, exceptional);

        Assert.Equal(
            expected,
            MoneyRules.WeightAllowance(member));
        Assert.Equal(
            expected + 1500,
            MoneyRules.CarryingCapacity(member));
    }

    [Fact]
    public void CheckOverloadReturnsMaximumTakableAmount()
    {
        var member = CreateCharacter(8, 0);
        member.Runtime.Encumbrance = 1_400;

        var overloaded = MoneyRules.CheckOverload(
            member,
            200,
            out var takable);

        Assert.True(overloaded);
        Assert.Equal(100, takable);
    }

    [Fact]
    public void CheckOverloadReturnsZeroWhenAlreadyOverCapacity()
    {
        var member = CreateCharacter(8, 0);
        member.Runtime.Encumbrance = 1_501;

        var overloaded = MoneyRules.CheckOverload(
            member,
            1,
            out var takable);

        Assert.True(overloaded);
        Assert.Equal(0, takable);
    }

    [Fact]
    public void SteelConversionClearsOtherCoinTypes()
    {
        Assert.Equal(
            new Money(0, 0, 0, 0, 125, 0, 0),
            MoneyRules.CoinsInSteel(125));
    }

    [Fact]
    public void TreasureStateDetectsMoneyAndItemsIndependently()
    {
        var moneyOnly = MoneyRules.DetermineTreasure(
            new Money(0, 0, 0, 0, 1, 0, 0),
            hasItems: false);
        var itemsOnly = MoneyRules.DetermineTreasure(
            Money.Empty,
            hasItems: true);
        var empty = MoneyRules.DetermineTreasure(
            Money.Empty,
            hasItems: false);

        Assert.True(moneyOnly.HasMoney);
        Assert.False(moneyOnly.HasItems);
        Assert.False(itemsOnly.HasMoney);
        Assert.True(itemsOnly.HasItems);
        Assert.False(empty.HasMoney);
        Assert.False(empty.HasItems);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    public void RandomBonusUsesPascalD10Table(
        int roll,
        sbyte expected)
    {
        Assert.Equal(
            expected,
            MoneyRules.RandomBonus(new FixedRandom(roll)));
    }

    private static Character CreateCharacter(
        byte strength,
        byte exceptional)
    {
        var character = new Character(
            new(
                new(1),
                "Carrier",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Strength] =
            new(strength, strength);
        character.Progression.ExceptionalStrength =
            exceptional;
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
