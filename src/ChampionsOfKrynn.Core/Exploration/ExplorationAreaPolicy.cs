namespace ChampionsOfKrynn.Core.Exploration;

public static class ExplorationAreaPolicy
{
    public static bool CanToggleAutomap(
        bool areaLocked,
        string comparisonArgument,
        string comparisonValue)
    {
        ArgumentNullException.ThrowIfNull(comparisonArgument);
        ArgumentNullException.ThrowIfNull(comparisonValue);
        return !areaLocked ||
            string.Equals(
                comparisonArgument,
                comparisonValue,
                StringComparison.Ordinal);
    }
}
