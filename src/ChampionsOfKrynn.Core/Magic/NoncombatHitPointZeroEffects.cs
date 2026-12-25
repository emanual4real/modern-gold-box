using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// TriggerEffectsWithCondition(HIT_POINTS_ZERO) (fxengine.pas:437-441) as
/// KillCreature runs it outside combat (fxengine.pas:255): effects 68, 67,
/// 13, 32 and 70, in that order, each through TriggerEffect
/// (fxengine.pas:309-342), which calls the handler of the creature's first
/// node with the id. The combat counterpart is
/// <c>CombatHitPointZeroEffectService</c>.
/// </summary>
/// <remarks>
/// None of the five is an aura (fxengine.pas:321), so only the creature's
/// own node counts. GDVars.overrideFlag (fxengine.pas:267) is set only
/// while an item grants or takes its effect (effhndlr.pas:2111-2120), never
/// during a kill, so the override is not consulted.
/// </remarks>
internal static class NoncombatHitPointZeroEffects
{
    /// <returns>
    /// True when a handler that rolls a die was due and no
    /// <paramref name="random"/> was given, so its part did not run.
    /// </returns>
    public static bool Trigger(
        Character creature,
        IRandom? random,
        NoncombatAcidPoolList acidPools,
        List<CreatureMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(acidPools);
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(messages);
        var incomplete = false;
        if (creature.HasEffect(KnownEffectIds.ExplodeWhenDowned))
        {
            QueueExplosion(creature);
        }
        if (creature.HasEffect(KnownEffectIds.DisarmAttacker))
        {
            if (random is null)
            {
                incomplete = true;
            }
            else
            {
                DisarmAttacker(random);
            }
        }
        if (creature.HasEffect(KnownEffectIds.ReviveAsMad))
        {
            ReviveAsMad(creature, messages, removeEffect: true);
        }
        if (creature.HasEffect(KnownEffectIds.Animated))
        {
            TransformOnDeath(creature, messages);
        }
        if (creature.HasEffect(KnownEffectIds.CreateAcidPool))
        {
            if (random is null)
            {
                incomplete |= creature.CurrentHitPoints <= 0 ||
                    !creature.InPlay;
            }
            else
            {
                CreateAcidPool(creature, random, acidPools, messages);
            }
        }
        return incomplete;
    }

    // effhndlr.pas:1503-1515 EffQueueExplosion. A creature out of play is
    // marked exploded and loses effect 68.
    // SOURCE DEFECT (effhndlr.pas:1507-1512): outside combat it is also put
    // in GDVars.explosionQueue, which only ProcessExplodingCreatures reads
    // (fxengine.pas:1106-1140, in combat) and combat start empties
    // (combatst.pas:869) before any read, so the entry is never used; the
    // port keeps no queue outside combat.
    private static void QueueExplosion(Character creature)
    {
        if (creature.InPlay)
        {
            return;
        }
        creature.Status = CreatureStatus.Exploded;
        creature.RemoveEffect(KnownEffectIds.ExplodeWhenDowned);
    }

    // effhndlr.pas:1471-1501 EffDisarmAttacker. Turbo Pascal evaluates the
    // condition of line 1477 left to right and stops at the first False,
    // so the d20 against curChar's Dexterity is always drawn.
    // SOURCE DEFECT (effhndlr.pas:1477-1479): the rest of the condition
    // reads GDVars.currentSpell, left from the last spell, and
    // CalcDistance(curChar, creature) (charhlp.pas:1393), which builds a
    // target list from combatAddr^ and the arena that CombatDoneCleanup
    // (combat.pas:64-96) has freed. C# cannot read freed memory, so the
    // port draws the die and disarms no one: outside combat there is no
    // attacker standing next to the creature.
    private static void DisarmAttacker(IRandom random) =>
        random.Next(1, 20);

