using ModernGoldBox.Core.Items;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Saves;

/// <summary>What the vault holds: the pooled steel, gems and jewelry and the items (saveload.pas:WriteVaultFile, 1020-1051).</summary>
public sealed record DkkVault(long Steel, long Gems, long Jewelry, IReadOnlyList<Item> Items);

/// <summary>
/// The vault file (saveload.pas:LoadVault 969-1018, WriteVaultFile 1020-1051), in the port's own format: leaving the vault writes
/// <c>dkk-vault.pending.json</c> (the original's tmpvault.dat), the next game save puts it over <c>dkk-vault.json</c> (the original's
/// vault&lt;letter&gt;.dat, saveload.pas:955-958), and a load reads the pending file when there is one.
/// </summary>
// Per slot as in the original (D2, decided 2026-12-23): one vault file per save letter (vaultA.dat to vaultJ.dat) and the vault is
// copied when a game is saved under another letter (saveload.pas:959-962). The quick save (F5) has its own key, "quick".
// PORT DEFECT: the files are the port's JSON, dkk-vault-A.json and so on (the original's vault<letter>.dat).
// The pending file's existence is vaultPending; Discard stands in for the clearing at program start and in ResetGameState
// (gameinit.pas:217-218, 323-324).
public sealed class DkkVaultStore(string directory)
{
    public const string QuickKey = "quick";
    public const string PendingName = "dkk-vault.pending.json";
    public const string VaultFormat = "modern-gold-box.vault";
    public const int CurrentVersion = 1;
    public const int MaximumLength = 1024 * 1024;
    public const int MaximumItems = 4096;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    /// <summary>GDVars.vaultLetter: the slot (a letter A to J, or <see cref="QuickKey"/>) the loaded or last saved game belongs to; null for a new game.</summary>
    public string? Key { get; set; }

    /// <summary>The vault file of a slot.</summary>
    public static string NameFor(string key) => $"dkk-vault-{key}.json";

    private string PathFor(string key) => Path.Combine(directory, NameFor(key));

    private string PendingPath => Path.Combine(directory, PendingName);

    /// <summary>GDVars.vaultPending: a vault was written and no game has been saved since.</summary>
    public bool Pending => File.Exists(PendingPath);

    /// <summary>gameinit.pas:323-324 (and 217-218): the pending vault is forgotten and the game belongs to no slot.</summary>
    public void Discard()
    {
        if (Pending)
        {
            File.Delete(PendingPath);
        }
        Key = null;
    }

    /// <summary>The pending vault, or else the saved one; null with no vault file yet.</summary>
    /// <exception cref="InvalidDataException">The file is not a valid vault.</exception>
    public DkkVault? Load()
    {
        var path = Pending ? PendingPath : Key is null ? null : PathFor(Key);
        if (path is null || !File.Exists(path))
        {
            return null;
        }
        if (new FileInfo(path).Length > MaximumLength)
        {
            throw new InvalidDataException("The vault file is too large.");
        }
        var (_, vault) = SaveEnvelope.Read<DkkVault>(
            File.ReadAllBytes(path), VaultFormat, DkkGameSaveCodec.GameId, CurrentVersion, Options, MaximumLength);
        if (vault.Items is null || vault.Items.Count > MaximumItems || vault.Steel < 0 || vault.Gems < 0 || vault.Jewelry < 0)
        {
            throw new InvalidDataException("The vault file is not a valid vault.");
        }
        return vault;
    }

    /// <summary>Writes the vault as the pending one, through a temporary file.</summary>
    public void WritePending(DkkVault vault)
    {
        ArgumentNullException.ThrowIfNull(vault);
        if (vault.Items.Count > MaximumItems)
        {
            throw new InvalidDataException("The vault holds too many items.");
        }
        Directory.CreateDirectory(directory);
        var data = SaveEnvelope.Write(new SaveHeader(VaultFormat, CurrentVersion, DkkGameSaveCodec.GameId), vault, Options, MaximumLength);
        var temporary = PendingPath + ".tmp";
        File.WriteAllBytes(temporary, data);
        File.Move(temporary, PendingPath, overwrite: true);
    }

    /// <summary>
    /// A game was saved under <paramref name="key"/> (saveload.pas:955-965): a pending vault becomes that slot's vault; otherwise, when
    /// the game was loaded from or last saved under another slot, that slot's vault is copied to this one.
    /// </summary>
    public void Commit(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (Pending)
        {
            File.Move(PendingPath, PathFor(key), overwrite: true);
        }
        else if (Key is not null && Key != key && File.Exists(PathFor(Key)))
        {
            var full = SaveFiles.ValidateDirectory(directory);
            SaveFiles.WriteAtomic(full, NameFor(key), SaveFiles.Find(full, NameFor(key)), File.ReadAllBytes(PathFor(Key)));
        }
        Key = key;
    }
}
