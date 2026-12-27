using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ExplorationViewFrameTests
{
    private const byte ClearBox = 0x3D;
    private const byte Picture = 0x0E;
    private const byte Exit = 0x00;

    [Fact]
    public void ClearBoxLeavesTheViewFrameForASmallPicture()
    {
        // The outpost's shape (ECL1 #17, $802E-$8035): CLEAR BOX, then
        // PICTURE 58. eclvm.pas:EclClearBox, lines 1617-1630, draws the view
        // frame; EclPicture, lines 360-362, puts a picture below 112 in its
        // inset without redrawing a frame.
        var session = CreateSession(
            ClearBox,
            Picture, 0, 58,
            Exit);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.True(session.ViewFrameVisible);
        Assert.NotNull(session.ScenePicture);
    }

    [Theory]
    [InlineData(112)]
    [InlineData(121)]
    [InlineData(255)]
    public void ABigPictureOrMapRedrawReplacesTheViewFrame(byte pictureId)
    {
        // eclvm.pas:EclPicture, lines 354-356 and 366-374: a picture of
        // 112 or more, and 255 on the overland (mapview.pas:DisplayMapView,
        // lines 93-95), go through portrait.pas:DisplayBigPic, which draws
        // the row divider (lines 255-261).
        var session = CreateSession(
            ClearBox,
            Picture, 0, pictureId,
            Exit);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.False(session.ViewFrameVisible);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(111)]
    public void ASmallPictureKeepsNoFrameThatWasNotDrawn(byte pictureId)
    {
        var session = CreateSession(
            Picture, 0, pictureId,
            Exit);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.False(session.ViewFrameVisible);
    }

    [Fact]
    public void ClearBoxUnderView3DPrintsPositionAndTimeThatOutlastsTheSwitchBack()
    {
        // The outpost's shape (ECL1 #17, $8021-$8035): SAVE 1 -> VIEW_3D
        // ($4BE6), CLEAR BOX, SAVE 0 -> VIEW_3D, PICTURE 58. Here the
        // facing offset ($4CFF, zone-0 byte $3FE) is 1. EclClearBox
        // (eclvm.pas, lines 1617-1630) prints the line while the interface
        // is VIEW_3D, so charhlp.pas:PrintPositionAndTime, lines 1581-1590,
        // gives "5,5 " and dirNames[1 * 2 + 0] = "E".
        var session = CreateSession(
            0x09, 0, 1, 2, 0xFF, 0x4C,
            0x09, 0, 1, 2, 0xE6, 0x4B,
            ClearBox,
            0x09, 0, 0, 2, 0xE6, 0x4B,
            Picture, 0, 58,
            Exit);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.True(session.ViewFrameVisible);
        Assert.Equal("5,5 E 00:00", session.PositionAndTime);
    }

    [Fact]
    public void ClearBoxUnderTheOverlandInterfacePrintsNoPositionAndTime()
    {
        // charhlp.pas:PrintPositionAndTime, line 1571: nothing is printed
        // in the overland interface (VIEW_3D 0).
        var session = CreateSession(
            ClearBox,
            Picture, 0, 58,
            Exit);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.True(session.ViewFrameVisible);
        Assert.Null(session.PositionAndTime);
    }

    [Fact]
    public void ClearBoxWithTheAreaLockedAndSearchingOmitsCoordinates()
    {
        // Lines 1581-1582 and 1595-1596: areaLock ($4BFB, zone-0 byte
        // $1F6) hides the coordinates; search flag bit 0 ($7ECA, zone-1
        // byte $594) adds " search".
        var session = CreateSession(
            0x09, 0, 1, 2, 0xFB, 0x4B,
            0x09, 0, 1, 2, 0xCA, 0x7E,
            0x09, 0, 1, 2, 0xE6, 0x4B,
            ClearBox,
            Exit);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal("N 00:00 search", session.PositionAndTime);
    }

    [Fact]
    public void ABigPictureAfterClearBoxRemovesPositionAndTime()
    {
        // portrait.pas:DisplayBigPic, lines 255-261, redraws over the
        // frame, line included.
        var session = CreateSession(
            0x09, 0, 1, 2, 0xE6, 0x4B,
            ClearBox,
            Picture, 0, 121,
            Exit);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.False(session.ViewFrameVisible);
        Assert.Null(session.PositionAndTime);
    }

    private static ExplorationSession CreateSession(
        params byte[] instructions)
    {
        var code = new byte[0x100];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        return new(
            new Party([CreateCharacter()]),
            new GameClock(),
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            script,
            pictureLoader: _ => new DaxPicture(
                1,
                1,
                0,
                0,
                [new byte[8]]));
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Member 1",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
