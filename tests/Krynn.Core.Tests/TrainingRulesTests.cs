using Krynn.Core.Characters;

namespace Krynn.Core.Tests;

public sealed class TrainingRulesTests
{
    // Fighter is class 2, Mage class 5; the needs are for the level after the one held.
    private static int Needed(int classIndex, int level) => level * (classIndex == 2 ? 1000 : 2000);

    [Fact]
    public void FindTellsTheClassesReadyAndTrimsToOneLevel()
    {
        var readiness = TrainingRules.Find([0, 0, 1, 0, 0, 1, 0, 0], 2500, false, (_, _) => false, Needed);

        Assert.Equal(0x09, readiness.Held);
        Assert.Equal(0x09, readiness.Ready);
        Assert.Equal(2500, readiness.Experience);
        Assert.Equal(1999, readiness.Trim);
    }

    [Fact]
    public void FreeTrainingRaisesTheExperienceAndACapStopsAClass()
    {
        var readiness = TrainingRules.Find([0, 0, 1, 0, 0, 1, 0, 0], 0, true, (index, _) => index == 5, Needed);

        Assert.Equal(0x08, readiness.Ready);
        Assert.Equal(1000, readiness.Experience);
    }

    // CoK chargen.pas:1651, DKK viewchar.pas:1328: the Bytes would make -1 shared by two classes into 127.
    [Fact]
    public void ANegativeConstitutionBonusStaysNegativeWhenShared()
    {
        var (rolled, bonus) = LevelHitPoints.Roll(
            [0, 0, 2, 0, 0, 2, 0, 0], 0x09, 2, true, _ => -1, (_, sides) => sides);

        Assert.Equal((7, -1), (rolled, bonus));
    }
}
