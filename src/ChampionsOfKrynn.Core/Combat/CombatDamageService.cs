using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class CombatDamageService
{
    public static int NullifyAttack(
        int damage,
        byte pendingEffectId,
        byte effectId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        return effectId == 0 || pendingEffectId == effectId
            ? 0
            : damage;
    }

    public static int NullifyAttack(
        Character character,
        int damage,
        byte effectId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        var nullified = effectId == 0 ||
            character.Runtime.PendingEffectId == effectId;
        if (nullified)
        {
            character.Runtime.PendingEffectId = 0;
        }

        return nullified ? 0 : damage;
    }

    public static CombatDamageResult? ApplyZapAttacker(
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        if (!defender.Character.HasEffect(KnownEffectIds.ZapAttacker) ||
            CombatPositionGeometry.ChebyshevDistance(attacker.Position, defender.Position) >= 2)
        {
            return null;
        }

        // effhndlr.pas:2048-2062 stores the reflected value in a byte-sized
        // currentDamage scratch area.
        return Apply(attacker, unchecked((byte)(damage * 2)));
    }

    public static CombatDamageResult Apply(
        CombatantState defender,
        int damage,
        Character? attacker = null,
        int? holyWaterDamage = null,
        CombatWeaponProfile? weapon = null,
        byte? breathElementMask = null,
        byte? ringFireElementMask = null)
    {
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        var breathDamageCancelled = breathElementMask is { } mask &&
            defender.Character.HasEffect(KnownEffectIds.ImmuneBreath) &&
            (mask & 0x20) != 0;
        var ringFireDamageCancelled = ringFireElementMask is { } ringMask &&
            defender.Character.HasEffect(KnownEffectIds.RingFireRes) &&
            (ringMask & 0x01) != 0 &&
            (ringMask & 0x08) == 0;
        if (breathDamageCancelled)
        {
            damage = 0;
        }
        if (ringFireDamageCancelled)
        {
            damage = 0;
        }
        if (defender.Character.Status == CreatureStatus.Dead &&
            !defender.Character.InPlay)
        {
            return new(0, [], null, breathDamageCancelled, ringFireDamageCancelled);
        }
        if (defender.Character.HasEffect(KnownEffectIds.CancelDamage))
        {
            // effhndlr.pas:1350-1353 calls NullifyAttack(0).
            damage = NullifyAttack(damage, 0, 0);
        }
        if (attacker is not null &&
            defender.Character.HasEffect(KnownEffectIds.NeedMagicWeapon))
        {
            var monsterExempt = attacker.Identity.Race == Race.Monster &&
                attacker.Progression.HighestLevel >= 4;
            var magicWeapon = weapon is { Plus: > 0 };
            if (!monsterExempt && !magicWeapon)
            {
                damage = 0;
            }
        }
        if (holyWaterDamage is { } waterDamage &&
            defender.Character.HasEffect(KnownEffectIds.HolyWater))
        {
            damage = waterDamage;
        }
        SpellId? spellInterrupted = null;
        if (damage > 0 && defender.QueuedSpell is { } queuedSpell)
        {
            defender.Character.Spells.ExpendMemorized(queuedSpell);
            defender.QueuedSpell = null;
            defender.QueuedSpellSource = null;
            defender.CanCast = false;
            spellInterrupted = queuedSpell;
        }

        var applied = TakeHitPoints(defender, damage);
        IReadOnlyList<EffectId> removed = [];
        if (!defender.Character.InPlay && defender.Character.Status is not (CreatureStatus.Okay or CreatureStatus.Animated))
        {
            removed = defender.RemoveHitPointZeroEffects();
        }

        return new(
            applied,
            removed,
            spellInterrupted,
            breathDamageCancelled,
            ringFireDamageCancelled)
        {
            ModifiedDamage = damage,
        };
    }

    /// <summary>
    /// charhlp.pas InflictDamage: the damage comes off the hit points. One brought to 0 is unconscious, dying with up to 9 more, and
    /// dead beyond that (an animated one at 0 already); it leaves play and loses its place in the turn order.
    /// </summary>
    /// <returns>The hit points taken.</returns>
    internal static int TakeHitPoints(CombatantState defender, int damage)
    {
        var hitPoints = defender.Character.CurrentHitPoints;
        var applied = Math.Min(hitPoints, damage);
        var excess = damage - applied;
        if (excess > 9 ||
            hitPoints == damage &&
            defender.Character.Status == CreatureStatus.Animated)
        {
            defender.Character.Status = CreatureStatus.Dead;
            defender.DyingTurns = 0;
        }
        else if (excess > 0)
        {
            defender.Character.Status = CreatureStatus.Dying;
            defender.DyingTurns = checked((byte)excess);
        }
        else if (hitPoints == damage)
        {
            defender.Character.Status = CreatureStatus.Unconscious;
            defender.DyingTurns = 0;
        }

        if (defender.Character.Status is not (
            CreatureStatus.Okay or CreatureStatus.Animated))
        {
            defender.Character.InPlay = false;
            defender.Character.CurrentHitPoints = 0;
            defender.Initiative = 0;
            return applied;
        }

        defender.Character.CurrentHitPoints =
            checked((byte)(hitPoints - applied));
        return applied;
    }
}
