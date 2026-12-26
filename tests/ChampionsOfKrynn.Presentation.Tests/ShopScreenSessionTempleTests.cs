using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Presentation.Shop;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ShopScreenSessionTempleTests
{
    [Fact]
    public void TempleMenuOffersHealAndTakeAndShareOnlyWithMoney()
    {
        // temple.pas:TempleMainMenu, lines 427 and 431-435.
        var member = CreateCharacter(1, steel: 40);
        var temple = CreateTemple([member]);

        Assert.True(temple.IsTemple);
        Assert.Equal(Money.Empty, temple.Pool);
        Assert.Empty(temple.Stock);
        Assert.Equal(
            ["Heal", "View", "Pool", "Appraise", "Exit"],
            temple.MenuOptions);

        Assert.True(temple.ActivateHotkey('P'));

        Assert.Equal(40, temple.Pool.Steel);
        Assert.Equal(
            ["Heal", "View", "Take", "Pool", "Share", "Appraise", "Exit"],
            temple.MenuOptions);
    }

    [Fact]
    public void HealOpensForTheCurrentCharacterAndExitReturns()
    {
        // temple.pas, line 438, and HealMenu, lines 405-408.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var temple = CreateTemple([first, second]);
        temple.MoveVertical(1);

        Assert.True(temple.ActivateHotkey('H'));

        Assert.Equal(ShopScreenMode.Heal, temple.Mode);
        Assert.Same(second, temple.Heal?.Character);
        Assert.Equal(["Heal", "Exit"], temple.CurrentOptions);

        Assert.True(temple.ActivateHotkey('E'));

        Assert.Equal(ShopScreenMode.Menu, temple.Mode);
        Assert.Null(temple.Heal);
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
        temple.ActivateHotkey('P');

        temple.ActivateHotkey('H');
        temple.MoveVertical(2);
        temple.ActivateHotkey('H');
        temple.ActivateHotkey('Y');
        Assert.True(temple.ShowingMessage);
        temple.AdvanceMessage(ShopScreenSession.MinimumMessageSeconds);
        Assert.False(temple.ShowingMessage);
        temple.Cancel();

        Assert.Equal(Money.Empty, temple.Pool);
        Assert.Equal(ShopScreenMode.Menu, temple.Mode);
        Assert.Equal(
            ["Heal", "View", "Pool", "Appraise", "Exit"],
            temple.MenuOptions);
        Assert.Equal("Heal", temple.MenuOptions[temple.MenuSelection]);
    }

    [Fact]
    public void EscapeOnTheMainMenuLeavesTheTemple()
    {
        // User decision 2026-12-26: as DKK's temple (temple.pas:278-339 there).
        var temple = CreateTemple([CreateCharacter(1)]);

        temple.Cancel();

        Assert.True(temple.ExitRequested);
    }

    [Fact]
    public void HitPointsShowUnlessACreatureMessageHasTheRow()
    {
        // User decision 2026-12-26: DKK's name and hit point line in the Heal menu.
        var temple = CreateTemple([CreateCharacter(1)]);
        temple.ActivateHotkey('H');
        Assert.True(temple.Heal!.ShowsHitPoints);

        temple.ActivateHotkey('H'); // Cure Blindness on a character who is not blind.

        Assert.False(temple.Heal.ShowsHitPoints);
    }

    [Fact]
    public void NotEnoughMoneyIsABottomLineMessage()
    {
        var temple = CreateTemple([CreateCharacter(1)]);
        temple.ActivateHotkey('H');
        temple.MoveVertical(2);
        temple.ActivateHotkey('H');

        temple.ActivateHotkey('Y');

        Assert.Equal("Not enough money.", temple.Message);
        Assert.True(temple.ShowingMessage);
        Assert.Equal(ShopScreenMode.Heal, temple.Mode);
    }

    [Fact]
    public void LeavingWithMoneyAsksWithThePriestsQuestion()
    {
        // temple.pas:TempleMainMenu, lines 446-461. SOURCE DEFECT: the
        // notice (line 451) is cleared by the question (lines 452-453).
        var temple = CreateTemple([CreateCharacter(1, steel: 5)]);
        temple.ActivateHotkey('P');

        temple.ActivateHotkey('E');

        Assert.Equal(ShopScreenMode.ConfirmLeave, temple.Mode);
        Assert.Null(temple.LeaveNotice);
        Assert.Equal(
            "Do you want to go back and retrieve your money?",
            temple.LeaveQuestion);

        temple.ActivateHotkey('Y');
        Assert.Equal(ShopScreenMode.Menu, temple.Mode);
        Assert.False(temple.ExitRequested);

        temple.ActivateHotkey('E');
        temple.ActivateHotkey('N');
        Assert.True(temple.ExitRequested);
        Assert.Equal(5, temple.Pool.Steel);
    }

    [Fact]
    public void LeavingWithoutMoneyExitsAtOnceAndBuyIsNotACommand()
    {
        var temple = CreateTemple([CreateCharacter(1)]);

        Assert.False(temple.ActivateHotkey('B'));
        Assert.Equal(ShopScreenMode.Menu, temple.Mode);

        temple.ActivateHotkey('E');
        Assert.True(temple.ExitRequested);
    }

    [Fact]
    public void ViewOpensTheCharacterSheet()
    {
        // temple.pas, line 440; viewchar.pas:ItemMenu, lines 497-501
        // offers Sell and Id under SHOP_TEMPLE.
        var member = CreateCharacter(1);
        var temple = CreateTemple([member]);

        temple.ActivateHotkey('V');

        Assert.Equal(ShopScreenMode.View, temple.Mode);
        Assert.Same(member, temple.CharacterView?.Character);
    }

    private static ShopScreenSession CreateTemple(
        IReadOnlyList<Character> members) =>
        ShopScreenSession.ForTemple(
            new Party(members),
            new BaseItemCatalog([]),
            new FixedRandom(1));

    private static Character CreateCharacter(
        int id,
        long steel = 0)
    {
        var character = new Character(
            new(
                new(id),
                $"Member {id}",
                Race.Human,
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
