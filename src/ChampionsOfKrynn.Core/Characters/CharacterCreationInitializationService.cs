using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

public static class CharacterCreationInitializationService
{
    public static void ApplyRace(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Appearance.IconSize =
            character.Identity.Race switch
            {
                Race.MountainDwarf or
                    Race.HillDwarf or
                    Race.Kender => 1,
                _ => 2,
            };
        foreach (var effect in RaceEffects(character.Identity.Race))
        {
            AddEffectOnce(character, effect);
        }
    }

    public static void ApplyClass(
        Character character,
        CharacterClass characterClass)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Progression.Experience = 0;
        for (var index = 0; index < 8; index++)
        {
            character.Progression.SetClassLevel(index, 0);
        }

        switch (characterClass)
        {
            case CharacterClass.Cleric:
                SetLevel(character, 0, 1);
                break;
            case CharacterClass.Thief:
                SetLevel(character, 6, 2);
                character.Progression.Experience = 1251;
                break;
            case CharacterClass.Fighter:
                SetLevel(character, 2, 2);
                character.Progression.Experience = 2001;
                break;
            case CharacterClass.Mage:
                SetLevel(character, 5, 2);
                character.Progression.Experience = 5000;
                break;
            case CharacterClass.Ranger:
                SetLevel(character, 4, 2);
                character.Progression.Experience = 2251;
                AddEffectOnce(character, 105);
                break;
            case CharacterClass.Knight:
                SetLevel(character, 7, 1);
                character.Progression.Experience = 2500;
                character.Identity.SetKnightOrder(1);
                break;
            case CharacterClass.ClericFighter:
                SetLevels(character, (0, 1), (2, 1));
                character.Progression.Experience = 2001;
                break;
            case CharacterClass.ClericFighterMage:
                SetLevels(
                    character,
                    (0, 1),
                    (2, 1),
                    (5, 1));
                character.Progression.Experience = 5000;
                break;
            case CharacterClass.ClericRanger:
                SetLevels(character, (0, 1), (4, 1));
                character.Progression.Experience = 2251;
                AddEffectOnce(character, 105);
                break;
            case CharacterClass.ClericMage:
                SetLevels(character, (0, 1), (5, 1));
                character.Progression.Experience = 5000;
                break;
            case CharacterClass.ClericThief:
                SetLevels(character, (0, 1), (6, 1));
                break;
            case CharacterClass.FighterMage:
                SetLevels(character, (2, 1), (5, 1));
                character.Progression.Experience = 5000;
                break;
            case CharacterClass.FighterThief:
                SetLevels(character, (2, 1), (6, 1));
                character.Progression.Experience = 2001;
                break;
            case CharacterClass.FighterMageThief:
                SetLevels(
                    character,
                    (2, 1),
                    (5, 1),
                    (6, 1));
                character.Progression.Experience = 5000;
                break;
            case CharacterClass.MageThief:
                SetLevels(character, (5, 1), (6, 1));
                character.Progression.Experience = 5000;
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(characterClass));
        }
    }

    private static IEnumerable<byte> RaceEffects(Race race) =>
        race switch
        {
            Race.Kender => [92, 94],
            Race.MountainDwarf or Race.HillDwarf =>
                [94, 26, 47],
            Race.SilvanestiElf or Race.QualinestiElf =>
                [95],
            Race.HalfElf => [18],
            _ => [],
        };

    private static void AddEffectOnce(
        Character character,
        byte effect)
    {
        var id = new EffectId(effect);
        if (!character.HasEffect(id))
        {
            character.AddEffect(new(id, 255, 0, 0));
        }
    }

    private static void SetLevel(
        Character character,
        int index,
        sbyte level) =>
        character.Progression.SetClassLevel(index, level);

    private static void SetLevels(
        Character character,
        params (int Index, sbyte Level)[] levels)
    {
        foreach (var (index, level) in levels)
        {
            SetLevel(character, index, level);
        }
    }
}
