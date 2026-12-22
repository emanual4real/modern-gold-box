namespace ChampionsOfKrynn.Core.Items;

public sealed class Item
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
        var revealed = UnidentifiedMask & 0x07;
        unidentifiedMask = checked(
            (byte)(UnidentifiedMask & 0xF8));
        return revealed != 0;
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
