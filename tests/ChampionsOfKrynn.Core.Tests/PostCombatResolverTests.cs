using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PostCombatResolverTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void BankFlagDependsOnFirstRemovedCreatureOnly(
        bool firstOutOfPlay, bool secondOutOfPlay, bool expected)
    {
        // PostCombatCreatureCleanup, postcbt.pas:527-542.
        var hero = CreateMember(1, CreatureStatus.Okay);
        var first = CreateMember(2, CreatureStatus.Dead);
        var second = CreateMember(3, CreatureStatus.Dead);
        first.InPlay = !firstOutOfPlay;
        second.InPlay = !secondOutOfPlay;
        var party = new Party([hero]);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(first, CombatSide.Enemy, new(2, 1), false),
            new CombatantState(second, CombatSide.Enemy, new(3, 1), false),
        };
        var resolution = PostCombatResolver.Resolve(party, false, false, combatants);

        Assert.Equal(expected, PostCombatResolver.ShouldRaiseBankFlag(party, combatants));
        var cleanup = PostCombatResolver.CompleteCreatureCleanup(
            party, combatants, resolution, false, false);
        Assert.Equal(expected, cleanup.BankFlagRaised);
        Assert.Equal((firstOutOfPlay ? 1 : 0) + (secondOutOfPlay ? 1 : 0),
            cleanup.MonstersDefeated);
    }

    [Fact]
    public void BankFlagUsesCurrentPartyOrderBeforeNonPartyCreatures()
    {
        // PostCombatCreatureCleanup traverses the current creature list, postcbt.pas:528-543.
        var hero = CreateMember(1, CreatureStatus.Okay);
        var first = CreateMember(2, CreatureStatus.Dead);
        var second = CreateMember(3, CreatureStatus.Okay);
        first.Runtime.Hostile = 1;
        second.Runtime.Hostile = 1;
        var party = new Party([hero, first, second]);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(first, CombatSide.Enemy, new(2, 1), true),
            new CombatantState(second, CombatSide.Enemy, new(3, 1), true),
        };
        party.Move(2, 1);
        Assert.False(PostCombatResolver.ShouldRaiseBankFlag(party, combatants));
        party.Move(1, 2);
        Assert.True(PostCombatResolver.ShouldRaiseBankFlag(party, combatants));
        Assert.False(PostCombatResolver.ShouldRaiseBankFlag(new Party([hero]), [combatants[0]]));
    }

    [Fact]
    public void BankFlagIgnoresPartyMemberAbandonedBeforeCreatureCleanup()
    {
        // DetermineCombatResults:224-233 removes non-runners before PostCombatCreatureCleanup:528-539.
        var runner = CreateMember(1, CreatureStatus.Running);
        var abandoned = CreateMember(2, CreatureStatus.Dead);
        abandoned.Runtime.Hostile = 1;
        var enemy = CreateMember(3, CreatureStatus.Running);
        var party = new Party([runner, abandoned]);
        var combatants = new[]
        {
            new CombatantState(runner, CombatSide.Player, new(1, 1), true),
            new CombatantState(abandoned, CombatSide.Enemy, new(2, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(3, 1), false),
        };
        var resolution = PostCombatResolver.Resolve(party, false, false, combatants);

        var cleanup = PostCombatResolver.CompleteCreatureCleanup(
            party, combatants, resolution, false, false);

        Assert.True(resolution.PartyFled);
        Assert.False(cleanup.BankFlagRaised);
        Assert.Equal(0, cleanup.MonstersDefeated);
    }

    [Theory]
    [InlineData(CreatureStatus.Okay, CreatureStatus.Dead, 0)]
    [InlineData(CreatureStatus.Okay, CreatureStatus.Running, 1)]
    [InlineData(CreatureStatus.Dead, CreatureStatus.Running, 0x80)]
    [InlineData(CreatureStatus.Running, CreatureStatus.Running, 0x81)]
    public void SourceResultDistinguishesEnemyEscapePartyFleeAndDefeat(
        CreatureStatus partyStatus,
        CreatureStatus enemyStatus,
        ushort expected)
    {
        // PostCbt.DetermineCombatResults:153-226, PostCombatCreatureCleanup:523-542,
        // PostCombat:650-685.
        var hero = CreateMember(1, partyStatus);
        var enemy = CreateMember(2, enemyStatus);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };

        Assert.Equal(expected, PostCombatResolver.GetSourceCombatResult(
            new Party([hero]), combatants, duel: false, reviveZone: false));
    }

    [Fact]
    public void SourceDefeatedCountIncludesOutOfPlayHostilesButNotPartyMembers()
    {
        // PostCbt.PostCombatCreatureCleanup, postcbt.pas:530-541.
        var hero = CreateMember(1, CreatureStatus.Dead);
        var enemy = CreateMember(2, CreatureStatus.Dead);
        var runner = CreateMember(3, CreatureStatus.Running);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
            new CombatantState(runner, CombatSide.Enemy, new(3, 1), false),
        };

        Assert.Equal(1, PostCombatResolver.CountDefeatedCreatures(combatants));
    }

    [Fact]
    public void HostilePartyMemberDoesNotPreventDefeat()
    {
        // PostCbt.DetermineCombatResults, postcbt.pas:184-188.
        var hero = CreateMember(1, CreatureStatus.Okay);
        hero.Runtime.Hostile = 1;
        var party = new Party([hero]);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Enemy, new(1, 1), true),
        };

        Assert.Equal(0x80, PostCombatResolver.GetSourceCombatResult(
            party, combatants, duel: false, reviveZone: false));
        Assert.True(PostCombatResolver.Resolve(
            party, duel: false, reviveZone: false).PartyDestroyed);
    }

    [Fact]
    public void DefeatIsDeterminedBeforeRemovingEachMembersEffects()
    {
        // DetermineCombatResults, postcbt.pas:184-193; EffCharm, effhndlr.pas:838-842.
        var hero = CreateMember(1, CreatureStatus.Okay);
        hero.Runtime.Hostile = 1;
        hero.AddEffect(new(KnownEffectIds.Charm, 1, 0, 1));
        var party = new Party([hero]);

        var result = PostCombatResolver.Resolve(party, duel: false, reviveZone: false);

        Assert.True(result.PartyDestroyed);
        Assert.Equal(0, hero.Runtime.Hostile);
        Assert.Contains(KnownEffectIds.Charm, result.EffectsRemoved[hero.Identity.Id]);
    }

    [Fact]
    public void CleanupRemovesHostilePartyMemberAndSelectsFirstSurvivor()
    {
        // PostCombatCreatureCleanup, postcbt.pas:530-552.
        var first = CreateMember(1, CreatureStatus.Okay);
        var hostile = CreateMember(2, CreatureStatus.Dead);
        hostile.Runtime.Hostile = 1;
        var last = CreateMember(3, CreatureStatus.Okay);
        var party = new Party([first, hostile, last]);
        party.Select(last.Identity.Id);
        var combatants = new[]
        {
            new CombatantState(first, CombatSide.Player, new(1, 1), true),
            new CombatantState(hostile, CombatSide.Enemy, new(2, 1), true),
            new CombatantState(last, CombatSide.Player, new(3, 1), true),
        };
        var resolution = PostCombatResolver.Resolve(party, false, false, combatants);

        var cleanup = PostCombatResolver.CompleteCreatureCleanup(
            party, combatants, resolution, false, false);

        Assert.Equal(1, cleanup.MonstersDefeated);
        Assert.Equal(new[] { first, last }, party.Members);
        Assert.Same(first, party.Current);
    }

    [Fact]
    public void VictoryRestoresRunningAndCleansPostCombatEffects()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Running);
        member.AddEffect(new(
            KnownEffectIds.Hasted,
            60,
            255,
            0));

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: false,
            reviveZone: false);

        Assert.Equal(
            CombatOutcome.Continuing,
            resolution.Outcome);
        Assert.Equal(
            CreatureStatus.Okay,
            member.Status);
        Assert.True(member.InPlay);
        Assert.Empty(resolution.EffectsRemoved);
    }

    [Fact]
    public void DyingMemberBecomesUnconsciousWithoutReviveZone()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Dying);

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: false,
            reviveZone: false);

        Assert.Equal(
            CreatureStatus.Dying,
            member.Status);
        Assert.True(resolution.PartyDestroyed);
        Assert.Equal(
            [member.Identity.Id],
            resolution.RemovedMembers);
    }

    [Fact]
    public void DyingMemberRevivesAtOneWithReviveZone()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Dying);

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: false,
            reviveZone: true);

        Assert.Equal(
            CreatureStatus.Okay,
            member.Status);
        Assert.True(member.InPlay);
        Assert.Equal(1, member.CurrentHitPoints);
    }

    [Fact]
    public void FleeNormalizesRunningMembers()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Running);

        var party = new Party([member]);
        var leftBehind = CreateMember(
            2,
            CreatureStatus.Dying);
        party.Add(leftBehind);

        var resolution = PostCombatResolver.Resolve(
            party,
            duel: false,
            reviveZone: false);

        Assert.True(resolution.PartyFled);
        Assert.Equal(
            CombatOutcome.Continuing,
            resolution.Outcome);
        Assert.Equal(
            CreatureStatus.Okay,
            member.Status);
        Assert.DoesNotContain(leftBehind, party.Members);
        Assert.Equal(
            [leftBehind.Identity.Id],
            resolution.RemovedMembers);
    }

    [Fact]
    public void DuelSurvivesWithoutReviveZone()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Okay);

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: true,
            reviveZone: false);

        Assert.Equal(
            CombatOutcome.PlayerVictory,
            resolution.Outcome);
        Assert.False(resolution.PartyDestroyed);
    }

    [Fact]
    public void VictoryClearsFleeAndRetainsAllMembers()
    {
        var runner = CreateMember(
            1,
            CreatureStatus.Running);
        var fighter = CreateMember(
            2,
            CreatureStatus.Okay);
        var party = new Party([runner, fighter]);

        var resolution = PostCombatResolver.Resolve(
            party,
            duel: false,
            reviveZone: false);

        Assert.False(resolution.PartyFled);
        Assert.Equal(
            CombatOutcome.PlayerVictory,
            resolution.Outcome);
        Assert.Equal(2, party.Members.Count);
        Assert.All(
            party.Members,
            member => Assert.Equal(
                CreatureStatus.Okay,
                member.Status));
    }

    private static Character CreateMember(
        int id,
        CreatureStatus status)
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
            Status = status,
            InPlay = status is not CreatureStatus.Dead,
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Identity.SetNpc(0);
        return character;
    }
}
