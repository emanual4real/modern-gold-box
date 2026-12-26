using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// fxengine.pas:RecalcAbility (805-1002, DKK): works one ability's current value out again from its base, the readied items that
/// change it and the effects on the creature; Constitution also re-works the maximum hit points and the regeneration effect.
/// </summary>
// SOURCE DEFECT (C# requirement): fxengine.pas:972 divides the accumulated Constitution bonus by the number of classes with
// levels, which is 0 for a creature with none (a runtime error in Pascal). The bonus is 0 then.
// SOURCE DEFECT: fxengine.pas:858-885 the strength candidate is not reset between the items, so a Strength item whose code gives
// no candidate (or a Potion of strength of an unknown kind) clamps in the candidate left by the previous item. Kept.
// SOURCE DEFECT: fxengine.pas:990-991 store nothing for Intelligence or Wisdom, although items raise them above, so those never change.
// SOURCE DEFECT: fxengine.pas:986-988 and effhndlr.pas:1192-1197 removing Constitution regeneration (a Constitution below 20) runs its handler,
// which ignores that it is being removed and adds the effect again (unless the effect lock is set). Kept.
internal static class AbilityRecalculator
{
    private const byte StrengthEffect = 38;
    private const byte Enlarge = 12;
    private const byte Friends = 14;
    private const byte ConstitutionRegeneration = 62;
    private const byte FrostGiantStrength = 113;
    private const int Strength = 0;
    private const int Intelligence = 1;
    private const int Wisdom = 2;
    private const int Dexterity = 3;
    private const int Constitution = 4;
    private const int Charisma = 5;
    private const int Fighter = 2;
    private const int Paladin = 3;
    private const int Ranger = 4;
    private const int Knight = 7;

