using ModernGoldBox.Engine;

namespace ModernGoldBox.Engine.Tests;

public sealed class TurboPascalRandomTests
{
    [Fact]
    public void AdvancesRandSeedUsingTurboPascalSequence()
    {
        var random = new TurboPascalRandom(0);

        var seeds = Enumerable.Range(0, 10)
            .Select(_ =>
            {
                _ = random.NextPascal(1);
                return random.Seed;
            })
            .ToArray();

        Assert.Equal(
            new uint[]
            {
                0x00000001,
                0x08088406,
                0xDC6DAC1F,
                0x33DC589C,
                0x45DE2B0D,
                0xABF18B42,
                0x5195C04B,
                0x296B6D78,
                0x5F4B0359,
                0x6CF8F4BE,
            },
            seeds);
    }

    [Fact]
    public void ProducesExactTurboPascal6IntegerRandomSequence()
    {
        var random = new TurboPascalRandom(0);

        var values = Enumerable.Range(0, 10)
            .Select(_ => random.NextPascal(100))
            .ToArray();

        Assert.Equal(
            [0, 56, 29, 76, 86, 17, 85, 3, 95, 96],
            values);
    }

    [Fact]
    public void InclusiveInterfaceTranslatesPascalRange()
    {
        var random = new TurboPascalRandom(0x12345678);

        var values = Enumerable.Range(0, 6)
            .Select(_ => random.Next(1, 6))
            .ToArray();

        Assert.Equal([4, 2, 1, 5, 6, 4], values);
    }

    [Fact]
    public void SupportsEveryInt32Value()
    {
        var random = new TurboPascalRandom(uint.MaxValue);

        var value = random.Next(int.MinValue, int.MaxValue);

        Assert.InRange(
            value,
            int.MinValue,
            int.MaxValue);
    }

    [Fact]
    public void RejectsInvalidRanges()
    {
        var random = new TurboPascalRandom(1);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => random.NextPascal(0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => random.Next(2, 1));
    }
}
