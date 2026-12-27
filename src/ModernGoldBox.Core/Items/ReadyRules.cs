namespace ModernGoldBox.Core.Items;

/// <summary>Which test of readying an item failed.</summary>
public enum ReadyFailure
{
    None,
    HandsFull,
    SlotOccupied,
    WrongClass,

    /// <summary>A test only the game has.</summary>
    GameRule,
}

/// <summary>
/// The tests of readying an item that the games share: viewchar.pas:ToggleReadyItem (CoK 615-665, DKK 610-678) and PoR
/// OVL19.PAS:547-630, ReadyItem. A later failure replaces an earlier one: hands, slot, the game's own, ammunition,
/// class.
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

    /// <summary>Whether an item that is not readied may be.</summary>
    /// <param name="type">The item's kind.</param>
    /// <param name="slot">Where the kind is worn or held.</param>
    /// <param name="hands">Hands it takes.</param>
    /// <param name="classMask">The classes that may use it.</param>
    /// <param name="handsEquipped">Hands the character has in use.</param>
    /// <param name="wearerClassMask">The character's classes.</param>
    /// <param name="occupied">
    /// True when something is in the equipped slot: 0-8 the item's own slot, 10 the second ring, 11 arrows, 12 quarrels.
    /// </param>
    /// <param name="arrows">The game's item kind of arrows.</param>
    /// <param name="quarrels">The game's item kind of quarrels.</param>
    /// <param name="refusedByGame">A test of the game's own failed.</param>
    /// <returns>
    /// The failure, and for an occupied slot the slot whose item the message names. A ring is refused only when the second
    /// ring finger is taken, and the message names the first, which is then taken too.
    /// </returns>
    public static (ReadyFailure Failure, int Slot) Check(
        byte type, byte slot, byte hands, byte classMask, int handsEquipped, byte wearerClassMask,
        Func<int, bool> occupied, byte arrows, byte quarrels, bool refusedByGame = false)
    {
        ArgumentNullException.ThrowIfNull(occupied);
        var failure = ReadyFailure.None;
        var named = (int)slot;
        if (handsEquipped + hands > 2)
        {
            failure = ReadyFailure.HandsFull;
        }

        if ((slot <= LastBodySlot && occupied(slot)) || (slot == FirstRing && occupied(SecondRing)))
        {
            failure = ReadyFailure.SlotOccupied;
        }

        if (refusedByGame)
        {
            failure = ReadyFailure.GameRule;
        }

        var ammunition = type == arrows ? ArrowSlot : type == quarrels ? QuarrelSlot : 0;
        if (ammunition != 0 && occupied(ammunition))
        {
            failure = ReadyFailure.SlotOccupied;
            named = ammunition;
        }

        if ((classMask & wearerClassMask) == 0)
        {
            failure = ReadyFailure.WrongClass;
        }

        return (failure, named);
    }
}
