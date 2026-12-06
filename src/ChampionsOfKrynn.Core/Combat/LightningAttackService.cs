using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class LightningAttackService
{
    private readonly SavingThrowService saves;

    public LightningAttackService(IRandom random)
    {
        saves = new(
            random ?? throw new ArgumentNullException(
                nameof(random)));
    }

    public LightningAttackResult AttackAt(
        CombatSession session,
        CombatPosition position,
        byte damage,
        int saveType,
        CharacterId? excluded,
        bool previouslyBlocked,
        bool view3d)
    {
        ArgumentNullException.ThrowIfNull(session);
        var movementCost =
            session.GetMovementCost(position);
        var blocked =
            view3d &&
            movementCost == 255 &&
            !previouslyBlocked;
        var target = session.Combatants
            .FirstOrDefault(combatant =>
                combatant.IsInPlay &&
                combatant.Position == position &&
                combatant.Character.Identity.Id != excluded);
        if (target is null)
        {
            return new(blocked, null, 0);
        }

        var saved = saves.Roll(
            target.Character,
            saveType).Saved;
        var applied = CombatDamageService.Apply(
            target,
            saved ? damage / 2 : damage);
        session.ResolveHitPointZeroEffects(target);
        return new(
            blocked,
            target,
            applied.Applied);
    }
}
