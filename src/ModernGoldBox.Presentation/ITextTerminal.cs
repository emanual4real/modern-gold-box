namespace ModernGoldBox.Presentation;

public interface ITextTerminal : ITextOutput
{
    string? ReadLine();
}
