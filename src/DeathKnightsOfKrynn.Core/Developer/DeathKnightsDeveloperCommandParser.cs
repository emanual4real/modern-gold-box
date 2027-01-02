// Developer tool: not present in the Pascal source (see Krynn.Core.Developer.DeveloperCommand).

using System.Globalization;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Developer;

namespace DeathKnightsOfKrynn.Core.Developer;

/// <summary><c>templates [name]</c>: lists the game's own items, which <c>give ... template</c> takes.</summary>
public sealed record DeveloperListTemplatesCommand(string Filter) : DeveloperCommand;

/// <summary><c>give &lt;who&gt; template &lt;n&gt;</c>: an exact copy of an item of the game's item file.</summary>
public sealed record DeveloperGiveTemplateCommand(string Who, int Template) : DeveloperCommand;

/// <summary>The shared Krynn developer commands with Death Knights of Krynn's limits, and the item templates.</summary>
public static class DeathKnightsDeveloperCommandParser
{
    private static readonly DeveloperDialect Dialect = new(
        [.. KrynnNames.Classes.Take(8).Select(name => name.ToLowerInvariant())],
        // types.pas (DKK): the ITEMS file holds base item types 0..128.
        MaximumItemType: 128,
        // gdconsts.pas (DKK): the THAC0 table stops at level 18.
        MaximumLevel: 18,
        ["steel", "gems", "jewelry"],
        ushort.MaxValue);

    public static IReadOnlyList<string> Usage { get; } =
    [
        .. DeveloperLineParser.Usage(Dialect),
        "templates [name]             the game's items, by template number",
        "give <who> template <n>      one of those items as the game makes it",
    ];

    public static DeveloperParseResult Parse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length > 0 && tokens[0].Equals("templates", StringComparison.OrdinalIgnoreCase))
        {
            return DeveloperParseResult.Ok(new DeveloperListTemplatesCommand(string.Join(' ', tokens[1..])));
        }

        if (tokens.Length > 2
            && tokens[0].Equals("give", StringComparison.OrdinalIgnoreCase)
            && tokens[2].Equals("template", StringComparison.OrdinalIgnoreCase))
        {
            return tokens.Length == 4
                && int.TryParse(tokens[3], NumberStyles.None, CultureInfo.InvariantCulture, out var template)
                ? DeveloperParseResult.Ok(new DeveloperGiveTemplateCommand(tokens[1], template))
                : DeveloperParseResult.Fail("Usage: give <who> template <n>  (n from templates)");
        }

        return DeveloperLineParser.Parse(line, Dialect);
    }
}
