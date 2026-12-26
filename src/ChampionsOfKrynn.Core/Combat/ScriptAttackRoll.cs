using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>fxengine.pas:547-560 the attack roll a script makes against a party member, with no attacker.</summary>
public static class ScriptAttackRoll
{
    public static bool Roll(
        IRandom random,
        CombatantState defender,
        byte sixtyMinusThac0)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(defender);
        var roll = random.Next(1, 20);
        if (roll == 1)
        {
            return false;
        }

        var adjustedRoll = ApplyEffectsWithoutAttacker(defender, roll == 20 ? 100 : roll);
        // fxengine.pas:557: strictly above the stored acCur[0], which is
        // 60 - the decoded FrontArmorClass.
        return adjustedRoll >= 0 &&
            adjustedRoll + sixtyMinusThac0 >
            60 - defender.FrontArmorClass;
    }

    /// <summary>
    /// The defender's condition 16 (25 Invisible, 37 Blinking, 47 and 89 Displaced, fxengine.pas:437-439) on a roll with no attacker.
    /// Scripts make these outside a fight, where there is no fight to run the effect engine.
    /// </summary>
    // PORT DEFECT (effhndlr.pas:985-992, 1275): Invisible and EffDwarfGiantDefense read GDVars.curChar, the party member current in the
    // script's context (eclvm.pas:1555). The port does not track it here, so effect 47 never lowers this roll and nobody sees invisible.
    private static int ApplyEffectsWithoutAttacker(CombatantState defender, int roll)
    {
        var character = defender.Character;
        if (character.HasEffect(KnownEffectIds.Invisibility))
        {
            roll -= 4;
        }

        if (character.HasEffect(KnownEffectIds.Blinking) && unchecked((byte)defender.Initiative) == 0)
        {
            roll = -1;
        }

        if (character.HasEffect(KnownEffectIds.Displaced) &&
            roll != 0 &&
            character.TryMarkEffectStrengthBit(KnownEffectIds.Displaced, 0x10))
        {
            roll = -1;
        }

        return roll;
    }
}
