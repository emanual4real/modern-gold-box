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
            // PORT DEFECT: effhndlr.pas:1026-1032 EffCoughing runs
            // RecalcStats, then lowers acCur[1] by 2 when above 52 (else
            // sets 50) and copies it to acCur[0]; the port sets both to 50.
            combatant.Character.Runtime.FrontArmorClass = 50;
            combatant.Character.Runtime.RearArmorClass = 50;
            combatant.RearArmorClass = 50;
        }
        else if (effect == KnownEffectIds.Fear)
        {
            combatant.Turned = false;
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
