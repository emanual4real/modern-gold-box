using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Tests;

public sealed class CursorFlightTests
{
    // cbtacts.pas:AdvanceAimTarget calls charhlp.pas:CombatAnimateMovingIcon, which flies a third of a cell at a time and not at all
    // when its list of steps is under four: the same cell (charhlp.pas:1136-1150).
    [Fact]
    public void TheCursorFliesToTheNextTargetsCell()
    {
        Assert.Null(FlightPath.Cursor(28, 10, 10, 10, 10));

        var flight = FlightPath.Cursor(28, 10, 10, 14, 10)!;

        Assert.True(flight.Pace > 0);
        Assert.Equal((42, 30), flight.Positions[^1]);
    }
}
