using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatIncomingDamageEffectService
{
    private readonly IRandom random;

    public CombatIncomingDamageEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public CombatIncomingDamageResult Apply(
        CombatantState target,
        CombatantState caster,
        SpellDefinition spell,
        int damage,
        byte diceCount,
        byte elementMask,
        EffectId? pendingEffect,
        int casterLevel,
        bool saved,
        bool multiTarget,
        CombatSession? session = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(spell);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        var resolvedTarget = target;
        var resolvedEffect = pendingEffect;
        // DECIDED (user, 2026-12-25, EH-10): DKK's rule, magic resistance
        // always applies to magical damage (DKK fxengine.pas:311-329).
        // In CoK's source, fxengine.pas:355 CheckSpellResistance resists only
        // while GDVars.currentEffectId <> 0. ResolveSpell deals damage
        // before AddEffectWithMessage sets it (magic.pas:867-871,
        // fxengine.pas:1042), so for a damage-only spell such as Magic
        // Missile the test reads the id the last AddEffectWithMessage left
        // anywhere in the game; a successful resistance (line 363) and
        // NullifyAttack (effhndlr.pas:712-714) set it to 0.
        // The port does not track that global and resists a
        // magical damage-only spell as if it were nonzero. It differs from
        // the source before the game's first AddEffectWithMessage, and
        // after a resistance or NullifyAttack zeroes it: there the source
        // lets the next damage-only spell through.
        // ResolveSpell calls this only when damage > 0 (magic.pas:866-867,
        // ResolveSpellService). The damage == 0 test keeps
        // CheckSpellResistance's currentDamage = 0 case (fxengine.pas:355)
        // for any caller that passes no damage with an effect pending.
        if ((damage > 0 &&
             (elementMask & 0x08) != 0) ||
            (damage == 0 && pendingEffect is not null))
        {
            var resistance = target.Character.Runtime.MagicResistance;
            if (resistance != 0)
            {
                var chance = unchecked((byte)(
                    resistance + (11 - casterLevel) * 5));
                if (random.Next(1, 100) <= chance)
                {
                    damage = 0;
                    if (pendingEffect != new EffectId(EffectKind.Effect91) &&
                        pendingEffect != new EffectId(EffectKind.FrightenAllEnemies))
                    {
                        resolvedEffect = null;
                    }
                }
            }
        }

        foreach (var effectId in
                 CombatEffectConditionService.GetEffectIds(6))
        {
            if (!resolvedTarget.Character.HasEffect(effectId))
            {
                continue;
            }

            // effhndlr.pas:1582-1583: the d10 is the leftmost operand, so
            // it is rolled whatever the spell's area.
            if (effectId == KnownEffectIds.ReflectSpell &&
                (random.Next(1, 10) == 1 && spell.Area < 8 ||
                 spell.Area > 14))
            {
                ReflectSpellEffect.Record(session, resolvedTarget, caster);
                resolvedTarget = caster;
            }
            else if (effectId == KnownEffectIds.CancelDamage)
            {
                damage = 0;
                resolvedEffect = null;
            }
            else if (effectId == KnownEffectIds.RingFireRes &&
                (elementMask & 0x01) != 0)
            {
                damage = Math.Max(
                    diceCount,
                    damage - diceCount * 2);
                if ((elementMask & 0x08) == 0)
                {
                    damage = 0;
                    resolvedEffect = null;
                }
            }
            else if (effectId == KnownEffectIds.ResistCold &&
                (elementMask & 0x02) != 0)
            {
                damage >>= 1;
            }
            else if (effectId == new EffectId(EffectKind.ResistFire) &&
                (elementMask & 0x01) != 0)
            {
                damage >>= 1;
            }
            else if (effectId == KnownEffectIds.Shield &&
                spell.Id.ChampionsNumber == 15)
            {
                damage = 0;
                resolvedEffect = null;
            }
            else if (effectId == KnownEffectIds.MirrorImage &&
                TryMirrorImage(resolvedTarget, multiTarget))
            {
                damage = 0;
                resolvedEffect = null;
            }
            else if (effectId == KnownEffectIds.ImmuneCold &&
                (elementMask & 0x02) != 0)
            {
                damage = 0;
                resolvedEffect = null;
            }
            else if (effectId == KnownEffectIds.ImmuneBreath &&
                (elementMask & 0x20) != 0)
            {
                damage = 0;
                resolvedEffect = null;
            }
            else if (effectId == KnownEffectIds.MinorGlobe &&
                // effhndlr.pas:1404: currentSpell 0 (no spell, as for a
                // monster's breath) is not stopped.
                spell.Id.ChampionsNumber > 0 &&
                spell.Level < 4)
            {
                damage = 0;
                resolvedEffect = null;
            }
        }

        return new(
            resolvedTarget,
            saved
                ? damage
                : new ElementVulnerabilityService().Apply(
                    resolvedTarget.Character,
                    Math.Min(damage, byte.MaxValue),
                    ToDamageElement(elementMask),
                    false),
            resolvedEffect);
    }

    /// <summary>
    /// effhndlr.pas:1004-1013 EffMirrorImage. The die is the left operand
    /// of the 'and' (line 1006), so it is rolled before multiTarget is
    /// tested and is spent even when a multi-target spell is not absorbed.
    /// </summary>
    private bool TryMirrorImage(CombatantState target, bool multiTarget)
    {
        var image = target.Character.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.MirrorImage);
        if (image is null ||
            random.Next(1, (image.Strength >> 4) + 1) <= 1 ||
            multiTarget)
        {
            return false;
        }

        target.Character.TryDecrementEffectStrength(
            KnownEffectIds.MirrorImage);
        return true;
    }

    private static DamageElement ToDamageElement(byte elementMask) =>
        (elementMask & 0x02) != 0
            ? DamageElement.Cold
            : (elementMask & 0x01) != 0
                ? DamageElement.Fire
                : DamageElement.None;
}
