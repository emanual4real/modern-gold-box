namespace ModernGoldBox.Presentation;

public sealed class TextWindowLayout
{
    private static readonly char[] BreakCharacters =
        ['!', ',', '-', '.', ':', ';', '?'];

    public IReadOnlyList<string> Wrap(
        string source,
        int width)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            width,
            1);
        if (source.Length == 0)
        {
            return [];
        }

        var lines = new List<string>();
        var sourceIndex = 0;
        var line = string.Empty;
        while (sourceIndex < source.Length)
        {
            while (sourceIndex < source.Length &&
                   source[sourceIndex] == ' ')
            {
                sourceIndex++;
            }
            if (sourceIndex >= source.Length)
            {
                break;
            }

            var tokenStart = sourceIndex;
            while (sourceIndex < source.Length &&
                   BreakCharacters.Contains(
                       source[sourceIndex]))
            {
                sourceIndex++;
            }
            while (sourceIndex < source.Length &&
                   !BreakCharacters.Contains(
                       source[sourceIndex]) &&
                   source[sourceIndex] != ' ')
            {
                sourceIndex++;
            }
            if (sourceIndex < source.Length &&
                source[sourceIndex] != ' ')
            {
                while (sourceIndex < source.Length &&
                       BreakCharacters.Contains(
                           source[sourceIndex]))
                {
                    sourceIndex++;
                }
            }
            var token = source[tokenStart..sourceIndex];
            if (token.Length > width)
            {
                if (line.Length > 0)
                {
                    lines.Add(line);
                    line = string.Empty;
                }
                while (token.Length > width)
                {
                    lines.Add(token[..width]);
                    token = token[width..];
                }
            }

            if (line.Length > 0 &&
                line.Length + 1 + token.Length > width)
            {
                lines.Add(line);
                line = token;
            }
            else
            {
                line +=
                    (line.Length > 0 ? " " : string.Empty) +
                    token;
            }
        }
        if (line.Length > 0)
        {
            lines.Add(line);
        }
        return lines;
    }
}
