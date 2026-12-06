namespace ChampionsOfKrynn.Presentation.Exploration;

public static class WallSymbolResolver
{
    public static bool TryResolve(
        byte sourceSymbol,
        int wallSlot,
        out int symbolSet,
        out int frame)
    {
        if (sourceSymbol == 0 ||
            wallSlot is < 0 or > 2)
        {
            symbolSet = 0;
            frame = 0;
            return false;
        }

        var symbol = sourceSymbol >= 45
            ? sourceSymbol + wallSlot * 70
            : sourceSymbol;
        if (symbol <= 45)
        {
            symbolSet = -1;
            frame = symbol - 1;
            return true;
        }

        var offset = symbol - 46;
        symbolSet = offset / 70;
        frame = offset % 70;
        return symbolSet is >= 0 and <= 2;
    }
}
