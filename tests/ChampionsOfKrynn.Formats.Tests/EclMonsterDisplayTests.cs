using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Tests;

// Expectations come from eclmenu.pas:DisplayMonster, lines 379-424, and the
// eclvm.pas commands that share its flags.
public sealed class EclMonsterDisplayTests
{
    private const ushort NoPortrait = 255;

    [Fact]
    public void TheFirstCallLoadsTheSpriteAndDrawsDistancePlusOne()
    {
        // Lines 389-399 and 404-405.
        var display = new EclMonsterDisplay();

        display.Display(35, 41, 2, view3d: true, inEncounterMenu: false, NoPortrait);

        Assert.Equal((byte)35, display.SpriteId);
        Assert.Equal(3, display.SpriteFrame);
        Assert.True(display.SpriteLoaded);
        Assert.True(display.SpriteShown);
        var requests = display.ConsumeRequests();
        Assert.True(requests.AutomapOff);
        Assert.False(requests.ViewRedraw);
        Assert.Null(requests.CloseUpPicture);
    }

    [Fact]
    public void LaterCallsRedrawTheViewThenTheNearerSprite()
    {
        // Lines 400-405.
        var display = new EclMonsterDisplay();
        display.Display(35, 41, 2, true, false, NoPortrait);
        display.ConsumeRequests();

        display.Display(35, 41, 1, true, false, NoPortrait);

        Assert.Equal(2, display.SpriteFrame);
        Assert.True(display.ConsumeRequests().ViewRedraw);
    }

    [Fact]
    public void OutsideThe3dViewNothingIsLoadedOrDrawn()
    {
        // Lines 395, 404 and 411.
        var display = new EclMonsterDisplay();

        display.Display(35, 41, 0, view3d: false, false, NoPortrait);

        Assert.False(display.SpriteLoaded);
        Assert.Null(display.SpriteFrame);
        Assert.Null(display.ConsumeRequests().CloseUpPicture);
    }

    [Fact]
    public void AtDistanceZeroThePicCloseUpIsShownOnce()
    {
        // Lines 410-418, then 388 and 407-409 on the next call.
        var display = new EclMonsterDisplay();

        display.Display(35, 41, 0, true, false, NoPortrait);

        Assert.Equal(1, display.SpriteFrame);
        Assert.True(display.CloseUpShown);
        Assert.True(display.EclGraphics);
        Assert.Equal((byte)255, display.PictureIdShown);
        Assert.Equal((byte)41, display.ConsumeRequests().CloseUpPicture);

        display.Display(35, 41, 0, true, false, NoPortrait);

        var again = display.ConsumeRequests();
        Assert.Null(again.CloseUpPicture);
        Assert.False(again.ViewRedraw);
    }

    [Fact]
    public void TheEncounterMenuShowsTheCloseUpWithPicturesOn()
    {
        // Line 412, with the SOURCE DEFECT fixed: the gate is the player's
        // pictures option (gdvars.pas, line 212), on by default
        // (gameinit.pas, line 150).
        var display = new EclMonsterDisplay();

        display.Display(35, 41, 0, true, inEncounterMenu: true, NoPortrait);

        Assert.Equal(1, display.SpriteFrame);
        Assert.True(display.CloseUpShown);
        Assert.Equal((byte)41, display.ConsumeRequests().CloseUpPicture);
    }

    [Fact]
    public void WithPicturesOffTheEncounterMenuShowsOnlyTheSprite()
    {
        // Line 412: the menu skips the close-up when pictures are off.
        var display = new EclMonsterDisplay();

        display.Display(
            35,
            41,
            0,
            true,
            inEncounterMenu: true,
            NoPortrait,
            picturesEnabled: false);

        Assert.Equal(1, display.SpriteFrame);
        Assert.False(display.CloseUpShown);
        Assert.Null(display.ConsumeRequests().CloseUpPicture);
    }

    [Fact]
    public void WithPicturesOffSetupMonsterStillShowsTheCloseUp()
    {
        // Line 412 tests the option only inside the encounter menu.
        var display = new EclMonsterDisplay();

        display.Display(
            35,
            41,
            0,
            true,
            inEncounterMenu: false,
            NoPortrait,
            picturesEnabled: false);

        Assert.Equal((byte)41, display.ConsumeRequests().CloseUpPicture);
    }

