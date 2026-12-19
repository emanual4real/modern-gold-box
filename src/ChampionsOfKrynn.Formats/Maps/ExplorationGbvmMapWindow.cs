using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Maps;

/// <summary>
/// Joins the GBVM map registers to the party's map position
/// (GDVars.mapState, types.pas:599-605). The source keeps one mapState for
/// both views; the port keeps the overland position apart, so the overland
/// map answers X, Y and facing while it is the current view.
/// </summary>
// PORT DEFECT: eclmenu.pas:ReadGbvm/WriteGbvm (lines 687-695, 767-768)
// always read and write mapState.x and mapState.y, which on the overland
// is the 3D map's position; the overland cursor is zone0^.partyX/partyY
// ($4BC3/$4BC4, explore.pas:294-302). While the overland is the current
// view the port answers $C04B/$C04C from the overland cursor instead.
public sealed class ExplorationGbvmMapWindow : IGbvmMapWindow
{
    private readonly ExplorationMapState map;
    private readonly Func<OverlandMovementState?> currentOverland;

    public ExplorationGbvmMapWindow(
        ExplorationMapState map,
        OverlandMovementState? overland = null)
        : this(map, () => overland)
    {
    }

    /// <summary>
    /// A window whose overland cursor is read at each access, so a script
    /// write to VIEW_3D that switches the interface (eclmenu.pas:655-662)
    /// takes effect on the next register access.
    /// </summary>
    public ExplorationGbvmMapWindow(
        ExplorationMapState map,
        Func<OverlandMovementState?> currentOverland)
    {
        this.map = map ?? throw new ArgumentNullException(nameof(map));
        this.currentOverland = currentOverland ??
            throw new ArgumentNullException(nameof(currentOverland));
    }

    private OverlandMovementState? Overland => currentOverland();

    public int X
    {
        get => Overland?.X ?? map.X;
        set
        {
            if (Overland is not null)
            {
                Overland.AssignPosition(x: value);
            }
            else
            {
                map.AssignPosition(x: value);
            }
        }
    }

    public int Y
    {
        get => Overland?.Y ?? map.Y;
        set
        {
            if (Overland is not null)
            {
                Overland.AssignPosition(y: value);
            }
            else
            {
                map.AssignPosition(y: value);
            }
        }
    }

    public byte Facing
    {
        get => (byte)(Overland?.Facing ?? (OverlandFacing)map.Facing);
        set
        {
            if (Overland is not null)
            {
                Overland.AssignFacing((OverlandFacing)value);
            }
            else
            {
                map.AssignFacing((MapFacing)value);
            }
        }
    }

    public byte WallAhead => map.WallAhead;

    public byte Event => map.Event;
}
