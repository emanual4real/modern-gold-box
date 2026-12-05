using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public static class EffectHandlerDispatcher
{
    public static bool CanHandleRemoval(EffectId id) =>
        IsRemovalHandledWithoutStateChange(id) ||
        id == KnownEffectIds.Friends ||
        id == KnownEffectIds.StrengthBonus ||
        id == KnownEffectIds.StrengthBonusTwelve ||
        SideEffectRemovalHandler.CanHandle(id);

    public static bool RemovalNeedsOuterLayer(EffectId id) =>
        id == KnownEffectIds.Charm ||
        id == KnownEffectIds.ClearStinkingCloud ||
        id == KnownEffectIds.SpiritualHammer ||
        id == KnownEffectIds.ConfusedBerserk ||
        id == KnownEffectIds.Silence ||
        id == KnownEffectIds.Coughing ||
        IsCombatActionEffect(id) ||
        id == KnownEffectIds.Fear ||
        id == KnownEffectIds.ExplodeOnRemoval;

    public static bool Call(
        Character character,
        EffectId id,
        ActiveEffect? node,
        bool removed)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.EffectHandlerOverride is { } overrideHandler)
        {
            return overrideHandler(character, id, node, removed);
        }

        if (node is null)
        {
            return false;
        }

        if (!removed)
        {
            return Apply(character, id, node);
        }

        if (IsRemovalHandledWithoutStateChange(id))
        {
            return true;
        }

        if (id == KnownEffectIds.Friends)
        {
            if (removed)
            {
                new AbilityRecalculationService()
                    .Recalculate(character, Ability.Charisma);
            }
            return true;
        }

        if (id == KnownEffectIds.StrengthBonus ||
            id == KnownEffectIds.StrengthBonusTwelve)
        {
            if (removed)
            {
                new AbilityRecalculationService()
                    .Recalculate(character, Ability.Strength);
            }
            return true;
        }

        return SideEffectRemovalHandler.TryApply(
            character,
            id,
            node.Strength);
    }

    private static bool IsRemovalHandledWithoutStateChange(EffectId id) =>
        id.Value is 1 or 2 or 5 or 6 or 7 or 8 or 9 or 10 or
            16 or 17 or 19 or 20 or 24 or 25 or 36 or 55 or 91 or
            92 or 102 or 109 or 113 or 116;

    private static bool IsCombatActionEffect(EffectId id) =>
        id.Value is 27 or 31 or 51 or 52 or 53 or 106;

    private static bool Apply(
        Character character,
        EffectId id,
        ActiveEffect node)
    {
        if (id == KnownEffectIds.Charm)
        {
            if ((node.Strength & 0x20) != 0)
            {
                return true;
            }

            var strength = unchecked((byte)(
                node.Strength + 0x20 +
                character.Runtime.Hostile * 64));
            character.ReplaceEffectNode(node, node with
            {
                Strength = strength,
            });
            character.Runtime.Hostile =
                unchecked((sbyte)(strength / 128));
            character.Runtime.QuickFight = 1;
            if (character.Identity.Npc <= 0x7F)
            {
                character.Identity.SetNpc(0xB3);
            }
            character.Runtime.Morale = 100;
            return true;
        }

        if (id == KnownEffectIds.Friends)
        {
            new AbilityRecalculationService()
                .Recalculate(character, Ability.Charisma);
            return true;
        }

        if (id == KnownEffectIds.StrengthBonus ||
            id == KnownEffectIds.StrengthBonusTwelve)
        {
            new AbilityRecalculationService()
                .Recalculate(character, Ability.Strength);
            return true;
        }

        if (id == new EffectId(17))
        {
            character.Runtime.FrontArmorClass =
                character.Runtime.FrontArmorClass is int current
                    ? Math.Max(current, 57)
                    : 57;
            return true;
        }

        if (id.Value is 1 or 2 or 5 or 6 or 7 or 8 or 19 or 24 or 25 or 36 or 92 or 102 or 109)
        {
            return true;
        }

        return SideEffectRemovalHandler.TryApply(
            character,
            id,
            node.Strength);
    }
}
