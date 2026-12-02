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

    [Theory]
    [InlineData(OverlandFacing.North, 5, 4)]
    [InlineData(OverlandFacing.NorthEast, 6, 4)]
    [InlineData(OverlandFacing.East, 6, 5)]
    [InlineData(OverlandFacing.SouthEast, 6, 6)]
    [InlineData(OverlandFacing.South, 5, 6)]
    [InlineData(OverlandFacing.SouthWest, 4, 6)]
    [InlineData(OverlandFacing.West, 4, 5)]
    [InlineData(OverlandFacing.NorthWest, 4, 4)]
    public void MovesOneCellInEveryPascalDirection(
        OverlandFacing facing,
        int expectedX,
        int expectedY)
    {
        var state = new OverlandMovementState(5, 5);

        var result = state.Move(facing);

        Assert.True(result.Moved);
        Assert.Equal(expectedX, result.X);
        Assert.Equal(expectedY, result.Y);
    }
}
