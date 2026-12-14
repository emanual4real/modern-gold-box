using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// combatai.pas:67-113 CombatAiControl run one pass at a time: the
/// CheckKeystroke calls (lines 72, 105, 384), the opening's morale
/// messages and surrender.
/// </summary>
public sealed class CombatAiTurnTests
{
    // Lines 72 and 91-92: Space before anything else hands a quick-fight
    // party member back and its turn ends with no action (initiative 20,
    // lines 635-638).
    [Fact]
    public void SpaceAtTheOpeningEndsAQuickFightTurnWithoutActing()
    {
        var (session, player, _) = Create(enemyX: 10);
        var reads = 0;
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(
                session,
                new(ReadKey: () =>
                    ++reads == 1
                        ? CombatAiKey.ReturnToManual
                        : CombatAiKey.None));

        var actions = Drain(turn);

        Assert.Empty(actions);
        Assert.True(turn.TookControl);
        Assert.Equal(1, reads);
        Assert.Equal(CombatSession.TurnFinishedInitiative, player.Initiative);
        Assert.Equal(0, player.Character.Runtime.QuickFight);
        Assert.Equal(new CombatPosition(1, 1), player.Position);
        Assert.False(player.Guarding);
    }

    // Reads: the opening (line 72), before the move/attack loop (105) and
    // AiMoveStep (384) precede the first step; the second step's AiMoveStep
    // check reads Space and returns without moving, and the loop stops at
    // initiative 20 (lines 505-506) without FinishRound.
    [Fact]
    public void SpaceDuringTheMovesStopsBeforeTheNextStep()
    {
        var (session, player, _) = Create(enemyX: 10);
        var reads = 0;
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(
                session,
                new(ReadKey: () =>
                    ++reads == 4
                        ? CombatAiKey.ReturnToManual
                        : CombatAiKey.None));

        var actions = Drain(turn);

        Assert.Equal(2, actions.Count);
        Assert.Equal(CombatAiIntent.Move, actions[0].Decision.Intent);
        var step = Assert.IsType<CombatMoveResult>(actions[0].Movement);
        Assert.True(step.Moved);
        Assert.Equal(new CombatPosition(1, 1), step.From);
        Assert.Equal(new CombatPosition(2, 1), step.To);
        Assert.Equal(CombatAiIntent.Done, actions[1].Decision.Intent);
        Assert.Null(actions[1].Movement);
        Assert.All(actions, action => Assert.True(action.ComputerControlled));
        Assert.Equal(4, reads);
        Assert.True(turn.TookControl);
        Assert.Equal(new CombatPosition(2, 1), player.Position);
        Assert.Equal(CombatSession.TurnFinishedInitiative, player.Initiative);
        Assert.False(player.Guarding);
    }

    // Lines 628-638: during a computer creature's turn Space releases the
    // party, but the creature's own quick fight byte is untouched, so it
    // keeps acting.
    [Fact]
    public void SpaceDuringAnEnemyTurnReleasesThePartyAndTheEnemyActs()
    {
        var (session, player, enemy) = Create(enemyX: 10, enemyFirst: true);
        var reads = 0;
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(
                session,
                new(ReadKey: () =>
                    ++reads == 1
                        ? CombatAiKey.ReturnToManual
                        : CombatAiKey.None));

        var actions = Drain(turn);

        Assert.Same(enemy, turn.Creature);
        Assert.False(turn.TookControl);
        Assert.Equal(0, player.Character.Runtime.QuickFight);
        Assert.Contains(
            actions,
            action => action.Movement is { Moved: true });
    }

    // Lines 619-626: Alt-M toggles quick magic and prints its state on the
    // bottom line, before the turn's first action.
    [Fact]
    public void AltMTogglesMagicAndPrintsTheBottomLine()
    {
        var (session, _, _) = Create(enemyX: 10);
        var reads = 0;
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(
                session,
                new(
                    MagicEnabled: false,
                    ReadKey: () =>
                        ++reads == 1
                            ? CombatAiKey.ToggleMagic
                            : CombatAiKey.None));

        var first = turn.Next()!;

        Assert.True(turn.MagicEnabled);
        Assert.False(turn.TookControl);
        Assert.IsType<CombatCreatureInfoEvent>(first.LeadingEvents[0]);
        Assert.Equal(
            new CombatBottomLineEvent("Magic On"),
            first.LeadingEvents[1]);
    }

