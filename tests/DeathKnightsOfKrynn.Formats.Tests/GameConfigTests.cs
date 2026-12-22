using DeathKnightsOfKrynn.Core.Input;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from gameboot.pas (DKK): the writes at 55-152 and the reads at 132-212, ReadMenuChoice 28.
public sealed class GameConfigTests
{
    [Fact]
    public void ParsesTheLettersAndPaths()
    {
        var c = GameConfig.Parse(["E", "A", "M", "C:\\SAVE\\", "C:\\CHAMP\\", "F"]);
        Assert.Equal((DkkDisplayMode.Ega, DkkSoundMode.AdLib, DkkInputDevice.Mouse), (c.Display, c.Sound, c.Input));
        Assert.Equal(("C:\\SAVE\\", "C:\\CHAMP\\", 'F'), (c.SavePath, c.ChampionsSavePath, c.Flag));
        Assert.Empty(c.JoystickCalibration);
    }

    [Theory]
    [InlineData("C", DkkDisplayMode.Cga)]
    [InlineData("T", DkkDisplayMode.Tandy)]
    [InlineData("Z", DkkDisplayMode.Cga)]
    public void DisplayLetters(string letter, DkkDisplayMode mode) => Assert.Equal(mode, GameConfig.Parse([letter, "C", "N"]).Display);

    [Theory]
    [InlineData("C", DkkSoundMode.Cms)]
    [InlineData("A", DkkSoundMode.AdLib)]
    [InlineData("T", DkkSoundMode.Tandy)]
    [InlineData("P", DkkSoundMode.Speaker)]
    [InlineData("S", DkkSoundMode.Off)]
    public void SoundLetters(string letter, DkkSoundMode mode) => Assert.Equal(mode, GameConfig.Parse(["C", letter, "N"]).Sound);

    [Fact]
    public void JoystickReadsFourteenWords()
    {
        var lines = new List<string> { "C", "S", "J", "C:\\A\\", "C:\\B\\", "F" };
        lines.AddRange(Enumerable.Range(1, 14).Select(i => (i * 10).ToString()));
        var c = GameConfig.Parse(lines);
        Assert.Equal(DkkInputDevice.Joystick, c.Input);
        Assert.Equal(14, c.JoystickCalibration.Count);
        Assert.Equal(140, c.JoystickCalibration[13]);
    }

    [Fact]
    public void ShortFileGivesEmptyFields()
    {
        var c = GameConfig.Parse(["E"]);
        Assert.Equal((DkkSoundMode.Off, DkkInputDevice.None, ""), (c.Sound, c.Input, c.SavePath));
    }

    [Theory]
    [InlineData(1, 3, '2', 2)]
    [InlineData(1, 3, '4', null)]
    [InlineData(1, 3, 'x', null)]
    [InlineData(1, 6, '6', 6)]
    public void MenuChoiceNeedsADigitInRange(int min, int max, char key, int? expected) => Assert.Equal(expected, GameConfig.MenuChoice(key, min, max));

    [Fact]
    public void ATypedPathIsUpperCasedAndClosed()
    {
        Assert.Equal("D:\\GAMES\\", GameConfig.ChoosePath("d:\\games", "C:\\SAVE\\", 'C', out var used));
        Assert.False(used);
    }

    [Theory]
    [InlineData("")]
    [InlineData("D:")]
    [InlineData("Q:\\X")]
    [InlineData("x")]
    public void AnInvalidPathFallsBackToTheDefault(string entered)
    {
        Assert.Equal("C:\\SAVE\\", GameConfig.ChoosePath(entered, "C:\\SAVE", 'C', out var used));
        Assert.True(used);
    }

    [Fact]
    public void ADriveAOrBMayNotBeTheGameDrive()
    {
        Assert.Equal("D:\\X\\", GameConfig.ChoosePath("A:\\SAVE", "D:\\X", 'A', out var used));
        Assert.True(used);
        Assert.Equal("B:\\SAVE\\", GameConfig.ChoosePath("B:\\SAVE", "D:\\X", 'A', out used));
        Assert.False(used);
    }
}
