using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterRuntimeStateTests
{
    [Fact]
    public void TracksFormerClassActivationAndEffectiveLevels()
    {
        var progression = new CharacterProgression
        {
            DualClassThreshold = 4,
        };
        progression.SetClassLevel(0, 5);
        progression.SetEarlierClassLevel(1, 3);

        Assert.True(progression.EarlierClassActive);
        Assert.Equal(3, progression.EffectiveLevel(1));
        Assert.Equal(5, progression.CurrentDualClassLevel);
        Assert.Equal(1, progression.ClassCount);
    }

    [Fact]
    public void EarlierClassesRemainInactiveAtThreshold()
    {
        var progression = new CharacterProgression
        {
            DualClassThreshold = 5,
        };
        progression.SetClassLevel(0, 5);
        progression.SetEarlierClassLevel(1, 3);

        Assert.False(progression.EarlierClassActive);
        Assert.Equal(0, progression.EffectiveLevel(1));
    }

    [Fact]
    public void StoresThiefAndCombatProfilesByIndex()
    {
        var state = new CharacterRuntimeState();

        state.SetThiefSkill(3, 80);
        state.SetUnarmedProfile(0, 2, 8, -1);
        state.SetCurrentProfile(1, 3, 1, 10, 2);

        Assert.Equal(80, state.ThiefSkills[3]);
        Assert.Equal(2, state.UnarmedRolls[0]);
        Assert.Equal(8, state.UnarmedDice[0]);
        Assert.Equal(-1, state.UnarmedModifiers[0]);
        Assert.Equal(3, state.CurrentAttacks[1]);
        Assert.Equal(10, state.CurrentDice[1]);
        Assert.Equal(2, state.CurrentModifiers[1]);
    }
}
