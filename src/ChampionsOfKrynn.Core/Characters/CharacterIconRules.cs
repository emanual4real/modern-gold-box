using Krynn.Core.Characters;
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
        byte[] defaults = [1, 2, 3, 4, 6, 7];
        for (var index = 0;
             index < defaults.Length;
             index++)
        {
            var color = defaults[index];
            character.Appearance.SetIconColor(
                index,
                (byte)(color + (color + 8) * 16));
        }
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

        // DECIDED (user, 2026-12-26, IC-4): a Paladin takes the fighters' weapon, as in DKK (chargen.pas:1323-1325); CoK
        // chargen.pas:1284-1290 has no Paladin test.
        if (progression.ClassLevels[7] > 0 ||
            progression.ClassLevels[3] > 0 ||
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
