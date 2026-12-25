using ModernGoldBox.Core.Combat;
using Xunit;

namespace ModernGoldBox.Core.Tests;

/// <summary>
/// The shared placement. Expectations are worked out by hand from combatst.pas (CoK 549-813, DKK 510-819) and its tables in
/// gdconsts.pas: a square (qx, qy) of a team whose anchor is (ox, oy) map cells away is arena cell
/// (qx + ox * 6 + oy * 5 + 22, qy + oy * 5 + 10).
/// </summary>
public sealed class CombatPlacementTests
{
    private const byte Floor = 1;
    private const byte Wall = 2;

    private sealed class Policy(int? demoDistance = null) : ICombatPolicy
    {
        public int TerrainCount => 3;

        public int? DemoMonsterDistance => demoDistance;

        public CombatTerrain GetTerrain(byte terrainId) =>
            new(terrainId == Wall ? CombatTerrain.Impassable : (byte)1, 1, 0, 0);

        public CombatSpecialTerrains SpecialTerrains { get; } = new(StinkingCloud: 3, Corpse: 3, AcidPool: null, Cloudkill: null);
    }

    private static PlacementCreature Member(bool inPlay = true, byte icon = 1) =>
        new(CombatSide.Player, inPlay, icon, IsPartyMember: true);

    private static PlacementCreature Monster(bool inPlay = true) =>
        new(CombatSide.Enemy, inPlay, 1, IsPartyMember: false);

    private static PlacementResult Place(PlacementSettings settings, params PlacementCreature[] creatures) =>
        CombatPlacement.PlaceAll(new CombatArenaGrid(new Policy(), Floor), creatures, settings);

    private static (int X, int Y, GridDirection Facing) At(PlacedCreature creature) =>
        (creature.X, creature.Y, creature.Facing);

    [Fact]
    public void WithNoFlagsTheMonstersStandAheadFacingBack()
    {
        var south = Place(new(GridDirection.South, 1), Member(), Monster()).Creatures;
        Assert.Equal((27, 12, GridDirection.SouthEast), At(south[0]));
        Assert.Equal((32, 18, GridDirection.NorthWest), At(south[1]));

        var north = Place(new(GridDirection.North, 1), Member(), Monster()).Creatures;
        Assert.Equal((27, 13, GridDirection.NorthWest), At(north[0]));
        Assert.Equal((22, 7, GridDirection.SouthEast), At(north[1]));
    }

    [Fact]
    public void MonstersTakeTheAllowedDirectionsInTurn()
    {
        // DKK combatst.pas:760-773: bits 1 and 3, east then west.
        var placed = Place(new(GridDirection.North, 1, DirectionFlags: 0x0A), Member(), Monster(), Monster()).Creatures;

        Assert.Equal((27, 13, GridDirection.NorthWest), At(placed[0]));
        Assert.Equal((34, 13, GridDirection.West), At(placed[1]));
        Assert.Equal((20, 12, GridDirection.East), At(placed[2]));
    }

    [Fact]
    public void DistanceZeroFromAnotherSideCountsAsOne()
    {
        // DKK combatst.pas:700-704; from the party's own direction it stays 0.
        var zero = Place(new(GridDirection.North, 0, DirectionFlags: 0x02), Member(), Monster()).Creatures;
        Assert.Equal((34, 13), (zero[1].X, zero[1].Y));

        var ahead = Place(new(GridDirection.North, 0), Member(), Monster()).Creatures;
        Assert.Equal((27, 12), (ahead[1].X, ahead[1].Y));
    }

    [Fact]
    public void FlagsWithoutADirectionKeepThePartysFacing()
    {
        // SOURCE DEFECT: DKK combatst.pas:766-769 loops forever here.
        var placed = Place(new(GridDirection.North, 1, DirectionFlags: 0x10), Member(), Monster()).Creatures;
        Assert.Equal((22, 7), (placed[1].X, placed[1].Y));
    }

