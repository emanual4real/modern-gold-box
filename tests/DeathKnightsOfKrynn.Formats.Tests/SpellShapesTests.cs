using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): ClampCell 1128, SetLine 1118, CollectAlong 1137, CollectConeTargets 1085-1230,
// LightningAttackAt 1932-, LightningPath 1954-; pathing.pas NextPathStep 113-.
public sealed class SpellShapesTests
{
    private const byte Floor = 5;
    private const byte Wall = 1;

    private static (SpellShapes Shapes, byte[] Cells) Shapes(
        Dictionary<(int, int), byte> creatures, Func<int, int, int, IReadOnlyList<byte>>? near = null)
    {
        var cells = Enumerable.Repeat(Floor, CombatArena.Width * CombatArena.Height).ToArray();
        var arena = new CombatArena(cells);
        return (new SpellShapes(arena, (x, y) => creatures.GetValueOrDefault((x, y)), near ?? ((_, _, _) => [])), cells);
    }

    private static (SpellShapes Shapes, CombatArena Arena) WithWalls(Dictionary<(int, int), byte> creatures, params (int X, int Y)[] walls)
    {
        var cells = Enumerable.Repeat(Floor, CombatArena.Width * CombatArena.Height).ToArray();
        var arena = new CombatArena(cells);
        foreach (var (x, y) in walls)
        {
            arena.SetTerrain(x, y, Wall);
        }

        return (new SpellShapes(arena, (x, y) => creatures.GetValueOrDefault((x, y)), (_, _, _) => []), arena);
    }

    [Theory]
    [InlineData(-3, -2, 0, 0)]
    [InlineData(60, 30, 49, 24)]
    [InlineData(10, 5, 10, 5)]
    public void ClampCellKeepsTheCellOnTheArena(int x, int y, int cx, int cy) =>
        Assert.Equal((cx, cy), SpellShapes.ClampCell(x, y));

    [Fact]
    public void SetLineReadsBytesAsShortInts()
    {
        var line = SpellShapes.SetLine(255, 3, 5, 3);
        Assert.Equal(-1, line.Start.X);
        Assert.Equal(3, line.Start.Y);
    }

    [Fact]
    public void ContentsOffTheArenaIsEmpty()
    {
        var (shapes, _) = Shapes(new() { [(2, 2)] = 7 });
        Assert.Equal(((byte)7, Floor), shapes.Contents(2, 2));
        Assert.Equal(((byte)0, (byte)0), shapes.Contents(-1, 2));
        Assert.Equal(((byte)0, (byte)0), shapes.Contents(50, 2));
    }

    [Fact]
    public void ALineConeTakesTheCreaturesOnItInOrderAndNotTheCaster()
    {
        // Caster (slot 1) at 5,10 aims east at 8,10 with reach 6: the line runs on to column 11 (6 cells from the caster).
        var (shapes, _) = Shapes(new() { [(5, 10)] = 1, [(7, 10)] = 2, [(11, 10)] = 3, [(9, 12)] = 4, [(12, 10)] = 8 });

        var targets = shapes.CollectConeTargets(1, 5, 10, 8, 10, 1, 6);

        Assert.Equal([(byte)2, (byte)3], targets);
    }

    [Fact]
    public void TheConeIsCutShortByAWall()
    {
        var (shapes, _) = WithWalls(new() { [(7, 10)] = 2, [(11, 10)] = 3 }, (10, 10));

        Assert.Equal([(byte)2], shapes.CollectConeTargets(1, 5, 10, 8, 10, 1, 6));
    }

    [Fact]
    public void ThreeRaysAlsoTakeCreaturesBesideTheEnd()
    {
        // The east line ends at 11,10, so the final direction is east (2): directionNear[2] = (0,-1) and directionFar[2] = (0,1), so lines run to 11,9 and 11,11.
        var (shapes, _) = Shapes(new() { [(11, 9)] = 5, [(11, 11)] = 6, [(7, 10)] = 2 });

        var single = shapes.CollectConeTargets(1, 5, 10, 8, 10, 1, 6);
        var triple = shapes.CollectConeTargets(1, 5, 10, 8, 10, 3, 6);
        var pair = shapes.CollectConeTargets(1, 5, 10, 8, 10, 2, 6);

        Assert.Equal([(byte)2], single);
        Assert.Contains((byte)6, triple);
        Assert.Contains((byte)5, triple);
        Assert.Contains((byte)6, pair);
        Assert.DoesNotContain((byte)5, pair);
    }

