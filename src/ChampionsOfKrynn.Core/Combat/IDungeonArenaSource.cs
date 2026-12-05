using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public interface IDungeonArenaSource
{
    byte GetBarrierType(int x, int y, GridDirection direction);
    byte GetWallType(int x, int y, GridDirection direction);
    byte GetMapEvent(int x, int y);
}
