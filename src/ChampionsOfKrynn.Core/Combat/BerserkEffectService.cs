using Krynn.Core.Combat;
namespace ChampionsOfKrynn.Core.Combat;

public static class BerserkEffectService
{
    public static void Apply(
        CombatSession session,
        CombatantState target)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(target);
        target.Character.Runtime.QuickFight = 1;
        target.Target = null;
        if (target.Character.Identity.Npc <= 0x7f ||
            target.Character.Identity.Npc == 0xb3)
        {
            target.Character.Identity.SetNpc(0xb3);
        }
        else
        {
            target.Character.Identity.SetNpc(0xb2);
        }
        target.CanCast = false;

        var selected = session
            .GetAdjacentEnemyTargets(
                target.Character.Identity.Id)
            .FirstOrDefault()
            ?.Target;
        selected ??= session.Combatants.FirstOrDefault(candidate =>
            candidate.IsInPlay &&
            candidate.Side != target.Side &&
            CombatPositionGeometry.ChebyshevDistance(
                target.Position,
                candidate.Position) <= 1);
        if (selected is not null)
        {
            target.Target = selected.Character.Identity.Id;
            target.Character.Runtime.Hostile =
                unchecked((sbyte)(
                    selected.Character.Runtime.Hostile ^ 1));
        }
        else
        {
            target.Character.Runtime.Hostile =
                unchecked((sbyte)(
                    target.Character.Runtime.Hostile ^ 1));
        }
    }
}
