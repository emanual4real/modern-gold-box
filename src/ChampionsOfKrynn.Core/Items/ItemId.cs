namespace ChampionsOfKrynn.Core.Items;

public readonly record struct ItemId
{
    public ItemId(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        Value = value;
    }

    public int Value { get; }
}
