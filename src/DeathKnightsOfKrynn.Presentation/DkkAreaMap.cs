using DeathKnightsOfKrynn.Formats.Maps;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>The area map's marks and colors.</summary>
// DECIDED (user, 2027-01-01): view3d.pas:DrawAutoMap (71-107) draws every cell of the window, a door as a plain wall, and
// no exits or stairs. DKK's area map works as CoK's: only explored cells, doors marked, secret doors hidden until found
// or walked through, exits and stairs marked. The map keeps DKK's own colors, light green walls on magenta.
// DECIDED (user, 2027-01-01): an arch the party can walk through is drawn as neither a wall nor a door; one that leaves
// the area keeps its exit mark. view3d.pas:DrawAutoMap (101-106) draws it as a wall.
public static class DkkAreaMap
{
    /// <summary>Exits and stairs are white: CoK's magenta is DKK's map floor (user, 2027-01-01).</summary>
    public const byte ExitColor = 15;

    /// <summary>The wall the map draws on one side of a cell: none for an open arch.</summary>
    public static byte WallType(DkkViewScene scene, int x, int y, MapFacing facing) =>
        IsOpenArch(scene, x, y, facing) ? (byte)0 : scene.Map!.WallType(x, y, facing);

    private static bool IsOpenArch(DkkViewScene scene, int x, int y, MapFacing facing) =>
        scene.Map!.BarrierType(x, y, facing) == 1 && DkkAreaWalls.IsArch(scene.MapId, scene.Map.WallType(x, y, facing));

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
            // A solid wall on the map's edge is no way out: only a script's own exit is marked on one.
            return type != 0 && DkkAreaWalls.IsScriptedExit(mapId, x, y, facing) ? AreaMapSide.Exit : AreaMapSide.Plain;
        }
        if (IsOpenArch(scene, x, y, facing))
        {
            return exit ? AreaMapSide.Exit : AreaMapSide.Plain;
        }
        if (!DkkAreaWalls.IsSecret(mapId, type))
        {
            return exit ? AreaMapSide.Exit : AreaMapSide.Door;
        }
        var known = scene.Explored?.IsDoorRevealed(DkkAreaWalls.ExploredId(mapId, scene.ScriptId), x, y, facing) == true ||
            DkkAreaWalls.IsSpotted(mapId, map.EventAt(x, y), facing, scene.SpottedDoors);
        return !known ? AreaMapSide.Plain : exit ? AreaMapSide.SecretExit : AreaMapSide.SecretDoor;
    }
}
