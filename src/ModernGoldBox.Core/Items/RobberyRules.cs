namespace ModernGoldBox.Core.Items;

/// <summary>eclmenu.pas:RobItems (CoK 1045-1073, DKK 859-882): the theft roll for each item.</summary>
public static class RobberyRules
{
    /// <summary>
    /// Whether the next item is taken. An item heavier than 255 lowers the chance by 90 and one heavier than 24 by 50, to no less
    /// than 0, and then a d100 at or under the chance takes it.
    /// </summary>
    /// <param name="chance">The chance in percent, carried from item to item.</param>
    /// <param name="roll">A d100.</param>
    // SOURCE DEFECT: the source lowers the chance itself (CoK eclmenu.pas:1053-1062, DKK 866-872), so the reduction carries over
    // to every item after a heavy one.
    public static bool Takes(ref byte chance, int weight, Func<int> roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        var reduction = weight > 255 ? 90 : weight > 24 ? 50 : 0;
        chance = (byte)Math.Max(chance - reduction, 0);
        return roll() <= chance;
    }
}
