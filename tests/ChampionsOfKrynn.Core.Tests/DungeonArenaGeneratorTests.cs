using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class DungeonArenaGeneratorTests
{
    [Theory]
    [InlineData(0, 1, DungeonArenaGenerator.WallSolid, DungeonArenaGenerator.WallOpen)]
    [InlineData(1, 0, DungeonArenaGenerator.WallOpen, DungeonArenaGenerator.WallOpen)]
    [InlineData(1, 1, DungeonArenaGenerator.WallDoor, DungeonArenaGenerator.WallOpen)]
    public void WallKindUsesBarrierBeforeWallType(
        byte barrier,
        byte wall,
        byte nearExpected,
        byte farExpected)
    {
        var source = new TestDungeonSource();
        source.Set(8, 8, GridDirection.East, barrier, wall);
        source.Set(9, 8, GridDirection.West, 1, 0);
        var generator = new DungeonArenaGenerator(new FixedRandom(100));

        var wallBetween = generator.WallBetween(
            source,
            8,
            8,
            GridDirection.East,
            8);

        Assert.Equal(
            (byte)(nearExpected | farExpected),
            wallBetween);
    }

    [Theory]
    [InlineData(16, 8, GridDirection.East, DungeonArenaGenerator.WallOpen)]
    [InlineData(16, 7, GridDirection.East, DungeonArenaGenerator.WallSolid)]
    [InlineData(8, -1, GridDirection.North, DungeonArenaGenerator.WallSolid)]
    public void OffMapWallKindPreservesSourceBoundaryRule(
        int x,
        int y,
        GridDirection direction,
        byte expected)
    {
        var generator = new DungeonArenaGenerator(new FixedRandom(100));

        var actual = generator.WallBetween(
            new TestDungeonSource(),
            x,
            y,
            direction,
            8);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void OpenDungeonDrawsSourceFloorBlockAtCellOrigin()
    {
        var source = new TestDungeonSource();
        var arena = new DungeonArenaGenerator(new FixedRandom(100))
            .Generate(source, 8, 8);

        for (var row = 2; row <= 4; row++)
        {
            for (var column = 0; column <= 5; column++)
            {
                Assert.Equal(
                    23,
                    arena.GetTerrainId(new(
                        21 + column,
                        10 + row)));
            }
        }
    }

    [Fact]
    public void SolidDungeonDrawsWestAndNorthSourceWallTiles()
    {
        var source = new TestDungeonSource(
            defaultBarrier: 0,
            defaultWall: 0);
        var arena = new DungeonArenaGenerator(new FixedRandom(100))
            .Generate(source, 8, 8);

        Assert.Equal(6, arena.GetTerrainId(new(24, 10)));
        Assert.Equal(11, arena.GetTerrainId(new(24, 11)));
        Assert.Equal(5, arena.GetTerrainId(new(22, 12)));
        Assert.Equal(4, arena.GetTerrainId(new(23, 12)));
        Assert.Equal(14, arena.GetTerrainId(new(24, 12)));
    }

    [Fact]
    public void DecorationUsesEnclosedEventFlagAndSourceTerrainIds()
    {
        var source = new TestDungeonSource(
            defaultBarrier: 0,
            defaultWall: 0);
        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                source.SetEvent(x, y, 0x40);
            }
        }

        var arena = new DungeonArenaGenerator(new FixedRandom(1))
            .Generate(source, 8, 8);

        Assert.Equal(26, arena.GetTerrainId(new(25, 12)));
    }

    [Fact]
    public void GeneratorRejectsInvalidPartyMapPosition()
    {
        var generator = new DungeonArenaGenerator(new FixedRandom(1));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => generator.Generate(
                new TestDungeonSource(),
                16,
                8));
    }

    private sealed class TestDungeonSource(
        byte defaultBarrier = 1,
        byte defaultWall = 0) : IDungeonArenaSource
    {
        private readonly Dictionary<
            (int X, int Y, GridDirection Direction),
            (byte Barrier, byte Wall)> edges = [];
        private readonly Dictionary<(int X, int Y), byte> events = [];

        public void Set(
            int x,
            int y,
            GridDirection direction,
            byte barrier,
            byte wall) =>
            edges[(x, y, direction)] = (barrier, wall);

        public void SetEvent(int x, int y, byte value) =>
            events[(x, y)] = value;

        public byte GetBarrierType(
            int x,
            int y,
            GridDirection direction) =>
            edges.TryGetValue((x, y, direction), out var edge)
                ? edge.Barrier
                : defaultBarrier;

        public byte GetWallType(
            int x,
            int y,
            GridDirection direction) =>
            edges.TryGetValue((x, y, direction), out var edge)
                ? edge.Wall
                : defaultWall;

        public byte GetMapEvent(int x, int y) =>
            events.GetValueOrDefault((x, y));
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
