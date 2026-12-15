using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiSpecialEffectService
{
    private readonly IRandom random;

    public CombatAiSpecialEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public bool Apply(
        CombatSession session,
        CombatantState creature,
        EffectId effectId,
        CombatAiSpecialEffectContext context)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(context);
        var effect = creature.Character.Effects.FirstOrDefault(
            candidate => candidate.Id == effectId);
        if (effect is null || context.Targets.Count == 0)
        {
            return false;
        }

        if (effectId.Value is 6 or 83 or 104 or 84 or 85 or 90)
        {
            return ApplyBreath(
                session,
                creature,
                effect,
                context.Targets,
                effectId);
        }

        if (effectId == new EffectId(4))
        {
            return ApplyBlindBreathOrBolt(
                session,
                creature,
                effect,
                context.Targets[0]);
        }

        if (effectId == new EffectId(78))
        {
            ApplyFireball(
                session,
                creature,
                context.Targets);
            creature.Character.RemoveEffect(effectId);
            return true;
        }

        if (effectId == KnownEffectIds.RandomDispelMagic)
        {
            if (random.Next(1, 20) != 1)
            {
                return false;
            }

            ApplyDispelMagic(creature, context.Targets[0]);
            return true;
        }

        return false;
    }

    private bool ApplyBreath(
        CombatSession session,
        CombatantState creature,
        ActiveEffect effect,
        IReadOnlyList<CombatantState> targets,
        EffectId effectId)
    {
        var strength = effect.Strength;
        if (session.Round <= 1 || strength > 3)
        {
            strength = effectId.Value == 6 ? (byte)1 : (byte)3;
        }

        if (strength == 0)
        {
            return false;
        }

        byte mask = effectId.Value switch
        {
            6 or 83 => (byte)0x22,
            104 => 0x21,
            84 => 0x20,
            85 => 0x24,
            90 => 0x30,
            _ => throw new InvalidOperationException(),
        };
        foreach (var target in targets.Where(candidate =>
                     candidate.IsInPlay &&
                     candidate.Side != creature.Side))
        {
            ApplyBreathDamage(
                session,
                creature,
                target,
                mask);
        }

        creature.Character.ReplaceEffectNode(
            effect,
            effect with
            {
                Strength = unchecked((byte)(strength - 1)),
            });
        creature.EndActions();
        return true;
    }

    private bool ApplyBlindBreathOrBolt(
        CombatSession session,
        CombatantState creature,
        ActiveEffect effect,
        CombatantState target)
    {
        var strength = effect.Strength;
        if (session.Round <= 1)
        {
            strength = 3;
        }
        if (random.Next(1, 100) > 75 || strength == 0)
        {
            return false;
        }

        if (random.Next(1, 100) <= 25)
        {
            var saved = new SavingThrowService(random).Roll(
                target.Character,
                3).Saved;
            var damage = saved ? 10 : 20;
            CombatDamageService.Apply(target, damage);
            session.ResolveHitPointZeroEffects(target);
            if (!saved)
            {
                target.Character.AddEffect(new(
                    KnownEffectIds.Blind,
                    0,
                    0,
                    0));
            }
            strength--;
            if (!saved)
            {
                creature.EndActions();
            }
        }
        else
        {
            var bolts = 0;
            while (bolts < 2 && target.IsInPlay)
            {
                CombatDamageService.Apply(
                    target,
                    random.Next(1, 8) + 2);
                session.ResolveHitPointZeroEffects(target);
                bolts++;
            }
            creature.EndActions();
        }

        creature.Character.ReplaceEffectNode(
            effect,
            effect with { Strength = strength });
        return true;
    }

    private void ApplyFireball(
        CombatSession session,
        CombatantState creature,
        IReadOnlyList<CombatantState> targets)
    {
        var spell = KnownSpellDefinitions.All.Single(
            definition => definition.Id == new SpellId(47));
        var damage = 0;
        for (var die = 0; die < 15; die++)
        {
            damage += random.Next(1, 6);
        }

        foreach (var target in targets.Where(candidate =>
                     candidate.IsInPlay &&
                     candidate.Side != creature.Side))
        {
            var saved = new SavingThrowService(random).Roll(
                target.Character,
                4,
                opposingCharacter: creature.Character,
                element: DamageElement.Fire).Saved;
            var incoming =
                new CombatIncomingDamageEffectService(random).Apply(
                    target,
                    creature,
                    spell,
                    damage,
                    15,
                    9,
                    null,
                    CasterLevelRules.Calculate(
                        creature.Character,
                        spell),
                    saved,
                    true);
            var applied = saved
                ? incoming.Damage / 2
                : incoming.Damage;
            CombatDamageService.Apply(
                incoming.Target,
                applied);
            session.ResolveHitPointZeroEffects(incoming.Target);
        }
    }

    private void ApplyBreathDamage(
        CombatSession session,
        CombatantState creature,
        CombatantState target,
        byte elementMask)
    {
        var spell = new SpellDefinition(
            new(0),
            0,
            Area: 15);
        var saved = new SavingThrowService(random).Roll(
            target.Character,
            3,
            opposingCharacter: creature.Character).Saved;
        var incoming =
            new CombatIncomingDamageEffectService(random).Apply(
                target,
                creature,
                spell,
                creature.Character.MaximumHitPoints,
                0,
                elementMask,
                null,
                creature.Character.Progression.HighestLevel,
                saved,
                true);
        var damage = saved
            ? incoming.Damage / 2
            : incoming.Damage;
        CombatDamageService.Apply(
            incoming.Target,
            damage);
        session.ResolveHitPointZeroEffects(incoming.Target);
    }

    // PORT DEFECT: effhndlr.pas:1632-1634 EffRandomDispelMagic runs
    // spellDispatch[41], the whole of SpellDispelMagic (magic.pas:
    // 1602-1698). This copy does only the target pass, once, with no
    // 'is affected' message and no 3x3 cloud pass
    // (CombatSpellEffectDispatcher.DispatchDispelMagic).
    private void ApplyDispelMagic(
        CombatantState creature,
        CombatantState target)
    {
        var spell = KnownSpellDefinitions.All.Single(
            definition => definition.Id == new SpellId(41));
        var casterLevel = CasterLevelRules.Calculate(
            creature.Character,
            spell);
        foreach (var effect in target.Character.Effects.ToArray())
        {
            if (effect.Strength >= 255)
            {
                continue;
            }

            var level = effect.Strength & 0x0f;
            var chance = casterLevel > level
                ? 50 + (casterLevel - level) * 5
                : casterLevel < level
                    ? 50 - (level - casterLevel) * 2
                    : 50;
            if (random.Next(1, 100) <= chance)
            {
                target.Character.RemoveEffectNode(effect);
            }
        }
    }
}
