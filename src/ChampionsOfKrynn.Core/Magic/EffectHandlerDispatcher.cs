using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public static class EffectHandlerDispatcher
{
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

        if (id.Value is 5 or 19 or 24 or 92 or 109)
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
}
