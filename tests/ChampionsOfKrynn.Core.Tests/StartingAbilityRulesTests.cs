using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class StartingAbilityRulesTests
{
    [Fact]
    public void UsesBestOfSixThreeDicePlusOne()
    {
        var character = CreateCharacter(Race.Human, 20);
        var rolls = Enumerable.Repeat(1, 6 * 6 * 3).ToArray();
        for (var attempt = 5; attempt < 6; attempt++)
        {
            for (var die = 0; die < 3; die++)
            {
                rolls[attempt * 3 + die] = 6;
            }
        }

        var values = rolls.ToList();
        values.Insert(18, 100);
        StartingAbilityRules.Roll(
            character,
            CharacterClass.Fighter,
            new SequenceRandom(values.ToArray()));

        Assert.True(
            character.Abilities[Ability.Strength].Current >= 9);
    }

    [Fact]
    public void StaleLoopDefectDoesNotApplyRacialRollBonuses()
    {
        var dwarf = CreateCharacter(Race.MountainDwarf, 60);
        var elf = CreateCharacter(Race.SilvanestiElf, 250);
        var rolls = Enumerable.Repeat(3, 6 * 6 * 3).ToArray();

        StartingAbilityRules.Roll(
            dwarf,
            CharacterClass.Fighter,
            new SequenceRandom(rolls));
        StartingAbilityRules.Roll(
            elf,
            CharacterClass.Fighter,
            new SequenceRandom(rolls));

        Assert.Equal(12, dwarf.Abilities[Ability.Constitution].Current);
        Assert.Equal(10, elf.Abilities[Ability.Dexterity].Current);
    }

    [Fact]
    public void MulticlassClericWisdomUsesThirteenFloor()
    {
        var character = CreateCharacter(Race.Human, 20);
        var rolls = Enumerable.Repeat(1, 6 * 6 * 3).ToArray();

        StartingAbilityRules.Roll(
            character,
            CharacterClass.ClericFighter,
            new SequenceRandom(rolls));

        Assert.Equal(
            13,
            character.Abilities[Ability.Wisdom].Current);
    }

    [Fact]
    public void MartialStrength18RollsAndCapsExceptionalStrength()
    {
        var character = CreateCharacter(Race.Human, 20);
        var rolls = Enumerable.Repeat(1, 6 * 6 * 3).ToArray();
        for (var attempt = 5; attempt < 6; attempt++)
        {
            for (var die = 0; die < 3; die++)
            {
                rolls[attempt * 3 + die] = 6;
            }
        }

        var values = rolls.ToList();
        values.Insert(18, 100);
        StartingAbilityRules.Roll(
            character,
            CharacterClass.Fighter,
            new SequenceRandom(values.ToArray()));

        Assert.Equal(
            100,
            character.Progression.ExceptionalStrength);
    }

    private static Character CreateCharacter(
        Race race,
        ushort age)
    {
        var identity = new CharacterIdentity(
            new(1),
            "Generated",
            race,
            CharacterClass.Fighter,
            0,
            0)
        {
            Age = age,
        };
        var character = new Character(identity, new(), new());
        CharacterCreationInitializationService.ApplyClass(
            character,
            CharacterClass.Fighter);
        return character;
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            var value = values[index++];
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }
    }
}
