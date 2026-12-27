using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclTreasureServiceTests
{
    [Fact]
    public void SetsSevenMoneyFieldsAndNoItemAt255()
    {
        var result = new EclTreasureService(
                new FixedRandom(1))
            .Apply(
                [1, 2, 3, 4, 5, 6, 7, 255]);

        Assert.Equal(
            new Money(1, 2, 3, 4, 5, 6, 7),
            result.Money);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void FixedBlockIsPrependedInReverseSourceOrder()
    {
        var items = new[]
        {
            Item(1),
            Item(2),
            Item(3),
        };
        var result = new EclTreasureService(
                new FixedRandom(1),
                id =>
                {
                    Assert.Equal(7, id);
                    return items;
                })
            .Apply(
                [0, 0, 0, 0, 0, 0, 0, 7]);

        Assert.Equal(
            [3, 2, 1],
            result.Items.Select(
                item => item.Id.Value));
    }

    [Fact]
    public void RandomBlockUsesSourceTypeTable()
    {
        var result = new EclTreasureService(
                new FixedRandom(1))
            .Apply(
                [0, 0, 0, 0, 0, 0, 0, 0x81]);

        var item = Assert.Single(
            result.Items);
        Assert.Equal(6, item.Type.Value);
    }

    [Fact]
    public void PartyHandlerRetainsTreasureState()
    {
        var handler =
            new EclPartyEventHandler(
                new(
                [
                    new Character(
                        new(
                            new(1),
                            "Hero",
                            Race.Human,
                            CharacterClass.Fighter,
                            0,
                            0),
                        new(),
                        new()),
                ]),
                random: new FixedRandom(1));
        handler.Handle(
            new(
                EclEventKind.Treasure,
                Values:
                [
                    1, 2, 3, 4, 5, 6, 7, 255,
                ]),
            new EclSession(
                new EclScript(
                    [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                    new byte[1],
                    0)));

        Assert.Equal(
            new Money(1, 2, 3, 4, 5, 6, 7),
            handler.Treasure!.Money);
    }

    [Fact]
    public void LaterTreasureEventKeepsPreviouslyPrependedItems()
    {
        var item = Item(1);
        var handler = new EclPartyEventHandler(
            new Party([new Character(
                new(
                    new(1),
                    "Hero",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())]),
            random: new FixedRandom(1),
            fixedTreasureLoader: _ => [item]);
        var session = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));

        handler.Handle(
            new(EclEventKind.Treasure,
                Values: [1, 0, 0, 0, 0, 0, 0, 7]),
            session);
        handler.Handle(
            new(EclEventKind.Treasure,
                Values: [2, 0, 0, 0, 0, 0, 0, 255]),
            session);

        Assert.Same(
            item,
            Assert.Single(handler.Treasure!.Items));
        Assert.Equal(2, handler.Treasure.Money.Silver);
        Assert.Same(handler.Treasure, handler.ConsumeTreasure());
        Assert.Null(handler.Treasure);
    }

    private static Item Item(int id) =>
        new(
            new(id),
            $"Item {id}",
            new(39),
            new StandardItemData(
                0,
                0,
                0));

    private sealed class FixedRandom(
        int value) : IRandom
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
