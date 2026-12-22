using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Magic;

/// <summary>magic.pas (DKK): RemoveSpellFromScroll, AddScrollSpells and AddAllScrollSpells: the scrolls as the spell lists see them.</summary>
public static class ScrollRules
{
    private const byte ReadMagic = 16;
    private const byte ScrollSlot = 12;
    private const int Cleric = 0;

    /// <summary>
    /// magic.pas:RemoveSpellFromScroll (2791-): clears the last scroll entry that holds the spell (bit 7 ignored) and counts one off the
    /// scroll's first name id; the scroll goes when that falls below 100 (charhlp.pas:RemoveItem). The character is returned.
    /// </summary>
    // SOURCE DEFECT (C# requirement): magic.pas:2800-2807 decrement a Byte name id that is 0 for a scroll with no count; it stays 0 here
    // where Pascal wraps to 255 (range checks are off, so the scroll then stays).
    public static DeathKnightsCharacter RemoveSpellFromScroll(DeathKnightsCharacter owner, Item scroll, byte spell)
    {
        var entries = scroll.ScrollSpells;
        if (entries is null)
        {
            return owner;
        }

        var found = -1;
        for (var index = 0; index < entries.Count && index < 3; index++)
        {
            if (entries[index].Spell == (spell & 0x7F))
            {
                found = index;
            }
        }

        if (found < 0)
        {
            return owner;
        }

        var spells = entries.ToArray();
        spells[found] = new ScrollSpell(0, false);
        var ids = scroll.NameIds.ToArray();
        ids[0] = unchecked((byte)(ids[0] - 1));
        var updated = scroll with { ScrollSpells = spells, NameIds = ids };
        var items = owner.Items.ToList();
        var at = items.FindIndex(item => ReferenceEquals(item, scroll));
        if (at < 0)
        {
            return owner;
        }

        if (ids[0] < 100)
        {
            items.RemoveAt(at);
        }
        else
        {
            items[at] = updated;
        }

        return owner with { Items = items };
    }

    /// <summary>
    /// magic.pas:AddScrollSpells (736-): adds the lines of a scroll's spells when the character can read it. Under Read Magic, or for a
    /// cleric with a priest scroll (base item slot 12), the scroll becomes identified (the low three bits of its mask clear).
    /// </summary>
    /// <param name="markedOnly">Only the spells marked for scribing (bit 7 set and more).</param>
    /// <param name="scrollIndex">The scroll's place in the character's items.</param>
    /// <returns>The character, with the scroll identified when it became so.</returns>
    // SOURCE DEFECT (C# requirement): magic.pas:742-749 add a line for an entry of $80 (marked, spell 0) when not marked-only; the spell
    // table has no row 0, so its level is read as 0 and its name as empty here.
    public static DeathKnightsCharacter AddScrollSpells(
        DeathKnightsCharacter character, int scrollIndex, bool markedOnly, BaseItemTable table, SpellList list)
    {
        var scroll = character.Items[scrollIndex];
        if (CharacterRules.HasEffect(character, ReadMagic) is not null
            || (character.Progression.ClassLevels[Cleric] > 0 && table[scroll.Type].Slot == ScrollSlot))
        {
            scroll = scroll with { UnidentifiedMask = (byte)(scroll.UnidentifiedMask & 0xF8) };
            var items = character.Items.ToList();
            items[scrollIndex] = scroll;
            character = character with { Items = items };
        }

        if ((scroll.UnidentifiedMask & 0x07) == 0 && scroll.ScrollSpells is { } entries)
        {
            foreach (var entry in entries.Take(3))
            {
                var value = entry.Spell | (entry.Pending ? 0x80 : 0);
                if ((markedOnly && value > 0x80) || (!markedOnly && value > 0))
                {
                    list.AddScrollLine((byte)value);
                    list.EntryScrolls.Add(scrollIndex);
                }
            }
        }

        return character;
    }

    /// <summary>
    /// magic.pas:AddAllScrollSpells (756-): the spells of each readable scroll that suits the character's robe order (bit $20 of the
    /// mask for order 1, $10 for order 2), in item order.
    /// </summary>
    public static DeathKnightsCharacter AddAllScrollSpells(
        DeathKnightsCharacter character, bool markedOnly, BaseItemTable table, SpellList list)
    {
        list.EntryScrolls.Clear();
        for (var index = 0; index < character.Items.Count; index++)
        {
            var item = character.Items[index];
            var robe = character.Identity.RobeOrder;
            if (ItemRules.ItemReadable(item)
                && ((robe == 1 && (item.UnidentifiedMask & 0x20) != 0) || (robe == 2 && (item.UnidentifiedMask & 0x10) != 0)))
            {
                character = AddScrollSpells(character, index, markedOnly, table, list);
            }
        }

        return character;
    }
}
