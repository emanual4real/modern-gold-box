using Microsoft.Xna.Framework.Input;
using ModernGoldBox.MonoGame;

namespace ModernGoldBox.Desktop.Tests;

public sealed class MouseSettingsTests
{
    [Fact]
    public void TheChoiceLastsBetweenRuns()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"mouse-{Guid.NewGuid():N}");
        try
        {
            var first = new GamePointer(new MouseSettings(directory, "cok-settings.json"));
            Assert.True(first.On);

            first.Switch(false);

            Assert.False(new GamePointer(new MouseSettings(directory, "cok-settings.json")).On);
            // Each game has its own file.
            Assert.True(new MouseSettings(directory, "dkk-settings.json").MouseOn());
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    // gameio.pas reads the mouse only while GDVars.mousePresent is set.
    [Fact]
    public void WithTheMouseOffNoButtonIsDown()
    {
        var state = new MouseState(3, 4, 5, ButtonState.Pressed, ButtonState.Released, ButtonState.Pressed, ButtonState.Released,
            ButtonState.Released);

        var seen = GamePointer.Filter(state, on: false);

        Assert.Equal((3, 4), (seen.X, seen.Y));
        Assert.Equal((ButtonState.Released, ButtonState.Released), (seen.LeftButton, seen.RightButton));
        Assert.Equal(state, GamePointer.Filter(state, on: true));
    }
}