    // Lines 668-671 and 89: a turned creature is forced to flee; "flees in
    // panic" is not printed for it.
    [Fact]
    public void TurnedCreatureIsForcedToFlee()
    {
        var (session, _, enemy) = Create(enemyX: 10, enemyFirst: true);
        enemy.Turned = true;

        var first = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(session)
            .Next()!;

        Assert.True(enemy.Fleeing);
        var messages = first.LeadingEvents
            .OfType<CombatCreatureMessageEvent>()
            .ToArray();
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    enemy.Character.Identity.Id,
                    "is forced to flee",
                    Pause: true),
            ],
            messages);
    }

    // Lines 694-698 and 89-90: a failed check by a creature twice as fast
    // as the fastest enemy flees, and "flees in panic" is printed.
    [Fact]
    public void FailedMoraleFleesInPanic()
    {
        var (session, _, enemy) = Create(enemyX: 10, enemyFirst: true);
        enemy.Character.Identity.SetNpc(0x80);
        enemy.Character.CurrentHitPoints = 5;
        enemy.Character.Progression.MovementBase = 24;

        var first = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(session)
            .Next()!;

        Assert.True(enemy.Fleeing);
        Assert.Contains(
            new CombatCreatureMessageEvent(
                enemy.Character.Identity.Id,
                "flees in panic",
                Pause: true),
            first.LeadingEvents);
    }

    // Lines 699-701 and 91-92: an intelligent creature too slow to flee
    // surrenders through PutOutOfPlayWithStatus and its turn ends.
    [Fact]
    public void SlowIntelligentCreatureSurrenders()
    {
        var (session, _, enemy) = Create(enemyX: 10, enemyFirst: true);
        enemy.Character.Identity.SetNpc(0x80);
        enemy.Character.CurrentHitPoints = 5;
        enemy.Character.Abilities[Ability.Intelligence] = new(10, 10);
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(session);

        var actions = Drain(turn);

        var action = Assert.Single(actions);
        Assert.Equal(CombatAiIntent.Done, action.Decision.Intent);
        Assert.Equal(
            [
                new CombatCreatureRemovedEvent(
                    enemy.Character.Identity.Id,
                    "Surrenders"),
            ],
            action.LeadingEvents.Skip(1));
        Assert.False(enemy.IsInPlay);
        Assert.Equal(CreatureStatus.Unconscious, enemy.Character.Status);
        Assert.Equal(0, enemy.Character.CurrentHitPoints);
        Assert.False(enemy.Fleeing);
    }

    private static List<CombatEncounterAction> Drain(CombatAiTurn turn)
    {
        var actions = new List<CombatEncounterAction>();
        while (turn.Next() is { } action)
        {
            actions.Add(action);
        }
        Assert.True(turn.Completed);
        return actions;
    }

    private static (CombatSession Session, CombatantState Player, CombatantState Enemy)
        Create(int enemyX, bool enemyFirst = false)
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player);
        player.Character.Runtime.QuickFight = 1;
        var enemy = CreateCombatant(2, new(enemyX, 1), CombatSide.Enemy);
        enemy.Character.Identity.SetNpc(0xB2);
        enemy.Character.Runtime.QuickFight = 1;
        (enemyFirst ? enemy : player).InitiativeModifier = 10;
        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound(0);
        Assert.Same(enemyFirst ? enemy : player, session.Current);
        return (session, player, enemy);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side)
    {
        var combatant = new CombatantState(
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
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);
        combatant.SetPrimaryWeapon(new(2, 1, 4));
        return combatant;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;

        public int GetBlockingLevel(CombatPosition position) => 0;

        public int GetClearance(CombatPosition position) => 1;

        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
