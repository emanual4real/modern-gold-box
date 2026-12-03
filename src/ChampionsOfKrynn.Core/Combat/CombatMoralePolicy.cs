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

        morale = ApplyMoraleEffects(creature.Character, morale);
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

        var groupMorale = ApplyMoraleEffects(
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

    private static int ApplyMoraleEffects(Character character, int morale)
    {
        if (character.HasEffect(KnownEffectIds.Bless))
        {
            morale += 5;
        }

        if (character.HasEffect(KnownEffectIds.Curse))
        {
            morale = Math.Max(0, morale - 5);
        }

        if (character.HasEffect(new(11)))
        {
            morale = 100;
        }

        return morale;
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
            creature.Character.Status = CreatureStatus.Unconscious;
            creature.Character.InPlay = false;
        }

        if (creature.Fleeing)
        {
            creature.Initiative = 0;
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
