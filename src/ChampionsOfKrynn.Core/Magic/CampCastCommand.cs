using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampCastCommand
{
    private readonly IRandom random;

    public CampCastCommand(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public CampCastResult Execute(Character caster, Character target, SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        var policy = SpellActivityPolicy.Check(caster, SpellActivity.Cast);
        if (!policy.Allowed)
        {
            return CampCastResult.Failure(spell, policy.FailureReason!);
        }

        var memorized = caster.Spells.Memorized.Any(slot =>
            slot is { Pending: false } && slot.Spell == spell);
        if (!memorized)
        {
            return CampCastResult.Failure(spell, "That spell is not currently memorized.");
        }

        var definition = KnownSpellDefinitions.All.FirstOrDefault(
            candidate => candidate.Id == spell);
        if (definition is null)
        {
            return CampCastResult.Failure(
                spell,
                "That spell has no source definition.");
        }

        if (definition.Targeting == 1 &&
            !ReferenceEquals(caster, target))
        {
            return CampCastResult.Failure(
                spell,
                "That spell targets the caster.");
        }

        CampCastResult result;
        var healing = spell.Value switch
        {
            3 => Roll(caster.Identity.Deity == 4 ? 2 : 1, 8),
            58 => Roll(2, 8) + 1 + (caster.Identity.Deity == 4 ? Roll(1, 8) : 0),
            _ => -1,
        };
        if (healing >= 0)
        {
            result = CastHealing(target, spell, healing);
        }
        else
        {
            result = spell.Value switch
            {
                26 => CastSlowPoison(target, spell),
                37 => RemoveEffects(target, spell, KnownEffectIds.Blind),
                39 => CastCureDisease(target, spell),
                43 or 89 or 104 => CastRemoveCurse(target, spell),
                67 => CastNeutralizePoison(target, spell),
                71 => CampCastResult.Success(spell, 0),
                _ => CampCastResult.Failure(
                    spell,
                    "That spell's noncombat handler is not implemented."),
            };
        }

        if (!result.Succeeded)
        {
            return result;
        }

        if (!caster.Spells.RemoveMemorized(spell))
        {
            throw new InvalidOperationException("The selected memorized spell could not be consumed.");
        }

        return result;
    }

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

    private static CampCastResult CastSlowPoison(Character target, SpellId spell)
    {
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

    private static CampCastResult CastCureDisease(Character target, SpellId spell)
    {
        if (target.HasEffect(KnownEffectIds.DiseaseStrength))
        {
            foreach (var item in target.Inventory.Where(item => item.Equipped))
                EquipmentItemEffect.ReadVariant(item);
        }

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

    private static CampCastResult CastNeutralizePoison(Character target, SpellId spell)
    {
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

    private static CampCastResult CastRemoveCurse(Character target, SpellId spell)
    {
        var result = new RemoveCurseService().Remove(target);
        return CampCastResult.Success(
            spell,
            result.EffectRemoved ? 1 : 0,
            itemsUnequipped: result.ItemsUnequipped);
    }

    private static CampCastResult RemoveEffects(
        Character target,
        SpellId spell,
        EffectId effect)
    {
        return CampCastResult.Success(
            spell,
            target.RemoveEffect(effect) ? 1 : 0);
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
