using Krynn.Core.Characters;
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
        Assert.Equal(1, character.Runtime.Modified);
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

    [Fact]
    public void AbilityAdjustmentUsesRaceAndClassLimits()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(17, 18);
        character.Abilities[Ability.Intelligence] = new(3, 3);
        var service = new CharacterModificationService();

        Assert.Equal(
            18,
            service.AdjustAbility(
                character,
                Ability.Strength,
                increase: true));
        Assert.Equal(
            3,
            service.AdjustAbility(
                character,
                Ability.Intelligence,
                increase: false));
    }

    [Fact]
    public void StrengthAdjustmentRaisesThenLowersExceptionalStrength()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(18, 18);
        var service = new CharacterModificationService();

        service.AdjustAbility(
            character,
            Ability.Strength,
            increase: true);
        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(1, character.Progression.ExceptionalStrength);

        service.AdjustAbility(
            character,
            Ability.Strength,
            increase: false);
        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(0, character.Progression.ExceptionalStrength);
    }

    [Fact]
    public void ConstitutionAdjustmentReclampsCurrentHitPoints()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Constitution] = new(16, 16);
        character.MaximumHitPoints = 12;
        character.CurrentHitPoints = 12;

        new CharacterModificationService().AdjustAbility(
            character,
            Ability.Constitution,
            increase: false);

        Assert.Equal(11, character.MaximumHitPoints);
        Assert.Equal(11, character.CurrentHitPoints);
    }

    [Fact]
    public void CancelRestoresPascalManagedModificationFields()
    {
        var character = CreateCharacter();
        character.Identity.Rename("Before");
        character.Abilities[Ability.Strength] = new(17, 18);
        character.Progression.ExceptionalStrength = 5;
        var service = new CharacterModificationService();
        var snapshot = service.Capture(character);
        character.Identity.Rename("After");
        character.Abilities[Ability.Strength] = new(17, 15);
        character.Progression.ExceptionalStrength = 2;
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 8;

        service.Cancel(character, snapshot);

        Assert.Equal("Before", character.Identity.Name);
        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(5, character.Progression.ExceptionalStrength);
        Assert.Equal(5, character.MaximumHitPoints);
        Assert.Equal(5, character.CurrentHitPoints);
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
