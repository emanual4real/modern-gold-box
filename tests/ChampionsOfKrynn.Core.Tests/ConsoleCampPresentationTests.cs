using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Presentation.Camp;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCampPresentationTests
{
    [Theory]
    [InlineData("v", CampCommand.View)]
    [InlineData("SAVE", CampCommand.Save)]
    [InlineData("exit", CampCommand.Exit)]
    public void ReadsCampCommands(string input, CampCommand expected)
    {
        using var reader = new StringReader(input);
        using var writer = new StringWriter();
        var presentation = new ConsoleCampPresentation(reader, writer);

        Assert.Equal(expected, presentation.ReadCommand());
    }

    [Fact]
    public void UnknownInputReturnsNull()
    {
        using var reader = new StringReader("unknown");
        using var writer = new StringWriter();

        Assert.Null(new ConsoleCampPresentation(reader, writer).ReadCommand());
    }
}
