using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// The GBVM map registers joined to the party position (GDVars.mapState,
/// types.pas:599-605; eclmenu.pas:ReadGbvm, lines 754-778, and WriteGbvm,
/// lines 684-712).
/// </summary>
public sealed class ExplorationGbvmMapWindowTests
{
    [Fact]
    public void ScriptMoveKeepsTheOldEventUntilTheMapRefresh()
    {
        // eclmenu.pas:687-690 sets mapState.x without reading the new
        // cell; CALL $AE11 then reads its event (eclvm.pas:1725).
        var events = new byte[256];
        events[5] = 0x42;
        var state = CreateState(events: events);
        var session = CreateSession(
            state,
            [
                0x09, 0, 5, 1, 0x4B, 0xC0,
                0x2D, 2, 0x10, 0x2E,
            ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            mapState: state);

        coordinator.ExecuteNext(session);

        Assert.Equal(5, state.X);
        Assert.Equal(0, state.Event);

        coordinator.ExecuteNext(session);

        Assert.Equal(0x42, state.Event);
        Assert.Equal(5, session.Memory.ReadWord(0xC04B));
        Assert.Equal(0x42, session.Memory.ReadWord(0xC04F));
    }

    [Theory]
    // view3d.pas:GetMapEvent, lines 268-270: above 15 becomes 0 and below
    // 0 becomes 15.
    [InlineData(16, 0)]
    [InlineData(0x00FF, 15)]
    [InlineData(9, 9)]
    public void ScriptPositionIsBroughtOntoTheMap(ushort value, int x)
    {
        var state = CreateState();
        var memory = new GbvmMemory
        {
            MapWindow = new ExplorationGbvmMapWindow(state),
        };

        memory.WriteWord(0xC04B, value);
        memory.WriteWord(0xC04C, value);

        Assert.Equal(x, state.X);
        Assert.Equal(x, state.Y);
    }

    [Fact]
    public void ScriptTurnKeepsTheOldWallAhead()
    {
        // eclmenu.pas:697-712 sets the facing alone; the wall ahead is read
        // again only by a refresh (eclvm.pas:1737, 1751).
        var northEastWalls = new byte[256];
        northEastWalls[0] = 0x03;
        var state = CreateState(northEastWalls: northEastWalls);
        var memory = new GbvmMemory
        {
            MapWindow = new ExplorationGbvmMapWindow(state),
        };

        memory.WriteWord(0xC04D, 1);

        Assert.Equal(MapFacing.East, state.Facing);
        Assert.Equal(0, state.WallAhead);
        Assert.Equal(0, memory.ReadWord(0xC04E));
    }

    [Fact]
    public void OverlandMapAnswersPositionAndFacing()
    {
        // types.pas:599-605: the overland map keeps its position in the
        // same mapState; with VIEW_3D zero the facing reads as stored
        // (eclmenu.pas:770-771).
        var overland = new OverlandMovementState(
            10,
            5,
            OverlandFacing.SouthEast);
        var memory = new GbvmMemory
        {
            MapWindow = new ExplorationGbvmMapWindow(
                CreateState(),
                overland),
        };

        Assert.Equal(10, memory.ReadWord(0xC04B));
        Assert.Equal(5, memory.ReadWord(0xC04C));
        Assert.Equal(3, memory.ReadWord(0xC04D));

        memory.WriteWord(0xC04B, 20);
        memory.WriteWord(0xC04C, 2);
        memory.WriteWord(0xC04D, 3);

        Assert.Equal(20, overland.X);
        Assert.Equal(2, overland.Y);
        Assert.Equal(OverlandFacing.West, overland.Facing);
    }

    private static ExplorationMapState CreateState(
        byte[]? northEastWalls = null,
        byte[]? events = null) =>
        new(
            new GeoMap(
                northEastWalls ?? new byte[256],
                new byte[256],
                events ?? new byte[256],
                new byte[256]),
            0,
            0,
            MapFacing.North);

    private static EclSession CreateSession(
        ExplorationMapState state,
        byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[Math.Max(0x30, headerLength + instructions.Length)];
        Array.Copy(instructions, 0, code, headerLength, instructions.Length);
        return new EclSession(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength),
            memory: new GbvmMemory
            {
                MapWindow = new ExplorationGbvmMapWindow(state),
            });
    }

    private sealed class FixedRandom(int value = 1) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
