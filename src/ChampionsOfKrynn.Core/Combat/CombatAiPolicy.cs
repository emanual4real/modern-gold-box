using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiPolicy
{
    private readonly CombatEffectConditionService conditions;
    private readonly CombatAiSpellSelectionService spellSelection;
    private readonly CombatAiSpellDecisionService spellDecision;
    private readonly CombatTargetAcquisitionService targetAcquisition;
    private readonly IRandom random;

    public CombatAiPolicy()
        : this(new SystemRandom())
    {
    }

    public CombatAiPolicy(IRandom random)
    {
        conditions = new(random);
        spellSelection = new(random);
        spellDecision = new(random);
        targetAcquisition = new(random);
        this.random = random;
    }

    /// <summary>
    /// combatai.pas:77-86 CombatAiControl: the approach pattern is kept
    /// 3 turns in 4; when unset, above 4 (a sweep pattern) or on a 1d4 of
    /// 1 it is rerolled: a 1d8 of 8 picks a sweep pattern (1d2 + 4),
    /// otherwise 1d4.
    /// </summary>
    public static void RollStance(
        CombatantState combatant,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ArgumentNullException.ThrowIfNull(random);
        if (combatant.ArtificialIntelligenceStance == 0 ||
            combatant.ArtificialIntelligenceStance > 4 ||
            random.Next(1, 4) == 1)
        {
            var stance = random.Next(1, 8);
            combatant.ArtificialIntelligenceStance =
                stance == 8
                    ? (byte)(random.Next(1, 2) + 4)
                    : (byte)random.Next(1, 4);
        }
    }

    /// <summary>
    /// One pass of the computer's choice for a creature. The once-per-turn
    /// CombatAiControl opening (keystroke, approach pattern, morale) is
    /// <see cref="CombatAiTurn"/>'s. <paramref name="triggerConditionFourteen"/>
    /// fires the condition-14 effects, which combatai.pas:490 runs once on
    /// entering AiMoveAttack rather than on each of its passes; a turn's
    /// later passes pass false. <paramref name="hasCombatProfile"/>, when
    /// given, turns down memorized spells the port cannot cast in combat;
    /// null accepts every spell.
    /// </summary>
    public CombatAiDecision Decide(
        CombatSession session,
        CombatantState combatant,
        int hostileHitPointPercent,
        SpellId? availableSpell = null,
        bool canTurnUndead = false,
        bool magicEnabled = false,
        bool triggerConditionFourteen = true,
        Func<SpellId, bool>? hasCombatProfile = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(combatant);
        var conditionTarget = !triggerConditionFourteen
            ? null
            : session.Combatants
            .Where(candidate =>
                candidate.IsInPlay &&
                candidate.Side != combatant.Side)
            .OrderBy(candidate => CombatPositionGeometry.ChebyshevDistance(
                combatant.Position,
                candidate.Position))
            .FirstOrDefault();
        if (conditionTarget is not null)
        {
            var targets = BuildConditionFourteenTargets(
                session,
                combatant,
                conditionTarget);
            var special = conditions.Dispatch(
                session,
                combatant,
                14,
                aiContext: new(
                    conditionTarget.Position,
                    targets));
            if (special.Applied.Count > 0 &&
                combatant.Initiative == 0)
            {
                return new(CombatAiIntent.Done);
            }

        }

        if (!combatant.IsInPlay || CombatActionPolicy.IsHelpless(combatant))
        {
            return new(CombatAiIntent.Done);
        }

        if (!targetAcquisition.Acquire(
                session,
                combatant,
                range: 255,
                relaxed: true))
        {
            return new(CombatAiIntent.Done);
        }
        var target = session.Combatants.FirstOrDefault(
            candidate =>
                candidate.Character.Identity.Id ==
                combatant.Target);
        if (target is null)
        {
            return new(CombatAiIntent.Done);
        }

        var progression = combatant.Character.Progression;
        var clericIndex = (int)CharacterClass.Cleric;
        // PORT DEFECT (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        var hasClericLevel =
            progression.ClassLevels[clericIndex] > 0;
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

        availableSpell ??= CombatActionPolicy.CanCast(combatant)
            ? spellSelection.Select(
                combatant.Character,
                magicEnabled:
                    magicEnabled ||
                    combatant.Character.Identity.Npc > 0x7f,
                hasEnemies: session.Combatants.Any(candidate =>
                    candidate.IsInPlay &&
                    candidate.Side != combatant.Side),
                // Unimplemented: combat profiles for some spells.
                // combatai.pas:245-301 SelectSpellToCast would cast one; the port turns it
                // down here, as a failed pick, so the selection's random draws stay in
                // source order. Remove this with the profile guard
                // (docs/krynn/cok/pending/combat-spells.md).
                (spell, priority) =>
                    (hasCombatProfile?.Invoke(spell) ?? true) &&
                    spellDecision.Decide(
                        session,
                        combatant,
                        spell,
                        priority))
            : null;
        if (availableSpell is not null && CombatActionPolicy.CanCast(combatant))
        {
            return new(
                CombatAiIntent.CastSpell,
                target.Character.Identity.Id,
                availableSpell);
        }

        // combatai.pas:87-112: CheckMorale only sets the fleeing flag. A
        // fleeing creature still tries SelectItemToUse, its queued spell,
        // TurnUndeadAi and SelectSpellToCast (lines 93-102); only when all
        // decline does AcquireTarget(255, 1, 0) succeed into AiMoveAttack,
        // whose flee steps (lines 499-503) follow condition 14 and party
        // bandaging (lines 491-493). With no target it finishes the round.
        // PORT DEFECT: AcquireTarget and condition 14 run here before
        // TurnUndeadAi and SelectSpellToCast; the source runs them after,
        // so their random draws and target lock come in a different order.
        if (combatant.Fleeing)
        {
            return new(CombatAiIntent.Flee);
        }

        if (CombatActionPolicy.CanAttack(combatant) &&
            CombatPositionGeometry.ChebyshevDistance(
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

        if (combatant.Character.Identity.CharacterClass ==
                CharacterClass.Mage &&
            combatant.Character.Runtime.Equipped[2] is null &&
            !combatant.Fleeing)
        {
            return new(CombatAiIntent.Guard);
        }
        if (combatant.Side == CombatSide.Player &&
            combatant.Character.Identity.Npc >= 0x80)
        {
            var groupMorale =
                CombatEffectConditionService.ApplyMoraleCondition(
                    combatant,
                    hostileHitPointPercent);
            if (hostileHitPointPercent >
                random.Next(1, 100) + groupMorale)
            {
                return new(CombatAiIntent.Guard);
            }
        }

        return CombatActionPolicy.CanMove(combatant) &&
                combatant.Movement / 2 > 0
            ? new(CombatAiIntent.Move, target.Character.Identity.Id)
            : new(CombatAiIntent.Guard);
    }

    private static IReadOnlyList<CombatantState>
        BuildConditionFourteenTargets(
            CombatSession session,
            CombatantState creature,
            CombatantState nearest)
    {
        var firstEffect = creature.Character.Effects
            .FirstOrDefault(effect =>
                CombatEffectConditionService
                    .GetEffectIds(14)
                    .Contains(effect.Id));
        if (firstEffect is null)
        {
            return [nearest];
        }

        (byte Rays, byte Reach) geometry = firstEffect.Id.ChampionsNumber switch
        {
            6 => (Rays: (byte)3, Reach: (byte)8),
            83 => (3, 7),
            104 => (3, 9),
            84 => (255, 3),
            78 => (255, 3),
            85 => (1, 10),
            90 => (1, 6),
            4 => (1, 10),
            _ => (0, 0),
        };
        if (geometry.Rays == 0)
        {
            return [nearest];
        }
        if (!session.HasArenaMap)
        {
            return [nearest];
        }

        var collected =
            new CombatSpellConeTargetCollector().Collect(
                session,
                creature,
                nearest.Position,
                geometry.Rays,
                geometry.Reach);
        return collected.Targets.Count == 0
            ? [nearest]
            : collected.Targets;
    }
}
