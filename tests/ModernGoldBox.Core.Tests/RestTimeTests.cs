using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Camp;


namespace ModernGoldBox.Core.Tests;

public sealed class RestTimeTests
{
    [Fact]
    public void PreparationMinutesFillHoursTensAndUnits()
    {
        // camp.pas:425-427: hours = minutes div 60, tens = remainder
        // div 10, units = minutes mod 10; days are left alone.
        var time = new RestTime();

        time.SetHoursAndMinutes(255);

        Assert.Equal(0, time.Days);
        Assert.Equal(4, time.Hours);
        Assert.Equal(15, time.Minutes);
        Assert.Equal("00", time.DaysText);
        Assert.Equal("04", time.HoursText);
        Assert.Equal("15", time.MinutesText);
    }

    [Fact]
    public void AddingMinutesMovesByFiveAndCarriesIntoHours()
    {
        // gametime.pas:314-320: the minutes field adds 5 to the unit
        // component; ValidateClock carries 10 units and 6 tens.
        var time = new RestTime();
        time.SetHoursAndMinutes(55);

        time.Add(CampRestField.Minutes);

        Assert.Equal(1, time.Hours);
        Assert.Equal(0, time.Minutes);
    }

    [Fact]
    public void AddingTheTwentyFourthHourCarriesADayAndStepsOrnaments()
    {
        // gametime.pas:170-176: an hour carry calls ClockDisplay, even
        // when the clock being validated is the rest time.
        var carries = 0;
        var time = new RestTime(() => carries++);
        time.SetHoursAndMinutes(23 * 60);

        time.Add(CampRestField.Hours);

        Assert.Equal(1, time.Days);
        Assert.Equal(0, time.Hours);
        Assert.Equal(1, carries);
    }

    [Fact]
    public void UnvalidatedHoursCarryOneDayPerValidation()
    {
        // gametime.pas:168-175 subtracts the scale once per call, so a
        // 50-hour preparation normalizes over two validations.
        var time = new RestTime();
        time.SetHoursAndMinutes(50 * 60);
        Assert.Equal("50", time.HoursText);

        time.Validate();
        Assert.Equal((1, 26), (time.Days, time.Hours));
        time.Validate();
        Assert.Equal((2, 2), (time.Days, time.Hours));
    }

    [Fact]
    public void DaysFoldMonthsAndStopAtNinetyNine()
    {
        // gametime.pas:188-192: months fold back into days, and only
        // that fold applies the 99-day cap.
        var time = new RestTime();
        for (var day = 1; day <= 120; day++)
        {
            time.Add(CampRestField.Days);
            Assert.Equal(Math.Min(day, 99), time.Days);
        }
    }

    [Fact]
    public void SubtractingMinutesBorrowsFromLargerComponents()
    {
        // gametime.pas:226-236.
        var time = new RestTime();
        time.Add(CampRestField.Days);

        time.Subtract(CampRestField.Minutes);

        Assert.Equal(0, time.Days);
        Assert.Equal(23, time.Hours);
        Assert.Equal(55, time.Minutes);
    }

    [Fact]
    public void SubtractingAnHourWithOnlyMinutesLeftClearsTheRestTime()
    {
        // gametime.pas:227-231: with nothing larger to borrow from,
        // the whole rest time is cleared.
        var time = new RestTime();
        time.SetHoursAndMinutes(30);

        time.Subtract(CampRestField.Hours);

        Assert.True(time.IsZero);
    }

    [Fact]
    public void SubtractingADayWithNoDaysClearsTheRestTime()
    {
        // gametime.pas:225-231: the borrow search starts at the month
        // component, which is never offered.
        var time = new RestTime();
        time.SetHoursAndMinutes(5 * 60);

        time.Subtract(CampRestField.Days);

        Assert.True(time.IsZero);
    }

    [Fact]
    public void SubtractingFromAnEmptyRestTimeDoesNothing()
    {
        // gametime.pas:222-223.
        var time = new RestTime();

        time.Subtract(CampRestField.Minutes);
        time.Subtract(CampRestField.Hours);
        time.Subtract(CampRestField.Days);

        Assert.True(time.IsZero);
    }

    [Fact]
    public void FiveMinuteStepNeverLeavesAPartialRemainder()
    {
        // gametime.pas:216-239 over every preparation length up to
        // two days: a step takes five minutes, or clears the rest
        // time when fewer than five remain.
        for (var minutes = 0; minutes <= 2_880; minutes++)
        {
            var time = new RestTime();
            time.SetHoursAndMinutes(minutes);

            time.Decrement(5, RestTimeRules.Minutes);

            Assert.Equal(
                minutes < 5 ? 0 : minutes - 5,
                time.Days * 1_440 + time.Hours * 60 + time.Minutes);
        }
    }

    [Theory]
    [InlineData(9, "09")]
    [InlineData(10, "10")]
    [InlineData(99, "99")]
    [InlineData(100, "10")]
    [InlineData(255, "25")]
    [InlineData(256, "00")]
    [InlineData(300, "44")]
    public void DisplayKeepsTheFirstTwoDigitsOfAByte(
        int hours,
        string expected)
    {
        // gametime.pas:244-252: the value is passed as a Byte, padded
        // below 10 and cut to its first two characters.
        var time = new RestTime();
        time.SetHoursAndMinutes(hours * 60);

        Assert.Equal(expected, time.HoursText);
    }

    [Fact]
    public void SnapshotRestoresEveryComponent()
    {
        // camp.pas:1118,1126: Fix saves and restores the rest time.
        var time = new RestTime();
        time.SetHoursAndMinutes(275);
        var saved = time.Snapshot();
        time.Clear();

        time.Restore(saved);

        Assert.Equal((4, 35), (time.Hours, time.Minutes));
    }
}
