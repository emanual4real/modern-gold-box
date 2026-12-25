using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Temple;
using ChampionsOfKrynn.Presentation.Temple;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class TempleHealSessionTests
{
    private const double Pause = 0.5;

    [Fact]
    public void ListsTheTenServicesWithHealAndExit()
    {
        // temple.pas:HealMenu, lines 370-386 with gdconsts.pas
        // templeMenuItems[1..10]: only ten members are allocated, so the
        // table's "Exit" is never listed.
        var (heal, _, _) = Create(CreateCharacter(steel: 0));

        Assert.Equal(
            [
                "Cure Blindness",
                "Cure Disease",
                "Cure Light Wounds",
                "Cure Serious Wounds",
                "Cure Critical Wounds",
                "Heal",
                "Neutralize Poison",
                "Raise Dead",
                "Remove Curse",
                "Stone to Flesh",
            ],
            heal.Rows);
        Assert.Equal(["Heal", "Exit"], heal.CurrentOptions);
        Assert.Equal("Patient, how can we help you?", heal.Title);
        Assert.Equal(TempleHealMode.List, heal.Mode);
        Assert.Equal(0, heal.ListSelection);
        Assert.Null(heal.Window);
    }

    [Theory]
    [InlineData(0, TempleServiceKind.CureBlindness)]
    [InlineData(1, TempleServiceKind.CureDisease)]
    [InlineData(2, TempleServiceKind.CureLightWounds)]
    [InlineData(3, TempleServiceKind.CureSeriousWounds)]
    [InlineData(4, TempleServiceKind.CureCriticalWounds)]
    [InlineData(5, TempleServiceKind.Heal)]
    [InlineData(6, TempleServiceKind.NeutralizePoison)]
    [InlineData(7, TempleServiceKind.RaiseDead)]
    [InlineData(8, TempleServiceKind.RemoveCurse)]
    [InlineData(9, TempleServiceKind.StoneToFlesh)]
    public void EachRowRunsItsService(
        int row,
        TempleServiceKind kind)
    {
        // temple.pas:HealMenu, lines 390-400.
        var (heal, _, _) = Create(CreateCharacter(steel: 0));
        heal.MoveVertical(row);

        heal.ActivateHotkey('H');

        Assert.Equal(
            TempleHealSession.ServiceName(kind),
            heal.Rows[row]);
        Assert.Equal(row, heal.ListSelection);
        Assert.NotEqual(TempleHealMode.List, heal.Mode);
    }

    [Fact]
    public void UpAndDownWrapWithinTheList()
    {
        // menucore.pas:MenuVertical, MoveLine (lines 619-638).
        var (heal, _, _) = Create(CreateCharacter(steel: 0));

        heal.MoveVertical(-1);
        Assert.Equal(9, heal.ListSelection);
        heal.MoveVertical(1);
        Assert.Equal(0, heal.ListSelection);
    }

    [Fact]
    public void WoundCuresAskOnlyThePriceWithNoHighlightedFirst()
    {
        // temple.pas:CureWounds calls ConfirmCureCost directly (line
        // 147); the price text is lines 55-56 and YesNoMenu starts on No
        // (menucore.pas, line 746).
        var (heal, _, _) = Create(CreateCharacter(steel: 0));
        heal.MoveVertical(2);

        heal.Activate();

        Assert.Equal(TempleHealMode.ConfirmCost, heal.Mode);
        Assert.Equal("pay for cure ", heal.Query);
        Assert.Equal(["Yes", "No"], heal.CurrentOptions);
        Assert.Equal(1, heal.CurrentOptionSelection);
        Assert.Equal(
            new TempleMessageWindow(
                null,
                true,
                "Cure Light Wounds will only cost 50 steel pieces."),
            heal.Window);
        Assert.Equal(17, heal.Window!.FirstTextRow);
    }

    [Fact]
    public void PayingHealsReportsTheCureAndClearsAfterThePause()
    {
        // temple.pas:ConfirmCureCost, lines 58-62 and 74-77; CureWounds,
        // lines 148-150: 1d8 hit points.
        var patient = CreateCharacter(steel: 60);
        patient.CurrentHitPoints = 5;
        patient.MaximumHitPoints = 20;
        var (heal, money, _) = Create(patient, random: new FixedRandom(3));
        heal.MoveVertical(2);
        heal.ActivateHotkey('H');

        heal.ActivateHotkey('Y');

        Assert.Equal(10, MoneyRules.CoinValueInSteel(patient.Money));
        Assert.Equal(Money.Empty, money.Pool);
        Assert.Equal(8, patient.CurrentHitPoints);
        Assert.True(heal.ShowingCured);
        Assert.Equal(
            new TempleMessageWindow("Patient", true, "is cured."),
            heal.Window);
        Assert.Equal(19, heal.Window!.FirstTextRow);

        heal.Advance(Pause / 2);
        Assert.True(heal.ShowingCured);
        heal.Advance(Pause / 2);

        Assert.Equal(TempleHealMode.List, heal.Mode);
        Assert.Null(heal.Window);
    }

    [Fact]
    public void DecliningThePriceSpendsNothingAndLeavesThePriceShowing()
    {
        // temple.pas:ConfirmCureCost: the window is cleared only after a
        // payment (lines 74-75).
        var patient = CreateCharacter(steel: 60);
        var (heal, _, _) = Create(patient);
        heal.MoveVertical(2);
        heal.ActivateHotkey('H');

        heal.Activate();

        Assert.Equal(TempleHealMode.List, heal.Mode);
        Assert.Equal(60, MoneyRules.CoinValueInSteel(patient.Money));
        Assert.Equal(
            "Cure Light Wounds will only cost 50 steel pieces.",
            heal.Window?.Text);
    }

    [Fact]
    public void TheCharactersCoinsMustCoverThePriceElseThePoolDoes()
    {
        // temple.pas:ConfirmCureCost, lines 59-67: the two are not
        // combined.
        var patient = CreateCharacter(steel: 40);
        var (heal, money, _) = Create(patient);
        money.ReplacePool(Money.Empty with { Steel = 100 });
        heal.MoveVertical(2);
        heal.ActivateHotkey('H');

        heal.ActivateHotkey('Y');

        Assert.Equal(40, MoneyRules.CoinValueInSteel(patient.Money));
        Assert.Equal(50, MoneyRules.CoinValueInSteel(money.Pool));
        Assert.True(heal.LastResult?.PaidFromPool);
    }

    [Fact]
    public void ShortOfMoneyPrintsTheBottomLineAndCuresNothing()
    {
        // temple.pas:ConfirmCureCost, lines 68-71.
        var patient = CreateCharacter(steel: 40);
        patient.CurrentHitPoints = 5;
        patient.MaximumHitPoints = 20;
        var (heal, money, printed) = Create(patient);
        money.ReplacePool(Money.Empty with { Steel = 49 });
        heal.MoveVertical(2);
        heal.ActivateHotkey('H');

        heal.ActivateHotkey('Y');

        Assert.Equal(["Not enough money."], printed);
        Assert.Equal(TempleHealMode.List, heal.Mode);
        Assert.Equal(5, patient.CurrentHitPoints);
        Assert.Equal(40, MoneyRules.CoinValueInSteel(patient.Money));
        Assert.Equal(49, MoneyRules.CoinValueInSteel(money.Pool));
        Assert.Equal(
            "Cure Light Wounds will only cost 50 steel pieces.",
            heal.Window?.Text);
    }

    [Theory]
    [InlineData(0, "is not blind.")]
    [InlineData(1, "is not Diseased.")]
    [InlineData(6, "is not poisoned.")]
    [InlineData(7, "is not dead.")]
    [InlineData(8, "is not cursed.")]
    [InlineData(9, "is not stoned.")]
    public void AnUnneededCureAsksWhetherToCastItAnyway(
        int row,
        string message)
    {
        // temple.pas:ConfirmCureAnyway (lines 36-41) and the messages at
        // lines 92, 118, 278, 220, 319 and 341.
        var (heal, _, _) = Create(CreateCharacter(steel: 0));
        heal.MoveVertical(row);

        heal.ActivateHotkey('H');

        Assert.Equal(TempleHealMode.ConfirmAnyway, heal.Mode);
        Assert.Equal("cast cure anyway: ", heal.Query);
        Assert.Equal(1, heal.CurrentOptionSelection);
        Assert.Equal(
            new TempleMessageWindow("Patient", true, message),
            heal.Window);
    }

    [Theory]
    [InlineData(Race.SilvanestiElf)]
    [InlineData(Race.QualinestiElf)]
    public void ElvesCannotBeRaisedDeadOrAlive(Race race)
    {
        // temple.pas:RaiseDead, lines 214-218: the race test wins.
        var patient = CreateCharacter(steel: 0, race: race);
        patient.Status = CreatureStatus.Dead;
        patient.InPlay = false;
        var (heal, _, _) = Create(patient);
        heal.MoveVertical(7);

        heal.ActivateHotkey('H');

        Assert.Equal(
            new TempleMessageWindow("Patient", false, "cannot be raised"),
            heal.Window);
    }

    [Fact]
    public void RefusingAnUnneededCureClearsTheWindow()
    {
        // temple.pas:ConfirmCureAnyway, line 40.
        var (heal, _, _) = Create(CreateCharacter(steel: 600));
        heal.ActivateHotkey('H');

        heal.ActivateHotkey('N');

        Assert.Equal(TempleHealMode.List, heal.Mode);
        Assert.Null(heal.Window);
    }

    [Fact]
    public void AnUnneededCureAcceptedIsStillChargedAndReported()
    {
        // temple.pas:CureBlindness, lines 93-96, then ConfirmCureCost.
        var patient = CreateCharacter(steel: 600);
        var (heal, _, _) = Create(patient);
        heal.ActivateHotkey('H');
        heal.ActivateHotkey('Y');

        Assert.Equal(TempleHealMode.ConfirmCost, heal.Mode);
        Assert.Equal(
            "Cure Blindness will only cost 500 steel pieces.",
            heal.Window?.Text);

        heal.ActivateHotkey('Y');

        Assert.Equal(100, MoneyRules.CoinValueInSteel(patient.Money));
        Assert.Equal(TempleServiceOutcome.NoEffect, heal.LastResult?.Outcome);
        Assert.Equal("is cured.", heal.Window?.Text);
    }

    [Fact]
    public void ANeededCureSkipsTheAnywayQuestion()
    {
        var patient = CreateCharacter(steel: 600);
        patient.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        var (heal, _, _) = Create(patient);

        heal.ActivateHotkey('H');
        Assert.Equal(TempleHealMode.ConfirmCost, heal.Mode);
        heal.ActivateHotkey('Y');

        Assert.False(patient.HasEffect(KnownEffectIds.Blind));
    }

    [Fact]
    public void EscapeAndExitLeaveTheListButNotAYesNoQuestion()
    {
        // menucore.pas:MenuVertical, line 686; YesNoMenu, lines 747-749.
        var (heal, _, _) = Create(CreateCharacter(steel: 0));
        heal.ActivateHotkey('H');

        heal.Cancel();
        Assert.False(heal.ExitRequested);
        Assert.Equal(TempleHealMode.ConfirmAnyway, heal.Mode);

        heal.ActivateHotkey('N');
        heal.Cancel();
        Assert.True(heal.ExitRequested);

        var (other, _, _) = Create(CreateCharacter(steel: 0));
        Assert.True(other.ActivateHotkey('E'));
        Assert.True(other.ExitRequested);
    }

    [Fact]
    public void LeftAndRightMoveTheBottomRowHighlight()
    {
        var (heal, _, _) = Create(CreateCharacter(steel: 0));

        heal.MoveSelection(1);
        Assert.Equal(1, heal.ActionSelection);
        heal.Activate();

        Assert.True(heal.ExitRequested);
    }

    private static (TempleHealSession Heal, ShopSession Money, List<string> Printed) Create(
        Character patient,
        IRandom? random = null)
    {
        var party = new Party([patient]);
        var money = new ShopSession(
            party,
            new BaseItemCatalog([]),
            Money.Empty,
            random ?? new FixedRandom(1));
        var printed = new List<string>();
        var heal = new TempleHealSession(
            money,
            patient,
            new TempleService(random ?? new FixedRandom(1)),
            printed.Add,
            Pause);
        return (heal, money, printed);
    }

    private static Character CreateCharacter(
        long steel,
        Race race = Race.Human)
    {
        var character = new Character(
            new(
                new(1),
                "Patient",
                race,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Strength] = new(18, 18);
        character.Money = Money.Empty with { Steel = steel };
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
