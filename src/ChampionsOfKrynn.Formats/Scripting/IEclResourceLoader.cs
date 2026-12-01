using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Formats.Scripting;

public interface IEclResourceLoader
{
    GeoMap LoadMap(byte id);
    void LoadWallSet(byte id, int slot);
}
