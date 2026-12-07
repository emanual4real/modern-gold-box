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
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()), [], []);

        var screen = new PostCombatScreenSession(party, combat, combatants, duel: true);

        Assert.False(screen.Resolution.PartyDestroyed);
        Assert.Equal(0x80, screen.SourceCombatResult);
        Assert.Equal(CreatureStatus.Unconscious, hero.Status);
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
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()), [], []);

        var screen = new PostCombatScreenSession(party, combat, combatants, reviveZone: true);

        Assert.False(screen.Resolution.PartyDestroyed);
        Assert.Equal(0x80, screen.SourceCombatResult);
        Assert.Equal(CreatureStatus.Okay, hero.Status);
        Assert.Equal(1, hero.CurrentHitPoints);
        Assert.Single(party.Members);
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
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()),
            [],
            []);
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
            new StandardItemData(0, new(0), 0))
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
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()),
            [],
            []);

        var screen = new PostCombatScreenSession(
            new Party([hero]), combat, combatants);

        Assert.Equal(401, screen.ExperienceAwards[hero.Identity.Id]);
        Assert.Equal(100, screen.Loot.Money.Silver);
        Assert.Equal(
            "Magic treasure",
            Assert.Single(screen.Loot.Items).Name);

        screen.Activate();
        Assert.Equal(PostCombatScreenMode.LootMenu, screen.Mode);
        Assert.False(screen.ReturnRequested);
        screen.BeginCharacterView();
        Assert.Equal(
            PostCombatScreenMode.ViewCharacter,
            screen.Mode);
        screen.EndCharacterView();
        Assert.Equal(PostCombatScreenMode.LootMenu, screen.Mode);
        screen.BeginMoneyTake();
        Assert.Equal(
            PostCombatScreenMode.TakeMoney,
            screen.Mode);
        screen.TypeMoneyDigit('2');
        screen.TypeMoneyDigit('5');
        screen.SubmitMoneyTake();
        Assert.Equal(PostCombatScreenMode.LootMenu, screen.Mode);
        Assert.Equal(25, hero.Money.Silver);
        Assert.Equal(75, screen.Loot.Money.Silver);
        screen.RequestExit();
        Assert.Equal(
            PostCombatScreenMode.ConfirmAbandon,
            screen.Mode);
        screen.Activate();
        Assert.Equal(PostCombatScreenMode.LootMenu, screen.Mode);
        screen.RequestExit();
        screen.SelectAbandon(true);
        screen.Activate();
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
            new StandardItemData(0, new(0), 0))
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
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()),
            [],
            []);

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
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()),
            [],
            []);

        var screen = new PostCombatScreenSession(
            new Party([hero]),
            combat,
            combatants,
            withholdExperience: true);

        Assert.True(screen.WithheldExperience);
        Assert.Empty(screen.ExperienceAwards);
        Assert.Equal(0, hero.Progression.Experience);
    }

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
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()),
            [],
            []);
        var pending = new PostCombatLoot(
            Money.Empty with { Silver = 100 },
            [new(
                new(9),
                "ECL treasure",
                new(1),
                new StandardItemData(0, new(0), 0))]);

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
}
