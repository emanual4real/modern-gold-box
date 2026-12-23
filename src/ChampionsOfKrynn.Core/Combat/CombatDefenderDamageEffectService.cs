using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatDefenderDamageEffectService
{
    private readonly IRandom random;

    public CombatDefenderDamageEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    /// <summary>
    /// The defender's condition-5 effects on one hit's damage, in
    /// fxengine.pas:392-395 order. <paramref name="damagingItemPlus"/> is
    /// the plus of the item FindDamagingWeapon returns for the attacker
    /// (effhndlr.pas:1223-1232): the fired or thrown ammunition, or the
    /// readied weapon when there is none; null means the readied weapon.
    /// Effect messages are appended to <paramref name="events"/>.
    /// </summary>
    public CombatDefenderDamageResult Apply(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage,
        ICollection<CombatEvent> events,
        sbyte? damagingItemPlus = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        var missileAvoided = false;
        foreach (var effectId in
                 CombatEffectConditionService.GetEffectIds(5))
        {
            if (!defender.Character.HasEffect(effectId))
            {
                continue;
            }

            if (effectId == KnownEffectIds.CancelDamage)
            {
                damage = CombatDamageService.NullifyAttack(
                    damage,
                    0,
                    0);
            }
            else if (effectId == KnownEffectIds.MirrorImage)
            {
                if (TryMirrorImage(defender))
                {
                    // effhndlr.pas:1007-1008 EffMirrorImage: NullifyAttack(0),
                    // then 'lost an image' at row 10 with the effect pause.
                    damage = 0;
                    events.Add(new CombatCreatureMessageEvent(
                        defender.Character.Identity.Id,
                        "lost an image",
                        Pause: true));
                }
            }
            else if (effectId ==
                     KnownEffectIds.ProtectionFromNormalMissiles)
            {
                // effhndlr.pas:1234-1238 EffProtNormalMissiles: a plus-zero
                // damaging item lets the defender avoid it at chance 100.
                if (attacker.PrimaryWeapon is { } weapon &&
                    (damagingItemPlus ?? weapon.Plus) == 0 &&
                    AvoidMissile(attacker, defender, 100, events))
                {
                    damage = 0;
                    missileAvoided = true;
                }
            }
            else if (effectId == KnownEffectIds.HalfSlashPierce)
            {
                // PORT DEFECT: effhndlr.pas:1956-1960 and 1902-1904 read the
                // defense flags of FindDamagingWeapon's item (the ammunition
                // when one is fired) and halve nothing when it is nil; the
                // port reads the readied weapon's flags and treats no
                // weapon as flags 0, which halves here.
                var defenseFlags =
                    attacker.PrimaryWeapon?.DefenseFlags ?? 0;
                if (defenseFlags == 0 ||
                    (defenseFlags & 0x01) != 0)
                {
                    damage >>= 1;
                }
            }
            else if (effectId == KnownEffectIds.HalfPierceBash)
            {
                if (((attacker.PrimaryWeapon?.DefenseFlags ?? 0) & 0x81) != 0)
                {
                    damage >>= 1;
                }
            }
            // PORT DEFECT: effhndlr.pas:1976-1977 tests the plus of
            // FindDamagingWeapon's item (the fired or thrown ammunition when
            // there is one); NeedsMagicWeapon tests the readied weapon and
            // ignores damagingItemPlus.
            else if (effectId == KnownEffectIds.NeedMagicWeapon &&
                NeedsMagicWeapon(attacker))
            {
                damage = 0;
            }
            else if (effectId == KnownEffectIds.HolyWater)
            {
                damage = ApplyHolyWater(attacker, defender, damage);
            }
            else if (effectId == KnownEffectIds.ZapAttacker &&
                CombatPositionGeometry.ChebyshevDistance(
                    attacker.Position,
                    defender.Position) < 2)
            {
                ZapAttacker(session, attacker, damage, events);
            }
        }

        return new(damage, missileAvoided);
    }

    /// <summary>
    /// effhndlr.pas:1206-1218 AvoidMissile: with a readied weapon
    /// (equipped[0]) and the defender more than one cell away, a d100 at
    /// most <paramref name="chance"/> prints "Avoids it" for the defender
    /// at row 10 with the effect pause (CombatCreatureMessageEvent with
    /// Pause) and zeroes the damage. The d100 is rolled only once both
    /// earlier tests pass (Turbo Pascal short-circuit evaluation). The
    /// source also sets gAttackRoll to -1 and decrements hitsMade[1];
    /// the caller mirrors those in its attack result.
    /// SOURCE DEFECT: hitsMade[1] is decremented even for a phase-2 hit;
    /// hitsMade is never read after RollAttacks resets it, so nothing
    /// observable follows.
    /// PORT DEFECT: CalcDistance (charhlp.pas:1421-1436) takes the target
    /// list's doubled distance from the attacker's footprint, ignoring
    /// terrain; the port measures cell to cell, which matches only for
    /// one-cell icons.
    /// </summary>
    public bool AvoidMissile(
        CombatantState attacker,
        CombatantState defender,
        byte chance,
        ICollection<CombatEvent> events)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentNullException.ThrowIfNull(events);
        if (attacker.PrimaryWeapon is null ||
            CombatPositionGeometry.ChebyshevDistance(
                attacker.Position,
                defender.Position) <= 1 ||
            random.Next(1, 100) > chance)
        {
            return false;
        }

        events.Add(new CombatCreatureMessageEvent(
            defender.Character.Identity.Id,
            "Avoids it",
            Pause: true));
        return true;
    }

    private bool TryMirrorImage(CombatantState defender)
    {
        var image = defender.Character.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.MirrorImage);
        if (image is null ||
            random.Next(1, (image.Strength >> 4) + 1) <= 1)
        {
            return false;
        }

        defender.Character.TryDecrementEffectStrength(
            KnownEffectIds.MirrorImage);
        return true;
    }

    /// <summary>
    /// effhndlr.pas:2048-2063 EffZapAttacker for an adjacent attacker (the
    /// source's GDVars.curChar): 'gets zapped' at row 10 with the effect
    /// pause, then InflictNonWeaponDamage(curChar, currentDamage * 2, 0,
    /// False) with element mask $08 ("from Magic"). The pending damage
    /// is left unchanged for the defender. Session events are drained into
    /// <paramref name="events"/> in order.
    /// SOURCE DEFECT: currentDamage is a Byte, so twice the damage wraps.
    /// Unimplemented: InflictNonWeaponDamage first runs conditions 6 and 20
    /// on the zapped creature (fxengine.pas:980-986), as in
    /// <see cref="CombatAdjacencyEffectService"/>.
    /// </summary>
    private static void ZapAttacker(
        CombatSession session,
        CombatantState attacker,
        int damage,
        ICollection<CombatEvent> events)
    {
        session.RecordEvent(new CombatCreatureMessageEvent(
            attacker.Character.Identity.Id,
            "gets zapped",
            Pause: true));
        CombatNonWeaponDamageService.Inflict(
            session,
            attacker,
            unchecked((byte)(damage * 2)),
            elementMask: 0x08,
            attacker: attacker);
        foreach (var combatEvent in session.TakeEvents())
        {
            events.Add(combatEvent);
        }
    }

    private static bool NeedsMagicWeapon(CombatantState attacker)
    {
        var monsterExempt =
            attacker.Character.Identity.Race == Race.Monster &&
            attacker.Character.Progression.HighestLevel >= 4;
        var magicWeapon = attacker.PrimaryWeapon is { Plus: > 0 };
        return !monsterExempt && !magicWeapon;
    }

    private int ApplyHolyWater(
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        if (!attacker.Character.Inventory.Any(item =>
                item.Equipped &&
                item.Type == KnownItemTypes.HolyWaterVial))
        {
            return damage;
        }

        return random.Next(1, 6) + 1;
    }
}
