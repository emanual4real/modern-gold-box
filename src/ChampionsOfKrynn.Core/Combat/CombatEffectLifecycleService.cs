using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class CombatEffectLifecycleService
{
    public static void ApplyAddition(
        CombatantState combatant,
        EffectId effect)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ApplyAction(
            combatant,
            effect);
    }

    /// <summary>
    /// cbtacts.pas:816-817 (RollAttacks) and magic.pas:858-859
    /// (ResolveSpell): RecalcStats on the defender, then its condition 11
    /// (DEFENDER_ARMOR_CLASS) handlers, before its armor class is read.
    /// </summary>
    /// <remarks>
    /// Of the condition 11 handlers only EffCoughing (effhndlr.pas:1021-
    /// 1031) writes the armor class, so it runs here; Blind, Shield and
    /// protection from evil/good are modifiers applied as the armor class
    /// is read (CombatantState.FrontArmorClass,
    /// CombatEffectConditionService.ApplyDefenderArmorClassCondition).
    /// PORT DEFECT (effhndlr.pas:892-895, 1027-1031): the source runs the
    /// handlers in effect order, so a cough after Shield replaces Shield's
    /// acCur[0]; the port applies Shield's cap after the cough whatever the
    /// order.
    /// PORT DEFECT (cbtacts.pas:816, magic.pas:858): without an item
    /// catalog nothing is recalculated, and the cough is not run again so
    /// it does not drop the armor class twice; its 'is coughing' message
    /// (effhndlr.pas:1023-1024) is skipped with it.
    /// </remarks>
    public static void PrepareDefenderArmorClass(CombatantState defender)
    {
        ArgumentNullException.ThrowIfNull(defender);
        if (defender.StatsRecalculation is not { } recalculate)
        {
            return;
        }

        recalculate(defender.Character);
        defender.RearArmorClass =
            defender.Character.Runtime.RearArmorClass ??
            defender.Character.Progression.BaseArmorClass;
        if (defender.Character.HasEffect(KnownEffectIds.Coughing))
        {
            ApplyAction(defender, KnownEffectIds.Coughing);
        }
    }

    public static AgedEffect ApplyExpired(
        CombatantState combatant,
        AgedEffect effect,
        bool outerLayerHandled = false)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ArgumentNullException.ThrowIfNull(effect);
        if (effect.OnRemove == 0)
        {
            return effect;
        }

        var handlerApplied = EffectHandlerDispatcher.Call(
            combatant.Character,
            effect.Id,
            new(
                effect.Id,
                0,
                effect.Strength,
                effect.OnRemove),
            removed: true);
        ApplyRemoval(combatant, effect.Id);
        SyncCharmSide(combatant, effect);
        // effhndlr.pas:982: the hammer's RecalcStats ran in ApplyAction.
        outerLayerHandled |=
            effect.Id == KnownEffectIds.SpiritualHammer &&
            combatant.StatsRecalculation is not null;
        var completedCombatAction =
            IsCombatActionEffect(effect.Id);
        return effect with
        {
            HandlerApplied = handlerApplied || outerLayerHandled,
            HandlerIncomplete =
                !(handlerApplied || outerLayerHandled) ||
                EffectHandlerDispatcher.RemovalNeedsOuterLayer(effect.Id) &&
                !outerLayerHandled &&
                !completedCombatAction,
        };
    }

    /// <summary>
    /// EffCharm (effhndlr.pas:835-856) on <paramref name="node"/> with
    /// removed False: the combat adapter of the portable handler. A first
    /// call on a node (strength bit 5 clear) also clears the creature's
    /// combat target (combatAddr^.target := nil) and calls CountTeams
    /// (charhlp.pas:1363-1375); the port clears
    /// <see cref="CombatantState.Target"/> and moves
    /// <see cref="CombatantState.Side"/> to the new hostile byte. The
    /// session's team counts are counted live from the sides, which is what
    /// CountTeams recomputes. Shared by the spell dispatch (magic.pas:1247,
    /// 2104-2106) and conditions 15 and 19.
    /// </summary>
    public static bool RunCharmHandler(
        CombatantState creature,
        ActiveEffect node)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(node);
        var firstCall = (node.Strength & 0x20) == 0;
        var handled = creature.Character.CallEffectHandler(
            KnownEffectIds.Charm,
            node,
            removed: false);
        if (firstCall)
        {
            creature.Target = null;
            creature.SetSide(creature.Character.Runtime.Hostile == 0
                ? CombatSide.Player
                : CombatSide.Enemy);
        }

        return handled;
    }

    /// <summary>
    /// effhndlr.pas:1027-1030: the rear armor class after a cough. acCur
    /// holds 60 minus the armor class, so acCur[1] above 52 dropping by 2
    /// is an armor class below 8 rising by 2, and 50 is armor class 10.
    /// </summary>
    internal static int CoughedArmorClass(int rearArmorClass) =>
        rearArmorClass < 8 ? rearArmorClass + 2 : 10;

    public static void ApplyRemoval(
        CombatantState combatant,
        EffectId effect)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ApplyAction(combatant, effect);
    }

    private static void ApplyAction(
        CombatantState combatant,
        EffectId effect)
    {
        if (effect == KnownEffectIds.Silence)
        {
            // effhndlr.pas:918-921 EffSilence ignores `removed`, so a
            // removal prints the message too, while item use is still
            // allowed.
            if (combatant.ItemUseAllowed)
            {
                combatant.EventSink?.Invoke(
                    new CombatCreatureMessageEvent(
                        combatant.Character.Identity.Id,
                        "is silenced",
                        Pause: true));
            }
            combatant.ItemUseAllowed = false;
            combatant.CanCast = false;
            combatant.SilenceBlocked = true;
            // PORT DEFECT: user override (2026-12-21), Death Knights of
            // Krynn effhndlr.pas:846-863 EffSilence: a pending spell is
            // lost ('lost a spell', RemoveSpell, EndActions), for CoK and
            // DKK. CoK (effhndlr.pas:916-922) leaves it to be cast.
            if (combatant.QueuedSpell is { } queuedSpell)
            {
                combatant.EventSink?.Invoke(
                    new CombatSpellLostEvent(
                        combatant.Character.Identity.Id));
                combatant.Character.Spells.ExpendMemorized(queuedSpell);
                combatant.EndActions();
            }
        }
        else if (effect == KnownEffectIds.Coughing)
        {
            // effhndlr.pas:1022-1024 EffCoughing ignores `removed`, so every
            // run (condition 11 or 15, the cloud, a removal) prints the
            // message while item use is still allowed.
            if (combatant.ItemUseAllowed)
            {
                combatant.EventSink?.Invoke(
                    new CombatCreatureMessageEvent(
                        combatant.Character.Identity.Id,
                        "is coughing",
                        Pause: true));
            }
            combatant.ItemUseAllowed = false;
            combatant.CanCast = false;
            // effhndlr.pas:1027-1031 EffCoughing: acCur[1] drops by 2 when
            // above 52, else becomes 50, and acCur[0] takes it. acCur
            // holds 60 minus the armor class; the port keeps the armor
            // class, so above 52 is below 8, a drop of 2 raises it by 2,
            // and 50 is armor class 10.
            // effhndlr.pas:1026: RecalcStats first, so a cough run again
            // (condition 11 or 15) starts from the recalculated value.
            // PORT DEFECT (effhndlr.pas:1026): RecalcStats runs only when
            // the session has an item catalog; without one the rule starts
            // from the rear armor class the combatant holds, so a second
            // cough drops it again.
            if (combatant.StatsRecalculation is { } recalculate)
            {
                recalculate(combatant.Character);
                combatant.RearArmorClass =
                    combatant.Character.Runtime.RearArmorClass ??
                    combatant.Character.Progression.BaseArmorClass;
            }
            var rear = CoughedArmorClass(combatant.RearArmorClass);
            combatant.Character.Runtime.FrontArmorClass = rear;
            combatant.Character.Runtime.RearArmorClass = rear;
            combatant.RearArmorClass = rear;
            // Unimplemented: effhndlr.pas:1032-1033, CombatPrintCreatureInfo
            // when the creature is curChar (a CombatCreatureInfoEvent with
            // MarkDirty false). The port does not track curChar, which the
            // cloud trigger swaps for the creature at the cell
            // (fxengine.pas:523-525, 531).
        }
        else if (effect == KnownEffectIds.Fear)
        {
            // effhndlr.pas:2037-2046 EffFear acts only when removed, so
            // callers must not run this on an addition; the port's Fear
            // callers (DragonFearEffectService, FrightenAllEnemiesEffect-
            // Service, CombatConfusionEffectService) set Turned themselves
            // as their source spell handlers do. The npc/quickFight half
            // runs in SideEffectRemovalHandler.
            combatant.Turned = false;
        }
        else if (effect == KnownEffectIds.SpiritualHammer)
        {
            // effhndlr.pas:982: RecalcStats after the hammer is removed
            // (SideEffectRemovalHandler, lines 951-952).
            // PORT DEFECT: skipped when the session has no item catalog.
            combatant.StatsRecalculation?.Invoke(combatant.Character);
        }
        else if (IsActionEndingEffect(effect))
        {
            combatant.EndActions();
        }
    }

    public static void ApplyRemoval(
        CombatantState combatant,
        ActiveEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (effect.OnRemove != 0)
        {
            ApplyRemoval(combatant, effect.Id);
            SyncCharmSide(combatant, effect);
        }
    }

    /// <summary>
    /// effhndlr.pas:835-843 EffCharm on removal sets hostile to the node's
    /// strength bit $40 (the hostile byte saved when the charm began), and
    /// effhndlr.pas:2011-2014 EffConfusedBerserk on removal sets hostile to
    /// the node's whole strength byte. CharHlp.CountTeams (charhlp.pas:
    /// 1363-1375) counts teams from that byte. The portable handler
    /// (<see cref="SideEffectRemovalHandler"/>) restores only the
    /// character; this moves <see cref="CombatantState.Side"/> to match, as
    /// CombatSpellEffectDispatcher.RunCharmHandler does when the charm
    /// starts. The new side is computed from the node's strength, so it
    /// does not depend on whether the handler has already run.
    /// PORT DEFECT: the source's removal does not clear the combat target
    /// (only the start does, effhndlr.pas:849), and neither does the port.
    /// </summary>
    private static void SyncCharmSide(
        CombatantState combatant,
        ActiveEffect effect)
    {
        if (effect.OnRemove != 0)
        {
            SyncRestoredSide(combatant, effect.Id, effect.Strength);
        }
    }

    private static void SyncCharmSide(
        CombatantState combatant,
        AgedEffect effect) =>
        SyncRestoredSide(combatant, effect.Id, effect.Strength);

    private static void SyncRestoredSide(
        CombatantState combatant,
        EffectId id,
        byte strength)
    {
        byte? hostile =
            id == KnownEffectIds.Charm ? (byte)((strength & 0x40) / 64) :
            id == KnownEffectIds.ConfusedBerserk ? strength :
            null;
        if (hostile is { } restored)
        {
            combatant.SetSide(restored == 0
                ? CombatSide.Player
                : CombatSide.Enemy);
        }
    }

    private static bool IsCombatActionEffect(EffectId effect) =>
        effect == KnownEffectIds.Silence ||
        effect == KnownEffectIds.Coughing ||
        effect == KnownEffectIds.Fear ||
        IsActionEndingEffect(effect);

    private static bool IsActionEndingEffect(EffectId effect) =>
        effect.ChampionsNumber is 27 or 31 or 51 or 52 or 53 or 106;
}