    [Fact]
    public void AnAreaTakesTheCreaturesNearTheEndWithoutTheCasterAndKeepsTheLinesTail()
    {
        var asked = new List<(int, int, int)>();
        var (shapes, _) = Shapes(new() { [(7, 10)] = 2, [(9, 10)] = 3 }, (x, y, range) =>
        {
            asked.Add((x, y, range));
            return [(byte)9, (byte)1];
        });

        var targets = shapes.CollectConeTargets(1, 5, 10, 8, 10, 255, 6);

        Assert.Equal((11, 10, 3), Assert.Single(asked));
        // The area overwrites candidates 1 and 2; the line's third creature does not exist, so the list is 9 then the caster (dropped).
        Assert.Equal([(byte)9], targets);
    }

    [Fact]
    public void AnAreaOverLongerLineKeepsTheLinesLaterCreatures()
    {
        var (shapes, _) = Shapes(new() { [(7, 10)] = 2, [(9, 10)] = 3, [(11, 10)] = 4 }, (_, _, _) => [(byte)9]);

        Assert.Equal([(byte)9, (byte)3, (byte)4], shapes.CollectConeTargets(1, 5, 10, 8, 10, 255, 6));
    }

    [Fact]
    public void ACreatureMetTwiceStopsLaterOnesBeingAdded()
    {
        // A creature 4 slots wide stands on two cells of the line; the source never clears `found`, so slot 3 after it is lost.
        var (shapes, _) = Shapes(new() { [(7, 10)] = 2, [(8, 10)] = 2, [(10, 10)] = 3 });

        Assert.Equal([(byte)2], shapes.CollectConeTargets(1, 5, 10, 8, 10, 1, 6));
    }

    [Fact]
    public void ABoltStrikesEachCreatureAlongItsPath()
    {
        var (shapes, _) = Shapes(new() { [(10, 10)] = 2, [(14, 10)] = 3, [(5, 10)] = 1 });
        var hit = new List<byte>();
        byte targetX = 10, targetY = 10, bounced = 0;

        shapes.LightningAttackAt(10, 10, 0, false, ref bounced, hit.Add);
        shapes.LightningPath(ref targetX, ref targetY, 5, 10, 7, 1, false, hit.Add);

        // The first call strikes the target at once (slot 2); the path starts at the same creature (prior) and strikes 3 only.
        Assert.Equal([(byte)2, (byte)3], hit);
    }

    [Fact]
    public void ABoltDoesNothingWhenAimedAtTheCaster()
    {
        var (shapes, _) = Shapes(new() { [(5, 10)] = 1, [(6, 10)] = 2 });
        var hit = new List<byte>();
        byte x = 5, y = 10;

        shapes.LightningPath(ref x, ref y, 5, 10, 7, 1, false, hit.Add);

        Assert.Empty(hit);
    }

    [Fact]
    public void ABoltStopsAtAWallOutsideADungeon()
    {
        var (shapes, _) = WithWalls(new() { [(7, 10)] = 2, [(14, 10)] = 3 }, (11, 10));
        var hit = new List<byte>();
        byte x = 6, y = 10;

        shapes.LightningPath(ref x, ref y, 5, 10, 7, 0, false, hit.Add);

        Assert.Equal([(byte)2], hit);
        Assert.Equal((6, 10), ((int)x, (int)y));
    }

    [Fact]
    public void ABoltReboundsOffADungeonWallAndStrikesTheWayBack()
    {
        var (shapes, _) = WithWalls(new() { [(8, 10)] = 2, [(5, 10)] = 1 }, (11, 10));
        var hit = new List<byte>();
        byte x = 7, y = 10;

        shapes.LightningPath(ref x, ref y, 5, 10, 7, 0, true, hit.Add);

        // Out to the wall at 11, then back through the creature at 8 (after the wall rebound the bolt's prior creature is cleared).
        Assert.Equal((11, 10), ((int)x, (int)y));
        Assert.Contains((byte)2, hit);
    }

    [Fact]
    public void LightningAttackAtRebountsOnlyOnceFromImpassableDungeonTerrain()
    {
        var (shapes, _) = WithWalls([], (11, 10));
        byte bounced = 0;
        shapes.LightningAttackAt(11, 10, 0, true, ref bounced, _ => { });
        Assert.Equal(1, bounced);
        shapes.LightningAttackAt(11, 10, 0, true, ref bounced, _ => { });
        Assert.Equal(0, bounced);
        bounced = 0;
        shapes.LightningAttackAt(11, 10, 0, false, ref bounced, _ => { });
        Assert.Equal(0, bounced);
        shapes.LightningAttackAt(3, 3, 0, true, ref bounced, _ => { });
        Assert.Equal(0, bounced);
    }

    [Fact]
    public void LightningAttackAtSkipsTheCreatureJustStruck()
    {
        var (shapes, _) = Shapes(new() { [(4, 4)] = 6 });
        var hit = new List<byte>();
        byte bounced = 0;

        shapes.LightningAttackAt(4, 4, 6, false, ref bounced, hit.Add);
        Assert.Empty(hit);
        shapes.LightningAttackAt(4, 4, 5, false, ref bounced, hit.Add);
        Assert.Equal([(byte)6], hit);
    }
}
