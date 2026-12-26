namespace ModernGoldBox.Core.Items;

/// <summary>What readying or putting away an item does besides changing what is worn.</summary>
public enum ItemToggleAction
{
    None,

    /// <summary>The item's effect handler grants its effect, or takes it away.</summary>
    ItemEffect,

    RecalculateStrength,

    /// <summary>The Spiritual Hammer effect goes with its item.</summary>
    EndSpiritualHammer,
}

/// <summary>viewchar.pas:ToggleItemEffect (CoK 576-611, DKK 569-608): the case on the item's special byte.</summary>
public static class ItemToggleRules
{
    /// <param name="special">
    /// The item record's special byte; its low seven bits choose. ToggleReadyItem runs this only for a byte above $7F.
    /// </param>
    /// <param name="equipping">True when the item is readied, false when it comes off.</param>
    // SOURCE DEFECT: the games' RecalcAbility also reads kinds 2, 6, 8, 10, 12 and 13, but readying or unreadying such an item
    // recalculates nothing; the change shows at the next recalculation of that ability. Preserved.
    public static ItemToggleAction ActionFor(byte special, bool equipping) =>
        (special & 0x7F) switch
        {
            0 or 2 => ItemToggleAction.ItemEffect,
            3 or 5 => ItemToggleAction.RecalculateStrength,
            9 when !equipping => ItemToggleAction.EndSpiritualHammer,
            _ => ItemToggleAction.None,
        };
}
