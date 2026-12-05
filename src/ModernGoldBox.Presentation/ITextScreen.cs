namespace ModernGoldBox.Presentation;

public interface ITextScreen
{
    void Clear();

    void ClearArea(
        int left,
        int top,
        int width,
        int height);

    void Write(
        int column,
        int row,
        byte foreground,
        byte background,
        string text);
}
