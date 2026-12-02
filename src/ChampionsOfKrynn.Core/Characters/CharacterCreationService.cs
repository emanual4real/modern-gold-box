using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterCreationService
{
    private readonly CharacterDerivedStatCalculator derivedStats = new();
    private readonly StartingMoneyService startingMoney = new();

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
        derivedStats.Recalculate(character);
        CharacterIconRules.SetDefault(character);
        return character;
    }
}
