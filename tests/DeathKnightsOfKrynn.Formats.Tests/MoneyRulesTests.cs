using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from money.pas (DKK): CheckOverload 99, GiveSteel 118, InputNumberMax 134, TradeMoney 183, PoolMoney 197, CountPoolers 220,
// ShareMoney 235, DropMoney 306, TakeMoney 321, ParseMoneyType 337, DetermineTreasure 426, AppraiseMenu 438.
public sealed class MoneyRulesTests
{
    private static DeathKnightsCharacter Person(byte npc = 0, ushort steel = 0, ushort gems = 0, ushort jewelry = 0, ushort load = 0)
    {
        var c = ResistanceEffectTests.Creature(0, 5).Character;
        return c.With(_w => { _w.Identity = c.Identity.With(_w => { _w.Npc = npc; }); _w.Money = new Money(steel, gems, jewelry); _w.Encumbrance = load; });
    }

    private static ushort Cap(DeathKnightsCharacter c) => MoneyRules.CarryingCapacity(c);

    [Fact]
    public void OverloadReportsWhatStillFits()
    {
        var c = Person(load: 100);
        var cap = Cap(c);
        Assert.False(MoneyRules.CheckOverload(c, 10, out var t0));
        Assert.Equal(0, t0);
        Assert.True(MoneyRules.CheckOverload(c, (ushort)(cap - 50), out var t1));
        Assert.Equal(cap - 100, t1);
        Assert.True(MoneyRules.CheckOverload(Person(load: (ushort)(cap + 1)), 1, out var t2));
        Assert.Equal(0, t2);
    }

    [Fact]
    public void PoolTakesPartyMoneyAndWeight()
    {
        var party = new List<DeathKnightsCharacter> { Person(0, 10, 2, 1, 13), Person(0x81, 99, 0, 0, 99), Person(0xB3, 5, 0, 0, 5) };
        var pool = new MoneyPool();
        MoneyRules.PoolMoney(party, pool);
        Assert.Equal([15, 2, 1], pool.Coins);
        Assert.True(pool.TreasureActive);
        AssertValue.Equal(new Money(0, 0, 0), party[0].Money);
        Assert.Equal(0, party[0].Encumbrance);
        AssertValue.Equal(new Money(99, 0, 0), party[1].Money);
        Assert.Equal(0, party[2].Encumbrance);
    }

    [Fact]
    public void ShareGivesEachAShareAndAnExtraCoinOfTheRemainder()
    {
        var party = new List<DeathKnightsCharacter> { Person(), Person(), Person() };
        var pool = new MoneyPool();
        pool.Coins[0] = 10;
        MoneyRules.ShareMoney(party, pool);
        // 10 div 3 = 3 each, remainder 1 goes to the first member only.
        Assert.Equal(4, party[0].Money.Steel);
        Assert.Equal(3, party[1].Money.Steel);
        Assert.Equal(3, party[2].Money.Steel);
        Assert.Equal(4, party[0].Encumbrance);
        Assert.False(pool.TreasureActive);
        Assert.Equal(0, pool.Coins[0]);
    }

    [Fact]
    public void ShareDividesByTheMembersPaidNotTheAnimated()
    {
        var party = new List<DeathKnightsCharacter> { Person(), Person(0xB3) };
        var pool = new MoneyPool();
        pool.Coins[1] = 5;
        MoneyRules.ShareMoney(party, pool);
        // money.pas:235-304 divides by CountPoolers (2) but pays only NPC < $80, leaving coins in the pool. Fixed by user decision 2026-12-23:
        // the divisor is the one member paid, who takes all 5.
        Assert.Equal(5, party[0].Money.Gems);
        Assert.Equal(0, party[1].Money.Gems);
        Assert.Equal(0, pool.Coins[1]);
    }

    [Fact]
    public void ShareWithNoPoolersLeavesEverythingInThePool()
    {
        var party = new List<DeathKnightsCharacter> { Person(0x85) };
        var pool = new MoneyPool();
        pool.Coins[0] = 7;
        MoneyRules.ShareMoney(party, pool);
        // The second pass gives the remainder to the first member with room regardless of NPC value.
        Assert.Equal(7, party[0].Money.Steel);
        Assert.False(pool.TreasureActive);
    }

