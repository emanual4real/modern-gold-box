using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterHitPointRulesTests
{
    [Theory]
    [InlineData(3, 2, -2)]
    [InlineData(6, 2, -1)]
    [InlineData(14, 2, 0)]
    [InlineData(15, 2, 1)]
    [InlineData(16, 2, 2)]
    [InlineData(17, 2, 3)]
    [InlineData(19, 4, 5)]
    [InlineData(19, 0, 2)]
    public void ConstitutionBonusUsesCreationTable(
        byte constitution,
        int classIndex,
        int expected)
    {
        var character = CreateCharacter(constitution);

        Assert.Equal(
            expected,
            CharacterHitPointRules.ConstitutionBonus(
                character,
                classIndex));
    }

    [Theory]
    [InlineData(16, 0, 2)]
    [InlineData(17, 2, 3)]
    [InlineData(18, 4, 4)]
    [InlineData(20, 7, 5)]
    [InlineData(23, 2, 6)]
    [InlineData(25, 2, 7)]
    [InlineData(25, 0, 2)]
    public void ClassBonusUsesExtendedTable(
        byte constitution,
        int classIndex,
        int expected)
    {
        var character = CreateCharacter(constitution);

        Assert.Equal(
            expected,
            CharacterHitPointRules.ClassConstitutionBonus(
                character,
                classIndex));
    }

    [Fact]
    public void MinimumAveragesPositiveClassLevelsAndBonuses()
    {
        var character = CreateCharacter(16);
        character.Progression.SetClassLevel(2, 3);
        character.Progression.SetClassLevel(5, 2);

        Assert.Equal(
            4,
            CharacterHitPointRules.Minimum(character));
    }

    [Fact]
    public void NegativeMinimumFloorsAtOne()
    {
        var character = CreateCharacter(3);
        character.Progression.SetClassLevel(5, 1);

        Assert.Equal(
            1,
            CharacterHitPointRules.Minimum(character));
    }

    [Fact]
    public void MaximumUsesClassDiceDeityAndLevelExtra()
    {
        var cleric = CreateCharacter(16, deity: 4);
        cleric.Progression.SetClassLevel(0, 2);
        var knight = CreateCharacter(16);
        knight.Progression.SetClassLevel(7, 2);

        Assert.Equal(
            30,
            CharacterHitPointRules.Maximum(cleric));
        Assert.Equal(
            36,
            CharacterHitPointRules.Maximum(knight));
    }

    [Fact]
    public void MaximumUsesFixedPastHitDiceLimit()
    {
        var fighter = CreateCharacter(16);
        fighter.Progression.SetClassLevel(2, 10);

        Assert.Equal(
            93,
            CharacterHitPointRules.Maximum(fighter));
    }

    [Fact]
    public void RollUsesBetterOfTwoAndAppliesConstitution()
    {
        var character = CreateCharacter(16);
        character.Progression.SetClassLevel(2, 1);
        character.MaximumHitPoints = 5;
        character.CurrentHitPoints = 3;

        var gain = CharacterHitPointRules.RollLevelHitPoints(
            character,
            0x08,
            1,
            new SequenceRandom(1, 4, 2, 3));

        Assert.Equal(6, gain);
        Assert.Equal(4, character.Progression.RolledHitPoints);
        Assert.Equal(11, character.MaximumHitPoints);
        Assert.Equal(9, character.CurrentHitPoints);
    }

    [Fact]
    public void RollUsesOneDieAfterFirstLevelAndSharesGain()
    {
        var character = CreateCharacter(14);
        character.Progression.SetClassLevel(2, 2);
        character.Progression.SetClassLevel(5, 2);

        var gain = CharacterHitPointRules.RollLevelHitPoints(
            character,
            0x09,
            2,
            new SequenceRandom(4, 6, 1, 3));

        Assert.Equal(4, gain);
        Assert.Equal(4, character.Progression.RolledHitPoints);
        Assert.Equal(4, character.MaximumHitPoints);
    }

    [Fact]
    public void RollPastHitDiceCapUsesFixedPerClassGain()
    {
        var character = CreateCharacter(16);
        character.Progression.SetClassLevel(2, 10);

        var gain = CharacterHitPointRules.RollLevelHitPoints(
            character,
            0x08,
            1,
            new SequenceRandom());

        Assert.Equal(3, gain);
        Assert.Equal(3, character.Progression.RolledHitPoints);
    }

    [Fact]
    public void RecalculatesRolledHitPointsAfterCharacterModification()
    {
        var character = CreateCharacter(16);
        character.Progression.SetClassLevel(2, 2);
        character.Progression.SetClassLevel(4, 3);
        character.MaximumHitPoints = 30;

        CharacterHitPointRules.RecalculateRolledHitPoints(character);

        Assert.Equal(24, character.Progression.RolledHitPoints);
    }

    private static Character CreateCharacter(
        byte constitution,
        sbyte deity = 0)
    {
        var identity = new CharacterIdentity(
            new(1),
            "Generated",
            Race.Human,
            CharacterClass.Fighter,
            0,
            0)
        {
            Deity = deity,
        };
        var character = new Character(identity, new(), new());
        character.Abilities[Ability.Constitution] =
            new(constitution, constitution);
        return character;
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Assert.True(minimumInclusive <= values[index]);
            Assert.True(values[index] <= maximumInclusive);
            return values[index++];
        }
    }
}
