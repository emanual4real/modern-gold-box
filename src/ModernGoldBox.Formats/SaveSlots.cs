namespace ModernGoldBox.Formats;

/// <summary>
/// The ten saved games A to J that every Gold Box game offers, each in a file of the port's own, <c>slotA</c> and the
/// game's suffix.
/// </summary>
public static class SaveSlots
{
    public const string Letters = "ABCDEFGHIJ";

    public static bool IsSlot(char letter) => Letters.Contains(letter);

    /// <summary>The save file of a slot.</summary>
    public static string FileName(char letter, string suffix) =>
        IsSlot(letter)
            ? $"slot{letter}{suffix}"
            : throw new ArgumentOutOfRangeException(nameof(letter), "A slot is a letter from A to J.");

    /// <summary>The letters that have a saved game, in order (a load menu offers only these).</summary>
    public static IReadOnlyList<char> Existing(string directory, string suffix) =>
        [.. Letters.Where(letter => File.Exists(Path.Combine(directory, FileName(letter, suffix))))];
}
