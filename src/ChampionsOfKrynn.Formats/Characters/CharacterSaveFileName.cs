using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Characters;

public static class CharacterSaveFileName
{
    public static string CreateStem(string value) => CharacterFileStem.Create(value);
}
