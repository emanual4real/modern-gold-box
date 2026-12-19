namespace ModernGoldBox.Presentation.Tests;

/// <summary>
/// menucore.pas:253-264, MenuHorizontal: Left on the first option goes to the last, Right on the last goes to the
/// first, and either otherwise moves one option. SelectionCursor counts from 0 where the Pascal counts from 1.
/// </summary>
public sealed class SelectionCursorTests
{
    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(2, -1, 1)]
    public void OneStepMovesOneOption(int current, int amount, int expected)
    {
        Assert.Equal(expected, SelectionCursor.Move(current, amount, 4));
    }

    [Fact]
    public void LeftOnTheFirstOptionGoesToTheLast()
    {
        Assert.Equal(3, SelectionCursor.Move(0, -1, 4));
    }

    [Fact]
    public void RightOnTheLastOptionGoesToTheFirst()
    {
        Assert.Equal(0, SelectionCursor.Move(3, 1, 4));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void ASingleOptionStaysSelected(int amount)
    {
        // menucore.pas:251 ignores the arrows when there is only one option.
        Assert.Equal(0, SelectionCursor.Move(0, amount, 1));
    }

    [Theory]
    [InlineData(0, -5, 3)]
    [InlineData(2, 6, 0)]
    public void SeveralStepsWrapAsRepeatedSingleSteps(int current, int amount, int expected)
    {
        var stepped = current;
        for (var step = 0; step < Math.Abs(amount); step++)
        {
            stepped = SelectionCursor.Move(stepped, Math.Sign(amount), 4);
        }

        Assert.Equal(expected, stepped);
        Assert.Equal(expected, SelectionCursor.Move(current, amount, 4));
    }

    [Fact]
    public void AnEmptyListIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SelectionCursor.Move(0, 1, 0));
    }
}
