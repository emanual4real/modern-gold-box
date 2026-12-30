namespace ModernGoldBox.Formats.Tests;

// The slots A to J of CoK saveload.pas, DKK saveload.pas:679-940 and PoR OVL17.PAS:593-790.
public sealed class SaveSlotsTests
{
    private const string Suffix = ".game-save.json";

    [Fact]
    public void ASlotIsALetterFromAToJ()
    {
        Assert.Equal("slotA.game-save.json", SaveSlots.FileName('A', Suffix));
        Assert.Equal("slotJ.game-save.json", SaveSlots.FileName('J', Suffix));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlots.FileName('K', Suffix));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlots.FileName('a', Suffix));
    }

    [Fact]
    public void OnlySavedSlotsAreListed()
    {
        var directory = Directory.CreateTempSubdirectory("slots-test-").FullName;
        try
        {
            Assert.Empty(SaveSlots.Existing(directory, Suffix));
            File.WriteAllText(Path.Combine(directory, "slotE" + Suffix), "{}");
            File.WriteAllText(Path.Combine(directory, "slotB" + Suffix), "{}");
            File.WriteAllText(Path.Combine(directory, "slotC.other-save.json"), "{}");

            Assert.Equal(['B', 'E'], SaveSlots.Existing(directory, Suffix));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
