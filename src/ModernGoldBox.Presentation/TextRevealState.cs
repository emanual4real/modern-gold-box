namespace ModernGoldBox.Presentation;

public sealed class TextRevealState
{
    private string text = string.Empty;
    private int visibleCharacters;
    private double remainder;

    public TextRevealState(
        double charactersPerSecond)
    {
        SetCharactersPerSecond(
            charactersPerSecond);
    }

    public double CharactersPerSecond { get; private set; }

    public string VisibleText =>
        text[..visibleCharacters];

    public bool Complete =>
        visibleCharacters == text.Length;

    public void SetCharactersPerSecond(
        double value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            value);
        CharactersPerSecond = value;
    }

    public void SetText(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value != text)
        {
            text = value;
            visibleCharacters = 0;
            remainder = 0;
        }
    }

    public void Advance(double elapsedSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            elapsedSeconds);
        if (Complete || elapsedSeconds == 0)
        {
            return;
        }
        remainder +=
            elapsedSeconds * CharactersPerSecond;
        var characters = (int)remainder;
        remainder -= characters;
        visibleCharacters = Math.Min(
            text.Length,
            visibleCharacters + characters);
    }

    public void CompleteImmediately()
    {
        visibleCharacters = text.Length;
        remainder = 0;
    }
}
