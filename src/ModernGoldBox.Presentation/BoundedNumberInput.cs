namespace ModernGoldBox.Presentation;

public sealed class BoundedNumberInput
{
    public BoundedNumberInput(ushort maximum)
    {
        Maximum = maximum;
    }

    public ushort Maximum { get; }

    public string Text { get; private set; } =
        string.Empty;

    public void Type(char character)
    {
        if (!char.IsAsciiDigit(character))
        {
            return;
        }
        var candidate = Text + character;
        if (int.TryParse(candidate, out var value) &&
            value <= Maximum)
        {
            Text = candidate;
            return;
        }
        Text = Maximum.ToString();
    }

    public void Backspace()
    {
        if (Text.Length > 0)
        {
            Text = Text[..^1];
        }
    }

    public ushort Confirm(bool canceled = false)
    {
        if (canceled || Text.Length == 0)
        {
            return 0;
        }
        return ushort.Parse(Text);
    }
}