    [Fact]
    public void FullMemberLeavesItsShareInThePool()
    {
        var full = Person();
        full = full.With(_w => { _w.Encumbrance = Cap(full); });
        var party = new List<DeathKnightsCharacter> { full };
        var pool = new MoneyPool();
        pool.Coins[0] = 4;
        MoneyRules.ShareMoney(party, pool);
        Assert.Equal(0, party[0].Money.Steel);
        Assert.Equal(4, pool.Coins[0]);
        Assert.True(pool.TreasureActive);
    }

    [Fact]
    public void TradeMovesCoinsAndWeightOrRefuses()
    {
        var giver = Person(steel: 50, load: 50);
        var receiver = Person();
        Assert.True(MoneyRules.TradeMoney(giver, receiver, 20, MoneyRules.Steel));
        Assert.Equal(30, giver.Money.Steel);
        Assert.Equal(30, giver.Encumbrance);
        Assert.Equal(20, receiver.Money.Steel);
        Assert.Equal(20, receiver.Encumbrance);
        var heavy = Person(load: Cap(receiver));
        Assert.False(MoneyRules.TradeMoney(giver, heavy, 1, MoneyRules.Steel));
        Assert.Equal(30, giver.Money.Steel);
    }

    [Fact]
    public void DropGoesToThePoolOnlyWhereTheSourceSays()
    {
        var c = Person(steel: 10, load: 10);
        var pool = new MoneyPool();
        MoneyRules.DropMoney(c, pool, 4, MoneyRules.Steel, false);
        Assert.Equal(6, c.Money.Steel);
        Assert.Equal(0, pool.Coins[0]);
        MoneyRules.DropMoney(c, pool, 6, MoneyRules.Steel, true);
        Assert.Equal(6, pool.Coins[0]);
        Assert.Equal(0, c.Encumbrance);
    }

    [Fact]
    public void TakeIsCutToThePoolBeforeTheOverloadTest()
    {
        var c = Person();
        var pool = new MoneyPool();
        pool.Coins[1] = 3;
        Assert.True(MoneyRules.TakeMoney(c, pool, 10, MoneyRules.Gems));
        Assert.Equal(3, c.Money.Gems);
        Assert.Equal(3, c.Encumbrance);
        Assert.Equal(0, pool.Coins[1]);
        pool.Coins[1] = 3;
        var near = Person(load: (ushort)(Cap(c) - 5));
        // money.pas:324-333 tested the 10 asked for and refused; fixed by user decision 2026-12-23: the 3 the pool holds fit.
        Assert.True(MoneyRules.TakeMoney(near, pool, 10, MoneyRules.Gems));
        Assert.Equal(0, pool.Coins[1]);
        var full = Person(load: Cap(c));
        pool.Coins[1] = 3;
        Assert.False(MoneyRules.TakeMoney(full, pool, 10, MoneyRules.Gems));
        Assert.Equal(3, pool.Coins[1]);
    }

    [Fact]
    public void GiveSteelSendsWhatDoesNotFitToThePool()
    {
        var c = Person();
        c = c.With(_w => { _w.Encumbrance = (ushort)(Cap(c) - 5); });
        var pool = new MoneyPool();
        Assert.True(MoneyRules.GiveSteel(c, pool, 20));
        Assert.Equal(5, c.Money.Steel);
        Assert.Equal(15, pool.Coins[0]);
        var d = Person();
        Assert.False(MoneyRules.GiveSteel(d, pool, 20));
        Assert.Equal(20, d.Money.Steel);
    }

    [Fact]
    public void ParseMoneyTypeReadsTheFirstLetter()
    {
        Assert.Equal(MoneyRules.Gems, MoneyRules.ParseMoneyType("  Gems 4"));
        Assert.Equal(MoneyRules.Steel, MoneyRules.ParseMoneyType("Steel 4"));
        Assert.Equal(MoneyRules.Jewelry, MoneyRules.ParseMoneyType("Jewelry"));
        Assert.Null(MoneyRules.ParseMoneyType("X"));
    }