    [Fact]
    public void AStagedPortraitAsksForTheHeadWithThePictureAsBody()
    {
        // Lines 413-414 and 419-423: DisplayPortrait(Byte(picLoading),
        // pictureId), then monFlags[1].
        var display = new EclMonsterDisplay();

        display.Display(35, 41, 0, true, false, pictureLoading: 7);

        Assert.True(display.CloseUpShown);
        Assert.True(display.EclGraphics);
        Assert.Equal((byte)7, display.PictureIdShown);
        var requests = display.ConsumeRequests();
        Assert.Null(requests.CloseUpPicture);
        Assert.Equal(((byte)7, (byte)41), requests.Portrait);
        Assert.Null(display.ConsumeRequests().Portrait);
    }

    [Fact]
    public void APictureReplacesAPortraitStillWaiting()
    {
        // eclvm.pas:EclPicture draws over the portrait DisplayMonster drew.
        var display = new EclMonsterDisplay();
        display.Display(35, 41, 0, true, false, pictureLoading: 7);

        display.Picture(12);

        Assert.Null(display.ConsumeRequests().Portrait);
    }

    [Fact]
    public void PictureMarksTheCloseUpAndStopsTheSprite()
    {
        // eclvm.pas:EclPicture, lines 349-350; DisplayMonster then skips
        // the sprite (line 388).
        var display = new EclMonsterDisplay();
        display.Display(35, 41, 2, true, false, NoPortrait);
        display.Picture(20);
        display.ConsumeRequests();

        display.Display(35, 41, 1, true, false, NoPortrait);

        Assert.Equal(3, display.SpriteFrame);
        Assert.False(display.ConsumeRequests().ViewRedraw);
    }

    [Fact]
    public void PictureTwoFiftyFiveRedrawsOverTheSpriteAndClearsTheFlags()
    {
        // eclvm.pas:EclPicture, lines 366-376.
        var display = new EclMonsterDisplay();
        display.Display(35, 41, 2, true, false, NoPortrait);
        display.ConsumeRequests();

        display.Picture(255);

        Assert.Null(display.SpriteFrame);
        Assert.False(display.SpriteShown);
        Assert.False(display.SpriteLoaded);
        Assert.False(display.CloseUpShown);
        Assert.True(display.ConsumeRequests().ViewRedraw);
    }

    [Fact]
    public void SpriteOffRedrawsOnlyWhenASpriteIsShown()
    {
        // eclvm.pas:EclSpriteOff, lines 1578-1587.
        var display = new EclMonsterDisplay();
        display.SpriteOff();
        Assert.False(display.ConsumeRequests().ViewRedraw);

        display.Display(35, 41, 2, true, false, NoPortrait);
        display.SpriteOff();

        Assert.Null(display.SpriteFrame);
        Assert.False(display.SpriteShown);
        Assert.True(display.SpriteLoaded);
        Assert.True(display.ConsumeRequests().ViewRedraw);
    }

    [Fact]
    public void ScriptStopClearsTheFlagsButLeavesTheSpriteDrawn()
    {
        // eclvm.pas:EclExit, lines 63-64: monFlags and eclGraphics only.
        var display = new EclMonsterDisplay();
        display.Display(35, 41, 2, true, false, NoPortrait);

        display.ScriptStopped();

        Assert.False(display.SpriteLoaded);
        Assert.Equal(3, display.SpriteFrame);
        display.Display(36, 41, 2, true, false, NoPortrait);
        Assert.Equal((byte)36, display.SpriteId);
    }

    [Fact]
    public void ALaterPictureDropsAWaitingCloseUp()
    {
        // The close-up (lines 416-418) is drawn before PICTURE in the source.
        var display = new EclMonsterDisplay();
        display.Display(35, 41, 0, true, false, NoPortrait);

        display.Picture(20);

        Assert.Null(display.ConsumeRequests().CloseUpPicture);
    }
}
