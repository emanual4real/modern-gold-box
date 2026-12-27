using Krynn.Core.Characters;
using Krynn.Core.Spells;
using Krynn.Core.Deities;
using ModernGoldBox.Core.Magic;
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

    public static void ApplyDeity(
        Character character,
        sbyte deity)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (character.Progression.ClassLevels[0] <= 0)
        {
            character.Identity.Deity = 0;
            return;
        }

        if (deity is < 1 or > 7)
        {
            throw new ArgumentOutOfRangeException(nameof(deity));
        }

        if (character.Identity.Race is
                Race.MountainDwarf or
                Race.HillDwarf)
        {
            deity = 6;
        }

        character.Identity.Deity = deity;
        switch (deity)
        {
            case 1:
                character.Spells.SetKnown(new(KrynnSpells.ProtectionFromEvilRadiusGift), true);
                break;
            case 2:
                character.Spells.SetKnown(new(KrynnSpells.SilenceRadiusGift), true);
                break;
            case 3:
                character.Spells.SetKnown(new(KrynnSpells.DetectMagicGift), true);
                character.Progression.BaseThac0++;
                break;
            case 4:
                character.Spells.SetKnown(new(KrynnSpells.RemoveCurseGift), true);
                character.Spells.SetKnown(new(KrynnSpells.BlessGift), true);
                character.Spells.SetKnown(new(KrynnSpells.CharmPersonGift), true);
                break;
            case 5:
                character.Spells.SetKnown(new(KrynnSpells.BurningHandsGift), true);
                break;
            case 6 when character.Identity.Race is
                Race.MountainDwarf or Race.HillDwarf:
                character.Progression.BaseThac0++;
                break;
            case 7:
                character.Spells.SetKnown(new(KrynnSpells.CharmPersonGift), true);
                break;
        }
    }

    public static void ApplyAlignment(
        Character character,
        sbyte alignment)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Identity.SetAlignment(alignment);
        if (alignment is 0 or 3 or 6)
        {
            if (character.Progression.Experience == 0 &&
                character.Progression.ClassLevels[0] > 0)
            {
                character.Progression.Experience = 2000;
            }

            if (character.Progression.ClassLevels[5] > 0)
            {
                character.Identity.SetRobeOrder(1);
            }
        }
        else if (alignment is 1 or 4 or 7)
        {
            if (character.Progression.Experience == 0 &&
                character.Progression.ClassLevels[0] > 0)
            {
                character.Progression.Experience = 1500;
            }

            if (character.Progression.ClassLevels[5] > 0)
            {
                character.Identity.SetRobeOrder(2);
            }
        }
    }

    public static void InitializeCombatProfile(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Progression.BaseExceptionalStrength =
            character.Progression.ExceptionalStrength;
        character.Progression.UsesStrength = true;
        character.Progression.MovementBase = 12;
        character.Progression.RolledHitPoints = 0;
        character.Runtime.Attacks = 2;
        // chargen.pas:732-733 unarmedRolls[1]/unarmedDice[1]: Pascal
        // phase 1 is runtime index 0.
        character.Runtime.SetUnarmedProfile(0, 1, 2, 0);
        character.Runtime.SetCurrentProfile(0, 2, 1, 2, 0);
        if (character.Progression.ClassLevels[0] > 0)
        {
            foreach (byte spell in new byte[] { 1, 3, 5, 6, 8 })
            {
                character.Spells.SetKnown(SpellId.FromChampions(spell), true);
            }
        }

        if (character.Progression.ClassLevels[5] > 0)
        {
            foreach (byte spell in new byte[] { 11, 18, 12, 15, 21 })
            {
                character.Spells.SetKnown(SpellId.FromChampions(spell), true);
            }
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
        var id = EffectId.FromChampions(effect);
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
