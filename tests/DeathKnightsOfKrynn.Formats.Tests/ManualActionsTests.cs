using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// combat.pas:MoveMenu (450-540), CombatMenu (330-372) and the commands of ManualControl (285-415).
public sealed class ManualActionsTests
{
    private static RoundCreature Creature(sbyte side, int x, int y = 5, byte movement = 12)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character with
        {
            Enabled = true,
            Identity = character.Identity with { Race = DeathKnightsOfKrynn.Core.Characters.Race.Human },
            Combat = character.Combat with { Side = side },
        })
        {
            X = x,
            Y = y,
            IconSize = 1,
            Movement = movement,
            Initiative = 5,
        };
    }

    private static ManualActions Actions(params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var state = new CombatState(arena, [], [], [], []) { InCombat = true };
        var fight = new FightAiServices(creatures, state, null, 0, 0, 0, new CombatRollsTests.Scripted([1]));
        var loop = new CombatLoop(creatures, state, new FightServices(creatures, fight, state, new CombatAi(fight, new CombatRollsTests.Scripted([1])),
            new ZoneClock(new ScriptMemory()), new ManualHook()), new CombatRollsTests.Scripted([1]));
        return new ManualActions(fight, loop, creatures);
    }

    // combat.pas:333-334: Move is offered only while the creature has movement left.
    [Fact]
    public void MoveIsOfferedOnlyWithMovementLeft()
    {
        var mover = Creature(0, 5);
        var still = Creature(0, 8, movement: 0);
        var actions = Actions(mover, still);

        Assert.Contains(0, actions.CommandChoices(mover));
        Assert.DoesNotContain(0, actions.CommandChoices(still));
        Assert.Equal([1, 5, 6, 7, 10, 11, 12], actions.CommandChoices(still));
    }

    // combat.pas:507-514: a free cell is stepped onto, and the move costs it from the movement (cost 1 x 2 orthogonally).
    [Fact]
    public void AnArrowStepsOntoAFreeCell()
    {
        var mover = Creature(0, 5);
        var actions = Actions(mover, Creature(1, 20));

        var outcome = actions.Move(mover, 2);

        Assert.Equal(MoveOutcome.Stepped, outcome);
        Assert.Equal(6, mover.X);
        Assert.False(actions.TurnOver);
    }

    // combat.pas:507-508: a step that costs more than the movement left is refused.
    [Fact]
    public void AStepThatCostsMoreThanTheMovementIsRefused()
    {
        var mover = Creature(0, 5, movement: 1);
        var actions = Actions(mover, Creature(1, 20));

        Assert.Equal(MoveOutcome.CantGoThere, actions.Move(mover, 2));
        Assert.Equal(5, mover.X);
    }

    // combat.pas:496: a creature in the way is attacked.
    [Fact]
    public void AnArrowAtACreatureBumpsIt()
    {
        var mover = Creature(0, 5);
        var foe = Creature(1, 6);
        var actions = Actions(mover, foe);

        Assert.Equal(MoveOutcome.Foe, actions.Move(mover, 2));
        Assert.Same(foe, actions.Foe);
    }

    // combat.pas:497-502: off the arena (terrain 0) the question is whether to flee.
    [Fact]
    public void AnArrowOffTheArenaAsksToFlee()
    {
        var mover = Creature(0, 0);
        var actions = Actions(mover, Creature(1, 20));

        Assert.Equal(MoveOutcome.AskFlee, actions.Move(mover, 6));
    }

    // combat.pas:469-477: Escape puts the creature back where the menu opened, with its movement and facing.
    [Fact]
    public void EscapeUndoesTheSteps()
    {
        var mover = Creature(0, 5);
        var actions = Actions(mover, Creature(1, 20));
        var start = actions.BeginMove(mover);
        actions.Move(mover, 2);
        actions.Move(mover, 2);

        actions.Undo(mover, start);

        Assert.Equal(5, mover.X);
        Assert.Equal(12, mover.Movement);
        Assert.Equal(start.Facing, mover.Facing);
    }

    // combat.pas:536: under 2 movement left counts as none.
    [Fact]
    public void UnderTwoMovementCountsAsNone()
    {
        var mover = Creature(0, 5, movement: 1);

        ManualActions.EndMove(mover);

        Assert.Equal(0, mover.Movement);
    }

    // charhlp.pas:1455-1462 and 1446-1453: Guard ends the creature's actions and it stands guard.
    [Fact]
    public void GuardEndsTheTurnAndGuards()
    {
        var guard = Creature(0, 5);
        var actions = Actions(guard, Creature(1, 20));

        Assert.True(actions.Guard(guard));

        Assert.True(guard.Guarding);
        Assert.Equal(0, guard.Initiative);
        Assert.True(actions.TurnOver);
    }

    // combat.pas:437-446: Quick puts the creature on quick-fight.
    [Fact]
    public void QuickSetsQuickFight()
    {
        var player = Creature(0, 5);

        ManualActions.SetQuickFight(player);

        Assert.Equal(1, player.Character.Combat.QuickFight);
    }

    // cbtacts.pas:1721-1745: the aim list is nearest first, and the creature itself heads it at distance 0.
    [Fact]
    public void TheAimListIsNearestFirst()
    {
        var archer = Creature(0, 5);
        var near = Creature(1, 7);
        var far = Creature(1, 15);
        var actions = Actions(archer, far, near);

        var (targets, _) = actions.AimTargets(archer);

        Assert.Same(near, targets[1]);
        Assert.Same(archer, targets[0]);
    }
}
