using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The monsters of the current disk (saveload.pas:527 reads
/// MON&lt;disk&gt;CHA).
/// </summary>
public sealed class DiskCreatureCatalog(
    GameDisk disk,
    Func<IEclCreatureCatalog> open) : IEclCreatureCatalog
{
    private readonly Dictionary<byte, IEclCreatureCatalog> catalogs = [];

    public Character Create(byte creatureId, int encounterIndex)
    {
        if (!catalogs.TryGetValue(disk.Number, out var catalog))
        {
            catalogs[disk.Number] = catalog = open();
        }

        return catalog.Create(creatureId, encounterIndex);
    }
}
