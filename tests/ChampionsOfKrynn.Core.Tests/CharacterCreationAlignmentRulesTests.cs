using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterCreationAlignmentRulesTests
{
    [Theory]
    [InlineData(CharacterClass.Fighter, 0, new sbyte[] { 0, 1, 3, 4, 6, 7 })]
    [InlineData(CharacterClass.Knight, 0, new sbyte[] { 0 })]
    [InlineData(CharacterClass.Ranger, 0, new sbyte[] { 0, 3, 6 })]
    // The Thief rows follow DKK's classAlignments ($2E), a user override of CoK's classAlignMask ($0E, gdconsts.pas:1035), 2026-12-23:
    // the thief classes may also be Chaotic Neutral (7).
    [InlineData(CharacterClass.Thief, 0, new sbyte[] { 1, 3, 4, 7 })]
    [InlineData(CharacterClass.Cleric, 1, new sbyte[] { 0, 3, 6 })]
    [InlineData(CharacterClass.Cleric, 6, new sbyte[] { 1, 3, 4, 7 })]
    [InlineData(CharacterClass.ClericThief, 1, new sbyte[] { 3 })]
    [InlineData(CharacterClass.ClericThief, 6, new sbyte[] { 1, 3, 4, 7 })]
    public void FiltersSourceAlignmentChoices(
        CharacterClass characterClass,
        sbyte deity,
        sbyte[] expected)
    {
        // gdconsts.pas:271-272,1035-1036; chargen.pas:493-531,540-551.
        Assert.Equal(expected, CharacterCreationAlignmentRules.For(characterClass, deity));
    }

    [Fact]
    public void RejectsUnknownClassAndDeity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CharacterCreationAlignmentRules.For((CharacterClass)17, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CharacterCreationAlignmentRules.For(CharacterClass.Cleric, 8));
    }
}
