using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ExplorationSessionTests
{
    [Fact]
    public void MovementUsesFacingClockSearchAndAutomapServices()
    {
        var session = CreateSession(CreateOpenMap(), 5, 5);

        session.Execute(ExplorationAction.MoveForward);
        session.Execute(ExplorationAction.TurnLeft);
        session.Execute(ExplorationAction.MoveForward);
        session.Execute(ExplorationAction.ToggleSearch);
        session.Execute(ExplorationAction.MoveForward);
        session.Execute(ExplorationAction.ToggleAutomap);

        Assert.Equal(3, session.Map.X);
        Assert.Equal(4, session.Map.Y);
        Assert.Equal(MapFacing.West, session.Map.Facing);
        Assert.Equal(1, session.Clock[GameClockUnit.TenMinutes]);
        Assert.True(session.Searching);
        Assert.True(session.AutomapVisible);
    }

    [Fact]
    public void BlockedWallDoesNotMoveOrAdvanceClock()
    {
        var northEast = new byte[256];
        var southWest = new byte[256];
        var barriers = new byte[256];
        northEast[0] = 0x10;
        var session = CreateSession(
            new GeoMap(
                northEast,
                southWest,
                new byte[256],
                barriers),
            0,
            0);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal((0, 0), (session.Map.X, session.Map.Y));
        Assert.Equal(0, session.Clock[GameClockUnit.Minute]);
        Assert.Contains("blocked", session.Status);
    }

    [Fact]
    public void ViewportFindsFrontAndSideWallsAtSourceDepth()
    {
        var northEast = new byte[256];
        var southWest = new byte[256];
        northEast[4 * 16 + 5] = 0x20;
        southWest[5 * 16 + 5] = 0x03;
        var map = new ExplorationMapState(
            new(
                northEast,
                southWest,
                new byte[256],
                new byte[256]),
            5,
            5,
            MapFacing.North);

        var viewport = new ExplorationViewportService().Build(map);

        Assert.Equal(2, viewport.FrontWall);
        Assert.Equal(1, viewport.FrontDistance);
        Assert.Equal(3, viewport.LeftWall);
        Assert.Equal(0, viewport.RightWall);
    }

    private static ExplorationSession CreateSession(
        GeoMap map,
        int x,
        int y) =>
        new(
            new Party([new Character(
                new(
                    new(1),
                    "Explorer",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())]),
            new GameClock(),
            map,
            x,
            y,
            MapFacing.North,
            new FixedRandom());

    private static GeoMap CreateOpenMap() =>
        new(
            new byte[256],
            new byte[256],
            new byte[256],
            new byte[256]);

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
