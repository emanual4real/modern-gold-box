using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTargetAcquisitionService
{
    private readonly IRandom random;

    public CombatTargetAcquisitionService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public bool Acquire(
        CombatSession session,
        CombatantState actor,
        int range,
        bool relaxed = false,
        bool forceNew = false,
        bool allies = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentOutOfRangeException.ThrowIfNegative(range);
        if (actor.TargetId is { } currentTarget)
        {
            var current = session.Combatants.FirstOrDefault(
                candidate =>
                    candidate.Character.Identity.Id == currentTarget);
            if (!forceNew &&
                current is not null &&
                current.IsInPlay &&
                current.Side != actor.Side &&
                session.CanTarget(
                    actor.Character.Identity.Id,
                    current.Character.Identity.Id))
            {
                return true;
            }
        }

        actor.Target = null;
        for (var pass = 0; pass < 2; pass++)
        {
            var ignoreTerrain = pass == 1 && !forceNew;
            var candidates = session.CollectSpellTargets(
                    actor.Position,
                    CombatSession.GetIconSize(actor),
                    range,
                    ignoreTerrain: ignoreTerrain)
                .Select(entry => entry.Target)
                .Where(candidate =>
                    candidate.IsInPlay &&
                    // DECIDED (user, 2026-12-24, CH-12): allies lists the actor's own side, as DKK's CountTargets can.
                    (candidate.Side == actor.Side) == allies)
                .ToArray();
            var exhausted = new bool[candidates.Length];
            for (var tries = 20;
                 tries > 0 && candidates.Length > 0;
                 tries--)
            {
                var available = Enumerable.Range(
                        0,
                        candidates.Length)
                    .Where(index => !exhausted[index])
                    .ToArray();
                if (available.Length == 0)
                {
                    break;
                }

                var pick = available[
                    random.Next(1, available.Length) - 1];
                var target = candidates[pick];
                if ((relaxed && ignoreTerrain) ||
                    session.CanTarget(
                        actor.Character.Identity.Id,
                        target.Character.Identity.Id,
                        allowSameSide: allies))
                {
                    actor.Target = target;
                    return true;
                }

                exhausted[pick] = true;
            }
        }

        return false;
    }
}
