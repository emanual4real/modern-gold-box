using ModernGoldBox.Core.Items;

namespace ChampionsOfKrynn.Core.Items;

public sealed class Item : IStackableItem
{
    private byte quantity;
    private byte unidentifiedMask;
    private ushort value;

    public Item(
        ItemId id,
        string name,
        ItemTypeId type,
        ItemVariant variant,
        byte firstNameId = 0,
        byte secondNameId = 0,
        byte thirdNameId = 0)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length > 40)
        {
            throw new ArgumentException("An item name cannot exceed 40 characters.", nameof(name));
        }

        Id = id;
        Name = name;
        Type = type;
        Variant = variant ?? throw new ArgumentNullException(nameof(variant));
        FirstNameId = variant is ScrollData scroll && firstNameId == 0
            ? checked((byte)(99 + CountSpells(scroll)))
            : firstNameId;
        SecondNameId = secondNameId;
        ThirdNameId = thirdNameId;
    }

    public ItemId Id { get; }
    public string Name { get; }
    public ItemTypeId Type { get; }
    public ItemVariant Variant { get; private set; }
    public sbyte Plus { get; init; }
    public sbyte SaveBonus { get; init; }
    public bool Equipped { get; set; }
    public byte UnidentifiedMask
    {
        get => unidentifiedMask;
        init => unidentifiedMask = value;
    }
    public bool Cursed { get; init; }
    public ushort Weight { get; init; }
    public byte Quantity
    {
        get => quantity;
        init => quantity = value;
    }
    public ushort Value
    {
        get => value;
        init => this.value = value;
    }
    public byte FirstNameId { get; private set; }
    public byte SecondNameId { get; }
    public byte ThirdNameId { get; }

    byte IStackableItem.Quantity { get => quantity; set => quantity = value; }
    int IStackableItem.NameKey => FirstNameId | (SecondNameId << 8) | (ThirdNameId << 16);
    byte IStackableItem.BaseType => Type.Value;

    // An item without the record's last three bytes never joins a stack.
    byte IStackableItem.Charges => RawByte(0, byte.MaxValue);
    byte IStackableItem.Effect => RawByte(1, 0);
    byte IStackableItem.Special => RawByte(2, 0);

    private byte RawByte(int index, byte missing) => Variant switch
    {
        StandardItemData standard => index == 0 ? standard.Charges : index == 1 ? standard.Effect : standard.Special,
        ScrollData scroll => Raw(index == 0 ? scroll.First : index == 1 ? scroll.Second : scroll.Third),
        _ => missing,
    };

    private static byte Raw(ScrollSpell spell) => (byte)(spell.Spell.ChampionsNumber | (spell.Pending ? 0x80 : 0));

    public void ReplaceVariant(ItemVariant variant)
    {
        Variant = variant ?? throw new ArgumentNullException(nameof(variant));
        if (FirstNameId == 0 && variant is ScrollData scroll)
        {
            FirstNameId = checked((byte)(99 + CountSpells(scroll)));
        }
    }

    public Item Copy(
        ItemId id,
        byte quantity,
        bool equipped,
        string? name = null)
    {
        return new(
            id,
            name ?? Name,
            Type,
            Variant,
            FirstNameId,
            SecondNameId,
            ThirdNameId)
        {
            Plus = Plus,
            SaveBonus = SaveBonus,
            Equipped = equipped,
            UnidentifiedMask = UnidentifiedMask,
            Cursed = Cursed,
            Weight = Weight,
            Quantity = quantity,
            Value = Value,
        };
    }

    internal void SetQuantity(byte value)
    {
        quantity = value;
    }

    internal ushort EnsureShopValue()
    {
        if (value == 0)
        {
            value = 1;
        }

        return value;
    }

    internal bool ClearIdentification()
    {
        var revealed = ItemServiceRules.HasHiddenName(UnidentifiedMask);
        unidentifiedMask = ItemServiceRules.Identified(UnidentifiedMask);
        return revealed;
    }

    internal bool ConsumeScrollNameId()
    {
        FirstNameId = checked((byte)(FirstNameId - 1));
        return FirstNameId < 100;
    }

    public bool Consume(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        if (quantity > Quantity)
        {
            return false;
        }

        this.quantity = checked((byte)(this.quantity - quantity));
        return true;
    }

    private static int CountSpells(ScrollData scroll)
    {
        return (scroll.First.Spell.ChampionsNumber != 0 ? 1 : 0) +
            (scroll.Second.Spell.ChampionsNumber != 0 ? 1 : 0) +
            (scroll.Third.Spell.ChampionsNumber != 0 ? 1 : 0);
    }
}
