namespace ChampionsOfKrynn.Core.Characters;

public static class PaladinCharacterService
{
    public static bool CanHeal(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return false;
    }

    public static bool CanCure(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return false;
    }

    public static void LayOnHands(Character character) =>
        ArgumentNullException.ThrowIfNull(character);

    public static void CureDisease(Character character) =>
        ArgumentNullException.ThrowIfNull(character);
}
