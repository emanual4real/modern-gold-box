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
                pendingEffect != new EffectId(91) &&
                pendingEffect != new EffectId(82))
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
                if (resolvedTarget.Identity.Race is
                        Race.SilvanestiElf or
                        Race.QualinestiElf or
                        Race.HalfElf &&
                    effect?.Value is 11 or 31 or 53 &&
                    random.Next(1, 100) <= 90)
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.ImmuneSleepCharm)
            {
                if (effect?.Value is 11 or 31 or 53)
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.ImmuneParalysis)
            {
                if (effect == new EffectId(52))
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
                if (resolvedTarget.Identity.Race ==
                        Race.HalfElf &&
                    effect?.Value is 11 or 31 or 53 &&
                    random.Next(1, 100) <= 30)
                {
                    effect = null;
                }
            }
            else if (effectId == KnownEffectIds.MinorGlobe &&
                // effhndlr.pas:1404: currentSpell 0 (no spell) is not
                // stopped.
                spell.Id.Value > 0 &&
                spell.Level < 4)
            {
                effect = null;
            }
        }

        return effect;
    }
}
