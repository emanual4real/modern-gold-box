using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class BoundedNumberInputTests
{
    [Fact]
    public void DigitsOverMaximumReplaceTextWithMaximum()
    {
        var input = new BoundedNumberInput(500);

        input.Type('4');
        input.Type('9');
        input.Type('9');
        input.Type('9');

        Assert.Equal("500", input.Text);
        Assert.Equal(500, input.Confirm());
    }

    [Fact]
    public void BackspaceAndCancelMatchSource()
    {
        var input = new BoundedNumberInput(500);
        input.Type('1');
        input.Type('2');

        input.Backspace();
        Assert.Equal("1", input.Text);
        Assert.Equal(0, input.Confirm(canceled: true));
    }
}
