using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>CoK's own handlers that change the arena or who and what is in it: pools, clouds, explosions, gated allies (effhndlr.pas).</summary>
internal static class ChampionsArenaEffects
{
    private const byte HammerNameId = 121;

    public static void Register(ChampionsEffectEngine engine)
    {
        engine.Register(EffectKind.DisarmAttacker, DisarmAttacker);

        // EffQueueExplosion (1503-1516).
        engine.Register(EffectKind.ExplodeWhenDowned, (e, call) => e.Session.QueueDownedExplosion(call.Creature));

        // EffCreateAcidPool (1518-1577) and EffRemoveAcidPool (1767-1830).
        engine.Register(
            EffectKind.AcidPoolOnFall,
            (e, call) => new CombatHitPointZeroEffectService(e.Random).ApplyCreateAcidPool(e.Session, call.Creature));
        engine.Register(EffectKind.DrainAcidPool, DrainAcidPool);

        // DECIDED (user, 2026-12-24, MG-5): EffClearStinkingCloud (1138-1205) has nothing to clear; a cloud is its own record
        // (CombatCloudNode) and no spell adds effect 40.
        engine.Register(EffectKind.ClearStinkingCloud, (_, _) => { });

        // EffGateInDeadAllies (1646-1724).
        engine.Register(
            EffectKind.GateInDeadAllies,
            (e, call) => CombatConditionFifteenTargetService.GateInDeadAllies(
                e.Session,
                call.Creature,
                revived => e.Messages.NameAnimation(revived, true, CombatConditionFifteenTargetService.GatesInText),
                () => e.Remove(call.Creature, EffectKind.GateInDeadAllies)));
    }

    private static void DrainAcidPool(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (engine.Session.DrainAcidPool(call.Creature.Character.Identity.Id, call.Node?.Strength ?? 0))
        {
            engine.Messages.SpellLine("The acid drains away..");
        }
    }

    // EffDisarmAttacker (1471-1501): the creature that struck this one down from the next cell may lose its weapon to it.
    // DECIDED (user, 2026-12-21): the creature "is turned to stone" and the attacker's "weapon is stuck in the stone", DKK's texts
    // (gdconsts.pas:875, DKK); CoK prints nothing for the first and 'loses his weapon' (1479) for the second.
    private static void DisarmAttacker(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        engine.Messages.CreatureMessage(call.Creature, "is turned to stone", true);
        if (engine.State.CurrentCreature is not { } attacker ||
            engine.Session.IsExplosionBusy ||
            attacker.QueuedSpell is not null ||
            attacker.PrimaryWeapon is { Ranged: true } ||
            CombatPositionGeometry.ChebyshevDistance(attacker.Position, call.Creature.Position) != 1)
        {
            return;
        }

        var dexterity = attacker.Character.Abilities[Ability.Dexterity].Current;
        if (unchecked((sbyte)(dexterity - 3)) > engine.Roll(1, 20) || ReadiedWeapon(engine, attacker) is not { Cursed: false } weapon)
        {
            return;
        }

        // The message comes before the test for the hammer (1479-1481), so a hammer is announced but kept.
        engine.Messages.CreatureMessage(attacker, "weapon is stuck in the stone", true);
        if (weapon.Type == KnownItemTypes.SpiritualHammer && weapon.ThirdNameId == HammerNameId)
        {
            return;
        }

        weapon.Equipped = false;
        attacker.Character.RemoveItem(weapon.Id);
        engine.Session.BankDisarmedWeapon(attacker.Character.Identity.Id, weapon);
        engine.Session.RefreshDisarmed(attacker);
        engine.DisarmedItem ??= weapon.Id;
    }

    // With item data the readied slot decides, so that an unarmed attacker does not lose its armor; without it no slots are built and the
    // first readied item stands for the weapon.
    private static Item? ReadiedWeapon(ChampionsEffectEngine engine, CombatantState attacker)
    {
        var readied = attacker.Character.Runtime.Equipped[0];
        return attacker.Character.Inventory.FirstOrDefault(item =>
            item.Equipped && (readied == item || (readied is null && !engine.Session.HasItemData)));
    }
}
