using Krynn.Core.Moons;

namespace Krynn.Core.Tests;

public sealed class MoonCalendarTests
{
    [Fact]
    public void MoonAtItsLimitStepsItsPhaseAndDrawsTheGamesSymbol()
    {
        var moons = new MoonCalendar([100, 200, 300]);
        moons.Counter[1] = 1;
        var drawn = new List<(int, int)>();
        moons.Step((column, symbol) => drawn.Add((column, symbol)));

        Assert.Equal(1, moons.Phase[1]);
        Assert.Equal(0, moons.Counter[1]);
        Assert.Equal([(19, 201)], drawn);
        Assert.Equal<byte[]>([1, 0, 1], moons.Counter);
    }

    [Fact]
    public void PhaseWrapsAfterThree()
    {
        var moons = new MoonCalendar([0, 0, 0]);
        moons.Phase[2] = 3;
        moons.Counter[2] = 6;
        moons.Step();
        Assert.Equal(0, moons.Phase[2]);
    }

    [Fact]
    public void RobeOrderFollowsItsMoon()
    {
        var moons = new MoonCalendar([0, 0, 0]);
        moons.Phase[0] = 2;
        moons.Phase[1] = 1;
        moons.Phase[2] = 3;

        Assert.Equal(2, moons.PhaseOf(RobeOrder.White));
        Assert.Equal(1, moons.PhaseOf(RobeOrder.Red));
        Assert.Equal(3, moons.PhaseOf(RobeOrder.Black));
        Assert.Equal(0, moons.PhaseOf(RobeOrder.None));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    public void OnlyPhasesOneAndTwoGiveBonusSpells(byte phase, byte bonus)
        => Assert.Equal(bonus, MoonCalendar.BonusSpells(phase));
}

public sealed class RobeMoonSourceTests
{
    [Fact]
    public void FunctionSourceAnswersByRobeOrder()
    {
        IRobeMoonSource source = new FuncRobeMoonSource(order => (byte)(order + 1));

        Assert.Equal(3, source.RobeMoonPhase(2));
    }
}
