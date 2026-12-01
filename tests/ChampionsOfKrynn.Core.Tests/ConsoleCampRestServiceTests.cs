using ChampionsOfKrynn.Presentation.Camp;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCampRestServiceTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("n", false)]
    [InlineData("yes", true)]
    public void ReadsInterruptionAnswer(string input, bool expected)
    {
        using var reader = new StringReader(input + "\n");
        using var writer = new StringWriter();

        var interrupted = new ConsoleCampRestService(reader, writer).Rest(60);

        Assert.Equal(expected, interrupted);
        Assert.Contains("60-minute rest", writer.ToString());
    }

    [Fact]
    public void ZeroMinuteRestDoesNotRequestInput()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        var interrupted = new ConsoleCampRestService(reader, writer).Rest(0);

        Assert.False(interrupted);
        Assert.Empty(writer.ToString());
    }

    [Fact]
    public void EndOfInputFailsExplicitly()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        Assert.Throws<IOException>(() => new ConsoleCampRestService(reader, writer).Rest(1));
    }
}
