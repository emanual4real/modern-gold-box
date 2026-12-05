using System.Text;

namespace ChampionsOfKrynn.Formats.Saves;

public sealed record LegacyGameSave(
    byte CurrentDisk,
    byte[] Zone0,
    byte[] Zone1,
    byte[] Zone2,
    LegacySaveMapState MapState,
    byte PreviousLocationType,
    byte InterfaceState,
    IReadOnlyList<LegacySaveWallSlot> WallSlots,
    byte CharacterCount,
    byte[] CharacterNameTable)
{
    public const int Zone0Length = 2048;
    public const int Zone1Length = 2048;
    public const int Zone2Length = 1024;
    public const int WallSlotCount = 3;
    public const int CharacterNameLength = 41;
    public const int CharacterNameCount = 8;
    public const int CharacterNameTableLength =
        CharacterNameLength * CharacterNameCount;

    public string GetCharacterName(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            index,
            CharacterCount);
        var offset = index * CharacterNameLength;
        var length = CharacterNameTable[offset];
        if (length > CharacterNameLength - 1)
        {
            throw new InvalidDataException(
                $"Character name {index + 1} exceeds 40 bytes.");
        }

        return Encoding.ASCII.GetString(
            CharacterNameTable,
            offset + 1,
            length);
    }
}
