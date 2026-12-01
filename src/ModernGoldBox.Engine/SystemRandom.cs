namespace ModernGoldBox.Engine;

public sealed class SystemRandom : IRandom
{
    private readonly Random random;

    public SystemRandom()
        : this(Random.Shared)
    {
    }

    public SystemRandom(Random random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public int Next(int minimumInclusive, int maximumInclusive)
    {
        if (maximumInclusive < minimumInclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumInclusive));
        }

        return random.Next(minimumInclusive, checked(maximumInclusive + 1));
    }
}
