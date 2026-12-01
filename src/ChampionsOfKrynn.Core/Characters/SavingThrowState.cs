namespace ChampionsOfKrynn.Core.Characters;

public sealed class SavingThrowState
{
    private readonly byte[] values = new byte[5];

    public sbyte Bonus { get; set; }
    public IReadOnlyList<byte> Values => values;

    public byte Get(int type)
    {
        ValidateType(type);
        return values[type];
    }

    public void Set(int type, byte value)
    {
        ValidateType(type);
        values[type] = value;
    }

    private static void ValidateType(int type)
    {
        if (type is < 0 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }
    }
}