    // effhndlr.pas:860-873 EffReviveAsMad with ReviveDeadCreature
    // (fxengine.pas:1084-1104). Outside combat IsValidCreatureLoc accepts
    // any place (cbtmap.pas:586, 616), so the revival always succeeds.
    internal static void ReviveAsMad(
        Character creature,
        List<CreatureMessage> messages,
        bool removeEffect)
    {
        if (creature.Status == CreatureStatus.Okay)
        {
            return;
        }
        Revive(creature, "goes mad!", messages);
        creature.AddEffect(new(KnownEffectIds.Animated, 0, 255, 0));
        creature.AddEffect(new(KnownEffectIds.Immolate, 0, 255, 0));
        creature.AddEffect(new(KnownEffectIds.CombatBonus, 0, 255, 0));
        creature.AddEffect(new(KnownEffectIds.EndTransformation, 6, 255, 1));
        // effhndlr.pas:871 removes handlerData, the first effect 13 node
        // that TriggerEffect found (fxengine.pas:320). An item coming off
        // passes removeEffect false: its node is the one being freed
        // (NoncombatItemRemoval).
        if (removeEffect)
        {
            creature.RemoveEffect(KnownEffectIds.ReviveAsMad);
        }
        creature.Spells.ClearMemorized();
    }

    // effhndlr.pas:1037-1055 EffTransformOnDeath, revived as above.
    private static void TransformOnDeath(
        Character creature,
        List<CreatureMessage> messages)
    {
        if (creature.Status == CreatureStatus.Okay)
        {
            return;
        }
        Revive(creature, "Arises in a new form", messages);
        creature.AddEffect(new(KnownEffectIds.CancelDamage, 0, 255, 0));
        creature.AddEffect(new(KnownEffectIds.ExplodeOnRemoval, 3, 255, 0));
        creature.AddEffect(new(KnownEffectIds.ZapNearbyEnemy, 0, 255, 0));
        creature.RemoveEffect(KnownEffectIds.Animated);
        creature.RemoveEffect(new(EffectKind.BlindBreathOrBolt));
        creature.RemoveEffect(KnownEffectIds.Immolate);
        creature.RemoveEffect(KnownEffectIds.CombatBonus);
        creature.RemoveEffect(KnownEffectIds.EndTransformation);
    }

    // fxengine.pas:1088-1101 ReviveDeadCreature outside combat: Okay, in
    // play, 20 hit points, then PrintNameStringAnim, which outside combat
    // is PrintCreatureMessage with a pause (charhlp.pas:1288-1289).
    // CountTeams (charhlp.pas:1362-1374) recounts GDVars.teamCount, which
    // only combat reads and combat start recounts; the port counts teams
    // live from the combatants, so it has nothing to update here.
    private static void Revive(
        Character creature,
        string text,
        List<CreatureMessage> messages)
    {
        creature.Status = CreatureStatus.Okay;
        creature.InPlay = true;
        creature.CurrentHitPoints = 20;
        messages.Add(new(creature.Identity.Id, text, creature.InPlay));
    }

    // effhndlr.pas:1522-1577 EffCreateAcidPool outside combat: a fallen
    // creature's pool node is linked into GDVars.acidPoolHead, with the
    // count of its earlier nodes as the instance id, and the creature gets
    // effect 80 for 1d6 minutes with that strength and 'dissolves into
    // acid!'. A later effect 80 expiry finds the node and prints 'The acid
    // drains away..' (effhndlr.pas:1787; CampSession).
    // SOURCE DEFECT (effhndlr.pas:1541-1572): the node's cell comes from
    // combatAddr^ and its terrain from GDVars.arena, which CombatDoneCleanup
    // (combat.pas:64-96) has freed, and line 1572 writes into that arena.
    // C# cannot read or write freed memory, so the port keeps only the
    // owner and instance id (NoncombatAcidPoolList).
    // effhndlr.pas:1538 draws the die before line 1539 fills the node.
    private static void CreateAcidPool(
        Character creature,
        IRandom random,
        NoncombatAcidPoolList acidPools,
        List<CreatureMessage> messages)
    {
        if (creature.CurrentHitPoints > 0 && creature.InPlay)
        {
            return;
        }
        var instanceId = acidPools.Add(creature.Identity.Id);
        var duration = (byte)random.Next(1, 6);
        creature.AddEffect(new(
            KnownEffectIds.RemoveAcidPool,
            duration,
            instanceId,
            1));
        // SOURCE DEFECT (effhndlr.pas:1573-1574): ScrollView
        // (cbtmap.pas:386-400) builds the combat view from the freed arena
        // and creature slots; C# cannot read them, so nothing is drawn.
        messages.Add(new(
            creature.Identity.Id,
            "dissolves into acid!",
            creature.InPlay));
    }
}