    public static void Recalc(EffectEngine engine, RoundCreature creature, int stat)
    {
        var character = creature.Character;
        byte accumulated = 0;
        byte candidateBase = 0;
        byte candidateExceptional = 0;
        byte overrideValue = 255;
        var bestBase = character.Abilities[stat].Base;
        var bestExceptional = character.BaseExceptionalStrength;
        int Base(int ability) => character.Abilities[ability].Base;

        // StrClamp (823-830).
        void StrClamp()
        {
            if (candidateBase > bestBase || (candidateBase == 18 && candidateExceptional > bestExceptional))
            {
                bestBase = candidateBase;
                bestExceptional = candidateExceptional;
            }
        }

        unchecked
        {
            foreach (var item in character.Items)
            {
                if (item.Special <= 0x80 || !item.Equipped)
                {
                    continue;
                }

                var code = item.Special & 0x7F;
                switch (stat)
                {
                    case Strength:
                        switch (code)
                        {
                            case 3:
                                candidateBase = 18;
                                candidateExceptional = 100;
                                break;
                            case 5:
                                switch (item.Effect)
                                {
                                    case 0:
                                        candidateBase = 18;
                                        candidateExceptional = 100;
                                        break;
                                    case >= 1 and <= 6:
                                        candidateBase = (byte)(18 + item.Effect);
                                        break;
                                }

                                break;
                            case 8 when Base(Strength) < 18 && item.Effect == Strength:
                                candidateBase = (byte)(Base(Strength) + 1);
                                candidateExceptional = 0;
                                break;
                            case 13:
                                overrideValue = 3;
                                break;
                        }

                        StrClamp();
                        break;
                    case Constitution:
                        if (code == 6 || (code == 8 && Base(Constitution) < 18 && item.Effect == Constitution))
                        {
                            bestBase++;
                        }

                        break;
                    case Intelligence:
                        if (code == 8 && Base(Intelligence) < 18 && item.Effect == Intelligence)
                        {
                            bestBase++;
                        }
                        else if (code == 12)
                        {
                            overrideValue = 7;
                        }
                        else if (code == 13)
                        {
                            overrideValue = 3;
                        }

                        break;
                    case Wisdom:
                        if (code == 8 && item.Effect == Wisdom && Base(Wisdom) < 18)
                        {
                            bestBase++;
                        }

                        break;
                    case Dexterity:
                        if (code == 2)
                        {
                            bestBase += Base(Dexterity) switch { <= 6 => (byte)4, <= 13 => (byte)2, _ => (byte)1 };
                        }
                        else if (code == 8 && Base(Dexterity) < 18 && item.Effect == Dexterity)
                        {
                            bestBase++;
                        }
                        else if (code == 10)
                        {
                            bestBase -= 2;
                        }

                        break;
                    case Charisma:
                        if (code == 6)
                        {
                            bestBase--;
                        }
                        else if (code == 8 && Base(Charisma) < 18 && item.Effect == Charisma)
                        {
                            bestBase++;
                        }

                        break;
                }
            }

            // DECIDED (user, 2026-12-25): DQK fxcore.c:850-855, Feeblemind (61) holds Intelligence and Wisdom at 3.
            if (stat is Intelligence or Wisdom && CharacterRules.HasEffect(character, 61) is not null)
            {
                bestBase = 3;
                overrideValue = 3;
            }

            var abilities = character.Abilities.ToArray();
            switch (stat)
            {
                case Strength:
                    var exceptional = character.ExceptionalStrength;
                    if (AbilityEffect(character, StrengthEffect) is { } strength)
                    {
                        (candidateBase, candidateExceptional) = StrengthRules.FromEffectStrength(strength.Strength);
                        if (bestBase <= 18 && bestExceptional < 100)
                        {
                            candidateBase = (byte)(bestBase + candidateBase);
                            if (candidateBase > 18)
                            {
                                var levels = character.Progression.ClassLevels;
                                if (levels[Fighter] > 0 || levels[Paladin] > 0 || levels[Knight] > 0 || levels[Ranger] > 0)
                                {
                                    candidateExceptional = (byte)(exceptional + (candidateBase - 18) * 10);
                                    if (candidateExceptional > 100)
                                    {
                                        candidateExceptional = 100;
                                    }
                                }

                                candidateBase = 18;
                            }
                        }

                        StrClamp();
                    }

                    foreach (var id in new[] { FrostGiantStrength, Enlarge })
                    {
                        if (AbilityEffect(character, id) is { } node)
                        {
                            (candidateBase, candidateExceptional) = StrengthRules.FromEffectStrength(node.Strength);
                            StrClamp();
                        }
                    }

                    abilities[Strength] = abilities[Strength].With(_w => { _w.Current = overrideValue != 255 ? overrideValue : bestBase; });
                    creature.Character.Abilities = abilities;
                    creature.Character.ExceptionalStrength = overrideValue != 255 ? (byte)0 : bestExceptional;
                    break;
                case Constitution:
                    byte factorCount = 0;
                    var oldMaximum = character.HitPoints.Maximum;
                    var hit = character.HitPoints.With(_w => { _w.Maximum = character.HitPoints.BaseMaximum; });
                    for (var index = 0; index < 8; index++)
                    {
                        var factor = (byte)character.Progression.ClassLevels[index];
                        if (factor > 0)
                        {
                            factorCount++;
                        }

                        if (ClassTables.FirstFixedHpLevel[index] < factor)
                        {
                            factor = ClassTables.FirstFixedHpLevel[index];
                        }

                        if (factor > 0)
                        {
                            accumulated = (byte)(accumulated + StatBonus(index, factor, bestBase));
                        }
                    }

                    accumulated = factorCount == 0 ? (byte)0 : (byte)(accumulated / factorCount);
                    hit = hit.With(_w => { _w.Maximum = (byte)(hit.Maximum + accumulated); });
                    if (hit.Maximum > oldMaximum)
                    {
                        hit = hit.With(_w => { _w.Current = (byte)(hit.Current + hit.Maximum - oldMaximum); });
                    }
                    else if (hit.Maximum < oldMaximum)
                    {
                        hit = hit.With(_w => {
                            _w.Current = hit.Current > oldMaximum - hit.Maximum ? (byte)(hit.Current - (oldMaximum - hit.Maximum)) : (byte)0;
                         });
                    }

                    abilities[Constitution] = abilities[Constitution].With(_w => { _w.Current = bestBase; });
                    creature.Character.Abilities = abilities;
                    creature.Character.HitPoints = hit;
                    if (bestBase >= 20)
                    {
                        if (EffectEngine.Find(creature, ConstitutionRegeneration) is null)
                        {
                            EffectEngine.AddEffect(creature, ConstitutionRegeneration, 60, 255, true);
                        }
                    }
                    else
                    {
                        engine.RemoveEffect(creature, ConstitutionRegeneration);
                    }

                    break;
                case Dexterity:
                    abilities[Dexterity] = abilities[Dexterity].With(_w => { _w.Current = overrideValue != 255 ? overrideValue : bestBase; });
                    creature.Character.Abilities = abilities;
                    break;
                case Charisma:
                    if (AbilityEffect(character, Friends) is { } friends)
                    {
                        bestBase += friends.Strength;
                    }

                    abilities[Charisma] = abilities[Charisma].With(_w => { _w.Current = bestBase; });
                    creature.Character.Abilities = abilities;
                    break;
            }
        }
    }

    private static Effect? AbilityEffect(DeathKnightsCharacter character, byte id) => character.Effects.FirstOrDefault(effect => effect.Id == id);

    // StatBonus (832-852): a class's Constitution hit-point bonus for its levels (capped below the fixed-gain level; a ranger counts one more).
    private static byte StatBonus(int targetClass, byte factor, byte bestBase)
    {
        unchecked
        {
            if (ClassTables.FirstFixedHpLevel[targetClass] <= factor)
            {
                factor = (byte)(ClassTables.FirstFixedHpLevel[targetClass] - 1);
            }

            if (targetClass == Ranger)
            {
                factor++;
            }

            if (targetClass is Fighter or Ranger or Paladin or Knight)
            {
                return bestBase switch
                {
                    >= 15 and <= 19 => (byte)((bestBase - 14) * factor),
                    20 => (byte)(factor * 5),
                    >= 21 and <= 23 => (byte)(factor * 6),
                    24 or 25 => (byte)(factor * 7),
                    _ => 0,
                };
            }

            return bestBase > 15 ? (byte)(factor * 2) : bestBase == 15 ? factor : (byte)0;
        }
    }
}
