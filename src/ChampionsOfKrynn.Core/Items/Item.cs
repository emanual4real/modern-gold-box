namespace ChampionsOfKrynn.Core.Items;

public sealed class Item
{
    private byte quantity;

    public Item(ItemId id, string name, ItemTypeId type, ItemVariant variant)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > 40)
        {
            throw new ArgumentException("An item name cannot exceed 40 characters.", nameof(name));
        }

        Id = id;
        Name = name;
        Type = type;
        Variant = variant ?? throw new ArgumentNullException(nameof(variant));
    }

    public ItemId Id { get; }
    public string Name { get; }
    public ItemTypeId Type { get; }
    public ItemVariant Variant { get; private set; }
    public sbyte Plus { get; init; }
    public sbyte SaveBonus { get; init; }
    public bool Equipped { get; set; }
    public byte UnidentifiedMask { get; init; }
    public bool Cursed { get; init; }
    public ushort Weight { get; init; }
    public byte Quantity
    {
        get => quantity;
        init => quantity = value;
    }
    public ushort Value { get; init; }

    public void ReplaceVariant(ItemVariant variant)
    {
        Variant = variant ?? throw new ArgumentNullException(nameof(variant));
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
}
