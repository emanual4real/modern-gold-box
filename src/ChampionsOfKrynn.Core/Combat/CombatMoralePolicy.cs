using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatMoralePolicy
{
    public CombatMoraleResult Check(
        CombatantState creature,
        int hostileHitPointPercent,
        int hostileMoraleBase,
        int fastestEnemyMovement = 0,
        ushort partyMovementModifier = 0)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (hostileHitPointPercent is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(hostileHitPointPercent));
        }

        if (hostileMoraleBase is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(hostileMoraleBase));
        }
        ArgumentOutOfRangeException.ThrowIfNegative(fastestEnemyMovement);

        if (creature.Turned)
        {
            return Complete(
                creature,
                CombatMoraleOutcome.Flees,
                0,
                hostileHitPointPercent,
                false,
                partyMovementModifier: partyMovementModifier);
        }

        if (creature.Character.Identity.Npc <= 0x7f)
        {
            return Complete(
                creature,
                CombatMoraleOutcome.Holds,
                0,
                hostileHitPointPercent,
                false,
                partyMovementModifier: partyMovementModifier);
        }

        var morale = (creature.Character.Identity.Npc & 0x7f) * 2;
        if (morale > 102)
        {
            morale = 0;
        }

        morale = CombatEffectConditionService.ApplyMoraleCondition(
            creature.Character,
            morale);
        var ownLoss = creature.Character.MaximumHitPoints == 0
            ? 100
            : 100 -
                creature.Character.CurrentHitPoints * 100 /
                creature.Character.MaximumHitPoints;
        if (morale != 0 && morale >= ownLoss)
        {
            return Complete(
                creature,
                CombatMoraleOutcome.Holds,
                morale,
                hostileHitPointPercent,
                false,
                ownLoss,
                partyMovementModifier);
        }

        var groupMorale = CombatEffectConditionService.ApplyMoraleCondition(
            creature.Character,
            hostileHitPointPercent);
        var groupCheck = creature.Side == CombatSide.Enemy;
        if (groupCheck &&
            groupMorale != 0 &&
            groupMorale >= 100 - hostileMoraleBase)
        {
            return Complete(
                creature,
                CombatMoraleOutcome.Holds,
                groupMorale,
                hostileHitPointPercent,
                true,
                ownLoss,
                partyMovementModifier);
        }

        var ownMovement =
            creature.CalculateMovementRate(partyMovementModifier) / 2;
        var outcome = fastestEnemyMovement <= ownMovement / 2
            ? CombatMoraleOutcome.Flees
            : creature.Character.Abilities[Ability.Intelligence].Current > 5
                ? CombatMoraleOutcome.Surrenders
                : CombatMoraleOutcome.Flees;
        return Complete(
            creature,
            outcome,
            groupMorale,
            hostileHitPointPercent,
            groupCheck,
            ownLoss,
            partyMovementModifier);
    }

    private static CombatMoraleResult Complete(
        CombatantState creature,
        CombatMoraleOutcome outcome,
        int morale,
        int hostileHitPointPercent,
        bool groupCheck,
        int ownLoss = 0,
        ushort partyMovementModifier = 0)
    {
        creature.Fleeing = outcome == CombatMoraleOutcome.Flees;
        if (outcome == CombatMoraleOutcome.Surrenders)
        {
            // PORT DEFECT: combatai.pas:701 calls PutOutOfPlayWithStatus
            // (Unconscious, 'Surrenders'), which also zeroes hit points,
            // removes hit-point-zero effects when the actions end, and
            // prints the message while the icon is drawn
            // (CombatSession.PutOutOfPlayWithStatus records it as a
            // CombatCreatureRemovedEvent). This policy has no session, so
            // the surrender sets only the status and in-play flag and
            // nothing presents it.
            creature.Character.Status = CreatureStatus.Unconscious;
            creature.Character.InPlay = false;
        }

        if (creature.Fleeing)
        {
            while (creature.Character.RemoveEffect(
                       KnownEffectIds.RandomDispelMagic))
            {
            }
            while (creature.Character.RemoveEffect(
                       KnownEffectIds.DragonSlayer))
            {
            }
            creature.Movement =
                creature.CalculateMovementRate(partyMovementModifier);
        }

        return new(
            outcome,
            morale,
            ownLoss,
            hostileHitPointPercent,
            groupCheck);
    }
}
