using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterCreationService
{
    private readonly CharacterDerivedStatCalculator derivedStats = new();
    private readonly KnightStartingEquipmentService knightEquipment = new();
    private readonly StartingMoneyService startingMoney = new();
    private readonly CharacterTrainingService training = new();

    public Character Create(CharacterCreationRequest request, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(random);
        if (!CharacterRaceClassRules.IsAllowed(
                request.Race,
                request.CharacterClass))
        {
            throw new ArgumentException(
                "The class is not available to the selected race.",
                nameof(request));
        }

        if (request.CharacterClass == CharacterClass.Knight &&
            request.KnightEquipmentFirstItemId is null)
        {
            throw new ArgumentException(
                "Knight creation requires a starting equipment item ID.",
                nameof(request));
        }

        // chargen.pas:306 draws the creature ID before any other roll.
        var creatureId = checked((byte)random.Next(0, 255));
        var character = new Character(
            new(
                request.Id,
                request.Name,
                request.Race,
                request.CharacterClass,
                request.Gender,
                0)
            {
                CreatureId = creatureId,
            },
            new(),
            new());
        character.Progression = new()
        {
            BaseArmorClass = 10,
        };
        CharacterCreationInitializationService.ApplyRace(character);
        CharacterCreationInitializationService.ApplyClass(
            character,
            request.CharacterClass);
        CharacterCreationInitializationService.ApplyDeity(
            character,
            request.Deity);
        CharacterCreationInitializationService.ApplyAlignment(
            character,
            request.Alignment);
        character.Identity.Age = StartingAgeRules.Calculate(
            request.Race,
            request.CharacterClass,
            random);
        Roll(character, random);
        if (request.CharacterClass == CharacterClass.Knight)
        {
            knightEquipment.Initialize(
                character,
                request.KnightEquipmentFirstItemId ??
                    throw new InvalidOperationException(
                        "Knight equipment validation did not run."));
        }

        derivedStats.Recalculate(character);
        CharacterIconRules.SetDefault(character);
        CommitBaseAbilities(character);
        return character;
    }

    // Repeats the "Reroll stats?" pass of chargen.pas:610-808. Only valid for
    // a character returned by Create that has not been saved or played.
    public void Reroll(Character character, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        Roll(character, random);
        derivedStats.Recalculate(character);
        CommitBaseAbilities(character);
    }

    private void Roll(Character character, IRandom random)
    {
        ResetRerolledClassLevels(character);
        StartingAbilityRules.Roll(
            character,
            character.Identity.CharacterClass,
            random);
        CharacterCreationInitializationService.InitializeCombatProfile(
            character);
        startingMoney.Initialize(character, random);
        // chargen.pas:778-780 clears hit points before the first-level roll.
        character.MaximumHitPoints = 0;
        character.CurrentHitPoints = 0;
        CharacterHitPointRules.RollLevelHitPoints(
            character,
            0xFF,
            checked((byte)character.Progression.ClassCount),
            random);
        while (training.Train(
                   character,
                   0xFF,
                   creationMode: true,
                   freeTraining: false,
                   random).Kind == CharacterTrainingResultKind.Trained)
        {
        }
    }

    private static void CommitBaseAbilities(Character character)
    {
        character.Abilities.CommitCurrentToBase();
        character.Progression.BaseExceptionalStrength =
            character.Progression.ExceptionalStrength;
    }

    private static void ResetRerolledClassLevels(Character character)
    {
        for (var classIndex = 0;
             classIndex < character.Progression.ClassLevels.Count;
             classIndex++)
        {
            if (character.Progression.ClassLevels[classIndex] > 0)
            {
                character.Progression.SetClassLevel(classIndex, 1);
            }
        }
    }
}
