using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Saves;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class DkkVaultStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "dkk-vault-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    private static Item Ring(byte plus) => new("", 1, [0, 0, 8], (sbyte)plus, 0, false, 0, false, 1, 0, 100, 0, 0, 0, null);

    // saveload.pas:969-1018: with no file the vault is not there (the caller uses the zone's vault funds).
    [Fact]
    public void WithNoFileThereIsNoVault()
    {
        Assert.Null(new DkkVaultStore(directory).Load());
    }

    // saveload.pas:1020-1051 and 969-1018: the money and the items come back in the order they were written.
    [Fact]
    public void AWrittenVaultReadsBackAsItWas()
    {
        var store = new DkkVaultStore(directory);
        store.WritePending(new DkkVault(500, 3, 2, [Ring(1), Ring(2)]));

        var read = store.Load()!;

        Assert.Equal((500, 3, 2), (read.Steel, read.Gems, read.Jewelry));
        Assert.Equal([1, 2], read.Items.Select(item => (int)item.Plus));
        Assert.True(store.Pending);
    }

    // saveload.pas:955-958 and 975-979: a saved game makes the pending file the vault; until then the pending one is read.
    [Fact]
    public void ASavedGameCommitsThePendingVault()
    {
        var store = new DkkVaultStore(directory);
        store.WritePending(new DkkVault(1, 0, 0, []));
        store.Commit("A");
        Assert.False(store.Pending);
        Assert.Equal(1, store.Load()!.Steel);

        store.WritePending(new DkkVault(2, 0, 0, []));
        Assert.Equal(2, store.Load()!.Steel);
        store.Commit("A");
        Assert.Equal(2, store.Load()!.Steel);
        Assert.Single(Directory.GetFiles(directory));
    }

    // gameinit.pas:323-324: a reset forgets the pending vault and the letter; the saved vaults stay.
    [Fact]
    public void DiscardingForgetsThePendingVault()
    {
        var store = new DkkVaultStore(directory);
        store.WritePending(new DkkVault(1, 0, 0, []));
        store.Commit("A");
        store.WritePending(new DkkVault(2, 0, 0, []));

        store.Discard();

        Assert.False(store.Pending);
        Assert.Null(store.Key);
        Assert.Null(store.Load());
        store.Key = "A";
        Assert.Equal(1, store.Load()!.Steel);
    }

    [Fact]
    public void ABrokenFileIsRefused()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, DkkVaultStore.NameFor("A")), "not json");
        Assert.Throws<InvalidDataException>(() => new DkkVaultStore(directory) { Key = "A" }.Load());
    }

    // saveload.pas:959-962: saving under another letter copies the vault the game had, so each slot keeps its own.
    [Fact]
    public void SavingUnderAnotherLetterCopiesTheVault()
    {
        var store = new DkkVaultStore(directory);
        store.WritePending(new DkkVault(7, 0, 0, []));
        store.Commit("A");
        store.Commit("B");
        Assert.Equal("B", store.Key);
        store.WritePending(new DkkVault(9, 0, 0, []));
        store.Commit("B");

        Assert.Equal(9, new DkkVaultStore(directory) { Key = "B" }.Load()!.Steel);
        Assert.Equal(7, new DkkVaultStore(directory) { Key = "A" }.Load()!.Steel);
    }

    // saveload.pas:959-962: the copy replaces the vault the other letter already had.
    [Fact]
    public void TheCopyReplacesTheOtherSlotsVault()
    {
        var store = new DkkVaultStore(directory);
        store.WritePending(new DkkVault(7, 0, 0, []));
        store.Commit("A");
        store.Commit("B");
        store.WritePending(new DkkVault(9, 0, 0, []));
        store.Commit("B");

        store.Commit("A");

        Assert.Equal(9, new DkkVaultStore(directory) { Key = "A" }.Load()!.Steel);
    }

    // A new game has no slot, so no vault file is read.
    [Fact]
    public void ANewGameReadsNoSlotVault()
    {
        var store = new DkkVaultStore(directory);
        store.WritePending(new DkkVault(7, 0, 0, []));
        store.Commit("A");
        Assert.Null(new DkkVaultStore(directory).Load());
    }
}
