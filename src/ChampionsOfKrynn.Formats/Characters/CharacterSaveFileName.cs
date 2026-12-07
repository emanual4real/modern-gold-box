namespace ChampionsOfKrynn.Formats.Characters;

public static class CharacterSaveFileName
{
    public static string CreateStem(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new string(
            value.Where(character =>
                    char.IsAsciiLetterOrDigit(character) ||
                    character is '-' or '_')
                .Take(8)
                .ToArray())
            .ToUpperInvariant();
    }
}
