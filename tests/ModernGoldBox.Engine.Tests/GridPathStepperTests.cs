using ModernGoldBox.Engine;

namespace ModernGoldBox.Engine.Tests;

/// <summary>
/// pathing.pas:104-116 PathFind and pathing.pas:118-166 NextPathStep.
/// </summary>
public sealed class GridPathStepperTests
{
    [Fact]
    public void StraightStepsCostTwoAndDiagonalStepsThree()
    {
        var path = new GridPathStepper(new(0, 0), new(3, 1));
        var cells = new List<(GridPoint Cell, byte Distance)>();
        while (path.Next())
        {
            cells.Add((path.Current, path.Distance));
        }

        // x-major: error += 2 * deltaY; at error >= deltaX it steps y
        // and takes 2 * deltaX off (lines 127-139).
        Assert.Equal(
            [
                (new GridPoint(1, 0), (byte)2),
                (new GridPoint(2, 1), (byte)5),
                (new GridPoint(3, 1), (byte)7),
            ],
            cells);
    }

    [Fact]
    public void NextIsFalseAndStaysPutAtTheEnd()
    {
        var path = new GridPathStepper(new(4, 4), new(4, 2));

        Assert.True(path.Next());
        Assert.True(path.Next());
        Assert.False(path.Next());
        Assert.Equal(new GridPoint(4, 2), path.Current);
        Assert.Equal(4, path.Distance);
    }

    [Fact]
    public void TheDistanceIsAByteTheCallerMayRaise()
    {
        var path = new GridPathStepper(new(0, 0), new(1, 0));
        path.Distance = 254;

        Assert.True(path.Next());

        Assert.Equal(0, path.Distance);
    }
}
