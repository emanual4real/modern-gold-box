using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class CombatActionPolicy
{
    private static readonly IReadOnlySet<byte> HelplessEffects =
        new HashSet<byte> { 31, 51, 52, 53 };

    public static bool IsHelpless(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return combatant.Character.Effects.Any(effect =>
            HelplessEffects.Contains(effect.Id.Value));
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
        !combatant.Character.HasEffect(new(21));

    public static bool CanUseItem(CombatantState combatant) =>
        combatant.IsInPlay &&
        combatant.ItemUseAllowed &&
        !IsHelpless(combatant) &&
        !combatant.Character.HasEffect(new(21));

    public static bool CanGuard(CombatantState combatant) =>
        combatant.IsInPlay &&
        !IsHelpless(combatant) &&
        !combatant.Turned;
}
