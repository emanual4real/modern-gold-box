using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Core.Characters;

public static class CharacterRaceClassRules
{
    private static readonly CharacterClass[][] Choices =
    [
        [
            CharacterClass.Cleric, CharacterClass.Fighter,
            CharacterClass.Mage, CharacterClass.Ranger,
            CharacterClass.ClericFighter,
            CharacterClass.ClericFighterMage,
            CharacterClass.ClericRanger,
            CharacterClass.ClericMage,
            CharacterClass.FighterMage,
        ],
        [
            CharacterClass.Cleric, CharacterClass.Fighter,
            CharacterClass.Mage, CharacterClass.Thief,
            CharacterClass.Ranger, CharacterClass.ClericFighter,
            CharacterClass.ClericRanger,
            CharacterClass.ClericFighterMage,
            CharacterClass.ClericMage,
            CharacterClass.FighterMage,
            CharacterClass.FighterThief,
            CharacterClass.FighterMageThief,
            CharacterClass.MageThief,
        ],
        [
            CharacterClass.Cleric, CharacterClass.Fighter,
            CharacterClass.Mage, CharacterClass.Thief,
            CharacterClass.Ranger, CharacterClass.Knight,
            CharacterClass.ClericFighter,
            CharacterClass.ClericRanger,
            CharacterClass.ClericFighterMage,
            CharacterClass.ClericMage,
            CharacterClass.FighterMage,
            CharacterClass.FighterThief,
            CharacterClass.FighterMageThief,
            CharacterClass.MageThief,
        ],
        [
            CharacterClass.Cleric, CharacterClass.Fighter,
            CharacterClass.Thief, CharacterClass.ClericFighter,
            CharacterClass.ClericThief,
            CharacterClass.FighterThief,
        ],
        [
            CharacterClass.Cleric, CharacterClass.Fighter,
            CharacterClass.Thief, CharacterClass.Ranger,
            CharacterClass.ClericFighter,
            CharacterClass.ClericRanger,
            CharacterClass.ClericThief,
            CharacterClass.FighterThief,
        ],
        [
            CharacterClass.Cleric, CharacterClass.Fighter,
            CharacterClass.Thief, CharacterClass.Ranger,
            CharacterClass.ClericFighter,
            CharacterClass.ClericRanger,
            CharacterClass.ClericThief,
            CharacterClass.FighterThief,
        ],
        [
            CharacterClass.Cleric, CharacterClass.Fighter,
            CharacterClass.Mage, CharacterClass.Thief,
            CharacterClass.Ranger, CharacterClass.Knight,
        ],
    ];

    public static IReadOnlyList<CharacterClass> For(Race race)
    {
        if (race is < Race.SilvanestiElf or > Race.Human)
        {
            throw new ArgumentOutOfRangeException(nameof(race));
        }

        return Choices[(int)race];
    }

    public static bool IsAllowed(
        Race race,
        CharacterClass characterClass) =>
        For(race).Contains(characterClass);
}
