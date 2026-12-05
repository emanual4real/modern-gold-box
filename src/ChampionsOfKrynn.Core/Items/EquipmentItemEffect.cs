using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

internal static class EquipmentItemEffect
{
    public static bool IsSupported(Item item)
    {
        var (special, effect) = ReadVariant(item);
        if ((special & 0x80) == 0)
            return true;

        // Item grants use the normal effect handler when the item is removed.
        return (special & 0x7F) switch
        {
            0 or 2 => EffectHandlerDispatcher.CanHandleRemoval(effect) &&
                !EffectHandlerDispatcher.RemovalNeedsOuterLayer(effect),
            9 => EffectHandlerDispatcher.CanHandleRemoval(
                KnownEffectIds.SpiritualHammer),
            1 or 3 or 5 or 8 or 10 or 12 or 13 => true,
            _ => false,
        };
    }

    public static void Apply(Character character, Item item, bool equipping)
    {
        var (special, effect) = ReadVariant(item);
        if ((special & 0x80) == 0)
            return;

        switch (special & 0x7F)
        {
            case 0 or 2:
                if (equipping)
                    character.AddEffect(new(effect, 0, 255, 1));
                else
                    RemoveGrantedEffect(character, effect);
                break;
            case 3 or 5:
                new AbilityRecalculationService().Recalculate(character, Ability.Strength);
                break;
            case 6:
                new AbilityRecalculationService().Recalculate(character, Ability.Constitution);
                break;
            case 8:
                new AbilityRecalculationService().Recalculate(character);
                break;
            case 9 when !equipping:
                RemoveGrantedEffect(
                    character,
                    KnownEffectIds.SpiritualHammer);
                break;
            case 10:
                new AbilityRecalculationService().Recalculate(character, Ability.Dexterity);
                break;
            case 12:
                new AbilityRecalculationService().Recalculate(character, Ability.Intelligence);
                break;
            case 13:
                new AbilityRecalculationService().Recalculate(character, Ability.Intelligence);
                break;
        }
    }

    public static void RemoveGrantedEffect(
        Character character,
        EffectId effect)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.RemoveEffect(effect);
    }

    internal static (byte Special, EffectId Effect) ReadVariant(Item item) =>
        item.Variant switch
        {
            StandardItemData standard => (standard.Special, standard.Effect),
            ScrollData scroll => (
                EncodeScrollSpell(scroll.Third),
                new(EncodeScrollSpell(scroll.Second))),
            _ => throw new ArgumentException($"Unsupported item variant {item.Variant.GetType().Name}.", nameof(item)),
        };

    private static byte EncodeScrollSpell(ScrollSpell spell) =>
        (byte)(spell.Spell.Value | (spell.Pending ? 0x80 : 0));
}
