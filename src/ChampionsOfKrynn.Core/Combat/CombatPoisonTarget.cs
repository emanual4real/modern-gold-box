using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// effhndlr.pas:1412-1428 PoisonTarget, shared by the weapon effects
/// (EffPoisonAttack 0, EffWeakPoisonAttack 4, EffStrongPoisonAttack -2,
/// EffSlightPoisonAttack 1; effhndlr.pas:1430-1437, 1870-1878) and the
/// Poison spell (magic.pas:2037).
/// </summary>
internal static class CombatPoisonTarget
{
    /// <summary>
    /// PoisonTarget with the attacking creature's combat target. Effect 116
    /// (Poison Resistance) on the target sets a negative saveMod to 0 and
    /// adds its strength to any other. If the type-0 save fails, the
    /// target "is Poisoned" (PrintCreatureMessage with no pause, then
    /// PauseOnly), gets effect 55 for 0 minutes at strength 255 with
    /// onRemove False (AddEffect, so no handler and no condition 9), and
    /// KillCreature(Dead, 'is killed') runs.
    /// </summary>
    /// <param name="target">
    /// The attacker's combat target (effhndlr.pas:1418). The weapon path
    /// passes the defender: MakeAttack sets the attacker's combat target
    /// to it (cbtacts.pas:913) before RollAttacks.
    /// </param>
    /// <param name="attacker">
    /// The opposing creature for the save. The source reads curChar,
    /// which is the attacker in both callers (cbtacts.pas:922-923 for the
    /// weapon path; the caster for the spell).
    /// </param>
    /// <returns>True when the target failed the save.</returns>
    /// <remarks>
    /// The source does not check whether the target is already poisoned
    /// and does not end its actions: a target kept alive by Slow Poison
    /// (effect 22) still rolls and, on a failed save, is killed.
    /// </remarks>
    internal static bool Apply(
        CombatSession session,
        SavingThrowService savingThrows,
        CombatantState attacker,
        CombatantState target,
        sbyte saveModifier)
    {
        // effhndlr.pas:1419-1423: HasEffect finds the first node. saveMod
        // is a ShortInt; Inc with a Byte strength wraps.
        // SOURCE DEFECT (effhndlr.pas:1423): a strength that takes saveMod
        // past 127 wraps negative, and fxengine.pas:607 adds it to the Byte
        // saveRoll, so a strong enough Poison Resistance lowers the save
        // (4 + 250 is -2) instead of raising it. Kept.
        var modifier = saveModifier;
        var resistance = target.Character.Effects.FirstOrDefault(
            effect => effect.Id == KnownEffectIds.PoisonResistance);
        if (resistance is not null)
        {
            modifier = modifier < 0
                ? (sbyte)0
                : unchecked((sbyte)(modifier + resistance.Strength));
        }

        // effhndlr.pas:1424: RollSavingThrow(other, 0, saveMod). curChar,
        // the attacker, is the opposing creature.
        if (savingThrows.Roll(
                target.Character,
                0,
                modifier,
                attacker.Character).Saved)
        {
            return false;
        }

        // effhndlr.pas:1425-1426.
        session.RecordEvent(new CombatCreatureMessageEvent(
            target.Character.Identity.Id,
            "is Poisoned"));
        session.RecordEvent(new CombatPauseEvent());
        // effhndlr.pas:1427: AddEffect(other, POISONED, 0, 255, False).
        target.Character.AddEffect(new(
            KnownEffectIds.Poisoned,
            0,
            255,
            0));
        // effhndlr.pas:1428.
        session.KillCreature(target, CreatureStatus.Dead, "is killed");
        return true;
    }
}
