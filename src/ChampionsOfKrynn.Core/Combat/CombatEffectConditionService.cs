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
/// conditions run on the shared effect engine (<see cref="ChampionsEffectEngine"/>); the conditions of an attack, a save and a spell are
/// still the static methods here and the services beside them.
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

    /// <summary>
    /// Condition 17 (MORALE) for a combatant: as the character overload,
    /// but EffCharm's first call on a node also clears the combatant's
    /// target and moves its side (effhndlr.pas:835-856, see
    /// <see cref="CombatEffectLifecycleService.RunCharmHandler"/>).
    /// </summary>
    public static int ApplyMoraleCondition(
        CombatantState combatant,
        int morale)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return ApplyMoraleCondition(
            combatant.Character,
            morale,
            charm => CombatEffectLifecycleService.RunCharmHandler(
                combatant,
                charm));
    }

    /// <remarks>
    /// Character only: Charm's first call changes the character but not a
    /// combatant's side or target. Use the combatant overload in combat.
    /// </remarks>
    public static int ApplyMoraleCondition(
        Character character,
        int morale) =>
        ApplyMoraleCondition(character, morale, null);

    private static int ApplyMoraleCondition(
        Character character,
        int morale,
        Action<ActiveEffect>? runCharm)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(morale);
        foreach (var effectId in GetEffectIds(17))
        {
            var effect = character.Effects.FirstOrDefault(
                candidate => candidate.Id == effectId);
            if (effect is null)
            {
                continue;
            }

            if (effectId == KnownEffectIds.Bless)
            {
                morale += 5;
            }
            else if (effectId == KnownEffectIds.Curse)
            {
                morale = Math.Max(0, morale - 5);
            }
            else if (effectId == KnownEffectIds.Charm)
            {
                if (runCharm is not null)
                {
                    runCharm(effect);
                }
                else
                {
                    character.CallEffectHandler(
                        effectId,
                        effect,
                        removed: false);
                }
                morale = 100;
            }
        }

        return morale;
    }

    public static int ApplyRateCondition(
        Character character,
        int rate,
        EffectModifierKind kind,
        Action? onAged = null)
    {
        return new RateEffectService().Apply(
            character,
            rate,
            kind,
            onAged);
    }

    /// <summary>
    /// Condition 18 for a combatant: a first Haste trigger records the
    /// source's 'ages' creature message (effhndlr.pas:1127) through the
    /// combatant's session event sink.
    /// </summary>
    public static int ApplyRateCondition(
        CombatantState combatant,
        int rate,
        EffectModifierKind kind)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return ApplyRateCondition(
            combatant.Character,
            rate,
            kind,
            () => combatant.EventSink?.Invoke(
                new CombatCreatureMessageEvent(
                    combatant.Character.Identity.Id,
                    "ages",
                    Pause: true)));
    }

    public static int ApplyDamageCondition(
        Character character,
        int damage,
        DamageElement element,
        bool saved)
    {
        return new ElementVulnerabilityService().Apply(
            character,
            damage,
            element,
            saved);
    }

    /// <param name="attackerModifier">
    /// The condition-10 change AttackRoll makes to gAttackRoll before
    /// condition 16 runs (fxengine.pas:571-572), so the defender's
    /// handlers see it. Callers that add it afterwards pass 0.
    /// </param>
    public static int ApplyDefenderAttackRollCondition(
        CombatantState defender,
        Character? attacker,
        int roll,
        int attackerModifier = 0)
    {
        ArgumentNullException.ThrowIfNull(defender);
        if (roll == 1)
        {
            return 1;
        }

        var adjustedRoll =
            (roll == 20 ? 100 : roll) + attackerModifier;
        foreach (var effectId in GetEffectIds(16))
        {
            var effect = defender.Character.Effects.FirstOrDefault(
                candidate => candidate.Id == effectId);
            if (effect is null)
            {
                continue;
            }

            if (effectId == KnownEffectIds.Invisibility)
            {
                if (attacker is null ||
                    !attacker.HasEffect(
                        KnownEffectIds.DetectInvisibility))
                {
                    adjustedRoll -= 4;
                }
            }
            else if (effectId == KnownEffectIds.Blinking)
            {
                if (unchecked((byte)defender.Initiative) == 0)
                {
                    adjustedRoll = -1;
                }
            }
            else if (effectId == KnownEffectIds.DwarfGiantDefense &&
                // effhndlr.pas:1275 reads GDVars.curChar, which both
                // AttackRoll callers set to the attacker (cbtacts.pas:923,
                // magic.pas:860).
                attacker is not null &&
                (attacker.Identity.CharacterType & 0x04) != 0)
            {
                adjustedRoll -= 4;
            }
            else if (effectId == KnownEffectIds.Displaced &&
                adjustedRoll != 0 &&
                defender.Character.TryMarkEffectStrengthBit(
                    KnownEffectIds.Displaced,
                    0x10))
            {
                adjustedRoll = -1;
            }
        }

        return adjustedRoll;
    }

    public static bool IsTargetVetoed(
        CombatantState target,
        Character attacker)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(attacker);
        foreach (var effectId in GetEffectIds(1))
        {
            if (!target.Character.HasEffect(effectId))
            {
                continue;
            }

            if (effectId == KnownEffectIds.Blinking &&
                unchecked((byte)target.Initiative) == 0)
            {
                return true;
            }

            if (effectId == KnownEffectIds.Invisibility &&
                !attacker.HasEffect(
                    KnownEffectIds.DetectInvisibility))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// fxengine.pas:419-421 condition 10: the change the attacker's handlers
    /// make to gAttackRoll, in source order, each ID once from its trigger
    /// node (fxengine.pas:309-342, so Prayer may come from an in-range
    /// carrier's aura and gives that carrier's side).
    /// </summary>
    /// <param name="combatTarget">
    /// The attacker's own combat target (combatAddr^.target), which
    /// EffDwarfHitBonus reads in place of the creature being attacked
    /// (effhndlr.pas:999-1001). Null when the attacker has none: the source
    /// reads through the nil pointer.
    /// SOURCE DEFECT (effhndlr.pas:999-1000): no nil check on that target.
    /// C# cannot read through null, so the attack's defender stands in.
    /// </param>
    public static int ApplyAttackerAttackRollCondition(
        Character attacker,
        Character defender,
        Character? combatTarget = null)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        var modifier = 0;
        var modifiers = new EffectModifierService();
        foreach (var effectId in GetEffectIds(10))
        {
            var node = attacker.FindTriggerNode(effectId);
            if (node is null)
            {
                continue;
            }

            modifier += modifiers.GetEffectModifier(
                attacker,
                effectId,
                EffectModifierKind.AttackRoll,
                opposingCharacter:
                    effectId == KnownEffectIds.DwarfHitBonus
                        ? combatTarget ?? defender
                        : defender,
                node: node);
        }

        return modifier;
    }

    /// <summary>
    /// fxengine.pas:424-426 condition 11: the change the defender's handlers
    /// make to gAttackRoll (Blind -4, effhndlr.pas:1056-1058; protection
    /// from evil/good -2 against the matching alignment, lines 809-825),
    /// each ID once from its trigger node; 45 and 46 may come from an
    /// in-range carrier's aura (fxengine.pas:322-338).
    /// </summary>
    /// <remarks>
    /// Callers must not add this to an attack roll: both source call sites
    /// (cbtacts.pas:817, magic.pas:859) run condition 11 before AttackRoll
    /// draws a fresh gAttackRoll (fxengine.pas:568), so the change never
    /// reaches a hit test.
    /// SOURCE DEFECT (cbtacts.pas:817, magic.pas:859, fxengine.pas:568):
    /// protection from evil/good therefore never penalises an attack
    /// roll, and Blind only through the armor class it lowers. Kept.
    /// </remarks>
    public static int ApplyDefenderArmorClassCondition(
        Character defender,
        Character attacker)
    {
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentNullException.ThrowIfNull(attacker);
        var modifier = 0;
        foreach (var effectId in GetEffectIds(11))
        {
            if (defender.FindTriggerNode(effectId) is null)
            {
                continue;
            }

            if (effectId == KnownEffectIds.Blind)
            {
                modifier -= 4;
            }
            else if (effectId.ChampionsNumber is 8 or 45 &&
                attacker.Identity.Alignment is 2 or 5 or 8)
            {
                modifier -= 2;
            }
            else if (effectId.ChampionsNumber is 9 or 46 &&
                attacker.Identity.Alignment is 0 or 3 or 6)
            {
                modifier -= 2;
            }
        }

        return modifier;
    }

    public static int ApplyWeaponDamageCondition(
        Character attacker,
        int damage,
        Character defender,
        int? dragonSlayerReplacement = null,
        int? setAttackReplacement = null)
    {
        return new EffectModifierService().ModifyWeaponDamage(
            attacker,
            damage,
            defender,
            dragonSlayerReplacement,
            setAttackReplacement);
    }
}
