namespace ModernGoldBox.Core.Items;

/// <summary>
/// The tests of readying an item that the games share: viewchar.pas:ToggleReadyItem (CoK 615-665, DKK 610-678) and PoR
/// OVL19.PAS:547-630, ReadyItem. Each game adds its own tests and keeps the order, in which a later failure replaces an
/// earlier one: hands, slot, the game's own, ammunition, class.
/// </summary>
public static class ReadyRules
{
    private const int LastBodySlot = 8;
    private const int FirstRing = 9, SecondRing = 10;

    /// <summary>The slots of arrows and quarrels.</summary>
    public const int ArrowSlot = 11, QuarrelSlot = 12;

    /// <summary>The bottom lines every game prints.</summary>
    public const string CursedText = "It's Cursed", WrongClassText = "Wrong Class", HandsFullText = "Your hands are full!";

    /// <summary>The line for a taken slot, naming what is in it.</summary>
    public static string AlreadyUsing(string item) => "already using " + item;

    public static bool HandsFull(int handsEquipped, int hands) => handsEquipped + hands > 2;

    /// <summary>Something is where the item would go. A ring is refused only when the second ring finger is taken.</summary>
    public static bool SlotTaken(int slot, Func<int, bool> occupied)
    {
        ArgumentNullException.ThrowIfNull(occupied);
        return (slot is >= 0 and <= LastBodySlot && occupied(slot)) || (slot == FirstRing && occupied(SecondRing));
    }

    /// <summary>The ammunition slot an item type fills, or 0.</summary>
    public static int AmmunitionSlot(byte type, byte arrows, byte quarrels) =>
        type == arrows ? ArrowSlot : type == quarrels ? QuarrelSlot : 0;
}
