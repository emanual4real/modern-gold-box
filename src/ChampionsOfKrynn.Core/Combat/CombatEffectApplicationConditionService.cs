using ModernGoldBox.Engine.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatEffectApplicationConditionService
{
    private readonly IRandom random;

    public CombatEffectApplicationConditionService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public CombatEffectApplicationConditionResult Apply(
        CombatantState target,
        CombatantState caster,
        SpellDefinition spell,
        EffectId pendingEffect,
        int casterLevel,
        DamageElement element,
        CombatSession? session = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(caster);
        var effect = Apply(
            target.Character,
            caster.Character,
            spell,
            pendingEffect,
            casterLevel,
            element,
            out var reflected);
        if (reflected)
        {
            ReflectSpellEffect.Record(session, target, caster);
        }

        return new(reflected ? caster : target, effect);
    }

    /// <summary>
    /// Condition 9 on characters, for callers outside a combat session
    /// (camp). <paramref name="reflected"/> is set when ReflectSpell turns
    /// the spell back on <paramref name="caster"/>, whose effects the
    /// later checks then read.
    /// </summary>
    /// <returns>The effect still pending, or null when it was stopped.</returns>
    public EffectId? Apply(
        Character target,
        Character caster,
        SpellDefinition spell,
        EffectId pendingEffect,
        int casterLevel,
        DamageElement element,
        out bool reflected)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(spell);
        reflected = false;
        var resolvedTarget = target;
        EffectId? effect = pendingEffect;
        var resistance = target.Runtime.MagicResistance;
        if (resistance != 0)
        {
            var chance = unchecked((byte)(
                resistance + (11 - casterLevel) * 5));
            if (random.Next(1, 100) <= chance &&
                pendingEffect != new EffectId(EffectKind.Effect91) &&
                pendingEffect != new EffectId(EffectKind.FrightenAllEnemies))
            {
                effect = null;
            }
        }

        foreach (var effectId in
                 CombatEffectConditionService.GetEffectIds(9))
        {
            if (!resolvedTarget.HasEffect(effectId))
            {
                continue;
            }

            if (effectId == KnownEffectIds.ReflectSpell)
            {
                if (spell.Area > 14 ||
                    spell.Area < 8 && random.Next(1, 10) == 1)
                {
                    resolvedTarget = caster;
                    reflected = true;
                }
            }
            else if (effectId == KnownEffectIds.CancelDamage)
            {
                effect = null;
            }
            else if (effectId == KnownEffectIds.ElfResistance)
            {
                // effhndlr.pas:1922-1928 EffElfResistance: the d100 is
                // drawn whenever the handler runs, then within 90 it runs
                // NullifyAttack(53) and NullifyAttack(11), which zero
                // currentEffectId only when it is that effect.
                // The handler tests no race: chargen gives the node to the
                // elven races (chargen.pas:346), and any holder resists.
                if (random.Next(1, 100) <= 90 &&
                    effect?.ChampionsNumber is 11 or 53)
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.ImmuneSleepCharm)
            {
                // effhndlr.pas:1930-1934 EffImmuneSleepCharm: NullifyAttack(11)
                // and NullifyAttack(53) only; effect 31 is not stopped.
                if (effect?.ChampionsNumber is 11 or 53)
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.ImmuneParalysis)
            {
                if (effect == new EffectId(EffectKind.Held))
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.ImmuneCold)
            {
                if (element == DamageElement.Cold)
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.ImmuneParalysisPoison)
            {
                if (effect == KnownEffectIds.Poisoned ||
                    effect == KnownEffectIds.Paralyzed)
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.HalfElfResistance)
            {
                // effhndlr.pas:900-906 EffHalfElfResistance: the d100 is
                // drawn whenever the handler runs, then within 30 it runs
                // NullifyAttack(11) and NullifyAttack(53).
                // The handler tests no race: chargen gives the node to
                // half-elves (chargen.pas:350), and any holder resists.
                if (random.Next(1, 100) <= 30 &&
                    effect?.ChampionsNumber is 11 or 53)
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.MinorGlobe &&
                // effhndlr.pas:1404: currentSpell 0 (no spell) is not
                // stopped.
                spell.Id.ChampionsNumber > 0 &&
                spell.Level < 4)
            {
                effect = null;
            }
        }

        return effect;
    }
}
