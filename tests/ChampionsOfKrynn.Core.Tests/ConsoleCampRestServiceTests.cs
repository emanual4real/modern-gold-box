using ChampionsOfKrynn.Presentation.Camp;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCampRestServiceTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("n", false)]
    public void ReadsUninterruptedAnswer(string input, bool expected)
    {
        using var reader = new StringReader(input + "\n");
        using var writer = new StringWriter();

        var outcome = new ConsoleCampRestService(reader, writer).Rest(60);

        Assert.Equal(expected, outcome.Interrupted);
        Assert.Equal(60, outcome.ElapsedMinutes);
        Assert.Contains("60-minute rest", writer.ToString());
    }

    [Fact]
    public void ReadsElapsedTimeAfterInterruption()
    {
        using var reader = new StringReader("yes\n25\n");
        using var writer = new StringWriter();

        var outcome = new ConsoleCampRestService(reader, writer).Rest(60);

        Assert.True(outcome.Interrupted);
        Assert.Equal(25, outcome.ElapsedMinutes);
    }

    [Fact]
    public void ZeroMinuteRestDoesNotRequestInput()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        var outcome = new ConsoleCampRestService(reader, writer).Rest(0);

        Assert.False(outcome.Interrupted);
        Assert.Equal(0, outcome.ElapsedMinutes);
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
