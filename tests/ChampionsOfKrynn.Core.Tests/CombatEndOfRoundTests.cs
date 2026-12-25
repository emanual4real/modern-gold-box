using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using static ChampionsOfKrynn.Core.Tests.CombatSessionTestCreatures;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// combat.pas:366-389 EndOfRound: the minute's effect aging
/// (gametime.pas:85-159 TimeOutEffects, called by AdvanceTime at line 210),
/// then UpdateHostileHpPercent (cbtacts.pas:1415-1434, line 375), before
/// each creature's condition-19 and terrain triggers.
/// </summary>
public sealed class CombatEndOfRoundTests
{
    // Effects with no condition-list entry (fxengine.pas:368-480), added
    // without onRemove, so aging alone changes them.
    private static readonly EffectId First = new(EffectKind.Disease);
    private static readonly EffectId Second = new(EffectKind.FrostGiantStrength);
    private static readonly EffectId Third = new(EffectKind.TransformationEnd);

    // gametime.pas:127-150: from the head, a permanent effect is skipped,
    // a longer one loses the minute and one of a minute runs out.
    [Fact]
    public void EachEffectLosesTheMinuteAndRunsOutAtOne()
    {
        var (session, creature, _) = Start();
        creature.Character.AddEffect(new(First, 1, 7, 0));
        creature.Character.AddEffect(new(Second, 0, 0, 0));
        creature.Character.AddEffect(new(Third, 4, 0, 0));

        var round = PlayRound(session);

        Assert.Equal(
            [new AgedEffect(creature.Character.Identity.Id, First, 7, 0)],
            round.ExpiredEffects);
        Assert.Equal(
            [new ActiveEffect(Second, 0, 0, 0), new ActiveEffect(Third, 3, 0, 0)],
            creature.Character.Effects);
    }

    // gametime.pas:139-143: when the second effect runs out, prev is the
    // head, so the walk resumes at the head and ages it again.
    // SOURCE DEFECT: the head loses two minutes in one round.
    [Fact]
    public void SecondEffectRunningOutAgesTheHeadAgain()
    {
        var (session, creature, _) = Start();
        creature.Character.AddEffect(new(First, 5, 0, 0));
        creature.Character.AddEffect(new(Second, 1, 0, 0));
        creature.Character.AddEffect(new(Third, 5, 0, 0));

        PlayRound(session);

        Assert.Equal(
            [new ActiveEffect(First, 3, 0, 0), new ActiveEffect(Third, 4, 0, 0)],
            creature.Character.Effects);
    }

    // gametime.pas:134: the walk ends at the tail found at the start, so a
    // second effect that is the tail ends it before the head is revisited.
    [Fact]
    public void SecondEffectAtTheTailDoesNotAgeTheHeadAgain()
    {
        var (session, creature, _) = Start();
        creature.Character.AddEffect(new(First, 5, 0, 0));
        creature.Character.AddEffect(new(Second, 1, 0, 0));

        PlayRound(session);

        Assert.Equal(
            [new ActiveEffect(First, 4, 0, 0)],
            creature.Character.Effects);
    }

    // fxengine.pas:285-286: RemoveEffect calls the handler only for an
    // effect added with onRemove set. EffTransformOnDeath adds effect 60
    // that way (effhndlr.pas:1045), so its time runs out with no explosion.
    [Fact]
    public void EffectWithoutOnRemoveRunsOutWithoutItsHandler()
    {
        var (session, owner, nearby) = Start(enemyPosition: new(2, 1));
        owner.Character.AddEffect(new(
            KnownEffectIds.ExplodeOnRemoval,
            1,
            255,
            0));

        var round = PlayRound(session);

        Assert.True(owner.IsInPlay);
        Assert.Equal(CreatureStatus.Okay, owner.Character.Status);
        Assert.Equal(10, nearby.Character.CurrentHitPoints);
        Assert.False(owner.Character.HasEffect(
            KnownEffectIds.ExplodeOnRemoval));
        var expired = Assert.Single(round.ExpiredEffects);
        Assert.False(expired.HandlerApplied);
    }

    // fxengine.pas:297-298: TimeOutEffects removes through RemoveEffect,
    // which recalculates Charisma once Friends (14) is unlinked. The
    // charm's +4 leaves with it, even without onRemove.
    [Fact]
    public void FriendsRunningOutRecalculatesCharisma()
    {
        var (session, creature, _) = Start();
        creature.Character.Abilities[Ability.Charisma] = new(10, 14);
        creature.Character.AddEffect(new(KnownEffectIds.Friends, 1, 4, 0));

        PlayRound(session);

        Assert.Equivalent(
            new AbilityScore(10, 10),
            creature.Character.Abilities[Ability.Charisma]);
    }

