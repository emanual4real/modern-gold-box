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
            combatant.ItemUseAllowed = false;
            combatant.CanCast = false;
        }
        else if (effect == KnownEffectIds.Coughing)
        {
            combatant.ItemUseAllowed = false;
            combatant.CanCast = false;
            // effhndlr.pas:1027-1031 EffCoughing: acCur[1] drops by 2 when
            // above 52, else becomes 50, and acCur[0] takes it. acCur
            // holds 60 minus the armor class; the port keeps the armor
            // class, so above 52 is below 8, a drop of 2 raises it by 2,
            // and 50 is armor class 10.
            // effhndlr.pas:1026: RecalcStats first, so a cough run again
            // (condition 11 or 15) starts from the recalculated value.
            // PORT DEFECT (effhndlr.pas:1026): only the equipment part of
            // RecalcStats (charhlp RecalcStats is Partial), and only when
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
            var rear = combatant.RearArmorClass < 8
                ? combatant.RearArmorClass + 2
                : 10;
            combatant.Character.Runtime.FrontArmorClass = rear;
            combatant.Character.Runtime.RearArmorClass = rear;
            combatant.RearArmorClass = rear;
        }
        else if (effect == KnownEffectIds.Fear)
        {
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
        }
    }

    private static bool IsCombatActionEffect(EffectId effect) =>
        effect == KnownEffectIds.Silence ||
        effect == KnownEffectIds.Coughing ||
        effect == KnownEffectIds.Fear ||
        IsActionEndingEffect(effect);

    private static bool IsActionEndingEffect(EffectId effect) =>
        effect.Value is 27 or 31 or 51 or 52 or 53 or 106;
}
