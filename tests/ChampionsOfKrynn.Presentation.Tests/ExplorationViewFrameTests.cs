using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Engine;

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
