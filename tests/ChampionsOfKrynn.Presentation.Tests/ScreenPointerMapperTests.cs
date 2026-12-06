using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ScreenPointerMapperTests
{
    [Fact]
    public void MapsScaledDisplayIntoCharacterCell()
    {
        var mapper = new ScreenPointerMapper();

        Assert.True(mapper.TryMap(
            319,
            199,
            640,
            400,
            out var column,
            out var row));
        Assert.Equal((19, 12), (column, row));
    }

    [Fact]
    public void RejectsCoordinatesOutsideDisplay()
    {
        var mapper = new ScreenPointerMapper();

        Assert.False(mapper.TryMap(
            640,
            200,
            640,
            400,
            out _,
            out _));
    }

    [Fact]
    public void MapsWithinLetterboxedViewport()
    {
        var mapper = new ScreenPointerMapper();

        Assert.True(mapper.TryMap(
            140,
            120,
            120,
            100,
            960,
            600,
            out var column,
            out var row));
        Assert.Equal((0, 0), (column, row));
    }
}
