namespace ChampionsOfKrynn.Core.Characters;

public static class CharacterIconRules
{
    public static void SetDefault(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Appearance.IconHead =
            SelectHead(character.Identity.Race,
                character.Identity.Gender,
                character.Appearance.IconSize);
        character.Appearance.IconBody =
            SelectBody(character.Progression);
    }

    private static byte SelectHead(
        Race race,
        sbyte gender,
        byte iconSize)
    {
        if (race == Race.Kender)
        {
            return 3;
        }

        if (gender == 1)
        {
            return iconSize == 2 ? (byte)9 : (byte)7;
        }

        return iconSize == 2 ? (byte)5 : (byte)0;
    }

    private static byte SelectBody(
        CharacterProgression progression)
    {
        if (progression.ClassLevels[0] > 0)
        {
            return 23;
        }

        if (progression.ClassLevels[4] > 0)
        {
            return 1;
        }

        if (progression.ClassLevels[7] > 0 ||
            progression.ClassLevels[2] > 0)
        {
            return 24;
        }

        if (progression.ClassLevels[5] > 0)
        {
            return 29;
        }

        return 5;
    }
}
