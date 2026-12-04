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

        var cursedItem = target.Inventory.FirstOrDefault(item =>
            item.Cursed);
        if (cursedItem is null)
        {
            return new(false, 0);
        }

        cursedItem.Equipped = false;
        if (IsSpecialItem(cursedItem))
        {
            ApplySpecialItemRemoval(target, cursedItem);
            new AbilityRecalculationService().Recalculate(target);
        }

        return new(false, 1);
    }

    private static bool IsSpecialItem(Item item) =>
        item.Variant switch
        {
            StandardItemData standard =>
                standard.Special > 0x7F,
            ScrollData scroll =>
                (scroll.Third.Spell.Value |
                 (scroll.Third.Pending ? 0x80 : 0)) > 0x7F,
            _ => false,
        };

    private static void ApplySpecialItemRemoval(
        Character target,
        Item item)
    {
        var (special, effect) =
            EquipmentItemEffect.ReadVariant(item);
        switch (special & 0x7F)
        {
            case 0 or 2:
                if (effect.Value is 5 or 19 or 24 or 92 or 102 or 109)
                {
                    target.RemoveEffect(effect);
                }
                break;
            case 3 or 5:
                new AbilityRecalculationService()
                    .Recalculate(target, Ability.Strength);
                break;
            case 6:
                new AbilityRecalculationService()
                    .Recalculate(target, Ability.Constitution);
                break;
            case 8:
                new AbilityRecalculationService().Recalculate(target);
                break;
            case 10:
                new AbilityRecalculationService()
                    .Recalculate(target, Ability.Dexterity);
                break;
            case 12 or 13:
                new AbilityRecalculationService()
                    .Recalculate(target, Ability.Intelligence);
                break;
            case 1:
                break;
            default:
                throw new ArgumentException(
                    $"Unsupported cursed-item effect callback kind {special & 0x7F}.",
                    nameof(item));
        }
    }
}
