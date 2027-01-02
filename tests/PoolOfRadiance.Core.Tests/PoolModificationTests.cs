using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

// Expectations come from OVL16.PAS:949-1180 and MinHitPoints/MaxHitPoints; the race limits are the table at DS:3E17's
// neighbour, ClassTables.RaceLimits. The Constitution bonus per hit die is the user's decision of 2026-12-27.
public sealed class PoolModificationTests
{
    private const int Strength = (int)Ability.Strength, Wisdom = (int)Ability.Wisdom, Constitution = (int)Ability.Constitution;

    private static PoolCharacter Human(ClassCombination classes, params (CharacterClass Class, byte Level)[] levels)
    {
        var character = new PoolCharacter { Race = Race.Human, Sex = Sex.Male, Classes = classes };
        for (var ability = 0; ability < 6; ability++)
        {
            character.Abilities[ability] = 12;
        }
        foreach (var (which, level) in levels)
        {
            character.ClassLevels[(int)which] = level;
        }
        character.MaximumHitPoints = 6;
        character.CurrentHitPoints = 6;
        return character;
    }

    private static PoolCharacter Fighter() => Human(ClassCombination.Fighter, (CharacterClass.Fighter, 1));

    private static void Times(PoolCharacter character, int field, bool increase, int count)
    {
        for (var step = 0; step < count; step++)
        {
            PoolModification.Adjust(character, field, increase);
        }
    }

    [Fact]
    public void OnlyACharacterWithoutExperienceIsModified()
    {
        var character = Fighter();
        Assert.True(PoolModification.IsModifiable(character));
        character.Experience = 1;
        Assert.False(PoolModification.IsModifiable(character));
    }

    [Fact]
    public void AFighterStrengthGoesOnIntoThePercentileAndBack()
    {
        var character = Fighter();

        Times(character, Strength, increase: true, count: 8);
        Assert.Equal((18, 2), (character.Abilities[Strength], character.ExceptionalStrength));
        Times(character, Strength, increase: false, count: 3);
        Assert.Equal((17, 0), (character.Abilities[Strength], character.ExceptionalStrength));
        Times(character, Strength, increase: false, count: 20);
        Assert.Equal(9, character.Abilities[Strength]);
    }

    [Fact]
    public void WisdomChangesAClericsFirstLevelSlots()
    {
        var character = Human(ClassCombination.Cleric, (CharacterClass.Cleric, 1));
        character.SpellSlots[0][0] = 1;

        Times(character, Wisdom, increase: true, count: 2);
        Assert.Equal((14, 3), (character.Abilities[Wisdom], character.SpellSlots[0][0]));
        Times(character, Wisdom, increase: false, count: 20);
        Assert.Equal((9, 1), (character.Abilities[Wisdom], character.SpellSlots[0][0]));
    }

    // A ranger has two dice of d8 at level 1, each with the fighting classes' bonus.
    [Fact]
    public void TheHitPointsStayBetweenTheDice()
    {
        var character = Human(ClassCombination.Ranger, (CharacterClass.Ranger, 1));
        character.Abilities[Constitution] = 16;

        Times(character, PoolModification.HitPointsField, increase: true, count: 30);
        Assert.Equal((20, 20), (character.MaximumHitPoints, character.CurrentHitPoints));
        Times(character, PoolModification.HitPointsField, increase: false, count: 30);
        Assert.Equal((6, 6), (character.MaximumHitPoints, character.CurrentHitPoints));

        Times(character, Constitution, increase: true, count: 1);
        Assert.Equal(8, character.MaximumHitPoints);
        PoolModification.Finish(character);
        Assert.Equal(2, character.RolledHitPoints);
    }

    [Fact]
    public void ExitPutsEverythingBack()
    {
        var character = Fighter();
        var saved = PoolModification.Snapshot(character);

        Times(character, Strength, increase: true, count: 8);
        Times(character, PoolModification.HitPointsField, increase: true, count: 2);
        PoolModification.Restore(character, saved);

        Assert.Equal((12, 0, 6), (character.Abilities[Strength], character.ExceptionalStrength, character.MaximumHitPoints));
    }
}
