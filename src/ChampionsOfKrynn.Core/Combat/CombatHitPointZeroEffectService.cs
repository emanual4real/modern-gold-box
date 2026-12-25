using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatHitPointZeroEffectService
{
    private readonly IRandom random;

    public CombatHitPointZeroEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public ItemId? Apply(
        CombatSession session,
        CombatantState creature,
        EffectId effect,
        CombatantState? attacker)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(creature);

        if (effect == KnownEffectIds.Feebleminded)
        {
            session.QueueFeeblemindedExplosion(creature);
        }
        else if (effect == KnownEffectIds.DisarmAttacker)
        {
            // DECIDED: user override (2026-12-21): a creature with this
            // effect (the Baaz) is announced as turning to stone. CoK prints
            // nothing here (effhndlr.pas:1471-1501); the text is DKK's
            // turnedToStoneText (gdconsts.pas:875).
            session.AddEvent(new CombatCreatureMessageEvent(
                creature.Character.Identity.Id,
                "is turned to stone",
                Pause: true));
            return attacker is null
                ? null
                : TryDisarmAttacker(session, attacker, creature);
        }
        else if (effect == KnownEffectIds.ReviveAsMad)
        {
            ApplyReviveAsMad(session, creature);
        }
        else if (effect == KnownEffectIds.Animated)
        {
            ApplyTransformOnDeath(session, creature);
        }
        else if (effect == KnownEffectIds.CreateAcidPool)
        {
            ApplyCreateAcidPool(session, creature);
        }
        else
        {
            throw new ArgumentOutOfRangeException(
                nameof(effect),
                effect,
                "The effect is not owned by the hit-point-zero condition.");
        }

        return null;
    }

    /// <param name="removeEffect">
    /// False when the effect's own node is already gone, as when an item
    /// that grants it comes off (effhndlr.pas:872 removes handlerData, the
    /// node being removed, so no other effect 13 may go).
    /// </param>
    public static void ApplyReviveAsMad(
        CombatSession session,
        CombatantState target,
        bool removeEffect = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Character.Status == CreatureStatus.Okay)
        {
            return;
        }

        // effhndlr.pas:860-873
        target.Character.Status = CreatureStatus.Okay;
        target.Character.InPlay = true;
        // fxengine.pas:1088 ReviveDeadCreature: IsValidCreatureLoc with
        // moving True.
        if (!session.TryRestoreToArena(target, moving: true))
        {
            return;
        }
        target.Character.CurrentHitPoints = 20;
        target.Character.AddEffect(new(
            KnownEffectIds.Animated,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.Immolate,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.CombatBonus,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.EndTransformation,
            6,
            255,
            1));
        if (removeEffect)
        {
            target.Character.RemoveEffect(KnownEffectIds.ReviveAsMad);
        }
        target.Character.Spells.ClearMemorized();
    }

    public static void ApplyTransformOnDeath(
        CombatSession session,
        CombatantState target)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Character.Status == CreatureStatus.Okay)
        {
            return;
        }

        // effhndlr.pas:1037-1056
        target.Character.Status = CreatureStatus.Okay;
        target.Character.InPlay = true;
        // fxengine.pas:1088 ReviveDeadCreature: IsValidCreatureLoc with
        // moving True.
        if (!session.TryRestoreToArena(target, moving: true))
        {
            return;
        }
        target.Character.CurrentHitPoints = 20;
        target.Character.AddEffect(new(
            KnownEffectIds.CancelDamage,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.ExplodeOnRemoval,
            3,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.ZapNearbyEnemy,
            0,
            255,
            0));
        target.Character.RemoveEffect(KnownEffectIds.Animated);
        target.Character.RemoveEffect(new(EffectKind.DispellingEvil));
        target.Character.RemoveEffect(KnownEffectIds.Immolate);
        target.Character.RemoveEffect(KnownEffectIds.CombatBonus);
        target.Character.RemoveEffect(KnownEffectIds.EndTransformation);
    }

    public (CombatPosition? Position, byte? Duration) ApplyCreateAcidPool(
        CombatSession session,
        CombatantState creature)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Character.CurrentHitPoints > 0 &&
            creature.IsInPlay)
        {
            return (null, null);
        }

        var ownedCount = (byte)creature.Character.Effects.Count(effect =>
            effect.Id == KnownEffectIds.RemoveAcidPool);
        var duration = (byte)random.Next(1, 6);
        creature.Character.AddEffect(new(
            KnownEffectIds.RemoveAcidPool,
            duration,
            ownedCount,
            1));
        var node = session.CreateAcidPool(creature, ownedCount);
        // effhndlr.pas:1575
        session.AddEvent(new CombatCreatureMessageEvent(
            creature.Character.Identity.Id,
            "dissolves into acid!"));
        return (node?.Position, duration);
    }

    private ItemId? TryDisarmAttacker(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender)
    {
        if (session.IsExplosionBusy ||
            attacker.QueuedSpell is not null ||
            attacker.PrimaryWeapon is { Ranged: true } ||
            CombatPositionGeometry.ChebyshevDistance(
                attacker.Position,
                defender.Position) != 1)
        {
            return null;
        }

        var dexterity =
            attacker.Character.Abilities[Ability.Dexterity].Current;
        if (unchecked((sbyte)(dexterity - 3)) > random.Next(1, 20))
        {
            return null;
        }

        // With item data the readied slot is authoritative: an unarmed
        // attacker must not lose armor. Without it (no slots are built),
        // the first readied item stands for the weapon.
        var readied = attacker.Character.Runtime.Equipped[0];
        var weapon = attacker.Character.Inventory.FirstOrDefault(item =>
            item.Equipped &&
            (readied == item ||
             (readied is null && !session.HasItemData)));
        if (weapon is null || weapon.Cursed)
        {
            return null;
        }

        // effhndlr.pas:1479-1481: the message prints before the Spiritual
        // Hammer test, so a hammer is announced but kept.
        // DECIDED: user override (2026-12-21): the source prints
        // 'loses his weapon' (effhndlr.pas:1479).
        session.AddEvent(new CombatCreatureMessageEvent(
            attacker.Character.Identity.Id,
            "weapon is stuck in the stone",
            Pause: true));
        if (weapon.Type == KnownItemTypes.SpiritualHammer &&
            weapon.ThirdNameId == 121)
        {
            return null;
        }

        weapon.Equipped = false;
        attacker.Character.RemoveItem(weapon.Id);
        session.BankDisarmedWeapon(
            attacker.Character.Identity.Id,
            weapon);
        // effhndlr.pas:1482 and 1497-1499: unreadying recalculates the
        // attacker, then CombatPrintCreatureInfo shows the result.
        session.RefreshDisarmed(attacker);
        return weapon.Id;
    }
}
