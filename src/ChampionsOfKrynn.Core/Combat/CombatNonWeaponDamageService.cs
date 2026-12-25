using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// The in-combat half of fxengine.pas:974-1033 InflictNonWeaponDamage
/// that follows the damage reduction: the damage message, InflictDamage,
/// the lost spell, "Goes Down" and the hit-point-zero handling, recorded
/// as ordered events on the session.
/// </summary>
/// <remarks>
/// Conditions 6 and 20 and the save reduction (lines 980-988) are the
/// caller's (<see cref="CombatIncomingDamageEffectService"/> and the save
/// rules); <paramref name="damage"/> here is the resulting
/// GDVars.currentDamage.
/// </remarks>
public static class CombatNonWeaponDamageService
{
    /// <summary>
    /// Deals <paramref name="damage"/> to <paramref name="target"/> in
    /// combat. Nothing happens unless the damage is positive and the target
    /// is in play (lines 989-990). Otherwise records, in order:
    /// <list type="number">
    /// <item><see cref="CombatNonWeaponDamageEvent"/> (lines 991-1003);</item>
    /// <item>after InflictDamage (line 1004), with castOk cleared (line
    /// 1006), <see cref="CombatSpellLostEvent"/> for a creature that was
    /// casting, whose spell and actions end (lines 1007-1011);</item>
    /// <item>for a creature now out of play,
    /// <see cref="CombatNonWeaponGoesDownEvent"/> (lines 1013-1019), then
    /// RemoveEffectsHp0 and condition 13, then CreatureDowned while it is
    /// still out of play and not Exploded, or else
    /// <see cref="CombatPauseEvent"/> (lines 1023-1028);</item>
    /// <item><see cref="CombatMessageWindowClearedEvent"/> (line 1031).</item>
    /// </list>
    /// </summary>
    /// <param name="attacker">
    /// The creature condition 13 treats as the attacker: the source's
    /// GDVars.curChar, read by the disarm handler (effhndlr.pas:1476-1479);
    /// null where the port's caller has none.
    /// </param>
    /// <returns>The damage result, or null when nothing was dealt.</returns>
    public static CombatDamageResult? Inflict(
        CombatSession session,
        CombatantState target,
        int damage,
        byte elementMask,
        CombatantState? attacker = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        if (damage == 0 || !target.Character.InPlay)
        {
            return null;
        }

        var result = CombatDamageService.Apply(target, damage);
        var id = target.Character.Identity.Id;
        // GDVars.currentDamage is a Byte; the port's damage effects can
        // only lower a Byte damage.
        session.RecordEvent(new CombatNonWeaponDamageEvent(
            id,
            checked((byte)result.ModifiedDamage),
            elementMask));
        // Line 1006: castOk := 0 for every creature damaged in combat.
        target.CanCast = false;
        if (result.SpellInterrupted is not null)
        {
            // Lines 1007-1011: 'lost a spell' (pause and clear), RemoveSpell
            // (done by CombatDamageService) and EndActions.
            session.RecordEvent(new CombatSpellLostEvent(id));
            target.EndActions();
        }
        if (!target.Character.InPlay)
        {
            session.RecordEvent(new CombatNonWeaponGoesDownEvent(
                id,
                target.Character.Status));
            session.ResolveHitPointZeroEffects(
                target,
                attacker,
                creatureDowned: true,
                out var downed);
            if (!downed)
            {
                // Line 1028: PauseOnly when condition 13 brought it back
                // or it exploded.
                session.RecordEvent(new CombatPauseEvent());
            }
        }
        session.RecordEvent(new CombatMessageWindowClearedEvent());
        return result;
    }

    /// <summary>
    /// fxengine.pas:991-1002: "takes N points of damage " (or "takes 1
    /// point of damage ") with the element of
    /// <c>elementMask and $F7</c> (1 Fire, 2 Cold, 4 Electricity, $10
    /// Acid), then "from Magic" when <c>(elementMask and $08) =
    /// elementMask</c>, which holds for masks 0 and 8.
    /// </summary>
    public static string DamageText(byte damage, byte elementMask)
    {
        var text = damage != 1
            ? $"takes {damage} points of damage "
            : "takes 1 point of damage ";
        text += (elementMask & 0xF7) switch
        {
            0x01 => "from Fire",
            0x02 => "from Cold",
            0x04 => "from Electricity",
            0x10 => "from Acid",
            _ => string.Empty,
        };
        if ((elementMask & 0x08) == elementMask)
        {
            text += "from Magic";
        }
        return text;
    }

    /// <summary>
    /// fxengine.pas:1014-1018: "Goes Down", with ", and is Dying" for a
    /// Dying creature, replaced by "is killed" for Dead, Stoned or Gone.
    /// </summary>
    public static string GoesDownText(CreatureStatus status) =>
        status switch
        {
            CreatureStatus.Dying => "Goes Down, and is Dying",
            CreatureStatus.Dead or
            CreatureStatus.Stoned or
            CreatureStatus.Gone => "is killed",
            _ => "Goes Down",
        };
}
