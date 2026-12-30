using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Presentation.Exploration;

public static class WallSymbolResolver
{
    public static bool TryResolve(
        byte sourceSymbol,
        int symbolShift,
        out int symbolSet,
        out int frame)
    {
        if (sourceSymbol == 0 ||
            symbolShift is < 0 or > 140)
        {
            symbolSet = 0;
            frame = 0;
            return false;
        }

        var symbol = sourceSymbol >= WallSetRules.FirstShiftedSymbol
            ? sourceSymbol + symbolShift
            : sourceSymbol;
        if (symbol <= 45)
        {
            symbolSet = 0;
            frame = symbol - 1;
            return true;
        }

        var offset = symbol - 46;
        symbolSet = 1 + offset / 70;
        frame = offset % 70;
        return symbolSet is >= 1 and <= 3;
    }
}
