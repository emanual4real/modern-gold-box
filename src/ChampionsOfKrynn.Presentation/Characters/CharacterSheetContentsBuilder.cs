using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>Makes the shared sheet's contents (<see cref="CharacterSheetContents"/>) from CoK's sheet model.</summary>
public static class CharacterSheetContentsBuilder
{
    /// <param name="character">The character, for the name color's rules.</param>
    /// <param name="sheet">What <see cref="CharacterSheetBuilder"/> made of the character.</param>
    /// <param name="includeMoney">False while another menu draws in the money box.</param>
    /// <param name="enemy">True for an enemy in a fight, whose name is yellow.</param>
    public static CharacterSheetContents Build(
        Character character, CharacterSheetView sheet, bool includeMoney = true, bool enemy = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(sheet);
        return new CharacterSheetContents
        {
            Member = new SheetMember(character, sheet, enemy),
            Status = sheet.Status,
            Gender = sheet.Gender,
            Age = sheet.Age,
            Alignment = sheet.Alignment,
            Race = sheet.Race,
            ClassLine = sheet.CharacterClass,
            Levels = sheet.Levels,
            Experience = sheet.Experience,
            Abilities = sheet.Abilities
                .Select(ability => new SheetAbility(
                    ability.Ability.ToString()[..3].ToUpperInvariant() + " ",
                    ability.Current,
                    ability.Ability == Ability.Strength && ability.Current == 18 && ability.ExceptionalStrength > 0
                        ? ability.ExceptionalStrengthText
                        : null,
                    ability.Modified || ability.ModifiedExceptionalStrength))
                .ToArray(),
            Money = includeMoney ? sheet.Money.Select(money => new SheetMoney(money.Type.ToString(), money.Amount)).ToArray() : [],
            Encumbrance = sheet.Encumbrance,
            Thac0 = sheet.Thac0,
            Movement = sheet.Movement,
            Damage = sheet.Damage,
            Weapon = sheet.WeaponName,
            Armor = sheet.ArmorName,
        };
    }

    private sealed class SheetMember(Character character, CharacterSheetView sheet, bool enemy) : IPartyMember
    {
        public string Name => sheet.Name;
        public bool InPlay => character.InPlay;
        public bool ReadyToTrain => CharacterTrainingService.IsReadyToTrain(character);
        public bool IsOpponent => enemy;
        public int CurrentHitPoints => sheet.CurrentHitPoints;
        public int MaximumHitPoints => sheet.MaximumHitPoints;
        public int ArmorClass => sheet.ArmorClass;
    }
}
