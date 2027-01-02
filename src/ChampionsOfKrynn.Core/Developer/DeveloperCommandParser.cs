// Developer tool: not present in the Pascal source (see Krynn.Core.Developer.DeveloperCommand).

using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Developer;

namespace ChampionsOfKrynn.Core.Developer;

/// <summary>The shared Krynn developer commands with Champions of Krynn's limits.</summary>
public static class DeveloperCommandParser
{
    private static readonly DeveloperDialect Dialect = new(
        [.. KrynnNames.Classes.Take(8).Select(name => name.ToLowerInvariant())],
        ItemTypeId.MaximumValue,
        // CharacterDerivedStatCalculator's thac0 table stops at 12.
        MaximumLevel: 12,
        [.. Enum.GetNames<CoinType>().Select(name => name.ToLowerInvariant())],
        long.MaxValue);

    public static IReadOnlyList<string> Usage { get; } = DeveloperLineParser.Usage(Dialect);

    public static DeveloperParseResult Parse(string line) => DeveloperLineParser.Parse(line, Dialect);
}
