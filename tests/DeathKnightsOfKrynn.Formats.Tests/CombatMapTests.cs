using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtmap.pas (DKK): CombatSlot, CombatCellX/Y, GetIconSize, ViewCoordsValid, GetIconTileDelta 146-154,
// CalcGridDeltas 157-165, ResolveTerrain, IsValidCreatureLoc and CreatureDowned; charhlp.pas ClampIconPosition 1111; gdconsts.pas iconDelta.
public sealed class CombatMapTests
{
    private static (FightAiServices Services, CombatMap Map, CombatState State, RoundCreature[] Creatures) Fight(params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)22, CombatArena.Width * CombatArena.Height).ToArray());
        var state = new CombatState(arena, [], [], [], []) { InCombat = true };
        var services = new FightAiServices(creatures, state, ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));
        return (services, services.Map, state, creatures);
    }

    [Fact]
    public void ACreatureHasASlotFromOneAndItsCell()
    {
        var a = ResistanceEffectTests.Creature(0, 5);
        var b = ResistanceEffectTests.Creature(1, 9);
        var (_, map, _, _) = Fight(a, b);

        Assert.Equal(1, map.CombatSlot(a));
        Assert.Equal(2, map.CombatSlot(b));
        Assert.Equal(0, map.CombatSlot(ResistanceEffectTests.Creature(1, 3)));
        Assert.Equal((9, 5, 1), (CombatMap.CombatCellX(b), CombatMap.CombatCellY(b), (int)CombatMap.GetIconSize(b)));
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(6, 6, true)]
    [InlineData(7, 0, false)]
    [InlineData(0, -1, false)]
    public void TheViewIsSevenBySeven(int x, int y, bool valid) => Assert.Equal(valid, CombatMap.ViewCoordsValid(x, y));

    [Theory]
    [InlineData(1, 0, true, 0, 0)]
    [InlineData(1, 1, false, -1, -1)]
    [InlineData(2, 1, true, 0, 1)]
    [InlineData(3, 1, true, 1, 0)]
    [InlineData(4, 3, true, 1, 1)]
    [InlineData(4, 2, true, 0, 1)]
    [InlineData(0, 0, false, 0, 0)]
    [InlineData(5, 0, false, 0, 0)]
    public void AnIconTileHasAnOffsetWhenItsSizeHasThatTile(int size, int index, bool has, int dx, int dy)
    {
        Assert.Equal((has, dx, dy), CombatMap.GetIconTileDelta((byte)size, index));
    }

    [Fact]
    public void GridDeltasAreRelativeToTheViewOrigin()
    {
        var a = ResistanceEffectTests.Creature(0, 12);
        var b = ResistanceEffectTests.Creature(1, 9);
        var (_, map, _, _) = Fight(a, b);
        map.ViewOriginX = 8;
        map.ViewOriginY = 3;

        map.CalcGridDeltas();

        Assert.Equal([4, 1], map.GridX);
        Assert.Equal([2, 2], map.GridY);
    }

    [Theory]
    [InlineData(-3, -1, 0, 0)]
    [InlineData(60, 40, 49, 24)]
    [InlineData(10, 10, 10, 10)]
    public void AnIconPositionIsClampedToTheArena(int x, int y, int ex, int ey) =>
        Assert.Equal((ex, ey), CombatMap.ClampIconPosition(x, y));

    [Fact]
    public void ACloudCellShowsTheTerrainUnderIt()
    {
        var (_, map, state, _) = Fight(ResistanceEffectTests.Creature(0, 5));
        var cloud = new SpellCloud(10, 10, 9, 3) { Terrain = 29 };
        (cloud.Covered[0], cloud.Covered[1]) = (true, true);
        (cloud.Under[0], cloud.Under[1]) = (7, 8);
        state.Clouds.Add(cloud);
        AreaEffects.RefreshExplosionMap(state);

        Assert.Equal(7, map.ResolveTerrain(10, 10));
        Assert.Equal(8, map.ResolveTerrain(11, 10)); // patchDir 2 is east
        Assert.Equal(22, map.ResolveTerrain(20, 20));
    }

    [Fact]
    public void ACorpseCellShowsTheTerrainUnderTheBody()
    {
        var (_, map, state, _) = Fight(ResistanceEffectTests.Creature(0, 5));
        state.Arena.SetTerrain(3, 3, 31);
        state.Downed.Add(new DownedBody(ResistanceEffectTests.Creature(0, 3), 3, 3, 9));

        Assert.Equal(9, map.ResolveTerrain(3, 3));
    }

    [Fact]
    public void APartyCreatureThatGoesDownLeavesACorpseAndLeavesTheArena()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        creature.Initiative = 4;
        creature.Movement = 3;
        creature.Guarding = true;
        var (services, map, state, _) = Fight(creature);

        ((IAttackServices)services).CreatureDowned(creature);

        var body = Assert.Single(state.Downed);
        Assert.Equal((5, 5, 22), (body.X, body.Y, (int)body.Terrain));
        Assert.Equal(31, state.Arena.TerrainId(5, 5));
        Assert.Equal((0, 0, 0, false), ((int)creature.IconSize, (int)creature.Initiative, (int)creature.Movement, creature.Guarding));
        Assert.Equal(22, map.ResolveTerrain(5, 5));

        ((IAttackServices)services).CreatureDowned(creature); // already down
        Assert.Single(state.Downed);
    }

    [Fact]
    public void AMonsterThatGoesDownLeavesNoCorpse()
    {
        var party = ResistanceEffectTests.Creature(0, 5);
        var monster = ResistanceEffectTests.Creature(1, 9);
        var (services, _, state, _) = Fight(party, monster);

        ((IAttackServices)services).CreatureDowned(monster);

        Assert.Empty(state.Downed);
        Assert.Equal(22, state.Arena.TerrainId(9, 5));
        Assert.Equal(0, monster.IconSize);
    }

    [Fact]
    public void ADownedCreatureInACloudLeavesTheCloudInPlace()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        var (services, _, state, _) = Fight(creature);
        state.Arena.SetTerrain(5, 5, 29);

        ((IAttackServices)services).CreatureDowned(creature);

        Assert.Equal(29, state.Arena.TerrainId(5, 5));
        Assert.Single(state.Downed);
    }

    [Fact]
    public void OutsideAFightAnyCellIsValid()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        var (_, map, state, _) = Fight(creature);
        state.InCombat = false;

        Assert.True(map.IsValidCreatureLoc(creature, 40, 20, false));
        Assert.Equal(5, creature.X);
    }

    [Fact]
    public void ACellIsValidWhenFreeAndEnterable()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        creature.IconSize = 0;
        var other = ResistanceEffectTests.Creature(1, 12);
        var (_, map, state, _) = Fight(creature, other);
        state.Arena.SetTerrain(8, 8, 5);

        Assert.True(map.IsValidCreatureLoc(creature, 8, 8, false));
        Assert.Equal((8, 8), (creature.X, creature.Y));
        Assert.Equal(1, creature.IconSize);

        Assert.False(map.IsValidCreatureLoc(creature, 12, 5, false)); // the other creature stands there
        Assert.Equal(0, creature.IconSize);
    }

    [Fact]
    public void AMovingPartyCreatureTakesItsBodyOffTheDownedAndWritesTheTerrainItCovered()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        var (_, map, state, _) = Fight(creature);
        state.Arena.SetTerrain(8, 8, 5);
        state.Downed.Add(new DownedBody(creature, 5, 5, 9));

        Assert.True(map.IsValidCreatureLoc(creature, 8, 8, true));

        Assert.Empty(state.Downed);
        Assert.Equal(9, state.Arena.TerrainId(8, 8));
    }
}
