using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ItemIdentificationServiceTests
{
    private readonly ItemIdentificationService service =
        new(new CharacterInventoryCalculator(
            new BaseItemCatalog([])));

    [Fact]
    public void PaysFromOwnerAndClearsOnlyIdentificationBits()
    {
        var owner = CreateCharacter();
        owner.Money = Money.Empty with
        {
            Copper = 1000,
            Gems = 7,
        };
        var item = CreateItem(0xAD);

        var result = service.Identify(owner, item, Money.Empty);

        Assert.True(result.Paid);
        Assert.True(result.Revealed);
        Assert.Equal(0xA8, item.UnidentifiedMask);
        Assert.Equal(0, owner.Money.Copper);
        Assert.Equal(0, owner.Money.Steel);
        Assert.Equal(7, owner.Money.Gems);
    }

    [Fact]
    public void PaysFromPoolAfterInsufficientOwnerFunds()
    {
        // The character's steel first, the pool for the rest, as in DKK (user, 2026-12-26).
        var owner = CreateCharacter();
        owner.Money = Money.Empty with { Steel = 99 };
        var pool = Money.Empty with
        {
            Platinum = 200,
            Gems = 7,
        };

        var result = service.Identify(
            owner,
            CreateItem(1),
            pool);

        Assert.True(result.Paid);
        Assert.Equal(0, owner.Money.Steel);
        Assert.Equal(
            MoneyRules.CoinValueInSteel(pool) - 1,
            MoneyRules.CoinValueInSteel(result.Pool));
        Assert.Equal(7, result.Pool.Gems);
    }

    [Fact]
    public void ChargesEvenWhenNothingCanBeRevealed()
    {
        var owner = CreateCharacter();
        owner.Money = Money.Empty with { Steel = 150 };
        var item = CreateItem(0x80);

        var result = service.Identify(owner, item, Money.Empty);

        Assert.True(result.Paid);
        Assert.False(result.Revealed);
        Assert.Equal(50, owner.Money.Steel);
        Assert.Equal(0x80, item.UnidentifiedMask);
    }

    [Fact]
    public void InsufficientFundsDoNotIdentify()
    {
        var owner = CreateCharacter();
        owner.Money = Money.Empty with { Steel = 99 };
        var pool = Money.Empty;
        var item = CreateItem(7);

        var result = service.Identify(owner, item, pool);

        Assert.False(result.Paid);
        Assert.False(result.Revealed);
        Assert.Equal(7, item.UnidentifiedMask);
        Assert.Equal(pool, result.Pool);
        Assert.Equal(99, owner.Money.Steel);
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Identifier",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static Item CreateItem(byte unidentifiedMask) =>
        new(
            new(1),
            "Item",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            UnidentifiedMask = unidentifiedMask,
        };
}
