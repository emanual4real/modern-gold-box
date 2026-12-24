using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

// combatai.pas:421-440 (AiMoveStep's stuck handling) with lastMoveDir and
// stuckCount reset to 8 and 0 at the start of AiMoveAttack (lines 485-486).
public sealed class CombatAiNavigationTests
{
    // Line 426: a step is reversing when lastMoveDir = (direction + 4) mod 8.
    // Every reset/earlier direction (0-8) against every step direction
    // (0-7). A first reversal only counts as stuck (lines 427-428), and the
    // step is still taken and recorded (line 439).
    [Fact]
    public void ReversalIsCountedAsStuckButTheStepIsStillTaken()
    {
        for (var last = 0; last <= 8; last++)
        {
            for (var direction = 0; direction <= 7; direction++)
            {
                var (session, actor, _) = CreateScenario(enemyPresent: true);
                var navigation = CreateNavigation(out _);
                if (last != CombatAiNavigation.NoDirection)
                {
                    Assert.True(navigation.Resolve(
                        session,
                        actor,
                        Step((byte)last)));
                }

                var taken = navigation.Resolve(
                    session,
                    actor,
                    Step((byte)direction));

                Assert.True(taken);
                Assert.Equal(
                    last == (direction + 4) % 8 ? 1 : 0,
                    navigation.StuckCount);
                Assert.Equal(direction, navigation.LastMoveDirection);
            }
        }
    }

    // Line 428: aiStance := aiStance mod 6 + 1, for every stance the
    // pattern table and the reset value can hold.
    [Fact]
    public void StuckRotatesTheApproachPattern()
    {
        for (byte stance = 0; stance <= 6; stance++)
        {
            var (session, actor, _) = CreateScenario(enemyPresent: true);
            actor.AiStance = stance;
            var navigation = CreateNavigation(out _);

            navigation.Resolve(session, actor, step: null);

            Assert.Equal(stance % 6 + 1, actor.AiStance);
        }
    }

    // Lines 424 and 441-442: with no walkable step (attempt = 6) the step
    // is stuck and not taken, and lastMoveDir is left alone. A probe that
    // found a destination but cannot step counts the same.
    [Fact]
    public void NoWalkableStepIsStuckAndKeepsTheLastDirection()
    {
        var (session, actor, _) = CreateScenario(enemyPresent: true);
        var navigation = CreateNavigation(out _);
        Assert.True(navigation.Resolve(session, actor, Step(2)));

        Assert.False(navigation.Resolve(session, actor, step: null));
        Assert.False(navigation.Resolve(
            session,
            actor,
            new CombatAiStepResult(new(6, 5), 6, CanStep: false, false)));

        Assert.Equal(2, navigation.StuckCount);
        Assert.Equal(2, navigation.LastMoveDirection);
    }

    // Lines 429-435: the second stuck drops the target and calls
    // AcquireTarget(character, 255, 1, 0); a new target lets the step go
    // ahead.
    [Fact]
    public void SecondStuckReacquiresATargetAndStillSteps()
    {
        var (session, actor, enemy) = CreateScenario(enemyPresent: true);
        actor.Target = CombatSessionTestCreatures.Absent(99);
        var navigation = CreateNavigation(out var finished);
        Assert.True(navigation.Resolve(session, actor, Step(2)));
        Assert.True(navigation.Resolve(session, actor, Step(6)));
        Assert.Equal(new CharacterId(99), actor.TargetId);

        var taken = navigation.Resolve(session, actor, Step(2));

        Assert.True(taken);
        Assert.Equal(2, navigation.StuckCount);
        Assert.Equal(enemy!.Character.Identity.Id, actor.TargetId);
        Assert.Empty(finished);
        Assert.Equal(2, navigation.LastMoveDirection);
    }

    // Lines 434-435: with no target to acquire the creature finishes its
    // round and the step is not taken; line 439 still records it.
    [Fact]
    public void SecondStuckWithoutATargetFinishesTheRound()
    {
        var (session, actor, _) = CreateScenario(enemyPresent: false);
        actor.Target = CombatSessionTestCreatures.Absent(99);
        var navigation = CreateNavigation(out var finished);
        navigation.Resolve(session, actor, step: null);

        var taken = navigation.Resolve(session, actor, step: null);

        Assert.False(taken);
        Assert.Null(actor.Target);
        Assert.Same(actor, Assert.Single(finished));

        // A reversal reaching the same point records its direction.
        (session, actor, _) = CreateScenario(enemyPresent: false);
        navigation = CreateNavigation(out finished);
        navigation.Resolve(session, actor, Step(1));
        navigation.Resolve(session, actor, Step(5));

        Assert.False(navigation.Resolve(session, actor, Step(1)));
        Assert.Single(finished);
        Assert.Equal(1, navigation.LastMoveDirection);
    }

    // Lines 431-433: the third stuck stops movement only; initiative is
    // kept and FinishRound is not called.
    [Fact]
    public void ThirdStuckStopsMovementWithoutEndingTheTurn()
    {
        var (session, actor, _) = CreateScenario(enemyPresent: true);
        actor.Initiative = 7;
        actor.Movement = 12;
        var navigation = CreateNavigation(out var finished);
        Assert.True(navigation.Resolve(session, actor, Step(7)));
        navigation.Resolve(session, actor, step: null);
        navigation.Resolve(session, actor, step: null);

        var taken = navigation.Resolve(session, actor, Step(3));

        Assert.False(taken);
        Assert.Equal(3, navigation.StuckCount);
        Assert.Equal(0, actor.Movement);
        Assert.Equal(7, actor.Initiative);
        Assert.Null(actor.Target);
        Assert.Empty(finished);
        Assert.Equal(3, navigation.LastMoveDirection);
    }

    private static CombatAiStepResult Step(byte direction) =>
        new(new(5, 5), direction, CanStep: true, LeavesMap: false);

    private static CombatAiNavigation CreateNavigation(
        out List<CombatantState> finished)
    {
        var calls = new List<CombatantState>();
        finished = calls;
        return new(
            new CombatTargetAcquisitionService(new FixedRandom(1)),
            calls.Add);
    }

    private static (
        CombatSession Session,
        CombatantState Actor,
        CombatantState? Enemy) CreateScenario(bool enemyPresent)
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Enemy);
        var enemy = enemyPresent
            ? CreateCombatant(2, new(3, 1), CombatSide.Player)
            : null;
        var ally = CreateCombatant(3, new(1, 3), CombatSide.Enemy);
        var session = new CombatSession(
            enemy is null ? [actor, ally] : [actor, ally, enemy],
            new FixedRandom(1));
        session.Start();
        return (session, actor, enemy);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
