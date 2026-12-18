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
        var previousTokenEnd = 0;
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

            // DisplayMessageWindow prints the source characters
            // verbatim (textrend.pas:380-410), so a break character
            // ends a token without adding a space: "2," + "100"
            // stays "2,100".
            var separator = line.Length > 0
                ? source[previousTokenEnd..tokenStart]
                : string.Empty;
            // PORT DEFECT: textrend.pas:385 counts a word's trailing space
            // in the width test and its "= lrCol" fallback (lines 386-389)
            // never runs, so a word ending on the right column before a
            // space wraps there; here it stays on the line. TextWindowFlow
            // follows the source.
            if (line.Length > 0 &&
                line.Length + separator.Length + token.Length > width)
            {
                lines.Add(line);
                line = token;
            }
            else
            {
                line += separator + token;
            }
            previousTokenEnd = sourceIndex;
        }
        if (line.Length > 0)
        {
            lines.Add(line);
        }
        return lines;
    }
}
