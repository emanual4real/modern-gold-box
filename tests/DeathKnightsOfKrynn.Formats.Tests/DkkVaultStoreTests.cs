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
        store.CommitPending();
        Assert.False(store.Pending);
        Assert.Equal(1, store.Load()!.Steel);

        store.WritePending(new DkkVault(2, 0, 0, []));
        Assert.Equal(2, store.Load()!.Steel);
        store.CommitPending();
        Assert.Equal(2, store.Load()!.Steel);
        Assert.Single(Directory.GetFiles(directory));
    }

    [Fact]
    public void ABrokenFileIsRefused()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, DkkVaultStore.MainName), "not json");
        Assert.Throws<InvalidDataException>(() => new DkkVaultStore(directory).Load());
    }
}
