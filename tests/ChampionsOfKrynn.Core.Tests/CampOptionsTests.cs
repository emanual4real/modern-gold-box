using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampOptionsTests
{
    [Fact]
    public void SpeedIsClampedFromZeroToNine()
    {
        var options = new CampOptions();

        options.SpeedUp();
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