    [Theory]
    [InlineData(null, 22, 7)]
    [InlineData(2, 17, 2)]
    public void TheGameSetsTheDemoDistance(int? demoDistance, int x, int y)
    {
        var placed = CombatPlacement.PlaceAll(
            new CombatArenaGrid(new Policy(demoDistance), Floor),
            [Member(), Monster()],
            new(GridDirection.North, 1, DemoMode: true)).Creatures;
        Assert.Equal((x, y), (placed[1].X, placed[1].Y));
    }

    [Fact]
    public void OnlyCreaturesInPlaySizeTheFormation()
    {
        // charhlp.pas CountTeams: two in play make one row, so the third creature starts a new leg.
        var placed = Place(
            new(GridDirection.South, 1),
            Member(), Member(), Member(inPlay: false), Member(inPlay: false), Member(inPlay: false)).Creatures;

        Assert.Equal((26, 11), (placed[1].X, placed[1].Y));
        Assert.Equal((25, 11), (placed[2].X, placed[2].Y));
    }

    [Fact]
    public void AMemberOutOfPlayBecomesABodyAndAMonsterDoesNot()
    {
        var result = Place(new(GridDirection.North, 1), Member(inPlay: false), Monster(inPlay: false));

        var body = Assert.Single(result.Bodies);
        Assert.Same(result.Creatures[0].Creature, body.Creature);
        Assert.Equal(Floor, body.CoveredTerrain);
        Assert.All(result.Creatures, creature => Assert.Equal(0, creature.IconSize));
    }

    [Fact]
    public void ACreatureThatLosesItsIconLeavesNoBody()
    {
        // CoK combatst.pas:788-791, the Removed status.
        var result = Place(new(GridDirection.North, 1), Member() with { LosesIcon = true });

        Assert.Empty(result.Bodies);
        var placed = Assert.Single(result.Creatures);
        Assert.True(placed.Placed);
        Assert.Equal(0, placed.IconSize);
    }

    [Fact]
    public void InADuelACreatureOutOfPlayIsNotPlaced()
    {
        // DKK combatst.pas:778-779 (CS-5).
        var result = Place(new(GridDirection.North, 1, Duel: true), Member(), Member(inPlay: false), Monster(inPlay: false));

        Assert.False(result.Creatures[1].Placed);
        Assert.Empty(result.Bodies);
        Assert.Single(result.Removed);
    }

    [Fact]
    public void WithNoRoomMonstersLeaveAndMembersStayUnplaced()
    {
        var result = CombatPlacement.PlaceAll(
            new CombatArenaGrid(new Policy(), Wall), [Member(), Monster(), Monster()], new(GridDirection.North, 1));

        Assert.Equal(2, result.Removed.Count);
        Assert.False(Assert.Single(result.Creatures).Placed);
    }

    [Fact]
    public void LargeIconsDoNotOverlap()
    {
        var placed = Place(new(GridDirection.South, 1), Member(icon: 4), Member(icon: 4), Member()).Creatures;
        var cells = placed.SelectMany(c => GridIconFootprint.GetTiles(new(c.X, c.Y), c.IconSize)).ToList();
        Assert.Equal(9, cells.Distinct().Count());
    }

    [Fact]
    public void AFacingThatIsNoCompassDirectionIsRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Place(new(GridDirection.Center, 1), Member()));

    [Theory]
    [InlineData(0x80, CombatSide.Player, false, 0xA8)]
    [InlineData(0x80 + 103, CombatSide.Player, false, 0xA8)]
    [InlineData(102, CombatSide.Player, false, 102)]
    [InlineData(0, CombatSide.Player, true, 0)]
    [InlineData(0, CombatSide.Enemy, false, 0)]
    public void OnlyAnAllyWithoutMoraleTakesTheZonesBase(int npc, CombatSide side, bool member, int expected) =>
        // InitCreatureCombatData: CoK 537-540, DKK 497-500; base 40.
        Assert.Equal(expected, CombatEntryRules.NpcOnEntry((byte)npc, side, member, 40));
}
