using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

/// <summary>chargen.pas:TrainingMenu (CoK 1700-1760) and OVL16.PAS:1250-1295.</summary>
public sealed class LevelTrainingRulesTests
{
    private static readonly byte[] Bits = [2, 2, 8, 16, 32, 1, 4, 16];

    // Levels 1 to 3 need 100, 200 and 300 for the next; there is no fourth.
    private static int Next(int index, int level) => level <= 3 ? level * 100 : 0;

    private static TrainingReadiness Find(int experience, params (int Index, byte Level)[] held)
    {
        var levels = new byte[8];
        foreach (var (index, level) in held)
        {
            levels[index] = level;
        }
        return LevelTrainingRules.Find(levels, experience, false, Bits, (_, _) => false, Next);
    }

    [Fact]
    public void OnlyClassesWithTheExperienceAreReady()
    {
        var found = Find(150, (2, 1), (5, 2));

        Assert.Equal((9, 8, 0), (found.Held, found.Ready, found.Trim));
    }

    [Fact]
    public void ExperiencePastTheLevelAfterNextIsTrimmed()
    {
        var found = Find(1000, (2, 1));

        Assert.Equal(199, found.Trim);
    }

    [Fact]
    public void ALevelLimitAndTheEndOfTheTableLeaveAClassUnready()
    {
        Assert.False(LevelTrainingRules.HasEarnedLevel(new byte[] { 0, 0, 4, 0, 0, 0, 0, 0 }, 1000, 8, Bits, (_, _) => false, Next));
        Assert.False(LevelTrainingRules.HasEarnedLevel(new byte[] { 0, 0, 1, 0, 0, 0, 0, 0 }, 1000, 8, Bits, (_, _) => true, Next));
        Assert.True(LevelTrainingRules.HasEarnedLevel(new byte[] { 0, 0, 1, 0, 0, 0, 0, 0 }, 100, 8, Bits, (_, _) => false, Next));
    }
}
