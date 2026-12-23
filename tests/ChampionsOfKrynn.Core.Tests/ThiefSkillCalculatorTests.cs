using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ThiefSkillCalculatorTests
{
    [Fact]
    public void RecalculatesHumanLevelFourWithDexterityAdjustments()
    {
        var character = CreateHumanThief(4, 18);

        new ThiefSkillCalculator().Recalculate(character);

        Assert.Equal(
            new byte[] { 55, 52, 40, 43, 35, 15, 88, 20 },
            character.Runtime.ThiefSkills);
    }

    [Fact]
    public void CountsActiveFormerThiefLevel()
    {
        var character = CreateHumanThief(0, 14);
        character.Progression.DualClassThreshold = 4;
        character.Progression.SetClassLevel(2, 5);
        character.Progression.SetEarlierClassLevel(6, 4);

        new ThiefSkillCalculator().Recalculate(character);

        Assert.Equal(45, character.Runtime.ThiefSkills[0]);
    }

    [Fact]
    public void EarlierThiefLevelRemainsInactiveAtThreshold()
    {
        var character = CreateHumanThief(0, 14);
        character.Progression.DualClassThreshold = 5;
        character.Progression.SetClassLevel(2, 5);
        character.Progression.SetEarlierClassLevel(6, 4);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ThiefSkillCalculator().Recalculate(character));
    }

    [Fact]
    public void EquippedSpecialElevenRaisesFirstTwoSkillBaselines()
    {
        var character = CreateHumanThief(1, 14);
        character.AddItem(CreateEquippedItem(11));

        new ThiefSkillCalculator().Recalculate(character);

        Assert.Equal(50, character.Runtime.ThiefSkills[0]);
        Assert.Equal(52, character.Runtime.ThiefSkills[1]);
    }

    [Fact]
    public void EquippedSpecialElevenCarriesSkillTwoBonusToLaterSkills()
    {
        var character = CreateHumanThief(7, 14);
        character.AddItem(CreateEquippedItem(11));

        new ThiefSkillCalculator().Recalculate(character);

        Assert.Equal(
            new byte[] { 65, 57, 55, 60, 48, 30, 99, 40 },
            character.Runtime.ThiefSkills);
    }

    [Fact]
    public void EquippedSpecialTwoRaisesBaseAndAllSkills()
    {
        var character = CreateHumanThief(1, 14);
        character.AddItem(CreateEquippedItem(2));

        new ThiefSkillCalculator().Recalculate(character);

        Assert.Equal(45, character.Runtime.ThiefSkills[0]);
        Assert.Equal(37, character.Runtime.ThiefSkills[1]);
    }

    [Fact]
    public void EquippedSpecialTwoAddsTenWhenBaseAlreadyQualifies()
    {
        var character = CreateHumanThief(5, 14);
        character.AddItem(CreateEquippedItem(2));

        new ThiefSkillCalculator().Recalculate(character);

        Assert.Equal(60, character.Runtime.ThiefSkills[0]);
        Assert.Equal(52, character.Runtime.ThiefSkills[1]);
        Assert.Equal(35, character.Runtime.ThiefSkills[7]);
    }

    [Fact]
    public void AppliesRaceAdjustmentsAndZeroFloor()
    {
        var character = CreateHumanThief(1, 14, Race.Kender);

        new ThiefSkillCalculator().Recalculate(character);

        Assert.Equal(25, character.Runtime.ThiefSkills[0]);
        Assert.Equal(25, character.Runtime.ThiefSkills[2]);
        Assert.Equal(0, character.Runtime.ThiefSkills[7]);
    }

    [Fact]
    public void RejectsMonsterAndUnsupportedDexterityTables()
    {
        var monster = CreateHumanThief(1, 14, Race.Monster);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ThiefSkillCalculator().Recalculate(monster));

        var lowDexterity = CreateHumanThief(1, 8);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ThiefSkillCalculator().Recalculate(lowDexterity));
    }

    private static Character CreateHumanThief(
        sbyte level,
        byte dexterity,
        Race race = Race.Human)
    {
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Thief",
                race,
                CharacterClass.Thief,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Dexterity] = new(
            dexterity,
            dexterity);
        character.Progression.SetClassLevel(6, level);
        return character;
    }

    private static Item CreateEquippedItem(byte effect)
    {
        return new(
            new(1),
            "Skill item",
            KnownItemTypes.Hoopak,
            new StandardItemData(
                0,
                0,
                (byte)(0x80 | effect)))
        {
            Equipped = true,
        };
    }
}
