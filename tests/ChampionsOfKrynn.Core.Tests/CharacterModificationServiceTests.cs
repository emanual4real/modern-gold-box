using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterModificationServiceTests
{
    [Fact]
    public void RequiresStartingExperienceAndNoDualClassThreshold()
    {
        var character = CreateCharacter();

        var service = new CharacterModificationService();
        Assert.True(service.CanModify(character));

        character.Progression.DualClassThreshold = 1;
        Assert.False(service.CanModify(character));

        character.Progression.DualClassThreshold = 0;
        character.Progression.Experience = 12345;
        Assert.False(service.CanModify(character));
    }

    [Fact]
    public void ClampsMaximumHitPointsToPascalBounds()
    {
        var character = CreateCharacter();
        var service = new CharacterModificationService();

        Assert.Equal(12, service.SetMaximumHitPoints(character, 255));
        Assert.Equal(12, character.CurrentHitPoints);
        Assert.Equal(3, service.SetMaximumHitPoints(character, 0));
    }

    [Fact]
    public void FinalizeRecalculatesRolledHitPointsAndBases()
    {
        var character = CreateCharacter();
        character.MaximumHitPoints = 5;
        character.CurrentHitPoints = 5;
        character.Abilities[Ability.Strength] = new(17, 18);
        character.Progression.ExceptionalStrength = 42;

        new CharacterModificationService().Finalize(character);

        Assert.Equal(18, character.Abilities[Ability.Strength].Base);
        Assert.Equal(
            42,
            character.Progression.BaseExceptionalStrength);
        Assert.Equal(3, character.Progression.RolledHitPoints);
    }

    [Fact]
    public void FinalizeRejectsIneligibleCharacter()
    {
        var character = CreateCharacter();
        character.Progression.Experience = 10000;

        Assert.Throws<InvalidOperationException>(
            () => new CharacterModificationService().Finalize(
                character));
    }

    private static Character CreateCharacter()
    {
        var character = new Character(
            new(
                new(1),
                "Editable",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            MaximumHitPoints = 5,
            CurrentHitPoints = 5,
            Status = CreatureStatus.Okay,
        };
        character.Progression.Experience = 2001;
        character.Progression.SetClassLevel(2, 1);
        character.Abilities[Ability.Constitution] = new(16, 16);
        return character;
    }
}
