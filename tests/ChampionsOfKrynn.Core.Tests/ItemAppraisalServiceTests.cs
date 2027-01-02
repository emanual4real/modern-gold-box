using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ItemAppraisalServiceTests
{
    [Theory]
    [InlineData(1, 5)]
    [InlineData(25, 5)]
    [InlineData(26, 25)]
    [InlineData(50, 25)]
    [InlineData(51, 50)]
    [InlineData(70, 50)]
    [InlineData(71, 250)]
    [InlineData(90, 250)]
    [InlineData(91, 500)]
    [InlineData(99, 500)]
    [InlineData(100, 2500)]
    public void GemValueFollowsSourceRollTable(
        int roll,
        int expected)
    {
        var service = new ItemAppraisalService(
            new FixedRandom(roll));
        var character = CreateCharacter(gems: 1);

        var result = service.Appraise(
            character,
            AppraisalKind.Gem,
            AppraisalAction.Sell,
            new(1),
            Money.Empty);

        Assert.Equal(expected, result.Value);
        Assert.Equal(0, character.Money.Gems);
        Assert.True(character.Money.Steel > 0 ||
            result.Pool.Steel > 0);
    }

    [Fact]
    public void JewelryUsesBracketAndRandomRange()
    {
        var service = new ItemAppraisalService(
            new SequenceRandom(11, 500));
        var character = CreateCharacter(jewelry: 1);

        var result = service.Appraise(
            character,
            AppraisalKind.Jewelry,
            AppraisalAction.Sell,
            new(1),
            Money.Empty);

        Assert.Equal(599, result.Value);
    }

    [Fact]
    public void KeepCreatesTypedItemAndPreservesValue()
    {
        var character = CreateCharacter(gems: 1);
        character.AddItem(DummyItem(1));
        var service = new ItemAppraisalService(
            new FixedRandom(1));

        var result = service.Appraise(
            character,
            AppraisalKind.Gem,
            AppraisalAction.Keep,
            new(2),
            Money.Empty);

        Assert.True(result.Kept);
        Assert.Equal(2, character.Inventory.Count);
        var gem = character.Inventory[1];
        Assert.Equal(new ItemTypeId(47), gem.Type);
        Assert.Equal(122, gem.ThirdNameId);
        Assert.Equal(1, gem.Weight);
        Assert.Equal(5, gem.Value);
        Assert.Equal(1, character.Runtime.Encumbrance);
    }

    [Fact]
    public void SourceDefectLosesKeptItemWhenListEmpty()
    {
        var character = CreateCharacter(gems: 1);
        var service = new ItemAppraisalService(
            new FixedRandom(1));

        var result = service.Appraise(
            character,
            AppraisalKind.Gem,
            AppraisalAction.Keep,
            new(1),
            Money.Empty);

        Assert.False(result.Kept);
        Assert.True(result.Lost);
        Assert.Empty(character.Inventory);
    }

    [Fact]
    public void SixteenItemsForceSale()
    {
        var character = CreateCharacter(gems: 1);
        for (var index = 0; index < 16; index++)
        {
            character.AddItem(DummyItem(index));
        }
        var service = new ItemAppraisalService(
            new FixedRandom(1));

        var result = service.Appraise(
            character,
            AppraisalKind.Gem,
            AppraisalAction.Keep,
            new(99),
            Money.Empty);

        Assert.False(result.Kept);
        Assert.Equal(16, character.Inventory.Count);
    }

    [Fact]
    public void BeginAppraisalValuesBeforeTheChoiceAndCompleteApplesIt()
    {
        // money.pas:AppraiseMenu, lines 798-829: the gem leaves the
        // coins and is valued and shown before Sell or Keep is asked.
        var service = new ItemAppraisalService(new FixedRandom(91));
        var character = CreateCharacter(gems: 2);
        character.AddItem(DummyItem(4));

        var offer = service.BeginAppraisal(character, AppraisalKind.Gem);

        Assert.Equal(new AppraisalOffer(AppraisalKind.Gem, 500, false), offer);
        Assert.Equal(1, character.Money.Gems);
        Assert.Single(character.Inventory);

        var result = service.CompleteAppraisal(
            character,
            offer,
            AppraisalAction.Keep,
            new(5),
            Money.Empty);

        Assert.True(result.Kept);
        Assert.Equal(500, character.Inventory[^1].Value);
        Assert.Equal(0, character.Money.Steel);
    }

    [Fact]
    public void FullInventoryOffersOnlySell()
    {
        // money.pas:AppraiseMenu, lines 812-818: 16 items force Sell.
        var service = new ItemAppraisalService(new FixedRandom(1));
        var character = CreateCharacter(gems: 1);
        for (var id = 0; id < 16; id++)
        {
            character.AddItem(DummyItem(id));
        }

        var offer = service.BeginAppraisal(character, AppraisalKind.Gem);
        var result = service.CompleteAppraisal(
            character,
            offer,
            AppraisalAction.Keep,
            new(99),
            Money.Empty);

        Assert.True(offer.MustSell);
        Assert.False(result.Kept);
        Assert.Equal(16, character.Inventory.Count);
        Assert.Equal(5, character.Money.Steel);
    }

    private static Character CreateCharacter(
        long gems = 0,
        long jewelry = 0)
    {
        var character = new Character(
            new(
                new(1),
                "Appraiser",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Strength] =
            new(18, 18);
        character.Progression.ExceptionalStrength = 100;
        character.Money = new(
            0,
            0,
            0,
            0,
            0,
            gems,
            jewelry);
        character.Runtime.Encumbrance =
            checked((ushort)(gems + jewelry));
        return character;
    }

    private static Item DummyItem(int id) =>
        new(
            new(id),
            $"Item {id}",
            new(1),
            new StandardItemData(0, 0, 0));

    private sealed class FixedRandom(int value) :
        IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                values[index++],
                minimumInclusive,
                maximumInclusive);
    }
}
