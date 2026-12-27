using DeathKnightsOfKrynn.Formats.Saves;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from saveload.pas (DKK) SaveGame 836-967 and LoadGame 679-735, and the user's decision of 2026-12-23 (D2): slots A to J.
public sealed class DkkSaveSlotsTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "dkk-slots-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ASlotIsALetterFromAToJ()
    {
        Assert.Equal("slotA.dkk-save.json", DkkSaveSlots.FileName('A'));
        Assert.Equal("slotJ.dkk-save.json", DkkSaveSlots.FileName('J'));
        Assert.Throws<ArgumentOutOfRangeException>(() => DkkSaveSlots.FileName('K'));
        Assert.Throws<ArgumentOutOfRangeException>(() => DkkSaveSlots.FileName('a'));
    }

    // saveload.pas:716-725: only the letters with a file are offered to load.
    [Fact]
    public void OnlySavedSlotsAreListed()
    {
        Assert.Empty(DkkSaveSlots.Existing(directory));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, DkkSaveSlots.FileName('E')), "{}");
        File.WriteAllText(Path.Combine(directory, DkkSaveSlots.FileName('B')), "{}");
        File.WriteAllText(Path.Combine(directory, DkkSaveSlots.QuickName), "{}");
        Assert.Equal(['B', 'E'], DkkSaveSlots.Existing(directory));
    }

    // The quick save is outside the slots and has its own vault.
    [Fact]
    public void TheKeyOfAFileNamesItsSlotOrTheQuickSave()
    {
        Assert.Equal("C", DkkSaveSlots.KeyOf(Path.Combine(directory, "slotC.dkk-save.json")));
        Assert.Equal(DkkVaultStore.QuickKey, DkkSaveSlots.KeyOf(Path.Combine(directory, DkkSaveSlots.QuickName)));
        Assert.Null(DkkSaveSlots.KeyOf(Path.Combine(directory, "other.json")));
    }
}
