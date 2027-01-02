using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

public sealed record RemoveCurseResult(
    bool EffectRemoved,
    int ItemsUnequipped);

public sealed class RemoveCurseService
{
    public RemoveCurseResult Remove(Character target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.RemoveEffect(KnownEffectIds.Cursed))
        {
            return new(true, 0);
        }

        return new(false, UnequipCursedItem(target) ? 1 : 0);
    }

    /// <summary>Un-equips the first cursed item, ending what a special one granted; false when there is none.</summary>
    internal static bool UnequipCursedItem(Character target)
    {
        var cursedItem = target.Inventory.FirstOrDefault(item =>
            item.Cursed);
        if (cursedItem is null)
        {
            return false;
        }

        cursedItem.Equipped = false;
        if (IsSpecialItem(cursedItem))
        {
            ApplySpecialItemRemoval(target, cursedItem);
        }

        return true;
    }

    private static bool IsSpecialItem(Item item) =>
        item.Variant switch
        {
            StandardItemData standard =>
                standard.Special > 0x7F,
            ScrollData scroll =>
                (scroll.Third.Spell.ChampionsNumber |
                 (scroll.Third.Pending ? 0x80 : 0)) > 0x7F,
            _ => false,
        };

    private static void ApplySpecialItemRemoval(
        Character target,
        Item item)
    {
        var (_, effect) = EquipmentItemEffect.ReadVariant(item);
        EquipmentItemEffect.RemoveGrantedEffect(target, EffectId.FromChampions(effect));
        for (var ability = (int)Ability.Strength;
             ability <= (int)Ability.Charisma;
             ability++)
        {
            new AbilityRecalculationService()
                .Recalculate(target, (Ability)ability);
        }
    }
}
