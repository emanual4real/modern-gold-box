using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclRobServiceTests
{
    [Fact]
    public void RobsMoneyAndWeightAdjustedItemsFromCurrent()
    {
        var current = Character(1);
        var untouched = Character(2);
        current.Money =
            new(101, 99, 77, 55, 33, 11, 9);
        current.AddItem(Item(1, 300));
        current.AddItem(Item(2, 10));
        var party = new Party([current, untouched]);

        var result = Assert.Single(
            new EclRobService(
                    new FixedRandom(1))
                .Apply(
                    party,
                    [0, 50, 100]));

        Assert.Equal(
            current.Identity.Id,
            result.Target);
        Assert.Equal(
            new Money(50, 49, 38, 27, 16, 5, 4),
            result.MoneyAfter);
        Assert.Equal(
            [new ItemId(1), new ItemId(2)],
            result.RemovedItems);
        Assert.Empty(current.Inventory);
        Assert.Equal(
            new Money(100, 100, 100, 100, 100, 100, 100),
            untouched.Money);
    }

    [Fact]
    public void WholeFlagAppliesToEveryPartyMember()
    {
        var first = Character(1);
        var second = Character(2);
        var party = new Party([first, second]);

        var results =
            new EclRobService(
                    new FixedRandom(100))
                .Apply(
                    party,
                    [1, 25, 0]);

        Assert.Equal(2, results.Count);
        Assert.All(
            results,
            result => Assert.Equal(
                new Money(75, 75, 75, 75, 75, 75, 75),
                result.MoneyAfter));
    }

    [Fact]
    public void PartyHandlerRecordsRobResult()
    {
        var party = new Party(
        [
            Character(1),
        ]);
        var handler =
            new EclPartyEventHandler(
                party,
                random: new FixedRandom(100));
        handler.Handle(
            new(
                EclEventKind.Rob,
                Values: [0, 50, 0]),
            new EclSession(
                new EclScript(
                    [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                    new byte[1],
                    0)));

        Assert.Single(handler.RobResults);
    }

    private static Character Character(int id)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Hero {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Money =
                new(100, 100, 100, 100, 100, 100, 100),
        };
        return character;
    }

    private static Item Item(
        int id,
        ushort weight) =>
        new(
            new(id),
            $"Item {id}",
            new(39),
            new StandardItemData(
                0,
                new(0),
                0))
        {
            Weight = weight,
        };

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
