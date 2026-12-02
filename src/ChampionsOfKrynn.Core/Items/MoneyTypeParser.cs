namespace ChampionsOfKrynn.Core.Items;

public static class MoneyTypeParser
{
    public static bool TryParse(
        string text,
        out CoinType type,
        out string name)
    {
        ArgumentNullException.ThrowIfNull(text);
        var start = 0;
        while (start < text.Length && text[start] == ' ')
        {
            start++;
        }

        if (start == text.Length)
        {
            type = default;
            name = string.Empty;
            return false;
        }

        switch (text[start])
        {
            case 'G':
                type = CoinType.Gems;
                name = "Gems ";
                return true;
            case 'P':
                type = CoinType.Platinum;
                name = "platinum ";
                return true;
            case 'B':
                type = CoinType.Bronze;
                name = "bronze ";
                return true;
            case 'S' when start + 1 < text.Length &&
                char.ToUpperInvariant(text[start + 1]) == 'I':
                type = CoinType.Silver;
                name = "silver ";
                return true;
            case 'S':
                type = CoinType.Steel;
                name = "steel ";
                return true;
            case 'C':
                type = CoinType.Copper;
                name = "Copper ";
                return true;
            case 'J':
                type = CoinType.Jewelry;
                name = "Jewelry ";
                return true;
            default:
                type = default;
                name = string.Empty;
                return false;
        }
    }
}
