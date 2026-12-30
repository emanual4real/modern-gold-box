using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>The names of the Champions of Krynn JSON save files.</summary>
public static class KrynnSaveFileNames
{
    public const string SlotSuffix = ".cok-save.json";
    public const string CharacterSuffix = ".cok-character.json";

    /// <summary>The slot save file, <c>slotA.cok-save.json</c>.</summary>
    public static string Slot(char slot) => SaveSlots.FileName(slot, SlotSuffix);

    /// <summary>A roster character file, <c>FRED.cok-character.json</c>.</summary>
    public static string Character(string stem) => stem + CharacterSuffix;
}
