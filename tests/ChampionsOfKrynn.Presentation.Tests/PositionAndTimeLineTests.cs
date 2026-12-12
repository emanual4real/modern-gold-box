using ChampionsOfKrynn.Presentation.Status;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class PositionAndTimeLineTests
{
    // gdconsts.pas:dirNames, lines 419-420.
    private static readonly string[] DirectionNames =
    [
        "N", "NE", "E", "SE", "S", "SW", "W", "NW",
    ];

    [Fact]
    public void DirectionCoversEveryFacingAndOffsetInBothViews()
    {
        // charhlp.pas:PrintPositionAndTime, lines 1583-1589: a 3D view
        // doubles the facing offset, the overland adds it, and one 8 is
        // taken off a Byte index of 8 or more.
        for (byte facing = 0; facing < 8; facing++)
        {
            for (byte offset = 0; offset < 5; offset++)
            {
                foreach (var view3d in new[] { false, true })
                {
                    var index = view3d
                        ? offset * 2 + facing
                        : facing + offset;
                    if (index >= 8)
                    {
                        index -= 8;
                    }

                    Assert.Equal(
                        $"{DirectionNames[index]} 00:00",
                        PositionAndTimeLine.Format(
                            0,
                            0,
                            facing,
                            offset,
                            view3d,
                            areaLocked: true,
                            0,
                            0,
                            PositionAndTimeSuffix.None));
                }
            }
        }
    }

    [Fact]
    public void AnIndexPastTheTableAfterOneSubtractionIsRejected()
    {
        // Lines 1587-1589 subtract 8 once; 7 + 2 * 4 = 15 leaves 7, but
        // 7 + 2 * 5 = 17 leaves 9, which reads past dirNames.
        Assert.Equal(
            "NW 00:00",
            PositionAndTimeLine.Format(
                0, 0, 7, 4, true, true, 0, 0,
                PositionAndTimeSuffix.None));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PositionAndTimeLine.Format(
                0, 0, 7, 5, true, true, 0, 0,
                PositionAndTimeSuffix.None));
    }

    [Theory]
    [InlineData(false, 7, 13, "7,13 N 05:04")]
    [InlineData(true, 7, 13, "N 05:04")]
    [InlineData(false, -1, 256, "255,0 N 05:04")]
    public void CoordinatesAreByteTextUnlessTheAreaIsLocked(
        bool areaLocked,
        int x,
        int y,
        string expected)
    {
        // Lines 1573-1574 and 1581-1582: mapX and mapY are Bytes printed
        // with Uint8Str, and areaLock hides them.
        Assert.Equal(
            expected,
            PositionAndTimeLine.Format(
                x, y, 0, 0, false, areaLocked, 5, 4,
                PositionAndTimeSuffix.None));
    }

    [Theory]
    [InlineData(0, 0, "00:00")]
    [InlineData(9, 59, "09:59")]
    [InlineData(23, 10, "23:10")]
    [InlineData(100, 5, "100:05")]
    public void HoursAndMinutesArePaddedToTwoDigits(
        long hours,
        long minutes,
        string expected)
    {
        // Lines 1575-1580: a part shorter than two digits gets one
        // leading zero; a longer part is printed whole.
        Assert.Equal(
            $"N {expected}",
            PositionAndTimeLine.Format(
                0, 0, 0, 0, false, true, hours, minutes,
                PositionAndTimeSuffix.None));
    }

    [Theory]
    [InlineData(PositionAndTimeSuffix.None, "N 00:00")]
    [InlineData(PositionAndTimeSuffix.Camping, "N 00:00 camping")]
    [InlineData(PositionAndTimeSuffix.Search, "N 00:00 search")]
    public void SuffixFollowsTheTime(
        PositionAndTimeSuffix suffix,
        string expected)
    {
        // Lines 1593-1596.
        Assert.Equal(
            expected,
            PositionAndTimeLine.Format(
                0, 0, 0, 0, false, true, 0, 0, suffix));
    }
}
