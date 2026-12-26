// Developer tool: not present in the Pascal sources.

using System.Globalization;

namespace ModernGoldBox.Core.Developer;

/// <summary>How a developer command picks party members and named things.</summary>
public static class DeveloperLookup
{
    /// <summary>A 1-based party position, <c>all</c>, or a name or unique name prefix.</summary>
    public static bool TryResolveMembers<T>(
        IReadOnlyList<T> party,
        Func<T, string> name,
        string who,
        out IReadOnlyList<T> members,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(who);
        members = [];
        error = string.Empty;
        if (party.Count == 0)
        {
            error = "The party is empty.";
            return false;
        }

        if (who.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            members = party.ToArray();
            return true;
        }

        if (int.TryParse(who, NumberStyles.None, CultureInfo.InvariantCulture, out var position))
        {
            if (position < 1 || position > party.Count)
            {
                error = $"Party position must be 1 to {party.Count}.";
                return false;
            }

            members = [party[position - 1]];
            return true;
        }

        var matches = Match(party, name, who);
        switch (matches.Count)
        {
            case 0:
                error = $"No party member matches '{who}'.";
                return false;
            case 1:
                members = matches;
                return true;
            default:
                error = $"'{who}' matches {string.Join(", ", matches.Select(name))}.";
                return false;
        }
    }

    /// <summary>The candidates whose name is the text, or else those whose name starts with it; case is ignored.</summary>
    public static IReadOnlyList<T> Match<T>(IEnumerable<T> candidates, Func<T, string> name, string text)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(text);
        var all = candidates.ToArray();
        var exact = all.Where(candidate => name(candidate).Equals(text, StringComparison.OrdinalIgnoreCase)).ToArray();
        return exact.Length > 0
            ? exact
            : all.Where(candidate => name(candidate).StartsWith(text, StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}
