using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Engine;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCharacterTrainingTests
{
    // magic.pas:717-762 lists each robe's spell table for spell levels that
    // have a slot and excludes spells already in spellsKnown.
    [Fact]
    public void MageLevelUpOffersAndLearnsALevelOneSpell()
    {
        var character = new Character(
            new(
                new(1),
                "Tika",
                Race.Human,
                CharacterClass.Mage,
                0,
                0)
            {
                RobeOrder = 1,
            },
            new(),
            new());
        character.Progression.SetClassLevel(5, 1);
        character.Progression.Experience = 5000;
        character.Abilities[Ability.Constitution] = new(14, 14);
        character.SpellSlots.Set(3, 1, 1);
        using var output = new StringWriter();

        new ConsoleCharacterTraining().Run(
            character,
            0x01,
            new SequenceRandom(2, 2, 2, 2),
            new StringReader("y\n15\n"),
            output);

        Assert.True(character.Spells.Known[14]);
        Assert.Equal(2, character.Progression.ClassLevels[5]);
        Assert.Contains("15: Magic Missile", output.ToString());
    }

    // chargen.pas:1700-1701, 1757-1758, and 1761-1763. A level-2 Fighter
    // needs 4001 for level 3 (gdconsts.pas:1048); mask $01 trains only Mages.
    [Theory]
    [InlineData(CreatureStatus.Unconscious, 0x08, 4001, "we only train conscious people")]
    [InlineData(CreatureStatus.Okay, 0x01, 4001, "We don't train that class here")]
    [InlineData(CreatureStatus.Okay, 0x08, 4000, "Not Enough Experience")]
    public void RefusalsUseSourceMessagesAndLeaveLevels(
        CreatureStatus status,
        byte trainableClassMask,
        int experience,
        string message)
    {
        var character = CreateCharacter((2, 2));
        character.Status = status;
        character.Progression.Experience = experience;
        using var output = new StringWriter();

        new ConsoleCharacterTraining().Run(
            character,
            trainableClassMask,
            new SequenceRandom(),
            new StringReader(string.Empty),
            output);

        Assert.Equal(message + Environment.NewLine, output.ToString());
        Assert.Equal(2, character.Progression.ClassLevels[2]);
    }

    // chargen.pas:1754-1755 trims experience before the prompt at line 1789.
    [Fact]
    public void DecliningKeepsLevelAndTrimmedExperience()
    {
        var character = CreateCharacter((2, 2));
        character.Progression.Experience = 100_000;
        using var output = new StringWriter();

        new ConsoleCharacterTraining().Run(
            character,
            0x08,
            new SequenceRandom(),
            new StringReader("n\n"),
            output);

        Assert.Contains(
            string.Join(
                Environment.NewLine,
                "Tika will become:",
                "    a level 3 Fighter"),
            output.ToString());
        Assert.DoesNotContain("Congratulations...", output.ToString());
        Assert.Equal(2, character.Progression.ClassLevels[2]);
        Assert.Equal(8000, character.Progression.Experience);
    }

    // chargen.pas:1775-1791: the first class line starts with "    a" and
    // later lines with "and a". At 2001 experience a level-1 Fighter (2001,
    // gdconsts.pas:1048) and Thief (1251, gdconsts.pas:1069) both advance.
    [Fact]
    public void AcceptingListsEachClassAndTrains()
    {
        var character = CreateCharacter((2, 1), (6, 1));
        character.Progression.Experience = 2001;
        using var output = new StringWriter();

        new ConsoleCharacterTraining().Run(
            character,
            0xFF,
            new SequenceRandom(2, 8, 2, 5),
            new StringReader("y\n"),
            output);

        Assert.Contains(
            string.Join(
                Environment.NewLine,
                "Tika will become:",
                "    a level 2 Fighter",
                "and a level 2 Thief"),
            output.ToString());
        Assert.Contains("Congratulations...", output.ToString());
        Assert.Equal(2, character.Progression.ClassLevels[2]);
        Assert.Equal(2, character.Progression.ClassLevels[6]);
        Assert.Equal(2001, character.Progression.Experience);
    }

    private static Character CreateCharacter(
        params (int ClassIndex, sbyte Level)[] levels)
    {
        var character = new Character(
            new(
                new(1),
                "Tika",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        foreach (var ability in Enum.GetValues<Ability>())
        {
            character.Abilities[ability] = new(10, 10);
        }

        foreach (var (classIndex, level) in levels)
        {
            character.Progression.SetClassLevel(classIndex, level);
        }

        return character;
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Assert.InRange(
                values[index],
                minimumInclusive,
                maximumInclusive);
            return values[index++];
        }
    }
}
