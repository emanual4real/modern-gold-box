using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Items;

/// <summary>Using an item or a scroll (OVL19.PAS:738-830, UseItem, and OVL09.PAS:205-260, UseMagicItem).</summary>
public static class PoolItemUse
{
    // OVL19.PAS: a third affect byte from $80 marks an item with an effect of its own, not a spell to use.
    private const byte OwnEffect = 0x80;

    // OVL19.PAS:770, SpellShift: a number past the last spell is $17 more than the spell's.
    private const byte SpellShift = 0x17;

    // OVL22.PAS:451-471: the Read Magic effect and a cleric's scroll show a scroll's hidden spells.
    private const byte ClericScrollSlot = 0x0C;

    public static bool IsUsable(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.ScrollSpells is not null || (item.Effect > 0 && item.Special < OwnEffect);
    }

    /// <summary>The spell an item other than a scroll casts, by Pool of Radiance's number; 0 for none.</summary>
    public static byte Spell(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.ScrollSpells is not null || !IsUsable(item))
        {
            return 0;
        }

        return item.Effect > PoolCharacter.SpellCount ? (byte)(item.Effect - SpellShift) : item.Effect;
    }

    /// <summary>
    /// Whether the member can read the scroll. Read Magic, or a cleric with a cleric's scroll, shows its hidden spells.
    /// </summary>
    public static bool Reveal(PoolCharacter member, Item scroll, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(table);
        if (member.Effects.Any(effect => effect.Id == (byte)EffectKind.ReadMagic) ||
            (member.Level(CharacterClass.Cleric) > 0 && table[scroll.Type].Slot == ClericScrollSlot))
        {
            scroll.UnidentifiedMask = 0;
        }

        return scroll.UnidentifiedMask == 0;
    }

    /// <summary>The spells the member can cast from the item, by Pool of Radiance's numbers.</summary>
    public static IReadOnlyList<byte> Spells(PoolCharacter member, Item item, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.ScrollSpells is null)
        {
            return Spell(item) is var spell and > 0 ? [spell] : [];
        }

        return Reveal(member, item, table)
            ? [.. item.ScrollSpells.Where(held => held.Spell is > 0 and <= PoolCharacter.SpellCount).Select(held => held.Spell)]
            : [];
    }

    /// <summary>
    /// The item was used: a scroll loses the spell; a charged item one of its stack or a charge, and goes with its last.
    /// An item with no charges is not used up.
    /// </summary>
    public static void Spend(PoolCharacter member, Item item, byte spell)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(item);
        if (item.ScrollSpells is not null)
        {
            PoolSpells.ConsumeScrollSpell(member, item, spell);
        }
        else if (item.Charges > 0)
        {
            if (item.Quantity > 1)
            {
                item.Quantity--;
            }
            else if (--item.Charges == 0)
            {
                member.Items.Remove(item);
            }
        }
    }
}
