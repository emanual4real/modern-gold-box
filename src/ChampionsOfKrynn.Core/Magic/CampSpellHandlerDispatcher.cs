using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampSpellHandlerDispatcher
{
    private readonly IRandom random;
    private readonly IReadOnlyDictionary<SpellId, Func<Character, IReadOnlyList<Character>, SpellId, CampCastResult>> handlers;

    public CampSpellHandlerDispatcher(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        handlers = new Dictionary<SpellId, Func<Character, IReadOnlyList<Character>, SpellId, CampCastResult>>
        {
            [new(3)] = CastCureLightWounds,
            [new(1)] = CastBless,
            [new(105)] = CastBless,
            [new(5)] = CastDetection,
            [new(11)] = CastDetection,
            [new(103)] = CastDetection,
            [new(6)] = CastProtection,
            [new(7)] = CastProtection,
            [new(16)] = CastProtection,
            [new(17)] = CastProtection,
            [new(52)] = CastProtection,
            [new(53)] = CastProtection,
            [new(69)] = CastProtection,
            [new(101)] = CastProtection,
            [new(8)] = CastResistCold,
            [new(12)] = CastEnlarge,
            [new(13)] = CastReduce,
            [new(14)] = CastFriends,
            [new(26)] = CastSlowPoison,
            [new(37)] = CastCureBlindness,
            [new(39)] = CastCureDisease,
            [new(43)] = CastRemoveCurse,
            [new(58)] = CastCureSeriousWounds,
            [new(67)] = CastNeutralizePoison,
            [new(71)] = CastCureCriticalWounds,
            [new(89)] = CastRemoveCurse,
            [new(104)] = CastRemoveCurse,
        };
    }

    public bool Supports(SpellId spell) =>
        handlers.ContainsKey(spell);

    public CampCastResult Dispatch(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        SpellCastSource? source = null)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(targets);
        if (!handlers.TryGetValue(spell, out var handler))
        {
            throw new InvalidOperationException(
                $"Spell {spell.Value} has no noncombat handler.");
        }

        if (targets.Count == 0)
        {
            throw new ArgumentException(
                "A dispatched spell must have at least one target.",
                nameof(targets));
        }

        if (source?.Kind == SpellCastSourceKind.Item)
        {
            if (spell.Value == 12)
            {
                return CastEnlarge(caster, targets, spell, true);
            }
            if (spell.Value == 14)
            {
                return CastFriends(caster, targets, spell, true);
            }
        }

        return handler(caster, targets, spell);
    }

    private CampCastResult CastCureLightWounds(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastHealing(
            targets[0],
            spell,
            Roll(caster.Identity.Deity == 4 ? 2 : 1, 8));

    private CampCastResult CastBless(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var selected = new CastOneSideTargetSelector()
            .Select(
                targets,
                spell,
                (byte)caster.Runtime.Hostile);
        var strength = checked((byte)CasterLevelRules.Calculate(
            caster,
            definition));
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        var applied = 0;
        foreach (var target in selected.Where(
                     target =>
                         target is not null &&
                         !target.HasEffect(
                             KnownEffectIds.MinorGlobe)))
        {
            var existing = target!.Effects.FirstOrDefault(effect =>
                effect.Id == KnownEffectIds.Bless &&
                effect.Duration > 0);
            if (existing is not null)
            {
                target.RemoveEffect(KnownEffectIds.Bless, existing);
            }

            target.AddEffectWithLifecycle(new(
                KnownEffectIds.Bless,
                duration,
                strength,
                0));
            applied++;
        }

        return CampCastResult.Success(spell, applied);
    }

    private CampCastResult CastDetection(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.HasEffect(KnownEffectIds.MinorGlobe))
        {
            return CampCastResult.Success(spell, 0);
        }

        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var strength = checked((byte)CasterLevelRules.Calculate(
            caster,
            definition));
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        var existing = target.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.GenericNoOpFive &&
            effect.Duration > 0);
        if (existing is not null)
        {
            target.RemoveEffect(KnownEffectIds.GenericNoOpFive, existing);
        }

        target.AddEffectWithLifecycle(new(
            KnownEffectIds.GenericNoOpFive,
            duration,
            strength,
            0));
        return CampCastResult.Success(spell, 1);
    }

    private CampCastResult CastProtection(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.HasEffect(KnownEffectIds.MinorGlobe))
        {
            return CampCastResult.Success(spell, 0);
        }

        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var effect = new EffectId(definition.Effect);
        var strength = checked((byte)CasterLevelRules.Calculate(
            caster,
            definition));
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        var existing = target.Effects.FirstOrDefault(node =>
            node.Id == effect &&
            node.Duration > 0);
        if (existing is not null)
        {
            target.RemoveEffect(effect, existing);
        }

        target.AddEffectWithLifecycle(new(
            effect,
            duration,
            strength,
            0));
        return CampCastResult.Success(spell, 1);
    }

    private CampCastResult CastResistCold(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.HasEffect(KnownEffectIds.MinorGlobe))
        {
            return CampCastResult.Success(spell, 0);
        }

        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var strength = checked((byte)CasterLevelRules.Calculate(
            caster,
            definition));
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        var existing = target.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.ResistCold &&
            effect.Duration > 0);
        if (existing is not null)
        {
            target.RemoveEffect(
                KnownEffectIds.ResistCold,
                existing);
        }

        target.AddEffectWithLifecycle(new(
            KnownEffectIds.ResistCold,
            duration,
            strength,
            0));
        return CampCastResult.Success(spell, 1);
    }

    private CampCastResult CastEnlarge(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastEnlarge(caster, targets, spell, false);

    private CampCastResult CastEnlarge(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        bool usedItem)
    {
        var target = targets[0];
        if (target.HasEffect(KnownEffectIds.MinorGlobe) ||
            !new AbilityEffectSpellService(random).ApplyEnlarge(
                caster,
                target,
                inCombat: false,
                usedItem))
        {
            return CampCastResult.Success(spell, 0)
                .WithPresentationEvents(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Unaffected"));
        }

        return CampCastResult.Success(spell, 1)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is stronger"));
    }

    private CampCastResult CastReduce(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.HasEffect(KnownEffectIds.MinorGlobe) ||
            !new AbilityEffectSpellService(random).ApplyReduce(target))
        {
            return CampCastResult.Success(spell, 0)
                .WithPresentationEvents(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Unaffected"));
        }

        return CampCastResult.Success(spell, 1)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "has been reduced"));
    }

    private CampCastResult CastFriends(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastFriends(caster, targets, spell, false);

    private CampCastResult CastFriends(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        bool usedItem)
    {
        var target = targets[0];
        if (target.HasEffect(KnownEffectIds.MinorGlobe))
        {
            return CampCastResult.Success(spell, 0)
                .WithPresentationEvents(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Unaffected"));
        }

        new AbilityEffectSpellService(random).ApplyFriends(
            caster,
            target,
            inCombat: false,
            usedItem);
        return CampCastResult.Success(spell, 1)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is friendly"));
    }

    private CampCastResult CastCureSeriousWounds(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastHealing(
            targets[0],
            spell,
            Roll(2, 8) + 1 + (caster.Identity.Deity == 4 ? Roll(1, 8) : 0));

    private static CampCastResult CastCureCriticalWounds(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        // SOURCE DEFECT: the original routine has no effect.
        return CampCastResult.Success(spell, 0);
    }

    private static SpellPresentationEvent TargetMessage(
        Character caster,
        Character target,
        SpellId spell,
        string message) =>
        new(
            SpellPresentationEventKind.TargetMessage,
            caster.Identity.Id,
            spell,
            target.Identity.Id,
            Text: $"{target.Identity.Name} {message}");

    private static CampCastResult CastHealing(
        Character target,
        SpellId spell,
        int healing)
    {
        if (target.Status is not (
                CreatureStatus.Okay or
                CreatureStatus.Animated or
                CreatureStatus.Unconscious or
                CreatureStatus.Dying) ||
            target.CurrentHitPoints >= target.MaximumHitPoints)
        {
            return CampCastResult.Success(spell, healing, 0);
        }

        var missing = target.MaximumHitPoints - target.CurrentHitPoints;
        var applied = Math.Min(missing, healing);
        target.CurrentHitPoints = checked((byte)(target.CurrentHitPoints + applied));
        if (!target.InPlay && target.Status == CreatureStatus.Dying)
        {
            target.Status = CreatureStatus.Unconscious;
        }

        if (!target.InPlay && target.Status == CreatureStatus.Unconscious)
        {
            target.Status = CreatureStatus.Okay;
            target.InPlay = true;
        }

        return CampCastResult.Success(spell, healing, applied);
    }

    private static CampCastResult CastSlowPoison(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.Status == CreatureStatus.Animated ||
            !target.HasEffect(KnownEffectIds.Poisoned))
        {
            return CampCastResult.Success(spell, 0);
        }

        if (target.CurrentHitPoints == 0)
        {
            target.CurrentHitPoints = 1;
        }

        target.Status = CreatureStatus.Okay;
        target.InPlay = true;
        target.RemoveEffect(KnownEffectIds.SlowPoison);
        target.AddEffect(new(KnownEffectIds.SlowPoison, 3_780, 255, 1));
        target.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 255, 1));
        return CampCastResult.Success(spell, 0, targetRestored: true);
    }

    private static CampCastResult CastCureBlindness(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CampCastResult.Success(
            spell,
            targets[0].RemoveEffect(KnownEffectIds.Blind) ? 1 : 0);

    private static CampCastResult CastCureDisease(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var removed = 0;
        using (target.LockEffects())
        {
            removed += DiseaseEffectHandler.Remove(target, KnownEffectIds.Diseased, effectLocked: true) ? 1 : 0;
            if (DiseaseEffectHandler.Remove(target, KnownEffectIds.DiseaseStrength, effectLocked: true))
            {
                removed++;
                removed += DiseaseEffectHandler.Remove(target, KnownEffectIds.DiseaseHitPoints, effectLocked: true) ? 1 : 0;
                removed += target.RemoveEffect(KnownEffectIds.Helpless) ? 1 : 0;
                new StrengthRecalculationService().Recalculate(target);
            }
        }

        return CampCastResult.Success(spell, removed);
    }

    private static CampCastResult CastNeutralizePoison(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.Status == CreatureStatus.Animated ||
            !target.HasEffect(KnownEffectIds.Poisoned))
        {
            return CampCastResult.Success(spell, 0);
        }

        var removed = 0;
        removed += target.RemoveEffect(KnownEffectIds.Poisoned) ? 1 : 0;
        removed += target.RemoveEffect(KnownEffectIds.SlowPoison) ? 1 : 0;
        removed += target.RemoveEffect(KnownEffectIds.PoisonDamage) ? 1 : 0;
        if (target.CurrentHitPoints == 0)
        {
            target.CurrentHitPoints = 1;
        }

        target.InPlay = true;
        target.Status = CreatureStatus.Okay;
        return CampCastResult.Success(spell, removed, targetRestored: true);
    }

    private static CampCastResult CastRemoveCurse(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var result = new RemoveCurseService().Remove(targets[0]);
        return CampCastResult.Success(
            spell,
            result.EffectRemoved ? 1 : 0,
            itemsUnequipped: result.ItemsUnequipped);
    }

    private int Roll(int count, int sides)
    {
        var result = 0;
        for (var index = 0; index < count; index++)
        {
            result += random.Next(1, sides);
        }

        return result;
    }
}
