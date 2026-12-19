using ChampionsOfKrynn.Presentation.Camp;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CampPictureAnimationTests
{
    [Fact]
    public void FrameWaitsTenHundredthsPerDurationUnit()
    {
        // menucore.pas:230-231: GetTicks - frameTick >= duration * 10,
        // GetTicks in hundredths of a second (textrend.pas:483).
        var animation = new CampPictureAnimation([3, 5, 1]);
        animation.BeginMenu(100);

        animation.Poll(129);
        Assert.Equal(0, animation.Frame);
        animation.Poll(130);
        Assert.Equal(1, animation.Frame);
        animation.Poll(179);
        Assert.Equal(1, animation.Frame);
        animation.Poll(180);
        Assert.Equal(2, animation.Frame);
        // Lines 233-234: past the last frame it wraps to the first.
        animation.Poll(190);
        Assert.Equal(0, animation.Frame);
    }

    [Fact]
    public void LateCheckAdvancesOneFrameAndRestartsFromNow()
    {
        // menucore.pas:232-236: one frame a pass, frameTick := GetTicks.
        var animation = new CampPictureAnimation([1, 1, 1]);
        animation.BeginMenu(0);

        animation.Poll(1000);
        Assert.Equal(1, animation.Frame);
        animation.Poll(1009);
        Assert.Equal(1, animation.Frame);
        animation.Poll(1010);
        Assert.Equal(2, animation.Frame);
    }

    [Fact]
    public void SingleFramePictureNeverAdvances()
    {
        // menucore.pas:224-225: fewer than two frames stop the animation.
        var animation = new CampPictureAnimation([0]);
        animation.BeginMenu(0);
        animation.Poll(10_000);
        Assert.Equal(0, animation.Frame);
    }

    [Fact]
    public void FrameIsKeptAcrossMenuCalls()
    {
        // bigAnim.currentFrame is global; only the timer restarts.
        var animation = new CampPictureAnimation([1, 1]);
        animation.BeginMenu(0);
        animation.Poll(10);
        animation.BeginMenu(500);
        Assert.Equal(1, animation.Frame);
        animation.Poll(509);
        Assert.Equal(1, animation.Frame);
        animation.Poll(510);
        Assert.Equal(0, animation.Frame);
    }
}
