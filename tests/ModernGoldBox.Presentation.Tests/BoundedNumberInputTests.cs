using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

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

    // money.pas:InputNumberMax: Enter on nothing typed gives 0, and keys that are not digits add nothing.
    [Fact]
    public void NothingTypedConfirmsAsZero()
    {
        var input = new BoundedNumberInput(9);
        input.Type('x');
        input.Backspace();

        Assert.Equal(string.Empty, input.Text);
        Assert.Equal(0, input.Confirm());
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
