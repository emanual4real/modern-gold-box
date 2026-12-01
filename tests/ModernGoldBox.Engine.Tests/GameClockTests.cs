using ModernGoldBox.Engine;

namespace ModernGoldBox.Engine.Tests;

public sealed class GameClockTests
{
    [Fact]
    public void AdvancesAndCarriesEveryComponent()
    {
        var clock = new GameClock();

        var advance = clock.Advance(GameClockUnit.Tick, 14_400);

        Assert.Equal(1, clock[GameClockUnit.Day]);
        Assert.Equal(0, clock[GameClockUnit.Hour]);
        Assert.Equal(1, advance.HourCarries);
    }

    [Fact]
    public void CarriesHoursIntoNewDayAndReportsCarry()
    {
        var clock = new GameClock(0, 0, 0, 23, 0, 0, 0);

        var advance = clock.Advance(GameClockUnit.Hour, 1);

        Assert.Equal(0, clock[GameClockUnit.Hour]);
        Assert.Equal(1, clock[GameClockUnit.Day]);
        Assert.Equal(1, advance.HourCarries);
    }

    [Fact]
    public void WrapsYearBoundaryAndReportsCrossing()
    {
        var clock = new GameClock(0, 0, 0, 0, 0, 0, 255);

        var advance = clock.Advance(GameClockUnit.Year, 1);

        Assert.Equal(0, clock[GameClockUnit.Year]);
        Assert.Equal(1, advance.YearBoundaryCrossings);
    }

    [Fact]
    public void RejectsNegativeAdvance()
    {
        var clock = new GameClock();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => clock.Advance(GameClockUnit.Hour, -1));
    }

    [Fact]
    public void InitialSnapshotIsNormalized()
    {
        var clock = new GameClock(0, 12, 0, 0, 0, 0, 0);

        Assert.Equal(2, clock[GameClockUnit.Minute]);
        Assert.Equal(1, clock[GameClockUnit.TenMinutes]);
    }
}
