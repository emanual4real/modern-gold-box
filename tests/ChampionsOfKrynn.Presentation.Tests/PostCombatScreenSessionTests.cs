using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class PostCombatScreenSessionTests
{
    [Fact]
    public void LostDuelKeepsPartyAndReportsSourceLoss()
    {
        // DetermineCombatResults:174-178, 209-216; PostCombatSummary:290-304.
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Dying, 0);
        var enemy = CreateCharacter(2, "Enemy", CreatureStatus.Running, 10);
        var party = new Party([hero]);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerDefeat, 1, 0, 1,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));

        var screen = new PostCombatScreenSession(party, combat, combatants, duel: true);

        Assert.False(screen.Resolution.PartyDestroyed);
        Assert.Equal(0x80, screen.SourceCombatResult);
        Assert.Equal(CreatureStatus.Unconscious, hero.Status);
    }

    [Fact]
    public void UnreturnedBankWeaponShowsOverLoaded()
    {
        // postcbt.pas:632 -> shop.pas:106 PrintBottomLine('OverLoaded').
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Okay, 10);
        var enemy = CreateCharacter(2, "Enemy", CreatureStatus.Dead, 0);
        var weapon = new Item(
            new(5),
            "Sword",
            new(3),
            new StandardItemData(0, 0, 0));
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerVictory, 1, 1, 0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>())
            {
                BankReturns =
                [
                    new(hero.Identity.Id, weapon, Failed: true),
                    new(hero.Identity.Id, weapon, Failed: false),
                    new(hero.Identity.Id, weapon, Failed: true),
                ],
            });

        var screen = new PostCombatScreenSession(
            new Party([hero]), combat, combatants);

        Assert.Equal(PostCombatScreenSession.OverLoadedMessage, screen.Message);
        screen.AdvanceMessage(60);
        Assert.Equal(PostCombatScreenSession.OverLoadedMessage, screen.Message);
        screen.AdvanceMessage(60);
        Assert.False(screen.ShowingMessage);
    }

    [Fact]
    public void DuelShareReadsLastBankOwner()
    {
        // postcbt.pas:629 leaves curChar on the last bank owner, and
        // DetermineLootExp (lines 57-58) gives a duel levelHighest * 100 of
        // curChar.
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Okay, 10);
        hero.Progression.HighestLevel = 3;
        var enemy = CreateCharacter(2, "Enemy", CreatureStatus.Dead, 0);
        enemy.Progression.HighestLevel = 7;
        var weapon = new Item(
            new(5),
            "Claw",
            new(3),
            new StandardItemData(0, 0, 0));
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerVictory, 1, 1, 0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>())
            {
                BankReturns = [new(enemy.Identity.Id, weapon, Failed: false)],
            });

        var screen = new PostCombatScreenSession(
            new Party([hero]), combat, combatants, duel: true);

        Assert.Equal(700, screen.ExperienceShare);
    }

    [Fact]
    public void RecalculatesEveryMemberAfterCreatureCleanup()
    {
        // postcbt.pas:PostCombat, lines 655-661: RecalcStats runs on each
        // party member after PostCombatCreatureCleanup. charhlp.pas:
        // RecalcStats, lines 723-726: with no primary weapon thac0Adj is
        // thac0Base plus the Strength to-hit adjustment.
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Okay, 10);
        var enemy = CreateCharacter(2, "Enemy", CreatureStatus.Dead, 0);
        hero.Runtime.AdjustedThac0 = 99;
        var party = new Party([hero]);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerVictory, 1, 1, 0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));

        _ = new PostCombatScreenSession(
            party,
            combat,
            combatants,
            itemCatalog: new BaseItemCatalog([]));

        Assert.Equal(
            hero.Progression.BaseThac0 +
                CharacterCombatAdjustments.StrengthToHit(hero),
            (int)hero.Runtime.AdjustedThac0!);
    }

    [Fact]
    public void ReviveZoneLostFightWritesDefeatWithoutDestroyingParty()
    {
        // DetermineCombatResults:174-178, 209-222; PostCombatSummary:290-304.
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Dying, 0);
        var enemy = CreateCharacter(2, "Enemy", CreatureStatus.Running, 10);
        var party = new Party([hero]);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerDefeat, 1, 0, 1,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));

        var screen = new PostCombatScreenSession(party, combat, combatants, reviveZone: true);

        Assert.False(screen.Resolution.PartyDestroyed);
        Assert.Equal(0x80, screen.SourceCombatResult);
        Assert.Equal(CreatureStatus.Okay, hero.Status);
        Assert.Equal(1, hero.CurrentHitPoints);
        Assert.Single(party.Members);
    }

    [Fact]
    public void DestroyedPartyShowsOnlyTheGameOverMessage()
    {
        // postcbt.pas:PostCombat, lines 662 and 684-692: a destroyed party
        // skips NpcTreasureShare, PostCombatSummary and LootMenu, sets
        // combat result $80 and waits for any key.
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Dead, 0);
        var enemy = CreateCharacter(2, "Enemy", CreatureStatus.Okay, 10);
        var party = new Party([hero]);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerDefeat, 1, 0, 1,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));

        var screen = new PostCombatScreenSession(party, combat, combatants);

        Assert.True(screen.Resolution.PartyDestroyed);
        Assert.Equal(PostCombatScreenMode.PartyDestroyed, screen.Mode);
        Assert.Equal(0x80, screen.SourceCombatResult);
        Assert.Empty(screen.CurrentOptions);
        Assert.False(screen.ReturnRequested);

        screen.PressAnyKey();

        Assert.True(screen.ReturnRequested);
        Assert.Equal(PostCombatScreenMode.PartyDestroyed, screen.Mode);
    }

    [Fact]
    public void LeaveQuestionArrowsChangeTheCurrentCharacter()
    {
        // eclmenu.pas:MenuHorizontalCharacterSelect, lines 947-951, called
        // by postcbt.pas:503: an arrow selects the next character and the
        // question stays.
        var first = CreateCharacter(1, "First", CreatureStatus.Okay, 20);
        var second = CreateCharacter(3, "Second", CreatureStatus.Okay, 20);
        var party = new Party([first, second]);
        var screen = new PostCombatScreenSession(
            party,
            new CombatEncounterResult(
                new(CombatOutcome.PlayerVictory, 0, 2, 0,
                    new Dictionary<CharacterId, IReadOnlyList<EffectId>>())),
            [
                new CombatantState(first, CombatSide.Player, new(1, 1), true),
                new CombatantState(second, CombatSide.Player, new(1, 2), true),
            ],
            pendingTreasure: new(Money.Empty with { Copper = 10 }, []));
        screen.Activate();
        Assert.Equal(PostCombatScreenMode.Menu, screen.Mode);
        Assert.True(screen.ActivateHotkey('E'));
        Assert.Equal(PostCombatScreenMode.ConfirmLeave, screen.Mode);
        Assert.Same(first, screen.CurrentCharacter);

        screen.MoveVertical(1);

        Assert.Same(second, screen.CurrentCharacter);
        Assert.Equal(PostCombatScreenMode.ConfirmLeave, screen.Mode);
        Assert.False(screen.ReturnRequested);
    }

    [Fact]
    public void ResolvesPartyAwardsExperienceAndWaitsForConfirmation()
    {
        var hero = CreateCharacter(
            1,
            "Hero",
            CreatureStatus.Okay,
            20);
        var enemy = CreateCharacter(
            2,
            "Enemy",
            CreatureStatus.Dead,
            0,
            experienceAward: 100);
        var combatants = new[]
        {
            new CombatantState(
                hero,
                CombatSide.Player,
                new(1, 1),
                isPartyMember: true),
            new CombatantState(
                enemy,
                CombatSide.Enemy,
                new(3, 1),
                isPartyMember: false),
        };
        var combat = new CombatEncounterResult(
            new(
                CombatOutcome.PlayerVictory,
                1,
                1,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));
        var screen = new PostCombatScreenSession(
            new Party([hero]),
            combat,
            combatants);

        Assert.Equal(
            CombatOutcome.PlayerVictory,
            screen.Resolution.Outcome);
        Assert.Equal(100, screen.ExperienceAwards[hero.Identity.Id]);
        Assert.Equal(100, hero.Progression.Experience);
        Assert.False(screen.ReturnRequested);
        Assert.Equal(PostCombatScreenMode.Summary, screen.Mode);

        // Decision PC-3 (DKK postcbt.pas:551): with no money or items left
        // the summary goes straight on, with no loot menu.
        screen.Activate();

        Assert.True(screen.ReturnRequested);
    }

    [Fact]
    public void DefeatedEnemyLootContributesToAwardsAndIsRetained()
    {
        // DetermineLootExp, postcbt.pas:47-109.
        var hero = CreateCharacter(
            1,
            "Hero",
            CreatureStatus.Okay,
            20);
        var enemy = CreateCharacter(
            2,
            "Enemy",
            CreatureStatus.Dead,
            0);
        enemy.Money = Money.Empty with { Silver = 100 };
        enemy.AddItem(new(
            new(1),
            "Magic treasure",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Plus = 1,
        });
        var combatants = new[]
        {
            new CombatantState(
                hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(
                enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(
                CombatOutcome.PlayerVictory,
                1,
                1,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));

        var screen = new PostCombatScreenSession(
            new Party([hero]), combat, combatants);

        Assert.Equal(401, screen.ExperienceAwards[hero.Identity.Id]);
        Assert.Equal(100, screen.Loot.Money.Silver);
        Assert.Equal(
            "Magic treasure",
            Assert.Single(screen.Loot.Items).Name);

        // postcbt.pas:LootMenu, lines 484 and 489-494.
        screen.Activate();
        Assert.Equal(PostCombatScreenMode.Menu, screen.Mode);
        Assert.Equal(
            ["View", "Take", "Pool", "Share", "Exit"],
            screen.MenuOptions);
        Assert.True(screen.ActivateHotkey('V'));
        Assert.Equal(PostCombatScreenMode.View, screen.Mode);
        screen.Cancel();
        Assert.Equal(PostCombatScreenMode.Menu, screen.Mode);

        // postcbt.pas:LootTakeMenu, lines 415-431: with money and items
        // both left, Take asks which.
        Assert.True(screen.ActivateHotkey('T'));
        Assert.Equal(PostCombatScreenMode.TakeKind, screen.Mode);
        Assert.Equal("Take: ", screen.CurrentQuery);
        Assert.True(screen.ActivateHotkey('M'));
        Assert.Equal(PostCombatScreenMode.TakeCoin, screen.Mode);
        Assert.Equal(["Silver 100"], screen.CoinRows);
        Assert.True(screen.ActivateHotkey('S'));
        Assert.Equal(PostCombatScreenMode.TakeAmount, screen.Mode);
        Assert.Equal(
            "How much silver will you take? ",
            screen.AmountPrompt);
        screen.Type('2');
        screen.Type('5');
        screen.Activate();
        Assert.Equal(25, hero.Money.Silver);
        Assert.Equal(75, screen.Loot.Money.Silver);
        // money.pas:TakeMoneyMenu, lines 512-517: the list stays while
        // money is left; leaving it returns to Money/Items while both are.
        Assert.Equal(PostCombatScreenMode.TakeCoin, screen.Mode);
        screen.Cancel();
        Assert.Equal(PostCombatScreenMode.TakeKind, screen.Mode);
        Assert.True(screen.ActivateHotkey('E'));
        Assert.Equal(PostCombatScreenMode.Menu, screen.Mode);

        // postcbt.pas:LootMenu, lines 495-509: Yes goes back, No leaves.
        Assert.True(screen.ActivateHotkey('E'));
        Assert.Equal(PostCombatScreenMode.ConfirmLeave, screen.Mode);
        Assert.Equal(
            "Do you want to go back and claim your treasure?",
            screen.LeaveQuestion);
        screen.Activate();
        Assert.Equal(PostCombatScreenMode.Menu, screen.Mode);
        Assert.False(screen.ReturnRequested);
        Assert.True(screen.ActivateHotkey('E'));
        Assert.True(screen.ActivateHotkey('N'));
        Assert.True(screen.ReturnRequested);
    }

    [Fact]
    public void NpcTreasureShareRunsAfterExperienceIsCalculated()
    {
        // NpcTreasureShare, postcbt.pas:570-601, called after AwardExperience.
        var hero = CreateCharacter(
            1, "Hero", CreatureStatus.Okay, 20);
        var npc = CreateCharacter(
            2, "Kender", CreatureStatus.Okay, 20);
        npc.Identity.SetNpc(0x81);
        npc.Runtime.Modified = 1;
        var enemy = CreateCharacter(
            3, "Enemy", CreatureStatus.Dead, 0);
        enemy.Money = Money.Empty with { Silver = 200 };
        enemy.AddItem(new(
            new(1),
            "Magic treasure",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Plus = 1,
        });
        var combatants = new[]
        {
            new CombatantState(
                hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(
                npc, CombatSide.Player, new(1, 2), true),
            new CombatantState(
                enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(
                CombatOutcome.PlayerVictory,
                1,
                1,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));

        var screen = new PostCombatScreenSession(
            new Party([hero, npc]), combat, combatants);

        Assert.Equal(201, screen.ExperienceAwards[hero.Identity.Id]);
        Assert.Equal(201, screen.ExperienceAwards[npc.Identity.Id]);
        Assert.Equal(100, screen.Loot.Money.Silver);
        Assert.Equal(
            "Kender takes and hides his share.",
            Assert.Single(screen.NpcShareMessages));
    }

    [Fact]
    public void FleeingNpcStillTakesItsShareOfPendingTreasure()
    {
        // postcbt.pas:PostCombat, lines 662-674: a flight frees only the
        // treasure items, so NpcTreasureShare (lines 570-601) still takes
        // the NPC's cut of the pending treasureMoney and shows its notice
        // (the cut leaves treasureMoney; no character receives it);
        // PostCombatSummary (lines 290-300) then clears the rest.
        var hero = CreateCharacter(
            1, "Hero", CreatureStatus.Running, 20);
        hero.InPlay = false;
        var npc = CreateCharacter(
            2, "Kender", CreatureStatus.Running, 20);
        npc.InPlay = false;
        npc.Identity.SetNpc(0x81);
        npc.Runtime.Modified = 1;
        var enemy = CreateCharacter(
            3, "Enemy", CreatureStatus.Okay, 10);
        var combatants = new[]
        {
            new CombatantState(
                hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(
                npc, CombatSide.Player, new(1, 2), true),
            new CombatantState(
                enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(
                CombatOutcome.Continuing,
                1,
                1,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));

        var screen = new PostCombatScreenSession(
            new Party([hero, npc]),
            combat,
            combatants,
            pendingTreasure: new(Money.Empty with { Silver = 200 }, []));

        Assert.True(screen.Resolution.PartyFled);
        Assert.Equal(PostCombatScreenMode.NpcShare, screen.Mode);
        Assert.Equal(Money.Empty, screen.Loot.Money);
        Assert.Equal(
            "Kender takes and hides his share.",
            Assert.Single(screen.NpcShareMessages));
    }

    [Fact]
    public void WithheldExperienceUsesBankWithdrawalSummary()
    {
        // PostCombatSummary checks mirrorDuel, postcbt.pas:311-324.
        var hero = CreateCharacter(
            1, "Hero", CreatureStatus.Okay, 20);
        var enemy = CreateCharacter(
            2, "Enemy", CreatureStatus.Dead, 0, 100);
        var combatants = new[]
        {
            new CombatantState(
                hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(
                enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(
                CombatOutcome.PlayerVictory,
                1,
                1,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));

        var screen = new PostCombatScreenSession(
            new Party([hero]),
            combat,
            combatants,
            withholdExperience: true);

        Assert.True(screen.WithheldExperience);
        Assert.Empty(screen.ExperienceAwards);
        Assert.Equal(0, hero.Progression.Experience);
        // Monsters were fought, so the win line shows; mirrorDuel drops
        // the experience lines (postcbt.pas:309 and 322).
        Assert.Equal(
            [(3, "The party has won."), (10, "the party has found no treasure")],
            screen.SummaryLines);
    }

    [Fact]
    public void BankWithdrawalWithoutMonstersShowsTheFeeSummary()
    {
        // postcbt.pas:PostCombatSummary, lines 311-313 and 322: no
        // monsters and mirrorDuel set name the bank fee and no experience.
        var hero = CreateCharacter(
            1, "Hero", CreatureStatus.Okay, 20);
        var screen = CreateWithoutFight(
            hero,
            withholdExperience: true,
            new(Money.Empty with { Steel = 80 }, []));

        Assert.False(screen.MonstersFought);
        Assert.Equal(PostCombatScreenMode.Summary, screen.Mode);
        Assert.Equal(
            [
                (5, "The party makes a withdrawl.  A small"),
                (7, "fee has been assessed by the bank."),
                // Decision PC-4: DKK's line.
                (10, "the party has found treasure"),
            ],
            screen.SummaryLines);
        Assert.Equal(
            [PostCombatScreenSession.ContinuePrompt],
            screen.CurrentOptions);

        // postcbt.pas:LootTakeMenu, lines 432-435: money alone goes
        // straight to the coin list.
        screen.Activate();
        Assert.True(screen.ActivateHotkey('T'));
        Assert.Equal(PostCombatScreenMode.TakeCoin, screen.Mode);
        Assert.Equal(["Steel 80"], screen.CoinRows);
        Assert.True(screen.ActivateHotkey('S'));
        screen.Type('8');
        screen.Type('0');
        screen.Activate();

        Assert.Equal(80, hero.Money.Steel);
        Assert.False(screen.HasMoney);
        Assert.Equal(PostCombatScreenMode.Menu, screen.Mode);
        Assert.True(screen.ActivateHotkey('E'));
        Assert.True(screen.ReturnRequested);
    }

    [Fact]
    public void TreasureWithoutMonstersShowsFoundTreasureAndItsExperience()
    {
        // postcbt.pas:PostCombatSummary, lines 315 and 321-324.
        var hero = CreateCharacter(
            1, "Hero", CreatureStatus.Okay, 20);
        var screen = CreateWithoutFight(
            hero,
            withholdExperience: false,
            new(Money.Empty with { Steel = 80 }, []));

        Assert.Equal(
            [
                (3, "The party has found Treasure!"),
                (5, $"Each character receives {screen.ExperienceShare}"),
                (7, "experience points."),
                // Decision PC-4: DKK's line.
                (10, "the party has found treasure"),
            ],
            screen.SummaryLines);
    }

    private static PostCombatScreenSession CreateWithoutFight(
        Character hero,
        bool withholdExperience,
        PostCombatLoot treasure) =>
        new(
            new Party([hero]),
            new CombatEncounterResult(
                new(
                    CombatOutcome.PlayerVictory,
                    0,
                    1,
                    0,
                    new Dictionary<CharacterId, IReadOnlyList<EffectId>>())),
            [new CombatantState(hero, CombatSide.Player, new(1, 1), true)],
            withholdExperience: withholdExperience,
            pendingTreasure: treasure);

    [Fact]
    public void PendingEclTreasureFeedsPostCombatXpAndLoot()
    {
        var hero = CreateCharacter(
            1, "Hero", CreatureStatus.Okay, 20);
        var enemy = CreateCharacter(
            2, "Enemy", CreatureStatus.Dead, 0);
        var combatants = new[]
        {
            new CombatantState(
                hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(
                enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(
                CombatOutcome.PlayerVictory,
                1,
                1,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));
        var pending = new PostCombatLoot(
            Money.Empty with { Silver = 100 },
            [new(
                new(9),
                "ECL treasure",
                new(1),
                new StandardItemData(0, 0, 0))]);

        var screen = new PostCombatScreenSession(
            new Party([hero]),
            combat,
            combatants,
            pendingTreasure: pending);

        Assert.Equal(1, screen.ExperienceAwards[hero.Identity.Id]);
        Assert.Equal(100, screen.Loot.Money.Silver);
        Assert.Equal(
            "ECL treasure",
            Assert.Single(screen.Loot.Items).Name);
    }

    [Fact]
    public void MoneyDroppedFromViewJoinsTheTreasure()
    {
        // postcbt.pas:654 sets interfaceState LOOT, so money dropped from
        // View (line 490, viewchar.pas:1057) is added to treasureMoney
        // (money.pas:391): 100 copper found plus 30 dropped. The view
        // drops coin types 1-6 only (viewchar.pas:916-1075).
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Okay, 20);
        hero.Money = Money.Empty with { Copper = 50 };
        hero.Runtime.Encumbrance = 50;
        var enemy = CreateCharacter(2, "Enemy", CreatureStatus.Dead, 0);
        enemy.Money = Money.Empty with { Copper = 100 };
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerVictory, 1, 1, 0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));
        var screen = new PostCombatScreenSession(
            new Party([hero]), combat, combatants);
        screen.Activate();
        Assert.True(screen.ActivateHotkey('V'));
        var view = screen.CharacterView!;

        var drop = view.Options
            .Select((value, index) => (value, index))
            .First(pair => pair.value.StartsWith("Drop", StringComparison.Ordinal))
            .index;
        view.MoveSelection(drop - view.Selection);
        view.Activate();
        view.Activate();
        view.Type('3');
        view.Type('0');
        view.Activate();

        Assert.Equal(20, hero.Money.Copper);
        Assert.Equal(130, screen.Loot.Money.Copper);
    }

    [Fact]
    public void DetectMiscastShowsInTheMessageWindowForThePause()
    {
        // postcbt.pas:494 runs Magic.CastSpell outside combat, so a
        // miscast (magic.pas:935-941, effect 74 and 1 on 1d2) goes through
        // PrintCastSpellMsg's noncombat branch (lines 2611-2618): the name
        // and "miscasts" on row 19, the spell on row 20, then pauseOnly and
        // ClearMessageWindow. The bottom line is not used.
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Okay, 20);
        hero.Spells.SetMemorized(0, new(SpellKind.DetectMagicCleric));
        hero.AddEffect(new(KnownEffectIds.RandomDispelMagic, 0, 0, 0));
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerVictory, 1, 1, 0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));
        var screen = new PostCombatScreenSession(
            new Party([hero]),
            combat,
            [new CombatantState(hero, CombatSide.Player, new(1, 1), true)],
            pendingTreasure: new(
                Money.Empty,
                [new(
                    new(7),
                    "Magic sword",
                    new(1),
                    new StandardItemData(0, 0, 0))]),
            random: new MinimumRandom());
        screen.Activate();

        Assert.True(screen.ActivateHotkey('D'));

        Assert.Equal(
            (true, "Hero", "miscasts", "Detect Magic", (string?)null),
            screen.CastMessage);
        Assert.Null(screen.Message);
        Assert.True(screen.ShowingMessage);

        screen.AdvanceMessage(60);

        Assert.Null(screen.CastMessage);
        Assert.False(screen.ShowingMessage);
    }

    [Fact]
    public void TakeMenuArrowsChangeTheCurrentCharacter()
    {
        // postcbt.pas:LootTakeMenu, lines 415-425: with money and items
        // left the Money/Items menu repeats, and Up and Down run
        // ViewChar.SelectPrevNextChar; the menu stays until one kind is
        // gone or Exit.
        var first = CreateCharacter(1, "First", CreatureStatus.Okay, 20);
        var second = CreateCharacter(2, "Second", CreatureStatus.Okay, 20);
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerVictory, 1, 1, 0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));
        var screen = new PostCombatScreenSession(
            new Party([first, second]),
            combat,
            [
                new CombatantState(first, CombatSide.Player, new(1, 1), true),
                new CombatantState(second, CombatSide.Player, new(1, 2), true),
            ],
            pendingTreasure: new(
                Money.Empty with { Copper = 10 },
                [new(
                    new(7),
                    "Magic sword",
                    new(1),
                    new StandardItemData(0, 0, 0))]));
        screen.Activate();
        Assert.True(screen.ActivateHotkey('T'));
        Assert.Equal(PostCombatScreenMode.TakeKind, screen.Mode);
        Assert.Same(first, screen.CurrentCharacter);

        screen.MoveVertical(1);

        Assert.Same(second, screen.CurrentCharacter);
        Assert.Equal(PostCombatScreenMode.TakeKind, screen.Mode);

        screen.MoveVertical(-1);

        Assert.Same(first, screen.CurrentCharacter);
        Assert.Equal(PostCombatScreenMode.TakeKind, screen.Mode);
    }

    [Fact]
    public void ViewExitHotkeyReturnsToTheLootMenu()
    {
        // viewchar.pas:ViewCharMenu, lines 340 and 366: the loop ends on
        // the 'E' hotkey; postcbt.pas:LootMenu then shows its menu again.
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Okay, 20);
        var enemy = CreateCharacter(2, "Enemy", CreatureStatus.Dead, 0);
        enemy.Money = Money.Empty with { Silver = 100 };
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerVictory, 1, 1, 0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));
        var screen = new PostCombatScreenSession(
            new Party([hero]), combat, combatants);
        screen.Activate();
        Assert.True(screen.ActivateHotkey('V'));
        Assert.Equal(PostCombatScreenMode.View, screen.Mode);

        screen.Type('E');

        Assert.Equal(PostCombatScreenMode.Menu, screen.Mode);
    }

    [Fact]
    public void TreasureItemListPagesWithNextAndPrev()
    {
        // postcbt.pas:355 MenuVertical(..., 1, 1, 38, 22, ...): 22 rows.
        // Next shows while count - rows > firstVisibleIndex and Prev
        // while firstVisibleIndex > 0 (menucore.pas:674-684); MovePage
        // keeps the highlighted row (lines 594-611); MoveLine wraps
        // within the page (lines 614-634).
        var screen = CreateTakingItems(25);

        Assert.Equal(["Take", "Next", "Exit"], screen.CurrentOptions);
        Assert.Equal(0, screen.ItemFirstVisible);
        Assert.Equal(0, screen.ItemSelection);

        screen.MoveVertical(-1);
        Assert.Equal(21, screen.ItemSelection);

        Assert.True(screen.ActivateHotkey('N'));
        Assert.Equal(3, screen.ItemFirstVisible);
        Assert.Equal(24, screen.ItemSelection);
        Assert.Equal(["Take", "Prev", "Exit"], screen.CurrentOptions);
        Assert.Equal(1, screen.ItemActionSelection);
        Assert.Equal(PostCombatScreenMode.TakeItem, screen.Mode);

        // Page Down does nothing without Next (menucore.pas:702).
        screen.TurnItemPage(down: true);
        Assert.Equal(3, screen.ItemFirstVisible);

        screen.Activate();
        Assert.Equal(0, screen.ItemFirstVisible);
        Assert.Equal(21, screen.ItemSelection);
        Assert.Equal(["Take", "Next", "Exit"], screen.CurrentOptions);
    }

    [Fact]
    public void TakingAnItemKeepsTheHighlightAndPageTop()
    {
        // LootTakeItemMenu (postcbt.pas:371-397) keeps idx and the global
        // firstVisibleIndex between takes; MenuVertical sets
        // horizontalChoice 1, so the command row returns to Take.
        var screen = CreateTakingItems(25);
        Assert.True(screen.ActivateHotkey('N'));
        Assert.Equal(3, screen.ItemSelection);

        Assert.True(screen.ActivateHotkey('T'));

        Assert.Equal(24, screen.Loot.Items.Count);
        Assert.Equal("Item 4", screen.Loot.Items[3].Name);
        Assert.Equal(3, screen.ItemFirstVisible);
        Assert.Equal(3, screen.ItemSelection);
        Assert.Equal(0, screen.ItemActionSelection);
        Assert.Equal(["Take", "Prev", "Exit"], screen.CurrentOptions);
    }

    private static PostCombatScreenSession CreateTakingItems(int count)
    {
        var hero = CreateCharacter(1, "Hero", CreatureStatus.Okay, 20);
        var items = Enumerable.Range(0, count)
            .Select(index => new Item(
                new(index + 1),
                $"Item {index}",
                new(1),
                new StandardItemData(0, 0, 0)))
            .ToArray();
        var screen = new PostCombatScreenSession(
            new Party([hero]),
            new CombatEncounterResult(
                new(
                    CombatOutcome.PlayerVictory,
                    0,
                    1,
                    0,
                    new Dictionary<CharacterId, IReadOnlyList<EffectId>>())),
            [new CombatantState(hero, CombatSide.Player, new(1, 1), true)],
            itemCatalog: new BaseItemCatalog([]),
            pendingTreasure: new(Money.Empty, items));
        screen.Activate();
        Assert.True(screen.ActivateHotkey('T'));
        Assert.Equal(PostCombatScreenMode.TakeItem, screen.Mode);
        return screen;
    }

    // A won fight with <paramref name="items"/> items of treasure, at the summary.
    internal static PostCombatScreenSession CreateWithItems(int items, int members = 1)
    {
        var heroes = Enumerable.Range(1, members)
            .Select(id => CreateCharacter(id, $"Hero{id}", CreatureStatus.Okay, 20))
            .ToArray();
        var treasure = Enumerable.Range(0, items)
            .Select(index => new Item(new(index + 1), $"Item {index}", new(1), new StandardItemData(0, 0, 0)))
            .ToArray();
        return new(
            new Party(heroes),
            new CombatEncounterResult(
                new(CombatOutcome.PlayerVictory, 0, members, 0, new Dictionary<CharacterId, IReadOnlyList<EffectId>>())),
            heroes.Select((hero, index) => new CombatantState(hero, CombatSide.Player, new(1, 1 + index), true)).ToArray(),
            itemCatalog: new BaseItemCatalog([]),
            pendingTreasure: new(Money.Empty, treasure));
    }

    private static Character CreateCharacter(
        int id,
        string name,
        CreatureStatus status,
        byte hitPoints,
        ushort experienceAward = 0) =>
        new(
            new(
                new(id),
                name,
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = status,
            InPlay = status is not CreatureStatus.Dead,
            CurrentHitPoints = hitPoints,
            MaximumHitPoints = 20,
            Progression = new()
            {
                RolledHitPoints = hitPoints,
                ExperienceAward = experienceAward,
            },
        };

    private sealed class MinimumRandom : ModernGoldBox.Core.IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
