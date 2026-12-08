using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampOptionsTests
{
    [Fact]
    public void NewGameUsesTheSourceGameSpeed()
    {
        // gameinit.pas:158 and gameinit.pas:269.
        Assert.Equal(4, new CampOptions().GameDelay);
    }

    [Fact]
    public void SpeedIsClampedFromZeroToNine()
    {
        var options = new CampOptions();

        for (var count = 0; count < 6; count++)
        {
            options.SpeedUp();
        }
        Assert.Equal(0, options.GameDelay);
        for (var count = 0; count < 12; count++)
        {
            options.SlowDown();
        }

        Assert.Equal(9, options.GameDelay);
    }

    [Fact]
    public void PresentationOptionsToggleIndependently()
    {
        var options = new CampOptions();

        Assert.False(options.TogglePictures());
        Assert.False(options.ToggleAnimations());
        Assert.True(options.TogglePictures());
        Assert.True(options.ToggleAnimations());
    }
}
