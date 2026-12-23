namespace ModernGoldBox.Engine;

public sealed class TurboPascalRandom : IRandom
{
    private const uint Multiplier = 0x08088405;

    public TurboPascalRandom(uint seed)
    {
        Seed = seed;
    }

    public uint Seed { get; private set; }

    public int NextPascal(int range)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(range);
        Advance();
        return checked((int)((Seed >> 16) % (uint)range));
    }

    public int Next(
        int minimumInclusive,
        int maximumInclusive)
    {
        if (maximumInclusive < minimumInclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumInclusive));
        }

        var range =
            (long)maximumInclusive -
            minimumInclusive +
            1;
        Advance();
        var offset = (Seed >> 16) % (ulong)range;
        return checked((int)(minimumInclusive + (long)offset));
    }

    private void Advance()
    {
        Seed = unchecked(Seed * Multiplier + 1);
    }
}
