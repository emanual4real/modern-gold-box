using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtmap.pas (DKK) GetArenaContents 288, BuildArenaArrays 269, CombatIconVisible 336 and BuildViewBuffer 368.
public sealed class CombatViewTests
{
    private static (CombatMap Map, RoundCreature[] Creatures) Fight(params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)22, CombatArena.Width * CombatArena.Height).ToArray());
        var state = new CombatState(arena, [], [], [], []) { InCombat = true };
        var services = new FightAiServices(creatures, state, ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));
        return (services.Map, creatures);
    }

    private static RoundCreature At(int x, int y, byte size)
    {
        var c = ResistanceEffectTests.Creature(0, x);
        c.X = x;
        c.Y = y;
        c.IconSize = size;
        return c;
    }

    [Fact]
    public void ArenaContentsGiveTheCreatureAndTheTerrain()
    {
        var big = At(10, 10, 4); // 2x2 footprint
        var (map, _) = Fight(big);
        Assert.Equal((1, 22), (map.GetArenaContents(11, 11).CreatureSlot, map.GetArenaContents(11, 11).Terrain));
        Assert.Equal(0, map.GetArenaContents(12, 10).CreatureSlot);
    }

    [Fact]
    public void ArenaContentsAreZeroOffTheArena()
    {
        var (map, _) = Fight(At(1, 1, 1));
        Assert.Equal((0, 0), map.GetArenaContents(-1, 0));
        Assert.Equal((0, 0), map.GetArenaContents(50, 0));
        Assert.Equal((0, 0), map.GetArenaContents(0, 25));
    }

    [Fact]
    public void ALaterCreatureWinsAnOverlappedCell()
    {
        var (map, _) = Fight(At(5, 5, 1), At(5, 5, 1));
        Assert.Equal(2, map.GetArenaContents(5, 5).CreatureSlot);
    }

    [Fact]
    public void IconVisibleNeedsOneOrAllTilesInTheView()
    {
        var edge = At(6, 6, 4); // tiles at view (6,6) (7,6) (6,7) (7,7)
        var (map, _) = Fight(edge);
        map.CalcGridDeltas();
        Assert.True(map.CombatIconVisible(edge, false));
        Assert.False(map.CombatIconVisible(edge, true));
        edge.X = 20;
        map.CalcGridDeltas();
        Assert.False(map.CombatIconVisible(edge, false));
    }

    [Fact]
    public void ACreatureWithoutAnIconIsNotVisible()
    {
        var c = At(2, 2, 0);
        var (map, _) = Fight(c);
        map.CalcGridDeltas();
        Assert.False(map.CombatIconVisible(c, false));
    }

    [Fact]
    public void ViewStaysWhenTheTargetIsWithinDelta()
    {
        var (map, _) = Fight(At(3, 3, 1));
        Assert.False(map.ScrollViewTo(5, 5, 3));
        Assert.Equal((0, 0), (map.ViewOriginX, map.ViewOriginY));
    }

    [Fact]
    public void ViewMovesToCentreOnAFarTarget()
    {
        var (map, _) = Fight(At(3, 3, 1));
        Assert.True(map.ScrollViewTo(20, 15, 2));
        Assert.Equal((17, 12), (map.ViewOriginX, map.ViewOriginY));
    }

    [Fact]
    public void ViewStaysInsideTheArena()
    {
        var (map, _) = Fight(At(3, 3, 1));
        Assert.True(map.ScrollViewTo(49, 24, 255));
        Assert.Equal((43, 18), (map.ViewOriginX, map.ViewOriginY));
        Assert.True(map.ScrollViewTo(0, 0, 255));
        Assert.Equal((0, 0), (map.ViewOriginX, map.ViewOriginY));
    }
}
