using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class OverlandMovementStateTests
{
    [Fact]
    public void MovesAndRecordsPreviousPositionAndTime()
    {
        var state = new OverlandMovementState(10, 5);

        var result = state.Move(OverlandFacing.East);

        Assert.True(result.Moved);
        Assert.Equal(10, result.PreviousX);
        Assert.Equal(5, result.PreviousY);
        Assert.Equal(11, result.X);
        Assert.Equal(12, result.HoursAdvanced);
    }

    [Fact]
    public void ClampsAtOverlandBoundsWithoutMoving()
    {
        var state = new OverlandMovementState(37, 14);

        var result = state.Move(OverlandFacing.South);

        Assert.False(result.Moved);
        Assert.Equal(37, state.X);
        Assert.Equal(14, state.Y);
        Assert.Equal(12, result.HoursAdvanced);
    }

    [Fact]
    public void ConstructorClampsInitialPosition()
    {
        var state = new OverlandMovementState(-5, 99);

        Assert.Equal(0, state.X);
        Assert.Equal(14, state.Y);
    }

    [Fact]
    public void MovesDiagonallyOneCellPerAxis()
    {
        var state = new OverlandMovementState(5, 5);

        var result = state.Move(OverlandFacing.SouthWest);

        Assert.True(result.Moved);
        Assert.Equal(4, result.X);
        Assert.Equal(6, result.Y);
    }
}