    [Fact]
    public void DetermineTreasureReadsPoolAndItems()
    {
        var pool = new MoneyPool();
        Assert.Equal((false, true), MoneyRules.DetermineTreasure(pool, true));
        pool.Coins[2] = 1;
        Assert.Equal((true, false), MoneyRules.DetermineTreasure(pool, false));
    }

    [Fact]
    public void RefreshTreasureActiveFollowsThePool()
    {
        var pool = new MoneyPool();
        pool.Coins[0] = 1;
        Assert.False(MoneyRules.RefreshTreasureActive(pool));
        Assert.True(pool.TreasureActive);
        pool.Coins[0] = 0;
        Assert.True(MoneyRules.RefreshTreasureActive(pool));
    }

    [Fact]
    public void NumberInputCutsToMaximumAndHandlesBackspace()
    {
        var input = new NumberInput(50);
        foreach (var k in "123") input.Press(k);
        Assert.Equal("50", input.Text);
        input.Press('\b');
        Assert.Equal("5", input.Text);
        input.Press('\r');
        Assert.True(input.Done);
        Assert.Equal(5, input.Result);
        var esc = new NumberInput(50);
        esc.Press('7');
        esc.Press('\u001b');
        Assert.Equal(0, esc.Result);
        var empty = new NumberInput(9);
        empty.Press('\r');
        Assert.Equal(0, empty.Result);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(25, 5)]
    [InlineData(26, 25)]
    [InlineData(51, 50)]
    [InlineData(71, 250)]
    [InlineData(91, 500)]
    [InlineData(99, 500)]
    [InlineData(100, 2500)]
    public void GemValues(int roll, int value) => Assert.Equal(value, MoneyRules.GemValue(roll));

    [Theory]
    [InlineData(1, 0, 50)]
    [InlineData(10, 449, 499)]
    [InlineData(11, 0, 100)]
    [InlineData(21, 0, 150)]
    [InlineData(41, 0, 250)]
    [InlineData(51, 0, 500)]
    [InlineData(71, 0, 1000)]
    [InlineData(100, 4999, 5999)]
    public void JewelValues(int roll, int random, int value) =>
        Assert.Equal(value, MoneyRules.JewelValue(roll, new CombatRollsTests.Scripted([random])));

    [Fact]
    public void AppraisedStoneIsKeptOrSold()
    {
        var c = Person(gems: 2, load: 0);
        c = c.With(_w => { _w.ItemCount = 1; _w.Items = [new Item("", 1, [0, 0, 1], 0, 0, false, 0, false, 1, 0, 0, 0, 0, 0, null)]; });
        var pool = new MoneyPool();
        Assert.True(MoneyRules.CanAppraise(c));
        MoneyRules.TakeAppraisedCoin(c, true);
        Assert.Equal(1, c.Money.Gems);
        MoneyRules.ResolveAppraised(c, pool, true, 250, true);
        Assert.Equal(2, c.Items.Count);
        Assert.Equal(47, c.Items[1].Type);
        Assert.Equal(122, c.Items[1].NameIds[2]);
        Assert.Equal(250, c.Items[1].Value);
        Assert.Equal(1, c.ItemCount); // not counted: money.pas:520-535
        MoneyRules.ResolveAppraised(c, pool, true, 25, false);
        Assert.Equal(25, c.Money.Steel);
        Assert.Equal(2, c.Items.Count);
    }

    [Fact]
    public void AppraisedStoneIsKeptEvenWithoutItems()
    {
        var c = Person(gems: 1);
        var pool = new MoneyPool();
        MoneyRules.ResolveAppraised(c, pool, true, 5, true);
        // money.pas:517-536 lost the stone when the character had no items; fixed by user decision 2026-12-23.
        Assert.Single(c.Items);
        Assert.False(MoneyRules.CanAppraise(Person()));
    }
}
