using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PartyMoneyServiceTests
{
    [Fact]
    public void CountPoolersIncludesPlayersAndAnimatedCreatures()
    {
        var party = new Party(
        [
            CreateMember(1, 0),
            CreateMember(2, 0xB3),
            CreateMember(3, 1),
        ]);

        Assert.Equal(2, PartyMoneyService.CountPoolers(party));
    }

    [Fact]
    public void PoolUsesNpcZeroAndAnimatedRules()
    {
        var player = CreateMember(1, 0, new(5, 0, 0, 0, 0, 0, 0));
        var animated = CreateMember(2, 0xB3, new(0, 7, 0, 0, 0, 0, 0));
        var npc = CreateMember(3, 1, new(9, 0, 0, 0, 0, 0, 0));
        var party = new Party([player, animated, npc]);
        var service = CreateService();

        var pool = service.Pool(
            party,
            new(1, 2, 0, 0, 0, 0, 0));

        Assert.Equal(new Money(6, 9, 0, 0, 0, 0, 0), pool);
        Assert.Equal(Money.Empty, player.Money);
        Assert.Equal(Money.Empty, animated.Money);
        Assert.Equal(9, npc.Money.Silver);
        Assert.Equal(0, player.Runtime.Encumbrance);
        Assert.Equal(0, animated.Runtime.Encumbrance);
    }

    [Fact]
    public void ShareDistributesEachCoinTypeAndKeepsRemainder()
    {
        var first = CreateMember(1);
        var second = CreateMember(2);
        var party = new Party([first, second]);
        var service = CreateService();

        var remaining = service.Share(
            party,
            new(5, 3, 0, 0, 0, 0, 0));

        Assert.Equal(3, first.Money.Silver);
        Assert.Equal(2, second.Money.Silver);
        Assert.Equal(2, first.Money.Copper);
        Assert.Equal(1, second.Money.Copper);
        Assert.Equal(Money.Empty, remaining);
    }

    [Fact]
    public void ShareKeepsMoneyThatCannotFit()
    {
        var full = CreateMember(1);
        var one = CreateMember(2);

        var remaining = new PartyMoneyService(
            member => member.Identity.Id.Value == 1 ? 0 : 1).Share(
            new([full, one]),
            new(5, 0, 0, 0, 0, 0, 0));

        Assert.Equal(0, full.Money.Silver);
        Assert.Equal(1, one.Money.Silver);
        Assert.Equal(4, remaining.Silver);
    }

    [Fact]
    public void TakeClampsToPoolBeforeCheckingWeight()
    {
        var member = CreateMember(1);
        var service = new PartyMoneyService(_ => 2);

        var overloaded = service.Take(
            member,
            CoinType.Silver,
            5,
            new(1, 0, 0, 0, 0, 0, 0));
        var taken = service.Take(
            member,
            CoinType.Silver,
            1,
            new(5, 0, 0, 0, 0, 0, 0));

        // money.pas:401-416 tested the 5 asked for and refused; fixed by user decision 2026-12-23: the 1 the pool holds fits.
        Assert.True(overloaded.Succeeded);
        Assert.Equal(1, overloaded.Amount);
        Assert.True(taken.Succeeded);
        Assert.Equal(1, taken.Amount);
        Assert.Equal(2, member.Money.Silver);
    }

    [Fact]
    public void TradeAndDropUpdateCoinWeight()
    {
        var giver = CreateMember(
            1,
            money: new(5, 0, 0, 0, 0, 0, 0));
        var receiver = CreateMember(2);
        var service = CreateService();

        Assert.True(service.Trade(
            giver,
            receiver,
            CoinType.Silver,
            2));
        var dropped = service.Drop(
            receiver,
            CoinType.Silver,
            1,
            Money.Empty,
            retainInPool: true);

        Assert.Equal(3, giver.Money.Silver);
        Assert.Equal(1, receiver.Money.Silver);
        Assert.Equal(1, dropped.Pool.Silver);
        Assert.Equal(3, giver.Runtime.Encumbrance);
        Assert.Equal(1, receiver.Runtime.Encumbrance);
    }

    [Fact]
    public void OverloadedTradeLeavesBothCharactersUnchanged()
    {
        var giver = CreateMember(
            1,
            money: new(5, 0, 0, 0, 0, 0, 0));
        var receiver = CreateMember(2);
        var beforeGiver = giver.Money;
        var beforeReceiver = receiver.Money;

        var success = new PartyMoneyService(_ => 1).Trade(
            giver,
            receiver,
            CoinType.Silver,
            2);

        Assert.False(success);
        Assert.Equal(beforeGiver, giver.Money);
        Assert.Equal(beforeReceiver, receiver.Money);
        Assert.Equal(5, giver.Runtime.Encumbrance);
        Assert.Equal(0, receiver.Runtime.Encumbrance);
    }

    [Fact]
    public void GiveSteelPutsOverflowIntoPool()
    {
        var member = CreateMember(1);
        var service = new PartyMoneyService(_ => 3);

        var result = service.GiveSteel(
            member,
            5,
            new(0, 0, 0, 0, 7, 0, 0));

        Assert.Equal(3, result.Amount);
        Assert.Equal(3, member.Money.Steel);
        Assert.Equal(3, member.Runtime.Encumbrance);
        Assert.Equal(9, result.Pool.Steel);
    }

    [Fact]
    public void GiveSteelWhenItFitsDoesNotTouchPool()
    {
        var member = CreateMember(1);

        var result = new PartyMoneyService(_ => 10).GiveSteel(
            member,
            5,
            new(0, 0, 0, 0, 7, 0, 0));

        Assert.Equal(5, result.Amount);
        Assert.Equal(5, member.Money.Steel);
        Assert.Equal(7, result.Pool.Steel);
    }

    private static PartyMoneyService CreateService() =>
        new(_ => 10_000);

    private static Character CreateMember(
        int id,
        byte npc = 0,
        Money? money = null)
    {
        var character = new Character(
            new(
                new(id),
                $"Member{id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Money = money ?? Money.Empty,
        };
        character.Identity.SetNpc(npc);
        character.Runtime.Encumbrance =
            checked((ushort)character.Money.Weight);
        return character;
    }
}
