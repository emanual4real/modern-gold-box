namespace ChampionsOfKrynn.Core.Items;

public readonly record struct ItemTypeId
{
    public const byte MaximumValue = 128;

    public ItemTypeId(byte value)
    {
        if (value > MaximumValue)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"The item type must not exceed {MaximumValue}.");
        }

        Value = value;
    }

    public byte Value { get; }
}
