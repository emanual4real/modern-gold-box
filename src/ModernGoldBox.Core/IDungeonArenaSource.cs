namespace ModernGoldBox.Engine;

/// <summary>The dungeon map as the arena builder reads it (View3D.GetBarrierType, GetWallType and GetMapEvent).</summary>
public interface IDungeonArenaSource
{
    byte GetBarrierType(int x, int y, GridDirection direction);
    byte GetWallType(int x, int y, GridDirection direction);
    byte GetMapEvent(int x, int y);
}
