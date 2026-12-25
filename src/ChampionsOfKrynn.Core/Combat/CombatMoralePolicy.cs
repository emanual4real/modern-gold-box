using Krynn.Core.Characters;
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

        if (creature.Panicked)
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

        morale = AdjustMorale(creature, morale);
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

        var groupMorale = AdjustMorale(creature, hostileHitPointPercent);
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

        // Lines 693-702: flee when no enemy is faster. HighestEnemyMovement
        // and CalcCreatureMovement div 2 are both whole squares, each
        // including the zone's modPartyMove for the party side
        // (cbtacts.pas:248). The routine's doc comment (lines 655-656) says
        // "at least twice as fast"; the code compares once. Otherwise
        // surrender with Intelligence above 5, else neither.
        var ownMovement =
            creature.CalculateMovementRate(partyMovementModifier) / 2;
        var outcome = fastestEnemyMovement <= ownMovement
            ? CombatMoraleOutcome.Flees
            : creature.Character.Abilities[Ability.Intelligence].Current > 5
                ? CombatMoraleOutcome.Surrenders
                : CombatMoraleOutcome.Falters;
        return Complete(
            creature,
            outcome,
            groupMorale,
            hostileHitPointPercent,
            groupCheck,
            ownLoss,
            partyMovementModifier);
    }

    // Bless, Curse and Charm (condition 17). A creature outside a session has no effects running.
    private static int AdjustMorale(CombatantState creature, int morale) =>
        creature.EffectEngine is { } engine ? engine().AdjustMorale(creature, (byte)morale) : morale;

    private static CombatMoraleResult Complete(
        CombatantState creature,
        CombatMoraleOutcome outcome,
        int morale,
        int hostileHitPointPercent,
        bool groupCheck,
        int ownLoss = 0,
        ushort partyMovementModifier = 0)
    {
        // combatai.pas:666: fleeing is cleared before every check, and set
        // again by a turned creature (line 669) or a flight (line 696).
        creature.Fleeing = outcome == CombatMoraleOutcome.Flees;
        // A surrender (lines 699-701) needs the session's
        // PutOutOfPlayWithStatus; CombatAiTurn applies it.
        if (creature.Fleeing && !creature.Panicked)
        {
            // Lines 697-698: a creature that flees in panic drops its bite
            // hold and blood drain (effects 74 and 75). The turned path
            // exits before this (line 671).
            while (creature.Character.RemoveEffect(
                       KnownEffectIds.RandomDispelMagic))
            {
            }
            while (creature.Character.RemoveEffect(
                       KnownEffectIds.DragonSlayer))
            {
            }
        }

        return new(
            outcome,
            morale,
            ownLoss,
            hostileHitPointPercent,
            groupCheck);
    }
}
