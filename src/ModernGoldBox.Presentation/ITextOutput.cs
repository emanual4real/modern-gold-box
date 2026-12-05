namespace ModernGoldBox.Presentation;

public interface ITextOutput
{
    void Write(string text);

    void WriteLine(string? text = null);
}
