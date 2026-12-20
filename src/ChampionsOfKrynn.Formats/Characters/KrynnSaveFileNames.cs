namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>The names of the Champions of Krynn JSON save files.</summary>
public static class KrynnSaveFileNames
{
    public const string SlotSuffix = ".save.json";
    public const string CharacterSuffix = ".character.json";

    /// <summary>The slot save file, <c>slotA.save.json</c>.</summary>
    public static string Slot(char slot) => $"slot{slot}{SlotSuffix}";

    /// <summary>A roster character file, <c>FRED.character.json</c>.</summary>
    public static string Character(string stem) => stem + CharacterSuffix;
}