    // gametime.pas:127-150 TimeOutEffects removes the effect through
    // RemoveEffect (fxengine.pas:274-296), which, with onRemove set, calls
    // the handler with removed True (fxengine.pas:285-286). Effects
    // 27/31/51/52/53 are EffHelpless (effhndlr.pas:734-740, registered at
    // 2148-2174): EndActions (charhlp.pas:1439-1446) clears the initiative,
    // spellCast, guarding and movement.
    [Theory]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    public void HelplessEffectRunningOutEndsTheCreaturesActions(byte id)
    {
        var (session, creature, _) = Start();
        creature.Character.AddEffect(new(EffectId.FromChampions(id), 1, 0, 255));
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }
        creature.Initiative = 9;
        creature.Guarding = true;
        creature.Movement = 6;

        var round = session.EndRound();

        Assert.False(creature.Character.HasEffect(EffectId.FromChampions(id)));
        Assert.True(Assert.Single(round.ExpiredEffects).HandlerApplied);
        Assert.Equal(0, creature.Initiative);
        Assert.False(creature.Guarding);
        Assert.Equal(0, creature.Movement);
    }

    // gametime.pas:127-150 TimeOutEffects removes the effect through
    // RemoveEffect, which with onRemove set calls the handler with removed
    // True (fxengine.pas:285-286). EffSilence (effhndlr.pas:916-922) ignores
    // removed: it prints 'is silenced' while itemUseAllowed is set, then
    // clears itemUseAllowed and castOk.
    [Fact]
    public void SilenceRunningOutClearsCastingAndItemUseAndPrintsItsMessage()
    {
        var (session, creature, _) = Start();
        creature.Character.AddEffect(new(KnownEffectIds.Silence, 1, 0, 255));
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }
        creature.CanCast = true;
        creature.CanUseItem = true;
        session.TakeEvents();

        var round = session.EndRound();

        Assert.False(creature.Character.HasEffect(KnownEffectIds.Silence));
        Assert.True(Assert.Single(round.ExpiredEffects).HandlerApplied);
        Assert.False(creature.CanCast);
        Assert.False(creature.CanUseItem);
        Assert.Contains(
            round.Events,
            evt => evt is CombatCreatureMessageEvent
            {
                Text: "is silenced",
                Pause: true,
            });
    }

    // combatst.pas:863: sampled when combat starts. cbtacts.pas:1433:
    // 3 * 20 div 10 * 5 = 30.
    [Fact]
    public void StartSamplesTheHostilesHitPoints()
    {
        var (session, _, _) = Start(enemyHitPoints: 3);

        Assert.Equal(30, session.HostileHitPointPercent);
    }

    // cbtacts.pas:1432: with no hostile maximum the value is left as the
    // last combat left it.
    [Fact]
    public void NoHostileMaximumKeepsTheCarriedValue()
    {
        var session = new CombatSession(
            [Create(1, CombatSide.Player, new(1, 1))],
            new FixedRandom(1));

        session.Start(carriedHostileHitPointPercent: 47);

        Assert.Equal(47, session.HostileHitPointPercent);
    }

    // The value is sampled only at the start and at a round's end
    // (combat.pas:375): a wound in the round is not seen until the round
    // ends. 5 * 20 div 10 * 5 = 50.
    [Fact]
    public void WoundDuringTheRoundIsSeenAtTheRoundsEnd()
    {
        var (session, _, enemy) = Start();
        Assert.Equal(100, session.HostileHitPointPercent);
        session.BeginRound();
        enemy.Character.CurrentHitPoints = 5;

        Assert.Equal(100, session.HostileHitPointPercent);

        while (session.AdvanceTurn())
        {
        }
        session.EndRound();
        Assert.Equal(50, session.HostileHitPointPercent);
    }

    // combat.pas:373-375: the minute's aging comes before the sample. A
    // Regeneration point (effect 62 run out, Constitution 20) heals the
    // hostile from 9 to 10 first: 100, not 9 * 20 div 10 * 5 = 90.
    [Fact]
    public void SampleFollowsTheMinutesEffectAging()
    {
        var (session, _, enemy) = Start(enemyHitPoints: 9);
        enemy.Character.Abilities[Ability.Constitution] = new(20, 20);
        enemy.Character.AddEffect(new(
            KnownEffectIds.Regeneration,
            1,
            0,
            1));
        Assert.Equal(90, session.HostileHitPointPercent);

        PlayRound(session);

        Assert.Equal(10, enemy.Character.CurrentHitPoints);
        Assert.Equal(100, session.HostileHitPointPercent);
    }

    private static (CombatSession Session, CombatantState Player, CombatantState Enemy) Start(
        byte enemyHitPoints = 10,
        CombatPosition? enemyPosition = null)
    {
        var player = Create(1, CombatSide.Player, new(1, 1));
        var enemy = Create(2, CombatSide.Enemy, enemyPosition ?? new(5, 1));
        enemy.Character.MaximumHitPoints = 10;
        enemy.Character.CurrentHitPoints = enemyHitPoints;
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        session.Start();
        return (session, player, enemy);
    }

    private static CombatRoundResult PlayRound(CombatSession session)
    {
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }
        return session.EndRound();
    }
}
