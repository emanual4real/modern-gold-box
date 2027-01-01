using DeathKnightsOfKrynn.Formats.Maps;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>The area map's marks and colors.</summary>
// DECIDED (user, 2027-01-01): view3d.pas:DrawAutoMap (71-107) draws every cell of the window, a door as a plain wall, and
// no exits or stairs. DKK's area map works as CoK's: only explored cells, doors marked, secret doors hidden until found
// or walked through, exits and stairs marked. The map keeps DKK's own colors, light green walls on magenta.
public static class DkkAreaMap
{
    /// <summary>Exits and stairs are white: CoK's magenta is DKK's map floor (user, 2027-01-01).</summary>
    public const byte ExitColor = 15;

    /// <summary>What to mark on one side of a cell of the scene's map.</summary>
    public static AreaMapSide Side(DkkViewScene scene, int x, int y, MapFacing facing)
    {
        var map = scene.Map!;
        var mapId = scene.MapId;
        if (DkkAreaWalls.IsStairs(mapId, x, y, facing))
        {
            return AreaMapSide.Exit;
        }
        var type = map.WallType(x, y, facing);
        var exit = DkkAreaWalls.IsExit(mapId, x, y, facing);
        if (type == 0 || map.BarrierType(x, y, facing) == 0)
        {
            return exit && type != 0 ? AreaMapSide.Exit : AreaMapSide.Plain;
        }
        if (!DkkAreaWalls.IsSecret(mapId, type))
        {
            return exit ? AreaMapSide.Exit : AreaMapSide.Door;
        }
        var known = scene.Explored?.IsDoorRevealed(mapId, x, y, facing) == true ||
            DkkAreaWalls.IsSpotted(mapId, map.EventAt(x, y), facing, scene.SpottedDoors);
        return !known ? AreaMapSide.Plain : exit ? AreaMapSide.SecretExit : AreaMapSide.SecretDoor;
    }
}
