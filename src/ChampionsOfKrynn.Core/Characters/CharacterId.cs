namespace ChampionsOfKrynn.Core.Characters;

public readonly record struct CharacterId
{
    public CharacterId(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        Value = value;
    }

    public int Value { get; }
}
