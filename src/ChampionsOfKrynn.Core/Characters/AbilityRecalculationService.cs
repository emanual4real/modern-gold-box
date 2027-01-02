using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class AbilityRecalculationService
{
    public void Recalculate(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        new StrengthRecalculationService().Recalculate(character);
        RecalculateConstitution(character);
        RecalculateIntelligence(character);
        RecalculateWisdom(character);
        RecalculateDexterity(character);
        RecalculateCharisma(character);
    }

    public void Recalculate(Character character, Ability ability)
    {
        ArgumentNullException.ThrowIfNull(character);
        switch (ability)
        {
            case Ability.Strength:
                new StrengthRecalculationService().Recalculate(character);
                break;
            case Ability.Intelligence:
                RecalculateIntelligence(character);
                break;
            case Ability.Wisdom:
                RecalculateWisdom(character);
                break;
            case Ability.Dexterity:
                RecalculateDexterity(character);
                break;
            case Ability.Constitution:
                RecalculateConstitution(character);
                break;
            case Ability.Charisma:
                RecalculateCharisma(character);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(ability));
        }
    }

    private static void RecalculateConstitution(Character character)
    {
        var baseValue = character.Abilities[Ability.Constitution].Base;
        var value = baseValue;

        foreach (var item in character.Inventory.Where(item => item.Equipped))
        {
            var (special, effect) = EquipmentItemEffect.ReadVariant(item);
            if (special <= 0x80)
            {
                continue;
            }

            switch (special & 0x7F)
            {
                case 6:
                    value = unchecked((byte)(value + 1));
                    break;
                case 8 when baseValue < 18 && effect == (byte)Ability.Constitution:
                    value = unchecked((byte)(value + 1));
                    break;
            }
        }

        var oldMaximum = character.MaximumHitPoints;
        character.MaximumHitPoints = character.Progression.RolledHitPoints;
        byte accumulator = 0;
        var countedClasses = 0;

        void StatBonus(int classIndex, int level)
        {
            if (level <= 0)
            {
                return;
            }

            if (CharacterHitPointRules.HitDiceLimitForClass(classIndex) <= level)
            {
                level = CharacterHitPointRules.HitDiceLimitForClass(classIndex) - 1;
            }

            // DECIDED (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
            if (classIndex == 4)
            {
                level++;
            }

            if (classIndex is 2 or 4 or 7)
            {
                var bonus = value switch
                {
                    >= 15 and <= 19 => (value - 14) * level,
                    20 => level * 5,
                    >= 21 and <= 23 => level * 6,
                    24 or 25 => level * 7,
                    _ => 0,
                };
                accumulator = unchecked((byte)(accumulator + bonus));
            }
            else
            {
                var bonus = value > 15
                    ? level * 2
                    : value == 15 ? level : 0;
                accumulator = unchecked((byte)(accumulator + bonus));
            }
        }

        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            var level = character.Progression.ClassLevels[classIndex];
            if (level <= 0)
            {
                continue;
            }

            countedClasses++;
            if (CharacterHitPointRules.HitDiceLimitForClass(classIndex) < level)
            {
                level = (sbyte)CharacterHitPointRules.HitDiceLimitForClass(classIndex);
            }

            StatBonus(classIndex, level);
        }

        if (countedClasses > 0)
        {
            character.MaximumHitPoints =
                unchecked((byte)(character.MaximumHitPoints +
                                 accumulator / countedClasses));
        }

        if (character.MaximumHitPoints > oldMaximum)
        {
            character.CurrentHitPoints = unchecked((byte)(
                character.CurrentHitPoints +
                (character.MaximumHitPoints - oldMaximum)));
        }
        else if (character.MaximumHitPoints < oldMaximum)
        {
            var loss = oldMaximum - character.MaximumHitPoints;
            character.CurrentHitPoints = character.CurrentHitPoints > loss
                ? unchecked((byte)(character.CurrentHitPoints - loss))
                : (byte)0;
        }

        character.Abilities[Ability.Constitution] =
            character.Abilities[Ability.Constitution].With(_w => { _w.Current = value; });

        if (value >= 20)
        {
            var effect = new EffectId(EffectKind.ConstitutionRegeneration);
            if (!character.Effects.Any(candidate => candidate.Id == effect))
            {
                character.AddEffect(new(effect, 60, 255, 1));
            }
        }
        else
        {
            character.RemoveEffect(new EffectId(EffectKind.ConstitutionRegeneration));
        }
    }

    // DECIDED (user, 2027-01-02): fxengine.pas:960-961 write no Intelligence, so items never change it; here they do.
    private static void RecalculateIntelligence(Character character)
    {
        var baseValue = character.Abilities[Ability.Intelligence].Base;
        var value = baseValue;
        byte? overrideValue = null;

        foreach (var item in character.Inventory.Where(item => item.Equipped))
        {
            var (special, effect) = EquipmentItemEffect.ReadVariant(item);
            if (special <= 0x80)
            {
                continue;
            }

            switch (special & 0x7F)
            {
                case 8 when baseValue < 18 && effect == (byte)Ability.Intelligence:
                    value = unchecked((byte)(value + 1));
                    break;
                case 12:
                    overrideValue = 7;
                    break;
                case 13:
                    overrideValue = 3;
                    break;
            }
        }

        if (character.HasEffect(KnownEffectIds.Feebleminded))
        {
            overrideValue = 3;
        }

        character.Abilities[Ability.Intelligence] =
            character.Abilities[Ability.Intelligence].With(_w => {
                _w.Current = overrideValue ?? value;
             });
    }

    // DECIDED (user, 2027-01-02): fxengine.pas:960-961 write no Wisdom, so items never change it; here they do.
    private static void RecalculateWisdom(Character character)
    {
        var baseValue = character.Abilities[Ability.Wisdom].Base;
        var value = baseValue;

        foreach (var item in character.Inventory.Where(item => item.Equipped))
        {
            var (special, effect) = EquipmentItemEffect.ReadVariant(item);
            if (special <= 0x80)
            {
                continue;
            }

            if ((special & 0x7F) == 8 &&
                baseValue < 18 &&
                effect == (byte)Ability.Wisdom)
            {
                value = unchecked((byte)(value + 1));
            }
        }

        // DECIDED (user, 2026-12-25): DQK fxcore.c:850-855, Feeblemind holds Intelligence and Wisdom at 3.
        if (character.HasEffect(KnownEffectIds.Feebleminded))
        {
            value = 3;
        }

        character.Abilities[Ability.Wisdom] =
            character.Abilities[Ability.Wisdom].With(_w => { _w.Current = value; });
    }

    private static void RecalculateDexterity(Character character)
    {
        var baseValue = character.Abilities[Ability.Dexterity].Base;
        var value = baseValue;
        byte? overrideValue = null;

        foreach (var item in character.Inventory.Where(item => item.Equipped))
        {
            var (special, effect) = EquipmentItemEffect.ReadVariant(item);
            if (special <= 0x80)
            {
                continue;
            }

            switch (special & 0x7F)
            {
                case 2:
                    value = unchecked((byte)(baseValue switch
                    {
                        <= 6 => value + 4,
                        <= 13 => value + 2,
                        _ => value + 1,
                    }));
                    break;
                case 8 when baseValue < 18 &&
                            effect == (byte)Ability.Dexterity:
                    value = unchecked((byte)(value + 1));
                    break;
                case 10:
                    value = unchecked((byte)(value - 2));
                    break;
            }
        }

        character.Abilities[Ability.Dexterity] =
            character.Abilities[Ability.Dexterity].With(_w => {
                _w.Current = overrideValue ?? value;
             });
    }

    private static void RecalculateCharisma(Character character)
    {
        var baseValue = character.Abilities[Ability.Charisma].Base;
        var value = baseValue;

        foreach (var item in character.Inventory.Where(item => item.Equipped))
        {
            var (special, effect) = EquipmentItemEffect.ReadVariant(item);
            if (special <= 0x80)
            {
                continue;
            }

            switch (special & 0x7F)
            {
                case 6:
                    value = unchecked((byte)(value - 1));
                    break;
                case 8 when baseValue < 18 &&
                            effect == (byte)Ability.Charisma:
                    value = unchecked((byte)(value + 1));
                    break;
            }
        }

        var friends = character.Effects.FirstOrDefault(
            effect => effect.Id.ChampionsNumber == 14);
        if (friends is not null)
        {
            value = unchecked((byte)(value + friends.Strength));
        }

        character.Abilities[Ability.Charisma] =
            character.Abilities[Ability.Charisma].With(_w => { _w.Current = value; });
    }
}
