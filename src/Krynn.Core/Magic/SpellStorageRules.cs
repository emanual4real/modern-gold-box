using ModernGoldBox.Core.Magic;

namespace Krynn.Core.Magic;

/// <summary>A memorized slot or a scroll's spell: the spell's number (0 when empty) and the pending bit ($80).</summary>
public readonly record struct StoredSpell(byte Spell, bool Pending);

/// <summary>The spells of one readable scroll.</summary>
public interface IStoredScroll
{
    int Count { get; }

    StoredSpell this[int index] { get; }

    void SetPending(int index, bool pending);
}

/// <summary>A character's memorized slots and scrolls, as <see cref="SpellStorageRules"/> reads and changes them.</summary>
public interface ISpellPreparer
{
    /// <summary>58 in CoK, 74 in DKK.</summary>
    int MemorizedSlots { get; }

    StoredSpell Memorized(int slot);

    void SetMemorized(int slot, StoredSpell spell);

    /// <summary>False for a member who is out of action (enabled = 0).</summary>
    bool InPlay { get; }

    short PreparationHours { set; }

    /// <summary>The scrolls that can be read (ItemReadable), in item order.</summary>
    IReadOnlyList<IStoredScroll> ReadableScrolls();
}

/// <summary>
/// The spells waiting for a rest, which camp.pas of both games keeps the same way: ResetMemorize (CoK 174-184, DKK 168-176), ResetScribe
/// (CoK 186-199, DKK 180-190), CampSpellPrepTime (CoK 52-96, DKK 54-96), and the marking in CampMemorizeMenu and CampScribeMenu.
/// </summary>
public static class SpellStorageRules
{
    public static void ResetMemorize(ISpellPreparer preparer)
    {
        ArgumentNullException.ThrowIfNull(preparer);
        for (var slot = 0; slot < preparer.MemorizedSlots; slot++)
        {
            if (preparer.Memorized(slot).Pending)
            {
                preparer.SetMemorized(slot, default);
            }
        }

        preparer.PreparationHours = 0;
    }

    public static void ResetScribe(ISpellPreparer preparer)
    {
        ArgumentNullException.ThrowIfNull(preparer);
        foreach (var scroll in preparer.ReadableScrolls())
        {
            for (var index = 0; index < scroll.Count; index++)
            {
                if (scroll[index].Pending)
                {
                    scroll.SetPending(index, false);
                }
            }
        }
    }

    /// <summary>The minutes a rest needs for the pending spells; the base hours are stored on the character.</summary>
    // DECIDED (user, 2026-12-27): DKK's rule for both games. A member out of action adds no time for spells waiting to be memorized
    // (DKK camp.pas:71); CoK camp.pas:64-70 counts them although it has no such check.
    public static int PreparationMinutes(ISpellPreparer preparer, Func<byte, int> level)
    {
        ArgumentNullException.ThrowIfNull(preparer);
        ArgumentNullException.ThrowIfNull(level);
        var time = new SpellPreparationTime();
        if (preparer.InPlay)
        {
            for (var slot = 0; slot < preparer.MemorizedSlots; slot++)
            {
                if (preparer.Memorized(slot) is { Pending: true } spell)
                {
                    time.AddMemorized(level(spell.Spell));
                }
            }
        }

        foreach (var scroll in preparer.ReadableScrolls())
        {
            for (var index = 0; index < scroll.Count; index++)
            {
                if (scroll[index] is { Pending: true } spell)
                {
                    time.AddScribed(level(spell.Spell));
                }
            }
        }

        preparer.PreparationHours = (short)time.BaseHours;
        return time.Minutes;
    }

    /// <summary>Puts the spell, pending, in the first empty slot and sorts the slots; false when none is empty.</summary>
    // SOURCE DEFECT (C# requirement): the search for a free slot has no limit (DKK camp.pas:466-470); with every slot taken it runs off
    // the table. Nothing is added.
    public static bool TryAddPending(ISpellPreparer preparer, byte spell)
    {
        ArgumentNullException.ThrowIfNull(preparer);
        for (var slot = 0; slot < preparer.MemorizedSlots; slot++)
        {
            if (preparer.Memorized(slot).Spell == 0)
            {
                preparer.SetMemorized(slot, new(spell, true));
                Sort(preparer);
                return true;
            }
        }

        return false;
    }

    /// <summary>camp.pas:SortMemorizedSpells.</summary>
    public static void Sort(ISpellPreparer preparer)
    {
        ArgumentNullException.ThrowIfNull(preparer);
        var slots = new StoredSpell[preparer.MemorizedSlots];
        for (var slot = 0; slot < slots.Length; slot++)
        {
            slots[slot] = preparer.Memorized(slot);
        }

        CampSpellRules.SortMemorized(slots, stored => stored.Spell);
        for (var slot = 0; slot < slots.Length; slot++)
        {
            preparer.SetMemorized(slot, slots[slot]);
        }
    }

    public static bool IsScribing(ISpellPreparer preparer, byte spell)
    {
        ArgumentNullException.ThrowIfNull(preparer);
        return preparer.ReadableScrolls().Any(scroll => Find(scroll, new(spell, true)) >= 0);
    }

    /// <summary>Marks the first unmarked copy of the spell on a readable scroll; false when there is none.</summary>
    // DECIDED (user, 2026-12-23, Fix; CA-D9): the source marks the first item of any kind whose overlaid spell bytes match (CoK
    // camp.pas:575-586, DKK 536-546); only a readable scroll is marked here.
    public static bool TryMarkScribing(ISpellPreparer preparer, byte spell)
    {
        ArgumentNullException.ThrowIfNull(preparer);
        foreach (var scroll in preparer.ReadableScrolls())
        {
            if (Find(scroll, new(spell, false)) is var index and >= 0)
            {
                scroll.SetPending(index, true);
                return true;
            }
        }

        return false;
    }

    private static int Find(IStoredScroll scroll, StoredSpell wanted)
    {
        for (var index = 0; index < scroll.Count; index++)
        {
            if (scroll[index] == wanted)
            {
                return index;
            }
        }

        return -1;
    }
}
