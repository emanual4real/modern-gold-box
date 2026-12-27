using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// What the shared <see cref="CharacterSheetPanel"/> shows of a Pool of Radiance character (OVL19.PAS:83-330), with the
/// game's words (POOLVARS.PAS, RaceNames and the tables after it).
/// </summary>
// DECIDED (user, 2026-12-27): DKK's sheet layout, not PoR's.
// Unimplemented: the weapon and armor lines, encumbrance, and the to-hit, damage and movement that items and abilities
// change (RecalcCombatValues); the NPC tag, and every status but Okay.
public static class PoolOfRadianceSheet
{
    public static IReadOnlyList<string> RaceNames { get; } =
        ["Monster", "Dwarf", "Elf", "Gnome", "Half-Elf", "Halfling", "Half-Orc", "Human"];

    public static IReadOnlyList<string> ClassNames { get; } =
    [
        "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Magic-User", "Thief", "Monk", "Cleric/Fighter",
        "Cleric/Fighter/Magic-User", "Cleric/Ranger", "Cleric/Magic-User", "Cleric/Thief", "Fighter/Magic-User",
        "Fighter/Thief", "Fighter/Magic-User/Thief", "Magic-User/Thief"
    ];

    private static readonly string[] AbilityNames = ["STR", "INT", "WIS", "DEX", "CON", "CHA"];
    private static readonly string[] CoinNames = ["Copper", "Silver", "Electrum", "Gold", "Platinum", "Gems", "Jewelry"];

    public static CharacterSheetContents Contents(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return new CharacterSheetContents
        {
            Member = character,
            Status = "Okay",
            Gender = CharacterWords.Genders[(int)character.Sex],
            Age = character.Age,
            Alignment = CharacterWords.Alignments[(int)character.Alignment],
            Race = RaceNames[(int)character.Race],
            ClassLine = ClassNames[(int)character.Classes],
            Levels = string.Join('/', character.ClassLevels.Where(level => level > 0)),
            Experience = 0,
            Abilities = [.. AbilityNames.Select((name, index) => Score(character, name, (Ability)index))],
            Money = [.. CoinNames.Select((name, kind) => new SheetMoney(name, character.Coins[kind]))],
            Encumbrance = 0,
            Thac0 = 60 - character.ToHit,
            Movement = character.Movement,
            Damage = $"1d{character.BaseDamageSides}"
        };
    }

    // OVL19.PAS:267-305.
    private static SheetAbility Score(PoolCharacter character, string name, Ability ability)
    {
        var score = character.Score(ability);
        var percentile = ability == Ability.Strength && score == 18 && character.ExceptionalStrength > 0
            ? CharacterWords.ExceptionalStrength(character.ExceptionalStrength)
            : null;
        return new SheetAbility(name, score, percentile, Changed: false);
    }
}
