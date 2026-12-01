namespace ChampionsOfKrynn.Core.Exploration;

public static class OverlandMenuPolicy
{
    public static bool CanEnterMovementMenu(bool wildernessEnabled) =>
        wildernessEnabled;
}
