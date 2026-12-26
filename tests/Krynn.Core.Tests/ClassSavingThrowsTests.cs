using Krynn.Core.Characters;
using Krynn.Core.SavingThrows;

namespace Krynn.Core.Tests;

/// <summary>Expectations from classcal.pas:RecalcSaves and gdconsts.pas:savingThrows.</summary>
public sealed class ClassSavingThrowsTests
{
    private static byte[] Saves(sbyte fighter, sbyte thief, Race race, int constitution, bool item = false)
    {
        var levels = new sbyte[8];
        levels[(int)CharacterClass.Fighter] = fighter;
        levels[(int)CharacterClass.Thief] = thief;
        return ClassSavingThrows.Calculate(KrynnClassTables.SavingThrows, levels, race, constitution, item);
    }

    [Fact]
    public void EachSaveIsTheLowestOfTheClassRows() =>
        Assert.Equal([11, 11, 12, 13, 13], Saves(5, 5, Race.Human, 10));

    [Theory]
    [InlineData(Race.Kender, false, 17)]
    [InlineData(Race.Human, true, 17)]
    [InlineData(Race.Human, false, 14)]
    public void DwarvesKenderAndTheRingAddToTheFirstSave(Race race, bool item, byte expected) =>
        Assert.Equal(expected, Saves(1, 0, race, 12, item)[0]);

    [Fact]
    public void ConstitutionAbove18AddsForAnyRace() =>
        Assert.Equal(16, Saves(1, 0, Race.Human, 21)[0]);

    [Fact]
    public void NoClassLeaves20() =>
        Assert.Equal([20, 20, 20, 20, 20], Saves(0, 0, Race.Human, 10));
}
