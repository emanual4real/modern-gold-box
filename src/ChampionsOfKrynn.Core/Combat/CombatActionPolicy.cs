namespace ChampionsOfKrynn.Core.Combat;

public static class CombatActionPolicy
{
    public static bool IsHelpless(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return combatant.Character.IsHelpless();
    }

    public static bool CanMove(CombatantState combatant) =>
        combatant.IsInPlay &&
        !IsHelpless(combatant) &&
        combatant.Movement > 0;

    public static bool CanAttack(CombatantState combatant) =>
        combatant.IsInPlay &&
        !IsHelpless(combatant);

    // combat.pas:340 and combatai.pas:267 read only castOk, combatai.pas:219
    // only itemUseAllowed. Silence (effect 21) does not gate either
    // directly: EffSilence (effhndlr.pas:916-922) clears both flags when
    // condition 15 runs it at the creature's turn start, so a silenced
    // creature still casts until then.
    public static bool CanCast(CombatantState combatant) =>
        combatant.IsInPlay &&
        combatant.CanCast &&
        !IsHelpless(combatant);

    public static bool CanUseItem(CombatantState combatant) =>
        combatant.IsInPlay &&
        combatant.ItemUseAllowed &&
        !IsHelpless(combatant);

    public static bool CanGuard(CombatantState combatant) =>
        combatant.IsInPlay &&
        !IsHelpless(combatant) &&
        !combatant.Turned;
}
