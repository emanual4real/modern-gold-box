using ModernGoldBox.Core.Items;

namespace Krynn.Core.Items;

/// <summary>Why an item cannot be readied (the error numbers of viewchar.pas:ToggleReadyItem).</summary>
public enum ReadyRefusal
{
    None = 0,
    WrongClass = 1,
    SlotOccupied = 2,
    HandsFull = 3,
    WrongMagicalOrder = 4,
    KenderOnly = 5,
    ThiefLevelTooLow = 6,
}

/// <summary>The base item being readied: its type and its ITEMS record, with the scroll bits of its unidentified mask.</summary>
public readonly record struct ReadiedItemInfo(byte Type, byte Slot, byte Hands, byte ClassMask, byte UnidentifiedMask);

/// <summary>What readying reads of the character.</summary>
public readonly record struct ItemWearer(int HandsEquipped, byte RobeOrder, int ThiefLevel, bool IsKender, byte ClassMask);

/// <summary>viewchar.pas:ToggleReadyItem (CoK 615-665, DKK 610-678): whether an item that is not readied may be.</summary>
public static class ReadyItemRules
{
    private const byte MageScroll = 39;
    private const byte Hoopak = 67;
    private const byte Arrows = 30;
    private const byte Quarrels = 12;

    /// <param name="occupied">
    /// True when something is in the equipped slot: 0-8 the item's own slot, 9 and 10 the rings, 11 arrows, 12 quarrels.
    /// </param>
    /// <returns>The refusal, and for an occupied slot the slot whose item the message names.</returns>
    public static (ReadyRefusal Refusal, int Slot) Check(in ReadiedItemInfo item, in ItemWearer wearer, Func<int, bool> occupied)
    {
        ArgumentNullException.ThrowIfNull(occupied);
        ReadyRefusal? own = null;
        // DECIDED (user, 2026-12-26): CoK (viewchar.pas:644-648 there) has no thief exception and always says
        // "Wrong Magical Order"; this is DKK's rule (viewchar.pas:645-655 there) for both.
        if (item.Type == MageScroll && !Moons.RobeRules.ScrollSuits(wearer.RobeOrder, item.UnidentifiedMask) &&
            wearer.ThiefLevel <= 9)
        {
            own = wearer.ThiefLevel > 0 ? ReadyRefusal.ThiefLevelTooLow : ReadyRefusal.WrongMagicalOrder;
        }

        if (item.Type == Hoopak && !wearer.IsKender)
        {
            own = ReadyRefusal.KenderOnly;
        }

        var (failure, slot) = ReadyRules.Check(
            item.Type, item.Slot, item.Hands, item.ClassMask, wearer.HandsEquipped, wearer.ClassMask, occupied,
            Arrows, Quarrels, own is not null);
        var refusal = failure switch
        {
            ReadyFailure.None => ReadyRefusal.None,
            ReadyFailure.HandsFull => ReadyRefusal.HandsFull,
            ReadyFailure.SlotOccupied => ReadyRefusal.SlotOccupied,
            ReadyFailure.WrongClass => ReadyRefusal.WrongClass,
            _ => own!.Value,
        };
        return (refusal, slot);
    }

    /// <summary>The bottom line a refusal prints; <paramref name="occupant"/> names the item in an occupied slot.</summary>
    public static string Message(ReadyRefusal refusal, string occupant = "") => refusal switch
    {
        ReadyRefusal.WrongClass => ReadyRules.WrongClassText,
        ReadyRefusal.SlotOccupied => ReadyRules.AlreadyUsing(occupant),
        ReadyRefusal.HandsFull => ReadyRules.HandsFullText,
        ReadyRefusal.WrongMagicalOrder => "Wrong Magical Order",
        ReadyRefusal.KenderOnly => "Usable Only By Kender",
        ReadyRefusal.ThiefLevelTooLow => "Thief Level Too Low",
        _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "Nothing was refused."),
    };
}
