using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class StrengthRecalculationService
{
    public void Recalculate(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var strength = character.Abilities[Ability.Strength];
        var value = strength.Base;
        var exceptional = character.Progression.BaseExceptionalStrength;
        byte candidate = 0;
        byte candidateExceptional = 0;
        byte? overrideValue = null;

        void Clamp()
        {
            if (candidate > value || candidate == 18 && candidateExceptional > exceptional)
            {
                value = candidate;
                exceptional = candidateExceptional;
            }
        }

        foreach (var item in character.Inventory.Where(item => item.Equipped))
        {
            var (special, effect) = EquipmentItemEffect.ReadVariant(item);
            if (special <= 0x80)
                continue;

            switch (special & 0x7F)
            {
                case 3:
                    candidate = 18;
                    candidateExceptional = 100;
                    break;
                case 5:
                    if (effect == 0)
                    {
                        candidate = 18;
                        candidateExceptional = 100;
                    }
                    else if (effect <= 6)
                    {
                        candidate = (byte)(18 + effect);
                    }
                    break;
                case 8 when strength.Base < 18 && effect == (byte)Ability.Strength:
                    candidate = (byte)(strength.Base + 1);
                    candidateExceptional = 0;
                    break;
                case 13:
                    overrideValue = 3;
                    break;
            }
            Clamp();
        }

        var effect38 = character.Effects.FirstOrDefault(effect => effect.Id.ChampionsNumber == 38);
        if (effect38 is not null)
        {
            (candidate, candidateExceptional) = DecodeStrength(effect38.Strength);
            if (value <= 18 && exceptional < 100)
            {
                candidate = unchecked((byte)(value + candidate));
                if (candidate > 18)
                {
                    if (HasWarriorLevel(character.Progression))
                    {
                        candidateExceptional = unchecked((byte)(
                            character.Progression.ExceptionalStrength + (candidate - 18) * 10));
                        if (candidateExceptional > 100)
                            candidateExceptional = 100;
                    }
                    candidate = 18;
                }
            }
            Clamp();
        }

        foreach (var effectId in new byte[] { 113, 12 })
        {
            var effect = character.Effects.FirstOrDefault(effect => effect.Id.ChampionsNumber == effectId);
            if (effect is null)
                continue;

            (candidate, candidateExceptional) = DecodeStrength(effect.Strength);
            Clamp();
        }

        character.Abilities[Ability.Strength] = strength.With(_w => { _w.Current = overrideValue ?? value; });
        character.Progression.ExceptionalStrength = overrideValue.HasValue ? (byte)0 : exceptional;
    }

    private static (byte Strength, byte Exceptional) DecodeStrength(byte encoded)
    {
        var value = encoded & 0x7F;
        return value <= 101
            ? ((byte)18, unchecked((byte)(value - 1)))
            : ((byte)(value - 100), (byte)0);
    }

    private static bool HasWarriorLevel(CharacterProgression progression) =>
        // PORT DEFECT (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        progression.ClassLevels[2] > 0 ||
        progression.ClassLevels[7] > 0 ||
        progression.ClassLevels[4] > 0;
}
