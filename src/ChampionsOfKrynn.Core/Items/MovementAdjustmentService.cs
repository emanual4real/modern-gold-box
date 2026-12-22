using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class MovementAdjustmentService
{
    private readonly BaseItemCatalog baseItems;

    public MovementAdjustmentService(BaseItemCatalog baseItems)
    {
        this.baseItems = baseItems ??
            throw new ArgumentNullException(nameof(baseItems));
    }

    public void AdjustArmor(Character character, Item item)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(item);
        if (baseItems.Require(item.Type).Slot != 2)
        {
            return;
        }

        var movement = ModernGoldBox.Engine.CarryingRules.ArmorMovement(
            character.Progression.MovementBase,
            item.Weight,
            item.Plus);
        character.Runtime.CurrentMovement = movement;
    }

    public void AdjustEncumbrance(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var current = character.Runtime.CurrentMovement ??
            character.Progression.MovementBase;
        character.Runtime.CurrentMovement = current;
        var movement = ModernGoldBox.Engine.CarryingRules.EncumbranceMovement(
            current,
            character.Runtime.Encumbrance,
            MoneyRules.WeightAllowance(character));
        if (movement < current)
        {
            character.Runtime.CurrentMovement = (byte)movement;
        }
    }
}
