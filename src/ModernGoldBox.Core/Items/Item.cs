using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Items;

/// <summary>A spell written on a scroll; <see cref="Pending"/> is bit 7 of the source's byte.</summary>
public sealed class ScrollSpell(byte Spell, bool Pending) : ICharacterPart<ScrollSpell>
{
    public byte Spell { get; set; } = Spell;

    public bool Pending { get; set; } = Pending;

    public ScrollSpell Clone() => (ScrollSpell)MemberwiseClone();
}

/// <summary>
/// A carried item: DKK's TItem (types.pas, lines 88-106) and Pool of Radiance's TMenuLine (POOLVARS.PAS:105-127), which hold
/// the same values. A scroll has <see cref="ScrollSpells"/>; any other item has the three bytes.
/// </summary>
public sealed class Item(
    string Name,
    byte Type,
    IReadOnlyList<byte> NameIds,
    sbyte Plus,
    sbyte SaveBonus,
    bool Equipped,
    byte UnidentifiedMask,
    bool Cursed,
    ushort Weight,
    byte Quantity,
    ushort Value,
    byte Charges,
    byte Effect,
    byte Special,
    IReadOnlyList<ScrollSpell>? ScrollSpells) : ICharacterPart<Item>, ModernGoldBox.Core.Combat.IEffectItem, IStackableItem
{
    public string Name { get; set; } = Name;

    public byte Type { get; set; } = Type;

    public IReadOnlyList<byte> NameIds { get; set; } = NameIds;

    public sbyte Plus { get; set; } = Plus;

    public sbyte SaveBonus { get; set; } = SaveBonus;

    public bool Equipped { get; set; } = Equipped;

    public byte UnidentifiedMask { get; set; } = UnidentifiedMask;

    public bool Cursed { get; set; } = Cursed;

    public ushort Weight { get; set; } = Weight;

    public byte Quantity { get; set; } = Quantity;

    public ushort Value { get; set; } = Value;

    public byte Charges { get; set; } = Charges;

    public byte Effect { get; set; } = Effect;

    public byte Special { get; set; } = Special;

    public IReadOnlyList<ScrollSpell>? ScrollSpells { get; set; } = ScrollSpells;

    int IStackableItem.NameKey => NameIds[0] | (NameIds[1] << 8) | (NameIds[2] << 16);

    byte IStackableItem.BaseType => Type;

    public Item Clone()
    {
        var copy = (Item)MemberwiseClone();
        copy.NameIds = [.. NameIds];
        copy.ScrollSpells = ScrollSpells is null ? null : [.. ScrollSpells.Select(s => s.Clone())];
        return copy;
    }
}
