using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>Fires one condition of an attack on the session's effect engine, with the attacker as GDVars.curChar.</summary>
internal static class EffectTestRolls
{
    public static int Roll(
        CombatSession session, int condition, CombatantState creature, CombatantState attacker, int roll = 0)
    {
        session.Effects.State.CurrentCreature = attacker;
        session.Effects.CurrentAttackRoll = roll;
        session.Effects.Trigger(condition, creature);
        return session.Effects.CurrentAttackRoll;
    }

    /// <summary>What the attacker's condition 10 adds to its roll against the target.</summary>
    public static int AttackerModifier(CombatSession session, CombatantState attacker, CombatantState target)
    {
        attacker.Target = target;
        return Roll(session, EffectCondition.AttackRollAttacker, attacker, attacker);
    }
}
