namespace ModernGoldBox.Presentation.Tests;

// Expectations come from CoK charhlp.pas:PrintPositionAndTime (1562-1598) and DKK charhlp.pas:PrintMiscInfo (1547-1570).
public sealed class LocationLineTests
{
    [Fact]
    public void ThePositionFacingAndTimeArePrinted() =>
        Assert.Equal("15,1 W 06:05", LocationLine.Format(15, 1, 6, 6, 5));

    [Fact]
    public void AnAreaMayHideThePosition() =>
        Assert.Equal("N 00:00", LocationLine.Format(3, 4, 0, 0, 0, positionHidden: true));

    [Theory]
    [InlineData(true, true, " camping")]
    [InlineData(false, true, " search")]
    [InlineData(false, false, "")]
    public void CampingIsNamedBeforeSearching(bool camping, bool searching, string note) =>
        Assert.Equal("0,0 NE 12:30*" + note,
            LocationLine.Format(0, 0, 1, 12, 30, mark: "*", camping: camping, searching: searching));
}
