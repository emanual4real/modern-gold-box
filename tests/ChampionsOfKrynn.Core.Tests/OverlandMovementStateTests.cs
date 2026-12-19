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

    // explore.pas:294-302: the step reads and writes zone0^.partyX/partyY.
    [Fact]
    public void AStoreBackedCursorStepsFromAndIntoTheStore()
    {
        var store = new OverlandPositionFields { X = 4, Y = 6 };
        var state = new OverlandMovementState(store, OverlandFacing.East);

        store.X = 10;
        var move = state.Move(OverlandFacing.SouthEast);

        Assert.Equal(10, move.PreviousX);
        Assert.Equal(6, move.PreviousY);
        Assert.Equal(11, store.X);
        Assert.Equal(7, store.Y);
        Assert.Equal(11, state.X);
    }

    // mapcurs.pas:29-41 draws from the words as they are.
    [Fact]
    public void AStoreBackedCursorTakesTheStoredPositionUnclamped()
    {
        var store = new OverlandPositionFields { X = 40, Y = 20 };

        var state = new OverlandMovementState(store);

        Assert.Equal(40, state.X);
        Assert.Equal(20, state.Y);
        Assert.Equal(40, store.X);
    }

    // explore.pas:296-301: partyX + delta goes into a ShortInt before the
    // clamp, so 300 + 1 = 301 ($012D) is 45 and clamps to 37, and
    // 200 + 0 = 200 ($C8) is -56 and clamps to 0.
    [Fact]
    public void AStoreBackedStepTruncatesTheSumToAShortInt()
    {
        var store = new OverlandPositionFields { X = 300, Y = 200 };
        var state = new OverlandMovementState(store);

        state.Move(OverlandFacing.East);

        Assert.Equal(37, store.X);
        Assert.Equal(0, store.Y);
    }
}
