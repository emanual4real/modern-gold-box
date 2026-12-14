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
        // GetArenaContents: the creature whose icon covers the cell.
        var target = session.GetArenaOccupant(position) is { } occupant &&
            occupant.Character.Identity.Id != excluded
                ? occupant
                : null;
        if (target is null)
        {
            return new(blocked, null, 0);
        }

        var saved = saves.Roll(
            target.Character,
            saveType).Saved;
        // PORT DEFECT: magic.pas:1823 deals this through
        // InflictNonWeaponDamage(tgt, damage, 2, saved) with the handler's
        // elementMask; the port applies it directly, without the
        // CombatNonWeaponDamageService events. Not yet reachable: no
        // combat profile runs this service.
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
