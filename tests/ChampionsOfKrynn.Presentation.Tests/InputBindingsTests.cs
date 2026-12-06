using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class InputBindingsTests
{
    [Fact]
    public void RemapsAnActionAndRejectsDuplicateInputs()
    {
        var bindings = new InputBindings<string, char>(
        [
            ("Move", new[] { 'W', 'w' }),
        ]);

        Assert.True(
            bindings.IsPressed(
                "Move",
                input => input == 'w'));

        bindings.Set("Move", 'I', 'I');
        Assert.Equal(
            ['I'],
            bindings.For("Move"));
        Assert.False(
            bindings.IsPressed(
                "Move",
                input => input == 'W'));
    }

    [Fact]
    public void MissingActionIsNotPressed()
    {
        var bindings = new InputBindings<string, char>([]);

        Assert.False(
            bindings.IsPressed(
                "Move",
                _ => true));
    }
}
