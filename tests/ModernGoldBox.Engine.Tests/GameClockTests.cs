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

    [Fact]
    public void BindWritesCurrentValuesAsLittleEndianWords()
    {
        var clock = new GameClock(1, 2, 3, 4, 5, 6, 300 - 256);
        var storage = new byte[GameClock.StorageLength];

        clock.Bind(storage);

        Assert.Equal(
            [1, 0, 2, 0, 3, 0, 4, 0, 5, 0, 6, 0, 44, 0],
            storage);
    }

    [Fact]
    public void BoundClockAdvancesThroughItsStorage()
    {
        var clock = new GameClock(0, 9, 5, 23, 29, 11, 7);
        var storage = new byte[GameClock.StorageLength];
        clock.Bind(storage);

        var advance = clock.Advance(GameClockUnit.Minute, 1);

        Assert.Equal(1, advance.HourCarries);
        Assert.Equal(
            [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 0],
            storage);
    }

    [Fact]
    public void BoundClockReadsWritesMadeToItsStorage()
    {
        // A script writing the clock words changes the live clock, as
        // AdvanceTime reads them fresh (gametime.pas:201-202).
        var clock = new GameClock();
        var storage = new byte[GameClock.StorageLength];
        clock.Bind(storage);

        storage[6] = 22;
        clock.Advance(GameClockUnit.Hour, 1);

        Assert.Equal(23, clock[GameClockUnit.Hour]);
        Assert.Equal(23, storage[6]);
    }

    [Fact]
    public void BindRejectsWrongStorageLength()
    {
        var clock = new GameClock();

        Assert.Throws<ArgumentException>(
            () => clock.Bind(new byte[GameClock.StorageLength - 1]));
    }
}
