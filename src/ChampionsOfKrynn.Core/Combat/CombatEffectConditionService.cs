using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Effects;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// fxengine.pas:371-473 TriggerEffectsWithCondition for a <see cref="CombatSession"/>. The turn, round, start and zero-hit-point
/// conditions are fired here on the shared effect engine (<see cref="ChampionsEffectEngine"/>); <see cref="CombatAttackHost"/> fires the
/// conditions of an attack on it. The conditions of a spell are still the services beside this one.
/// </summary>
public sealed class CombatEffectConditionService
{
    private const byte MonsterSpecials = 14;

    private readonly CombatAiSpecialEffectService aiSpecialEffects;
    private readonly IRandom random;

    public CombatEffectConditionService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        aiSpecialEffects = new(this.random);
    }

    public CombatEffectConditionResult Dispatch(
        CombatSession session,
        CombatantState combatant,
        byte condition,
        CombatantState? attacker = null,
        CombatAiSpecialEffectContext? aiContext = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(combatant);
        if (!session.Combatants.Any(candidate =>
                ReferenceEquals(candidate, combatant)))
        {
            throw new ArgumentException(
                "The combatant does not belong to the session.",
                nameof(combatant));
        }
        var encountered = new List<EffectId>();
        var applied = new List<EffectId>();
        var unsupported = new List<EffectId>();
        var engine = session.EffectsFor(random);
        var previous = session.EffectState.CurrentCreature;
        engine.DisarmedItem = null;
        session.EffectState.CurrentCreature = condition switch
        {
            // The creature that struck this one down (effhndlr.pas:1476).
            EffectCondition.HitPointsZero => attacker,
            // The creature whose turn it is (combat.pas:204).
            15 or 21 => combatant,
            _ => previous,
        };

        foreach (var effectId in GetEffectIds(condition))
        {
            // fxengine.pas:309-342 TriggerEffect: the first own node, or for
            // Silence (condition 15), protection 10' (11, 12) and Prayer
            // (10, 12) the first in-range carrier's node.
            if (combatant.Character.FindTriggerNode(effectId) is null)
            {
                continue;
            }

            encountered.Add(effectId);
            if (condition == MonsterSpecials && aiContext is null)
            {
                unsupported.Add(effectId);
                continue;
            }

            if (condition == MonsterSpecials)
            {
                _ = aiSpecialEffects.Apply(session, combatant, effectId, aiContext!);
            }
            else if (condition is 7 or 8 or 13 or 15 or 17 or 19 or 21 or 24)
            {
                engine.TriggerEffect(combatant, (byte)effectId.Kind);
            }

            applied.Add(effectId);
        }

        if (condition == EffectCondition.HitPointsZero)
        {
            session.EffectState.CurrentCreature = previous;
        }

        return new(
            condition,
            combatant.Character.Identity.Id,
            encountered,
            applied,
            unsupported,
            engine.DisarmedItem);
    }

    private static readonly IReadOnlyDictionary<byte, IReadOnlyList<EffectId>> EffectIds =
        ChampionsEffectTables.Tables.Conditions.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyList<EffectId>)[.. entry.Value.Select(id => new EffectId((EffectKind)id))]);

    public static IReadOnlyList<EffectId> GetEffectIds(
        byte condition)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(condition, (byte)24);
        return EffectIds.GetValueOrDefault(condition, []);
    }
}
