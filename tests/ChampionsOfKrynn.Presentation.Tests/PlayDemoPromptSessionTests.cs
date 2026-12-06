using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class PlayDemoPromptSessionTests
{
    [Fact]
    public void TimeoutSelectsDemo()
    {
        var prompt = new PlayDemoPromptSession(30);

        Assert.False(prompt.Advance(29.9));
        Assert.True(prompt.Advance(0.2));
        Assert.Equal(1, prompt.Selection);
    }

    [Fact]
    public void ResetAppliesPostDemoTimeout()
    {
        var prompt = new PlayDemoPromptSession(30);

        prompt.Select(1);
        prompt.Reset(10);

        Assert.Equal(0, prompt.Selection);
        Assert.False(prompt.Advance(9));
        Assert.True(prompt.Advance(1));
        Assert.Equal(1, prompt.Selection);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 0)]
    [InlineData(5, 1)]
    [InlineData(8, 1)]
    public void SelectsOptionFromMenuColumn(
        int column,
        int expected)
    {
        var prompt = new PlayDemoPromptSession(30);

        Assert.True(prompt.TrySelectAt(column));
        Assert.Equal(expected, prompt.Selection);
    }

    [Fact]
    public void IgnoresMenuWhitespaceAndOutsideColumns()
    {
        var prompt = new PlayDemoPromptSession(30);

        Assert.False(prompt.TrySelectAt(4));
        Assert.False(prompt.TrySelectAt(-1));
    }
}
