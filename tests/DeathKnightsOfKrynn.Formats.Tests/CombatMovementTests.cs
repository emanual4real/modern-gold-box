using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtmap.pas (DKK) ProbeDirection 495-534 and BuildArenaArrays 269-286, pathing.pas WalkLine 166-200,
// cbtacts.pas CombatMoveCreature 425-472 and GuardersAttack 402-423, and gdconsts.pas:directionX/Y, terrain 1501-1560.
public sealed class CombatMovementTests
{
    private const byte Open = 5;
    private const byte Wall = 1;
    private const byte Rough = 26;
    private const byte Cloudkill = 28;
    private const byte StinkingCloud = 29;

    private static RoundCreature Creature(sbyte side, int x, int y, byte size = 1)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character with
        {
            Enabled = true,
            Combat = character.Combat with { Side = side },
        })
        {
            X = x,
            Y = y,
            IconSize = size,
        };
    }

    private static CombatArena Arena(params (int X, int Y, byte Terrain)[] cells)
    {
        var bytes = Enumerable.Repeat(Open, CombatArena.Width * CombatArena.Height).ToArray();
        foreach (var (x, y, terrain) in cells)
        {
            bytes[y * CombatArena.Width + x] = terrain;
        }

        return new CombatArena(bytes);
    }

    [Theory]
    [InlineData(0, 10, 9)]
    [InlineData(1, 11, 9)]
    [InlineData(2, 11, 10)]
    [InlineData(3, 11, 11)]
    [InlineData(4, 10, 11)]
    [InlineData(5, 9, 11)]
    [InlineData(6, 9, 10)]
    [InlineData(7, 9, 9)]
    public void AProbeLooksOneCellAlongTheDirection(int direction, int x, int y)
    {
        var mover = Creature(1, 10, 10);
        var other = Creature(0, x, y);
        var movement = new CombatMovement(Arena(), [mover, other]);

        // Slots count from 1; the probe reports the other creature's.
        Assert.Equal(2, movement.Probe(mover, direction).CreatureIndex);
        Assert.Equal(0, movement.Probe(mover, (direction + 1) % 8).CreatureIndex);
    }

    [Fact]
    public void AProbeOfTheCenterIgnoresTheCreatureItself()
    {
        var mover = Creature(1, 10, 10);

        Assert.Equal(0, new CombatMovement(Arena(), [mover]).Probe(mover, 8).CreatureIndex);
    }

    [Fact]
    public void AProbeOffTheArenaFindsTerrainZero()
    {
        var mover = Creature(1, 0, 0);

        var probe = new CombatMovement(Arena(), [mover]).Probe(mover, 7);

        Assert.Equal(0, probe.Terrain);
    }

    [Fact]
    public void AProbeReportsTheTerrainOfTheHighestCost()
    {
        var mover = Creature(1, 10, 10);

        // Terrain 26 costs 2 (gdconsts.pas:1501 on); open ground costs 1.
        Assert.Equal(Rough, new CombatMovement(Arena((11, 10, Rough)), [mover]).Probe(mover, 2).Terrain);
        Assert.Equal(Open, new CombatMovement(Arena(), [mover]).Probe(mover, 2).Terrain);
    }

    [Fact]
    public void AProbeFlagsTheCloudsOfBothKinds()
    {
        var mover = Creature(1, 10, 10);
        var movement = new CombatMovement(Arena((11, 10, StinkingCloud), (10, 11, Cloudkill)), [mover]);

        var east = movement.Probe(mover, 2);
        var south = movement.Probe(mover, 4);

        Assert.True(east.StinkingCloud);
        Assert.False(east.Cloudkill);
        Assert.True(south.Cloudkill);
        Assert.False(south.StinkingCloud);
    }

    [Fact]
    public void ALargeIconProbesEachOfItsCells()
    {
        // A size 4 icon covers (10,10) to (11,11); a step east reaches column 12 and a creature in its second row.
        var mover = Creature(1, 10, 10, 4);
        var other = Creature(0, 12, 11);

        Assert.Equal(2, new CombatMovement(Arena(), [mover, other]).Probe(mover, 2).CreatureIndex);
    }

    [Fact]
    public void ALaterSlotWinsACellTwoIconsShare()
    {
        var mover = Creature(1, 10, 10);
        var first = Creature(0, 11, 10);
        var second = Creature(0, 11, 10);

        Assert.Equal(3, new CombatMovement(Arena(), [mover, first, second]).Probe(mover, 2).CreatureIndex);
    }

    [Fact]
    public void ACreatureOutOfTheArenaIsNotFound()
    {
        var mover = Creature(1, 10, 10);
        var gone = Creature(0, 11, 10, 0);

        Assert.Equal(0, new CombatMovement(Arena(), [mover, gone]).Probe(mover, 2).CreatureIndex);
    }

    [Fact]
    public void ALineIsClearAcrossOpenGroundAndLeavesTheDoubledDistance()
    {
        var mover = Creature(1, 10, 10);
        var target = Creature(0, 13, 10);
        ushort distance = 5;

        Assert.True(new CombatMovement(Arena(), [mover, target]).WalkLine(mover, target, ref distance));
        Assert.Equal(6, distance);
    }

    [Fact]
    public void AWallStopsALine()
    {
        var mover = Creature(1, 10, 10);
        var target = Creature(0, 13, 10);
        ushort distance = 5;

        Assert.False(new CombatMovement(Arena((12, 10, Wall)), [mover, target]).WalkLine(mover, target, ref distance));
    }

    [Fact]
    public void ALineBeyondTheRangeIsNotClear()
    {
        var mover = Creature(1, 10, 10);
        var target = Creature(0, 20, 10);
        ushort distance = 2;

        Assert.False(new CombatMovement(Arena(), [mover, target]).WalkLine(mover, target, ref distance));
    }

    [Theory]
    [InlineData(2, 10, 8)]
    [InlineData(3, 10, 7)]
    public void AStepCostsTwoStraightAndThreeDiagonally(int direction, byte start, int left)
    {
        var mover = Creature(1, 10, 10);
        mover.Movement = start;
        mover.AttacksTaken = 3;
        mover.AttackAngles = 5;

        new CombatMovement(Arena(), [mover]).Step(mover, direction);

        Assert.Equal(left, mover.Movement);
        Assert.Equal((10 + (direction == 2 ? 1 : 1), 10 + (direction == 2 ? 0 : 1)), (mover.X, mover.Y));
        Assert.Equal(0, mover.AttacksTaken);
        Assert.Equal(0, mover.AttackAngles);
    }

    [Fact]
    public void AStepThatCostsMoreThanIsLeftTakesAllOfIt()
    {
        var mover = Creature(1, 10, 10);
        mover.Movement = 1;

        new CombatMovement(Arena(), [mover]).Step(mover, 2);

        Assert.Equal(0, mover.Movement);
    }

    [Fact]
    public void ARoughCellDoublesTheCostOfTheStep()
    {
        var mover = Creature(1, 10, 10);
        mover.Movement = 10;

        new CombatMovement(Arena((11, 10, Rough)), [mover]).Step(mover, 2);

        Assert.Equal(6, mover.Movement);
    }

    [Fact]
    public void AMonsterFacesAndStepsThroughTheServices()
    {
        var monster = Creature(1, 10, 10);
        monster.Movement = 6;
        var party = Creature(0, 20, 10);
        var services = new FightAiServices([monster, party], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));

        services.BeginStep(monster, 2, true);
        services.MoveCreature(monster);

        Assert.Equal(ModernGoldBox.Engine.GridDirection.East, monster.Facing);
        Assert.Equal(11, monster.X);
        Assert.Equal(4, monster.Movement);
    }

    [Fact]
    public void ADirectionTowardAMissingTargetLooksToTheOrigin()
    {
        var monster = Creature(1, 10, 10);
        var services = new FightAiServices([monster], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));

        Assert.Equal(7, services.DirectionToward(monster, null));
        Assert.Equal(2, services.DirectionToward(monster, Creature(0, 20, 10)));
    }

    [Fact]
    public void TheMapFacingIsWhatTheMachineGave()
    {
        var services = new FightAiServices([], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]), mapFacing: 4);

        Assert.Equal(4, services.MapFacing);
    }

    [Fact]
    public void AiMoveAttackRunsOnTheAiItIsGiven()
    {
        // Out of initiative, the turn is over without moving.
        var monster = Creature(1, 10, 10);
        monster.Initiative = 0;
        var party = Creature(0, 20, 10);
        var services = new FightAiServices([monster, party], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));
        services.Ai = new CombatAi(services, new CombatRollsTests.Scripted([1]));

        Assert.True(services.AiMoveAttack(monster));
        Assert.Equal(10, monster.X);
    }

    [Fact]
    public void AMonsterWalksUpToThePartyAndItsTurnEnds()
    {
        var monster = Creature(1, 10, 10);
        monster.Movement = 12;
        monster.Initiative = 5;
        var party = Creature(0, 14, 10);
        var services = new FightAiServices([monster, party], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));
        var ai = new CombatAi(services, new CombatRollsTests.Scripted([1]));
        services.Ai = ai;

        ai.Control(monster);

        // Without the ITEMS table nothing can be struck, so it ends beside the target.
        Assert.Equal(13, monster.X);
        Assert.Equal(0, monster.Initiative);
    }
}
