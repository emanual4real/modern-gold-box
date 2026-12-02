using ChampionsOfKrynn.Core.Magic;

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

    public static bool CanCast(CombatantState combatant) =>
        combatant.IsInPlay &&
        combatant.CanCast &&
        !IsHelpless(combatant) &&
        !combatant.Character.HasEffect(KnownEffectIds.Silence);

    public static bool CanUseItem(CombatantState combatant) =>
        combatant.IsInPlay &&
        combatant.ItemUseAllowed &&
        !IsHelpless(combatant) &&
        !combatant.Character.HasEffect(KnownEffectIds.Silence);

    public static bool CanGuard(CombatantState combatant) =>
        combatant.IsInPlay &&
        !IsHelpless(combatant) &&
        !combatant.Turned;
}
