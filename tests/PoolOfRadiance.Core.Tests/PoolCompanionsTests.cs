using ModernGoldBox.Core;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolCompanionsTests
{
    private sealed class Highest : IRandom
    {
        public int Next(int minimum, int maximum) => maximum;
    }

    // OVL17.PAS:398-530 and FigureBankTable (POOLVARS.PAS:998-1001): the highest rolls give the last head and body of
    // the sex and class, and the last of two classes.
    [Theory]
    [InlineData(Sex.Male, CharacterClass.Cleric, 12, 2)]
    [InlineData(Sex.Female, CharacterClass.MagicUser, 7, 9)]
    [InlineData(Sex.Male, CharacterClass.Thief, 12, 2)]
    [InlineData(Sex.Female, CharacterClass.Fighter, 7, 8)]
    public void AJoiningMonsterIsGivenAPortraitAndColors(Sex sex, CharacterClass which, int head, int body)
    {
        var monster = new PoolCharacter { Race = Race.Dwarf, Sex = sex };
        monster.ClassLevels[(int)which] = 1;

        PoolCompanions.Dress(monster, new Highest());

        Assert.Equal((head, body, 1, 255), (monster.Head, monster.Body, monster.IconSize, monster.RandomTag));
        Assert.Equal([0xE6, 0xE6, 0xE6, 0xC4, 0xE6, 0xE6], monster.IconColors);
    }
}
