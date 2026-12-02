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

        character.Runtime.CurrentMovement = item.Weight switch
        {
            <= 150 => character.Progression.MovementBase,
            <= 399 => 9,
            _ => 6,
        };
        if (item.Plus != 0 &&
            character.Runtime.CurrentMovement <= 9)
        {
            character.Runtime.CurrentMovement = checked(
                (byte)(character.Runtime.CurrentMovement + 3));
        }
    }

    public void AdjustEncumbrance(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var current = character.Runtime.CurrentMovement == 0
            ? character.Progression.MovementBase
            : character.Runtime.CurrentMovement;
        character.Runtime.CurrentMovement = current;
        var excess = Math.Max(
            0L,
            character.Runtime.Encumbrance -
                MoneyRules.WeightAllowance(character));
        var movement = excess switch
        {
            <= 512 => current,
            <= 768 => 9,
            <= 1024 => 6,
            _ => 3,
        };
        if (movement < current)
        {
            character.Runtime.CurrentMovement = (byte)movement;
        }
    }
}
