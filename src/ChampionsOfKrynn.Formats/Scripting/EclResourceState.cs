using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclResourceState
{
    private readonly int?[] wallSetIds = new int?[3];

    public GeoMap? Map { get; private set; }
    public byte? MapId { get; private set; }
    public bool MovementLocked { get; private set; } = true;
    public bool MapRequested { get; private set; }
    public bool PiecesRequested { get; private set; }
    public IReadOnlyList<int?> WallSetIds => wallSetIds;

    public void LoadMap(byte id, GeoMap map)
    {
        Map = map ?? throw new ArgumentNullException(nameof(map));
        MapId = id;
        MapRequested = true;
        MovementLocked = false;
    }

    public void SkipMapLoad()
    {
        MapRequested = true;
    }

    public void SetWallSet(int slot, int? id)
    {
        if (slot is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        wallSetIds[slot - 1] = id;
        PiecesRequested = true;
    }
}
