namespace DeathKnightsOfKrynn.Formats.Saves;

/// <summary>
/// The ten save slots A to J (saveload.pas:679-940, gdconsts.pas:saveSlotMenu, saveGameStem), in the port's own files:
/// <c>slotA.dkk-save.json</c> and so on (the original's savgamA.pty). The quick save (F5 and F7) is <see cref="QuickName"/>, outside the slots.
/// </summary>
// PORT DEFECT: the files are the port's JSON, not the original's savgam&lt;letter&gt;.pty and CHRDAT files (decided 2026-12-22, docs/archived/dkk/save-format.md).
public static class DkkSaveSlots
{
    public const string Letters = "ABCDEFGHIJ";
    public const string QuickName = "dkk-quicksave.json";

    public static bool IsSlot(char letter) => Letters.Contains(letter);

    /// <summary>The save file of a slot.</summary>
    public static string FileName(char letter) =>
        IsSlot(letter) ? $"slot{letter}.dkk-save.json" : throw new ArgumentOutOfRangeException(nameof(letter), "A slot is a letter from A to J.");

    /// <summary>The slot a save file belongs to (its letter), or the quick save's key; null for any other file.</summary>
    public static string? KeyOf(string path)
    {
        var name = Path.GetFileName(path);
        if (string.Equals(name, QuickName, StringComparison.OrdinalIgnoreCase))
        {
            return DkkVaultStore.QuickKey;
        }
        foreach (var letter in Letters)
        {
            if (string.Equals(name, FileName(letter), StringComparison.OrdinalIgnoreCase))
            {
                return letter.ToString();
            }
        }
        return null;
    }

    /// <summary>saveload.pas:716-725: the letters that have a saved game, in order (the load menu offers only these).</summary>
    public static IReadOnlyList<char> Existing(string directory) =>
        Letters.Where(letter => File.Exists(Path.Combine(directory, FileName(letter)))).ToArray();
}
