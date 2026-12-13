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
            [new(18)] = CastDetection,
            [new(22)] = CastDetection,
            [new(52)] = CastProtection,
            [new(53)] = CastProtection,
            [new(69)] = CastProtection,
            [new(101)] = CastProtection,
            [new(8)] = CastResistCold,
            [new(19)] = CastProtection,
            [new(24)] = CastProtection,
            [new(28)] = CastSpiritualHammer,
            [new(29)] = CastDetection,
            [new(30)] = CastProtection,
            [new(32)] = CastMirrorImage,
            [new(35)] = CastStrength,
            [new(36)] = CastNoOp,
            [new(42)] = CastPrayer,
            [new(12)] = CastEnlarge,
            [new(13)] = CastReduce,
            [new(14)] = CastFriends,
            [new(26)] = CastSlowPoison,
            [new(37)] = CastCureBlindness,
            [new(39)] = CastCureDisease,
            [new(43)] = CastRemoveCurse,
            [new(41)] = CastDispelMagic,
            [new(46)] = CastDispelMagic,
            [new(48)] = CastHaste,
            [new(50)] = CastInvisibilityRadius,
            [new(54)] = CastProtection,
            [new(56)] = CastRestoration,
            [new(57)] = CastPotionOfSpeed,
            [new(58)] = CastCureSeriousWounds,
            [new(59)] = CastGiantStrength,
            [new(62)] = CastPotionOfHealing,
            [new(63)] = CastProtection,
            [new(67)] = CastNeutralizePoison,
            [new(71)] = CastCureCriticalWounds,
            [new(75)] = CastNoOp,
            [new(77)] = CastDetection,
            [new(80)] = CastNoOp,
            [new(85)] = CastNoOp,
            [new(88)] = CastProtection,
            [new(89)] = CastRemoveCurse,
            [new(95)] = CastProtection,
            [new(96)] = CastProtection,
            [new(97)] = CastProtection,
            [new(99)] = CastPotionOfHealing,
            [new(90)] = CastNoOp,
            [new(104)] = CastRemoveCurse,
        };
    }

    public bool Supports(SpellId spell) =>
        handlers.ContainsKey(spell);

    public CampCastResult Dispatch(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        SpellCastSource? source = null,
        bool? fireShieldHot = null)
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
        if (spell.Value == 85)
        {
            return CastFireShield(
                caster,
                targets,
                spell,
                fireShieldHot ??
                    (caster.Runtime.QuickFight != 0
                        ? random.Next(1, 10) > 5
                        : (bool?)null));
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
            caster,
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
        var messages = new List<SpellPresentationEvent>();
        foreach (var target in selected.Where(
                     target => target is not null))
        {
            if (target!.HasEffect(KnownEffectIds.MinorGlobe))
            {
                messages.Add(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Unaffected"));
                continue;
            }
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
            messages.Add(TargetMessage(
                caster,
                target,
                spell,
                "is Blessed"));
        }

        return CampCastResult.Success(spell, applied)
            .WithPresentationEvents(messages.ToArray());
    }

    private CampCastResult CastDetection(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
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
        var effect = new EffectId(definition.Effect);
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
        return CampCastResult.Success(spell, 1)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is affected"));
    }

    private CampCastResult CastProtection(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var selected = definition.Targeting == 4
            ? new CastOneSideTargetSelector().Select(
                targets,
                spell,
                (byte)caster.Runtime.Hostile)
            : [targets[0]];
        var effect = new EffectId(definition.Effect);
        var strength = checked((byte)CasterLevelRules.Calculate(
            caster,
            definition));
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        var applied = 0;
        var messages = new List<SpellPresentationEvent>();
        foreach (var target in selected.Where(
                     target => target is not null))
        {
            if (target!.HasEffect(KnownEffectIds.MinorGlobe))
            {
                messages.Add(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Unaffected"));
                continue;
            }
            ApplyTimedEffect(
                target,
                effect,
                duration,
                strength);
            applied++;
            messages.Add(TargetMessage(
                caster,
                target,
                spell,
                "is protected"));
        }
        return CampCastResult.Success(spell, applied)
            .WithPresentationEvents(messages.ToArray());
    }

    private CampCastResult CastResistCold(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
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
        return CampCastResult.Success(spell, 1)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is cold-resistant"));
    }

    private CampCastResult CastMirrorImage(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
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

        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        var strength = unchecked((byte)(
            random.Next(1, 4) * 16 |
            CasterLevelRules.Calculate(caster, definition)));
        var effect = KnownEffectIds.MirrorImage;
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
        return CampCastResult.Success(spell, 1)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is duplicated"));
    }

    private CampCastResult CastSpiritualHammer(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        // magic.pas:1410-1414 SpellSpiritualHammer: ResolveSpell(spell, 0,
        // True, 0, 0, '') then effect handler 23 on the target.
        var target = targets[0];
        var messages = new List<SpellPresentationEvent>();
        var applied = 0;
        if (target.HasEffect(KnownEffectIds.MinorGlobe))
        {
            // fxengine.pas:1042-1045: the globe cancels the level-2 effect
            // at condition 9 and AddEffectWithMessage prints 'is Unaffected'.
            messages.Add(TargetMessage(
                caster,
                target,
                spell,
                "is Unaffected"));
        }
        else
        {
            var definition = KnownSpellDefinitions.All.Single(
                candidate => candidate.Id == spell);
            var duration = MagicSpellRules.CalculateSpellDuration(
                caster,
                definition,
                random,
                inCombat: false);
            // magic.pas:851: eff 0 is the caster level; onRemove True, so
            // the hammer goes when the effect expires.
            var strength = checked((byte)CasterLevelRules.Calculate(
                caster,
                definition));
            var existing = target.Effects.FirstOrDefault(node =>
                node.Id == KnownEffectIds.SpiritualHammer &&
                node.Duration > 0);
            if (existing is not null)
            {
                target.RemoveEffect(
                    KnownEffectIds.SpiritualHammer,
                    existing);
            }
            target.AddEffectWithLifecycle(new(
                KnownEffectIds.SpiritualHammer,
                duration,
                strength,
                1));
            applied = 1;
        }

        // The handler runs even when the effect was not taken
        // (magic.pas:1413); effhndlr.pas:980 prints 'Gains an item'.
        if (SpiritualHammerService.Grant(target))
        {
            messages.Add(TargetMessage(
                caster,
                target,
                spell,
                "Gains an item"));
        }
        return CampCastResult.Success(spell, applied)
            .WithPresentationEvents(messages.ToArray());
    }

    private CampCastResult CastPrayer(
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
        var strength = checked((byte)(
            CasterLevelRules.Calculate(caster, definition) +
            caster.Runtime.Hostile * 16));
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        var applied = 0;
        var messages = new List<SpellPresentationEvent>();
        foreach (var target in selected.Where(
                     target => target is not null))
        {
            ApplyTimedEffect(
                target!,
                KnownEffectIds.Prayer,
                duration,
                strength);
            applied++;
            messages.Add(TargetMessage(
                caster,
                target!,
                spell,
                "is praying"));
        }
        return CampCastResult.Success(spell, applied)
            .WithPresentationEvents(messages.ToArray());
    }

    private CampCastResult CastInvisibilityRadius(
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
        var messages = new List<SpellPresentationEvent>();
        foreach (var target in selected.Where(
                     target => target is not null))
        {
            if (target!.HasEffect(KnownEffectIds.MinorGlobe))
            {
                messages.Add(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Unaffected"));
                continue;
            }
            ApplyTimedEffect(
                target,
                KnownEffectIds.Invisibility,
                duration,
                strength);
            applied++;
            messages.Add(TargetMessage(
                caster,
                target,
                spell,
                "is invisible"));
        }
        return CampCastResult.Success(spell, applied)
            .WithPresentationEvents(messages.ToArray());
    }

    private CampCastResult CastHaste(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var casterLevel = CasterLevelRules.Calculate(
            caster,
            definition);
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        var applied = 0;
        var messages = new List<SpellPresentationEvent>();
        foreach (var target in targets)
        {
            if (target is null ||
                target.Runtime.Hostile != caster.Runtime.Hostile ||
                casterLevel <= 0)
            {
                continue;
            }
            casterLevel--;
            if (target.RemoveEffect(KnownEffectIds.Slowed))
            {
                continue;
            }
            if (target.HasEffect(KnownEffectIds.MinorGlobe))
            {
                messages.Add(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Unaffected"));
                continue;
            }

            ApplyTimedEffect(
                target,
                KnownEffectIds.Hasted,
                duration,
                strength: 0);
            applied++;
            messages.Add(TargetMessage(
                caster,
                target,
                spell,
                "is Hasted"));
        }
        return CampCastResult.Success(spell, applied)
            .WithPresentationEvents(messages.ToArray());
    }

    private static CampCastResult CastRestoration(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CampCastResult.Success(spell, 0);

    private CampCastResult CastPotionOfSpeed(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.RemoveEffect(KnownEffectIds.Slowed))
        {
            return CampCastResult.Success(spell, 1);
        }

        return CastProtection(caster, targets, spell);
    }

    private CampCastResult CastPotionOfHealing(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastHealing(
            caster,
            targets[0],
            spell,
            Roll(2, 4) + 2);

    private static CampCastResult CastNoOp(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CampCastResult.Success(spell, 0);

    private CampCastResult CastStrength(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var dice = 0;
        if (HasActiveLevel(target, CharacterClass.Mage))
        {
            dice = random.Next(1, 4);
        }
        if (HasActiveLevel(target, CharacterClass.Cleric) ||
            HasActiveLevel(target, CharacterClass.Thief))
        {
            dice = random.Next(1, 6);
        }
        if (HasActiveLevel(target, CharacterClass.Fighter))
        {
            dice = random.Next(1, 8);
        }
        if (dice == 0)
        {
            return CampCastResult.Failure(
                spell,
                "The target has no source Strength hit-die class.");
        }

        var strength = target.Abilities[Ability.Strength].Base + dice;
        var exceptional = 0;
        var warrior = HasActiveLevel(target, CharacterClass.Fighter) ||
            HasActiveLevel(target, CharacterClass.Knight) ||
            HasActiveLevel(target, CharacterClass.Ranger);
        if (strength > 18)
        {
            if (warrior)
            {
                exceptional = Math.Min(
                    100,
                    target.Progression.ExceptionalStrength +
                    (strength - 18) * 10);
                strength = 18;
            }
            else
            {
                strength = 18;
            }
        }

        var improves =
            strength > target.Abilities[Ability.Strength].Base ||
            strength == 18 &&
            exceptional > target.Progression.BaseExceptionalStrength;
        if (!improves)
        {
            return CampCastResult.Success(spell, 0);
        }

        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        target.AddEffect(new(
            KnownEffectIds.StrengthBonus,
            duration,
            checked((byte)(dice + 100)),
            1));
        new StrengthRecalculationService().Recalculate(target);
        return CampCastResult.Success(spell, 1);
    }

    private CampCastResult CastGiantStrength(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var duration = random.Next(1, 4) * 10 + 40;
        target.AddEffect(new(
            KnownEffectIds.GiantStrength,
            checked((ushort)duration),
            121,
            1));
        new StrengthRecalculationService().Recalculate(target);
        return CampCastResult.Success(spell, 1)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is stronger"));
    }

    private CampCastResult CastDispelMagic(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var casterLevel = CasterLevelRules.Calculate(
            caster,
            KnownSpellDefinitions.All.Single(
                candidate => candidate.Id == spell));
        var removed = 0;
        foreach (var effect in target.Effects
                     .Where(effect =>
                         effect.Strength < 255)
                     .ToArray())
        {
            var effectLevel = effect.Strength & 0x0f;
            var chance = casterLevel > effectLevel
                ? (casterLevel - effectLevel) * 5 + 50
                : casterLevel < effectLevel
                    ? 50 - (effectLevel - casterLevel) * 2
                    : 50;
            if (random.Next(1, 100) <=
                unchecked((byte)chance) &&
                target.RemoveEffect(effect.Id, effect))
            {
                removed++;
            }
        }
        return removed > 0
            ? CampCastResult.Success(spell, removed)
                .WithPresentationEvents(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is affected"))
            : CampCastResult.Success(spell, 0);
    }

    private CampCastResult CastFireShield(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        bool? hot)
    {
        if (hot is null)
        {
            return CampCastResult.Failure(
                spell,
                "Fire Shield requires a hot or cold flame choice.");
        }
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster,
            definition,
            random,
            inCombat: false);
        ApplyTimedEffect(
            targets[0],
            new(hot.Value ? (byte)50 : (byte)54),
            duration,
            strength: 0);
        ApplyTimedEffect(
            targets[0],
            new(112),
            duration,
            strength: 0);
        var result = CampCastResult.Success(spell, 2);
        return hot.Value
            ? result.WithPresentationEvents(TargetMessage(
                caster,
                targets[0],
                spell,
                "is protected"))
            : result;
    }

    private static bool HasActiveLevel(
        Character character,
        CharacterClass characterClass)
    {
        var index = (int)characterClass;
        return character.Progression.ClassLevels[index] > 0 ||
            character.Progression.EarlierClassLevels[index] >
                character.Progression.DualClassThreshold;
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
            caster,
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
        Character caster,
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

        return CampCastResult.Success(spell, healing, applied)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                target.CurrentHitPoints == target.MaximumHitPoints
                    ? "is fully healed"
                    : "is partially healed"));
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
        return CampCastResult.Success(
                spell,
                0,
                targetRestored: true)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is affected"));
    }

    private static CampCastResult CastCureBlindness(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var removed =
            targets[0].RemoveEffect(KnownEffectIds.Blind);
        var result = CampCastResult.Success(
            spell,
            removed ? 1 : 0);
        return removed
            ? result.WithPresentationEvents(TargetMessage(
                caster,
                targets[0],
                spell,
                "can see"))
            : result;
    }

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

        return removed > 0
            ? CampCastResult.Success(spell, removed)
                .WithPresentationEvents(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Cured"))
            : CampCastResult.Success(spell, 0);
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
        return CampCastResult.Success(
                spell,
                removed,
                targetRestored: true)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is unpoisoned"));
    }

    private static CampCastResult CastRemoveCurse(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var result = new RemoveCurseService().Remove(targets[0]);
        var cast = CampCastResult.Success(
            spell,
            result.EffectRemoved ? 1 : 0,
            itemsUnequipped: result.ItemsUnequipped);
        if (result.ItemsUnequipped > 0)
        {
            return cast.WithPresentationEvents(TargetMessage(
                caster,
                targets[0],
                spell,
                "has an item un-cursed"));
        }
        return result.EffectRemoved
            ? cast.WithPresentationEvents(TargetMessage(
                caster,
                targets[0],
                spell,
                "is un-cursed"))
            : cast;
    }

    private static void ApplyTimedEffect(
        Character target,
        EffectId effect,
        ushort duration,
        byte strength)
    {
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
