using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Temple;
using ChampionsOfKrynn.Presentation.Shop;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ShopScreenSessionTempleTests
{
    private const string WithMoney = "HEAL VIEW TAKE POOL SHARE APPRAISE EXIT";
    private const string WithoutMoney = "HEAL VIEW POOL APPRAISE EXIT";

    [Fact]
    public void TempleMenuOffersHealAndTakeAndShareOnlyWithMoney()
    {
        // temple.pas:TempleMainMenu, lines 427 and 431-435.
        var temple = CreateTemple([CreateCharacter(1, steel: 40)]);

        Assert.True(temple.IsTemple);
        Assert.Equal(Money.Empty, temple.Pool);
        Assert.Empty(temple.Stock);
        Assert.Equal(WithoutMoney, temple.Row(24));

        temple.Press("P");

        Assert.Equal(40, temple.Pool.Steel);
        Assert.Equal(WithMoney, temple.Row(24));
    }

    [Fact]
    public void HealListsTheTenServicesWithTheHitPointsAndExitReturns()
    {
        // temple.pas:HealMenu, lines 370-386 with gdconsts.pas templeMenuItems[1..10]; the hit points are DKK's line.
        var member = CreateCharacter(1);
        member.CurrentHitPoints = 5;
        member.MaximumHitPoints = 20;
        var temple = CreateTemple([member]);

        temple.Press("H");

        Assert.Equal(ShopLayer.ServiceList, temple.Layer);
        Assert.Equal(" MEMBER 1, HOW CAN WE HELP YOU?", temple.Row(1));
        Assert.Contains("CURE BLINDNESS", temple.Row(4));
        Assert.Contains("STONE TO FLESH", temple.Row(13));
        Assert.Contains("5/20", temple.Row(19));

        temple.Press("E");

        Assert.Equal(WithoutMoney, temple.Row(24));
    }

    [Theory]
    [InlineData(0, "IS NOT BLIND.")]
    [InlineData(1, "IS NOT DISEASED.")]
    [InlineData(6, "IS NOT POISONED.")]
    [InlineData(7, "IS NOT DEAD.")]
    [InlineData(8, "IS NOT CURSED.")]
    [InlineData(9, "IS NOT STONED.")]
    public void AnUnneededCureAsksWhetherToCastItAnyway(int row, string message)
    {
        // temple.pas:ConfirmCureAnyway (lines 36-41) and the messages at lines 92, 118, 278, 220, 319 and 341.
        var temple = CreateTemple([CreateCharacter(1)]);
        temple.Press("H");
        temple.Down(row);

        temple.Press("H");

        Assert.Equal(" MEMBER 1", temple.Row(18));
        Assert.Contains(message, temple.Row(19));
        Assert.Equal("CAST CURE ANYWAY? YES NO", temple.Row(24));

        temple.Press("N");

        Assert.Equal(string.Empty, temple.Row(18));
        Assert.Null(temple.LastCure);
    }

    [Theory]
    [InlineData(Race.SilvanestiElf)]
    [InlineData(Race.QualinestiElf)]
    public void ElvesCannotBeRaisedDeadOrAlive(Race race)
    {
        // temple.pas:RaiseDead, lines 214-218: the race test wins.
        var patient = CreateCharacter(1, race: race);
        patient.Status = CreatureStatus.Dead;
        patient.InPlay = false;
        var temple = CreateTemple([patient]);
        temple.Press("H");
        temple.Down(7);

        temple.Press("H");

        Assert.Contains("CANNOT BE RAISED.", temple.Row(19));
    }

    [Fact]
    public void DecliningThePriceSpendsNothingAndLeavesThePriceShowing()
    {
        // temple.pas:CureWounds calls ConfirmCureCost directly (line 147); YesNoMenu starts on No, and the window is cleared only
        // after a payment (lines 74-75).
        var patient = CreateCharacter(1, steel: 60);
        var temple = CreateTemple([patient]);
        temple.Press("H");
        temple.Down(2);
        temple.Press("H");

        Assert.Contains("CURE LIGHT WOUNDS WILL ONLY COST 50", temple.Row(17));
        Assert.Equal("PAY FOR CURE YES NO", temple.Row(24));

        temple.Press($"{ShopKeys.Enter}");

        Assert.Equal(60, patient.Money.Steel);
        Assert.Contains("CURE LIGHT WOUNDS WILL ONLY COST 50", temple.Row(17));
    }

    [Fact]
    public void PayingHealsReportsTheCureAndClearsAfterThePause()
    {
        // temple.pas:ConfirmCureCost, lines 58-62 and 74-77; CureWounds, lines 148-150: 1d8 hit points.
        var patient = CreateCharacter(1, steel: 60);
        patient.CurrentHitPoints = 5;
        patient.MaximumHitPoints = 20;
        var temple = CreateTemple([patient], new FixedRandom(3));
        temple.Press("H");
        temple.Down(2);

        temple.Press("HY");

        Assert.Equal(10, patient.Money.Steel);
        Assert.Equal(8, patient.CurrentHitPoints);
        Assert.Contains("IS CURED.", temple.Row(19));

        temple.Wait();

        Assert.Equal(string.Empty, temple.Row(18));
        Assert.Contains("8/20", temple.Row(19));
    }

    [Fact]
    public void ACurePaidFromThePoolUpdatesTheTempleMenu()
    {
        // temple.pas:ConfirmCureCost, lines 64-67: the pool is the treasure
        // money the menu tests with DetermineTreasure (line 431).
        var member = CreateCharacter(1, steel: 50);
        member.CurrentHitPoints = 1;
        member.MaximumHitPoints = 20;
        var temple = CreateTemple([member]);
        temple.Press("PH");
        temple.Down(2);
        temple.Press("HY");
        temple.Wait();
        temple.Press("E");

        Assert.True(temple.LastCure?.PaidFromPool);
        Assert.Equal(Money.Empty, temple.Pool);
        Assert.Equal(WithoutMoney, temple.Row(24));
    }

    [Fact]
    public void NotEnoughMoneyIsABottomLineMessage()
    {
        var temple = CreateTemple([CreateCharacter(1)]);
        temple.Press("H");
        temple.Down(2);

        temple.Press("HY");

        Assert.StartsWith("NOT ENOUGH MONEY.", temple.Row(24));
    }

    [Fact]
    public void ANeededCureSkipsTheAnywayQuestion()
    {
        var patient = CreateCharacter(1, steel: 600);
        patient.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        var temple = CreateTemple([patient]);

        temple.Press("HH");
        Assert.Equal("PAY FOR CURE YES NO", temple.Row(24));
        temple.Press("Y");

        Assert.False(patient.HasEffect(KnownEffectIds.Blind));
    }

    [Fact]
    public void EscapeOnTheMainMenuLeavesTheTemple()
    {
        // User decision 2026-12-26: as DKK's temple (temple.pas:278-339 there).
        var temple = CreateTemple([CreateCharacter(1)]);

        temple.Press($"{ShopKeys.Escape}");

        Assert.True(temple.ExitRequested);
    }

    [Fact]
    public void LeavingWithMoneyShowsTheNoticeWithTheQuestion()
    {
        // temple.pas:TempleMainMenu, lines 446-461, with DKK's words and its notice kept on screen (user decision).
        var temple = CreateTemple([CreateCharacter(1, steel: 5)]);

        temple.Press("PE");

        Assert.Contains("AS YOU LEAVE A MAN SAYS,", temple.Row(17));
        Assert.Contains("DO YOU WANT TO GO BACK AND GET YOUR", string.Concat(Enumerable.Range(18, 5).Select(temple.Row)));

        temple.Press("Y");
        Assert.False(temple.ExitRequested);

        temple.Press("EN");
        Assert.True(temple.ExitRequested);
        Assert.Equal(5, temple.Pool.Steel);
    }

    [Fact]
    public void LeavingWithoutMoneyExitsAtOnceAndBuyIsNotACommand()
    {
        var temple = CreateTemple([CreateCharacter(1)]);

        temple.Press("B");
        Assert.Equal(WithoutMoney, temple.Row(24));

        temple.Press("E");
        Assert.True(temple.ExitRequested);
    }

    [Fact]
    public void ViewOpensTheCharacterSheet()
    {
        // temple.pas, line 440; viewchar.pas:ItemMenu, lines 497-501
        // offers Sell and Id under SHOP_TEMPLE.
        var member = CreateCharacter(1);
        var temple = CreateTemple([member]);

        temple.Press("V");

        Assert.Equal(ShopLayer.View, temple.Layer);
        Assert.Same(member, temple.CharacterView?.Character);
    }

    private static ShopScreenSession CreateTemple(
        IReadOnlyList<Character> members,
        IRandom? random = null) =>
        ShopScreenSession.ForTemple(
            new Party(members),
            new BaseItemCatalog([]),
            random ?? new FixedRandom(1));

    private static Character CreateCharacter(
        int id,
        long steel = 0,
        Race race = Race.Human)
    {
        var character = new Character(
            new(
                new(id),
                $"Member {id}",
                race,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Strength] = new(18, 18);
        character.Money = Money.Empty with { Steel = steel };
        character.Runtime.Encumbrance = checked((ushort)steel);
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
