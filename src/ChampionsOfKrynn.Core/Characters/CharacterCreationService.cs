using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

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

        var character = new Character(
            new(
                request.Id,
                request.Name,
                request.Race,
                request.CharacterClass,
                request.Gender,
                0),
            new(),
            new());
        CharacterCreationInitializationService.ApplyRace(character);
        CharacterCreationInitializationService.ApplyClass(
            character,
            request.CharacterClass);
        ResetRerolledClassLevels(character);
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
        StartingAbilityRules.Roll(
            character,
            request.CharacterClass,
            random);
        CharacterCreationInitializationService.InitializeCombatProfile(
            character);
        startingMoney.Initialize(character, random);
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
        character.Abilities.CommitCurrentToBase();
        character.Progression.BaseExceptionalStrength =
            character.Progression.ExceptionalStrength;
        return character;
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
