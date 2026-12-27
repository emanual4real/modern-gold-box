namespace ModernGoldBox.Formats.Tests;

public sealed class ExplorationViewportBuilderTests
{
    // view3d.pas:GetWallType (DKK) has no case for a diagonal side; a party turned diagonally sees no walls.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    public void ADiagonalFacingShowsNoWalls(int facing)
    {
        var view = new ExplorationViewportBuilder().Build(7, 7, (MapFacing)facing, (_, _, _) => 1);

        Assert.Empty(view.Slices);
    }
}
