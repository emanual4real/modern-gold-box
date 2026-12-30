using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolBattleSetupTests
{
    private sealed class Lowest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }

    // A map with no walls, but for the west side of the party's cell and its solid neighbor.
    private sealed class Map(bool westWall = false) : IDungeonArenaSource
    {
        public byte GetBarrierType(int x, int y, GridDirection direction) =>
            GetWallType(x, y, direction) == 0 ? (byte)1 : (byte)0;

        public byte GetWallType(int x, int y, GridDirection direction) =>
            westWall && x == 8 && y == 8 && direction == GridDirection.West ? (byte)1 : (byte)0;

        public byte GetMapEvent(int x, int y) => 0;
    }

    // POOLVARS.PAS, CombatTiles.
    [Theory]
    [InlineData(1, 255, 0, 2, 0)]
    [InlineData(23, 1, 0, 0, 22)]
    [InlineData(31, 1, 0, 0, 39)]
    [InlineData(65, 255, 0, 2, 33)]
    public void TheTerrainTableIsTheGames(byte id, byte cost, byte clearance, byte blocking, byte picture) =>
        Assert.Equal(new CombatTerrain(cost, clearance, blocking, picture), new PoolCombatPolicy().GetTerrain(id));

    // OVL10.PAS, DrawFloorAndWest: the party's block starts at (21, 10), and a west wall runs down it as pictures 4, 3 and
    // $D, each a terrain one higher. With open ground everywhere the lowest die scatters nothing.
    [Fact]
    public void ADungeonArenaDrawsTheWallsBesideTheParty()
    {
        var open = PoolDungeonArena.Build(new Map(), 8, 8, 0, new Lowest());
        var walled = PoolDungeonArena.Build(new Map(westWall: true), 8, 8, 0, new Lowest());

        Assert.Equal(23, open.TerrainId(23, 12));
        Assert.Equal((5, 4, 14), (walled.TerrainId(22, 12), walled.TerrainId(23, 12), walled.TerrainId(24, 12)));
    }

    // OVL10.PAS:654-680 and 856-956: the party faces the monsters, who start ahead of it; a member already down leaves a
    // body; a monster with no morale takes the script's, at most 100.
    [Fact]
    public void BothSidesAreOnTheArenaFacingEachOther()
    {
        var up = Fighter("up");
        var down = Fighter("down");
        down.Status = ModernGoldBox.Core.Characters.CreatureStatus.Dead;
        var monster = Fighter("orc");
        monster.Side = 1;
        var ally = Fighter("ally");
        var arena = PoolDungeonArena.Build(new Map(), 8, 8, 0, new Lowest());

        var battle = PoolBattleSetup.Create(
            [up, down], [monster, ally], arena, new(GridDirection.North, 1, Map: new Map(), PartyX: 8, PartyY: 8), 200,
            new BaseItemTable([]));

        var creatures = battle.Creatures;
        Assert.Equal([CombatSide.Player, CombatSide.Player, CombatSide.Enemy, CombatSide.Player],
            creatures.Select(creature => creature.Side));
        Assert.Equal([1, 0, 1, 1], creatures.Select(creature => (int)creature.IconSize));
        Assert.True(creatures[2].Y < creatures[0].Y);
        var body = Assert.Single(battle.Bodies);
        Assert.Equal(31, battle.Arena.TerrainId(body.X, body.Y));
        Assert.Equal((0, 0, 100 + 0x80), (up.Npc, monster.Npc, ally.Npc));
    }

    private static PoolCharacter Fighter(string name)
    {
        var character = new PoolCharacter { Name = name, Race = Race.Human, CombatSize = 1 };
        character.Abilities.AsSpan().Fill(10);
        return character;
    }
}
