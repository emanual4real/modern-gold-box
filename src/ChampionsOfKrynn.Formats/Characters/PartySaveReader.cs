using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Saves;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>Reads a slot save file (<c>slotA.cok-save.json</c>) into a camp session.</summary>
public sealed class PartySaveReader
{
    private readonly KrynnSaveFileCodec codec = new();
    private readonly LoadedCharacterRecalculation? recalculation;

    /// <param name="recalculation">
    /// Applied to every loaded member, as saveload.pas:LoadGame loads each
    /// through LoadChar (lines 677-684), which ends with RecalcStats and
    /// RecalcClassStats (lines 511-512). Leave it null to read a save
    /// unchanged, as the developer save editor does.
    /// </param>
    public PartySaveReader(
        LoadedCharacterRecalculation? recalculation = null)
    {
        this.recalculation = recalculation;
    }

    /// <summary>The slots, A to J, that have a save file.</summary>
    public IReadOnlyList<char> Discover(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        return SaveFiles.ListStems(
                Path.GetFullPath(directory),
                KrynnSaveFileNames.SlotSuffix)
            .Where(stem => stem.Length == 5 &&
                stem.StartsWith("slot", StringComparison.OrdinalIgnoreCase))
            .Select(stem => char.ToUpperInvariant(stem[4]))
            .Where(slot => slot is >= 'A' and <= 'J')
            .Distinct()
            .Order()
            .ToArray();
    }

    public CampSession Read(string directory, char slot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (slot is < 'A' or > 'J')
        {
            throw new ArgumentOutOfRangeException(
                nameof(slot),
                "A party save slot must be between A and J.");
        }

        var fullDirectory = Path.GetFullPath(directory);
        var name = KrynnSaveFileNames.Slot(slot);
        var path = SaveFiles.Find(fullDirectory, name) ??
            throw new FileNotFoundException(
                $"Party save slot {slot} was not found.",
                Path.Combine(fullDirectory, name));
        var file = codec.Read(
            SaveFiles.ReadBounded(path, KrynnSaveFileCodec.MaximumLength));
        return KrynnSessionSaveMapper.ToSession(file, recalculation);
    }
}
