using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiPolicy
{
    private readonly CombatMoralePolicy morale = new();

    public CombatAiDecision Decide(
        CombatSession session,
        CombatantState combatant,
        int hostileHitPointPercent,
        int hostileMoraleBase,
        int fastestEnemyMovement = 0,
        SpellId? availableSpell = null,
        bool canTurnUndead = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(combatant);
        if (combatant.Fleeing)
        {
            return new(CombatAiIntent.Flee);
        }

        var moraleResult = morale.Check(
            combatant,
            hostileHitPointPercent,
            hostileMoraleBase,
            fastestEnemyMovement,
            session.PartyMovementModifier);
        if (moraleResult.Outcome == CombatMoraleOutcome.Flees)
        {
            return new(CombatAiIntent.Flee);
        }

        if (moraleResult.Outcome == CombatMoraleOutcome.Surrenders)
        {
            return new(CombatAiIntent.Surrender);
        }

        if (!combatant.IsInPlay || CombatActionPolicy.IsHelpless(combatant))
        {
            return new(CombatAiIntent.Done);
        }

        var target = session.Combatants
            .Where(candidate =>
                candidate.IsInPlay &&
                candidate.Side != combatant.Side)
            .OrderBy(candidate => CombatGeometry.ChebyshevDistance(
                combatant.Position,
                candidate.Position))
            .FirstOrDefault();
        if (target is null)
        {
            return new(CombatAiIntent.Done);
        }

        var progression = combatant.Character.Progression;
        var clericIndex = (int)CharacterClass.Cleric;
        var hasClericLevel =
            progression.ClassLevels[clericIndex] > 0 ||
            progression.EarlierClassLevels[clericIndex] >
                progression.DualClassThreshold;
        var undeadCount = session.Combatants.Count(candidate =>
            candidate.UndeadLevel > 0);
        var turnTarget = session.Combatants
            .Where(candidate =>
                candidate.Side != combatant.Side &&
                candidate.IsInPlay &&
                candidate.UndeadLevel > 0 &&
                !candidate.Turned)
            .OrderByDescending(candidate => candidate.UndeadLevel)
            .FirstOrDefault();
        if (canTurnUndead &&
            hasClericLevel &&
            combatant.TurnUses < undeadCount &&
            turnTarget is not null)
        {
            return new(
                CombatAiIntent.TurnUndead,
                turnTarget.Character.Identity.Id);
        }

        if (availableSpell is not null && CombatActionPolicy.CanCast(combatant))
        {
            return new(
                CombatAiIntent.CastSpell,
                target.Character.Identity.Id,
                availableSpell);
        }

        if (CombatActionPolicy.CanAttack(combatant) &&
            CombatGeometry.ChebyshevDistance(
                combatant.Position,
                target.Position) == 1)
        {
            return new(
                CombatAiIntent.MeleeAttack,
                target.Character.Identity.Id);
        }

        if (combatant.PrimaryWeapon is { Ranged: true })
        {
            var line = session.WalkLine(
                combatant.Character.Identity.Id,
                target.Position,
                combatant.PrimaryWeapon.Range);
            if (line.Reached)
            {
                return new(
                    CombatAiIntent.RangedAttack,
                    target.Character.Identity.Id);
            }
        }

        return CombatActionPolicy.CanMove(combatant)
            ? new(CombatAiIntent.Move, target.Character.Identity.Id)
            : new(CombatAiIntent.Guard);
    }
}
