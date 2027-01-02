using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

// Expectations come from OVL23.PAS:124-139 and the tables at DS:3CF4, DS:3D3C and DS:3D4F.
public sealed class ThiefSkillTests
{
    // A level 1 human moves silently on 15, and Dexterity 9 takes 20: the source stores -5 as 251.
    // DECIDED (user, 2026-12-27): 0, as the Krynn games do.
    [Fact]
    public void ATotalBelowZeroIsZero()
    {
        var thief = new PoolCharacter { Race = Race.Human };
        thief.ClassLevels[(int)CharacterClass.Thief] = 1;
        thief.Abilities[(int)Ability.Dexterity] = 9;

        ClassStatistics.ComputeThiefSkills(thief);

        Assert.Equal(0, thief.ThiefSkills[3]);
        Assert.Equal(15, thief.ThiefSkills[0]);
    }
}
