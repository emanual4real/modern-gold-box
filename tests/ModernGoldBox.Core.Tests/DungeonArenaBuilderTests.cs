using Xunit;

namespace ModernGoldBox.Engine.Tests;

// Expectations come from the corner tiles of CoK combatst.pas:193-333 and DKK
// combatst.pas:153-278, which differ in two cases (comparison CS-7), and from
// the arena's starting fill (CoK combatst.pas:488, DKK combatst.pas:290).
public sealed class DungeonArenaBuilderTests
{
    private static readonly DungeonArenaProfile Cok = new(23, 13, 1, id => id == 23);
    private static readonly DungeonArenaProfile Dkk = new(22, 0, 7, id => id == 23);

    // The cell the party stands on, (5, 5), draws its north-west corner's
    // top-left spot at arena (22, 10): x = 21 + 1, y = 10, and no other cell reaches it.
    private const int NorthWestSpot = 10 * DungeonArenaBuilder.Width + 22;

    // Its north-east corner's top-right spot is (27, 10).
    private const int NorthEastSpot = 10 * DungeonArenaBuilder.Width + 27;

    [Theory]
    [InlineData(true, 13)]    // CoK: tile 13
    [InlineData(false, 0)]    // DKK: tile 0
    public void ADoorToTheWestOfAnOpenCornerUsesTheGamesTile(bool cok, int tile)
    {
        var map = new Map();
        map.Door(5, 5, GridDirection.West);

        var arena = Build(cok, map);

        Assert.Equal(tile + 1, arena[NorthWestSpot]);
    }

    [Theory]
    [InlineData(true, 1)]     // CoK: tile 1
    [InlineData(false, 7)]    // DKK: tile 7
    public void ADoorNorthOfAnOpenEastUsesTheGamesTile(bool cok, int tile)
    {
        var map = new Map();
        map.Door(5, 4, GridDirection.East);

        var arena = Build(cok, map);

        Assert.Equal(tile + 1, arena[NorthEastSpot]);
    }

    [Fact]
    public void AnOpenCornerIsFloorInBothGames()
    {
        var arena = Build(cok: false, new Map());

        Assert.Equal(23, arena[NorthWestSpot]);
        Assert.Equal(23, arena[NorthEastSpot]);
    }

    // CoK starts the arena as floor (23) and DKK as wall (22), but the 13 by 5
    // map cells cover every spot of the arena, so DKK's wall fill is never seen.
    [Fact]
    public void TheMapCellsDrawEverySpotOfTheArena()
    {
        var arena = Build(cok: false, new Map());

        Assert.Equal(DungeonArenaBuilder.Width * DungeonArenaBuilder.Height, arena.Length);
        Assert.DoesNotContain((byte)22, arena);
        Assert.DoesNotContain((byte)0, arena);
    }

    [Fact]
    public void FeaturesReplaceFloorOnlyInACellWithTheFeatureBit()
    {
        var map = new Map { Events = { [5 * 16 + 5] = 0x40 } };
        // A cell with one solid wall is a room whose floor can take features.
        map.Solid(5, 5, GridDirection.North);

        var arena = new DungeonArenaBuilder(new Always(1), Dkk).Build(map, 5, 5);

        Assert.Contains((byte)26, arena);
        Assert.Contains((byte)27, arena);
    }

    [Fact]
    public void AnOpenCellWithNoWallsTakesNoFeatures()
    {
        var map = new Map { Events = { [5 * 16 + 5] = 0x40 } };

        var arena = new DungeonArenaBuilder(new Always(1), Dkk).Build(map, 5, 5);

        Assert.DoesNotContain((byte)26, arena);
    }

    private static byte[] Build(bool cok, Map map) =>
        new DungeonArenaBuilder(new Always(10), cok ? Cok : Dkk).Build(map, 5, 5);

    private sealed class Always(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    // Every edge is open (wall type 0, barrier 1) until a test changes it.
    private sealed class Map : IDungeonArenaSource
    {
        private readonly byte[] walls = new byte[16 * 16 * 4];
        private readonly byte[] barriers = Enumerable.Repeat((byte)1, 16 * 16 * 4).ToArray();

        public byte[] Events { get; } = new byte[256];

        public void Door(int x, int y, GridDirection direction) => walls[Index(x, y, direction)] = 1;

        public void Solid(int x, int y, GridDirection direction) => barriers[Index(x, y, direction)] = 0;

        public byte GetBarrierType(int x, int y, GridDirection direction) => barriers[Index(x, y, direction)];

        public byte GetWallType(int x, int y, GridDirection direction) => walls[Index(x, y, direction)];

        public byte GetMapEvent(int x, int y) => Events[y * 16 + x];

        private static int Index(int x, int y, GridDirection direction) => (y * 16 + x) * 4 + (int)direction / 2;
    }
}
