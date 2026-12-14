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
        byte elementMask,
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
        // magic.pas:1823: InflictNonWeaponDamage(tgt, damage, 2, saved),
        // with the elementMask the handler set (magic.pas:1919, 1968,
        // 2452); save reduction 2 halves the damage (fxengine.pas:983).
        // PORT DEFECT: the source runs condition 6, and condition 20 on a
        // failed save, before the reduction (fxengine.pas:978-986); the
        // port does not. Not yet reachable: no combat profile runs this
        // service.
        var applied = CombatNonWeaponDamageService.Inflict(
            session,
            target,
            saved ? damage / 2 : damage,
            elementMask);
        return new(
            blocked,
            target,
            applied?.Applied ?? 0);
    }
}
