using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SourceTurnUndeadTableTests
{
    [Fact]
    public void MatchesAllSourceTurnUndeadRows()
    {
        // gdconsts.pas:134-147 defines all 12 undead levels by 13 turn levels.
        sbyte[][] expected =
        [
            [10, 7, 4, 1, 1, 0, 0, -1, -1, -1, -1, -1, -1],
            [13, 10, 7, 1, 1, 0, 0, 0, -1, -1, -1, -1, -1],
            [16, 13, 10, 4, 1, 1, 0, 0, 0, 0, 0, 0, 0],
            [19, 16, 13, 7, 4, 1, 1, 0, 0, 0, 0, 0, 0],
            [20, 19, 16, 10, 7, 4, 1, 1, 0, 0, 0, 0, 0],
            [99, 20, 19, 13, 10, 7, 4, 1, 1, 1, 1, 1, 1],
            [99, 99, 20, 16, 13, 10, 7, 4, 1, 1, 1, 1, 1],
            [99, 99, 99, 20, 16, 13, 10, 7, 4, 4, 4, 4, 4],
            [99, 99, 99, 99, 20, 16, 13, 10, 7, 7, 7, 7, 7],
            [99, 99, 99, 99, 99, 20, 16, 13, 10, 10, 10, 10, 10],
            [99, 99, 99, 99, 99, 99, 20, 16, 13, 10, 10, 10, 10],
            [99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99],
        ];
        var table = new SourceTurnUndeadTable();

        for (var undead = 1; undead <= 12; undead++)
        {
            for (var turning = 1; turning <= 13; turning++)
            {
                Assert.Equal(
                    expected[undead - 1][turning - 1],
                    table.GetRequirement(
                        undead,
                        turning));
            }
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(13, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 14)]
    public void RejectsOutOfRangeAxes(
        int undead,
        int turning)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SourceTurnUndeadTable()
                .GetRequirement(undead, turning));
    }
}
