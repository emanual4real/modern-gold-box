using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

// Expectations come from eclvm.pas:EclPicture (lines 343-377),
// eclmenu.pas:DisplayMonster (lines 410-423) and DisplayPortrait (lines
// 370-377), and portrait.pas:LoadPortraitBufs/DisplayPortraitBufs (lines
// 198-227). The scripts follow the shipped pattern: SAVE a head id to
// $7EE1, PICTURE the body, SAVE 255 to $7EE1.
public sealed class ExplorationPortraitTests
{
    // SAVE head $45 to $7EE1; PICTURE $44; SAVE 255 to $7EE1.
    private static readonly byte[] PortraitPicture =
    [
        0x09, 0, 0x45, 1, 0xE1, 0x7E,
        0x0E, 0, 0x44,
        0x09, 0, 0xFF, 1, 0xE1, 0x7E,
    ];

    [Fact]
    public void PictureWithAStagedHeadShowsThePortrait()
    {
        // Lines 350 and 363-364: picLoading is not 255, so the picture is
        // the portrait's body and the staged byte its head.
        var session = CreateScene([.. PortraitPicture, 0x00]);

        Assert.True(session.PortraitShown);
        Assert.Equal(0x45, session.PortraitHead?.OriginX);
        Assert.Equal(0x44, session.PortraitBody?.OriginX);
        Assert.Null(session.ScenePicture);
        Assert.Null(session.ScenePictureId);
        Assert.Equal((byte)0x45, session.Portraits.HeadId);
        Assert.Equal((byte)0x44, session.Portraits.BodyId);
    }

    [Fact]
    public void PictureWithoutAStagedHeadStillLoadsPic()
    {
        // Lines 351-361: picLoading 255 (EclInit) is the PIC path.
        var session = CreateScene([0x0E, 0, 0x44, 0x00]);

        Assert.False(session.PortraitShown);
        Assert.Equal((byte)0x44, session.ScenePictureId);
        Assert.Equal(EclPortraitSlots.NoFile, session.Portraits.HeadFileId);
    }

    [Fact]
    public void Picture255RemovesThePortrait()
    {
        // Lines 366-374: the view is drawn again over it.
        var session = CreateScene([.. PortraitPicture, 0x0E, 0, 0xFF, 0x00]);

        Assert.False(session.PortraitShown);
        Assert.Null(session.ScenePicture);
    }

    [Fact]
    public void ALaterPictureReplacesThePortrait()
    {
        var session = CreateScene([.. PortraitPicture, 0x0E, 0, 12, 0x00]);

        Assert.False(session.PortraitShown);
        Assert.Equal((byte)12, session.ScenePictureId);
    }

    [Fact]
    public void AMissingPictureReportsHeadNotFoundAndDrawsTheRest()
    {
        // portrait.pas, lines 206-208: the head slot stays empty and the
        // message is shown; the body is drawn.
        var session = CreateScene(
            [.. PortraitPicture, 0x00],
            heads: id => throw new KeyNotFoundException($"No head {id}."));

        Assert.True(session.PortraitShown);
        Assert.Null(session.PortraitHead);
        Assert.Equal(0x44, session.PortraitBody?.OriginX);
        Assert.Equal("head not found", session.Status);
    }

    [Fact]
    public void SetupMonsterAtDistanceZeroShowsAStagedPortrait()
    {
        // eclmenu.pas:DisplayMonster, lines 419-423: SAVE head $45 to
        // $7EE1, SETUP MONSTER 35 at distance 0 with picture $44, EXIT.
        var session = CreateScene(
        [
            0x09, 0, 0x45, 1, 0xE1, 0x7E,
            0x0C, 0, 35, 0, 0, 0, 0x44,
            0x00,
        ]);

        Assert.True(session.PortraitShown);
        Assert.Equal(0x45, session.PortraitHead?.OriginX);
        Assert.Equal(0x44, session.PortraitBody?.OriginX);
        Assert.Null(session.ScenePictureId);
    }

    [Fact]
    public void TheNextStepFreesTheSlots()
    {
        // explore.pas:ResolveMovement, lines 539-543.
        var session = CreateScene([.. PortraitPicture, 0x00]);
        Assert.Equal((byte)0x45, session.Portraits.HeadFileId);

        session.Execute(ExplorationAction.TurnLeft);

        Assert.Equal(EclPortraitSlots.NoFile, session.Portraits.HeadFileId);
        Assert.Equal(EclPortraitSlots.NoFile, session.Portraits.BodyFileId);
        Assert.Null(session.Portraits.Head);
    }

    private static ExplorationSession CreateScene(
        byte[] body,
        Func<byte, DaxPicture>? heads = null)
    {
        var code = new byte[0x60];
        body.CopyTo(code, 0x20);
        var session = new ExplorationSession(
            new Party([Member(1), Member(2)]),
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
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
                code,
                0),
            pictureLoader: Picture,
            worldState: new KrynnWorldState(),
            spriteLoader: Sprite,
            headLoader: heads ?? Picture,
            bodyLoader: Picture);
        Assert.True(session.InitializeScene(), session.Status);
        return session;
    }

    /// <summary>A one-cell picture whose origin X is its id.</summary>
    private static DaxPicture Picture(byte id) =>
        new(1, 1, id, 0, [new byte[8]]);

    private static DaxSpriteAnimation Sprite(byte id) =>
        new(Enumerable.Range(1, 3)
            .Select(frame => new DaxSpriteFrame(
                1,
                1,
                frame,
                0,
                new(new byte[8], new bool[8])))
            .ToArray());

    private static Character Member(int id) =>
        new(
            new(
                new(id),
                $"Member {id}",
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
