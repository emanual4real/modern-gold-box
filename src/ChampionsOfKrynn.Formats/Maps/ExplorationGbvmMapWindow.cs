using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Maps;

/// <summary>
/// Joins the GBVM map registers to the party's map position
/// (GDVars.mapState, types.pas:599-605). The source keeps one mapState for
/// both views; the port keeps the overland position apart, so the overland
/// map answers X, Y and facing while it is the current view.
/// </summary>
public sealed class ExplorationGbvmMapWindow : IGbvmMapWindow
{
    private readonly ExplorationMapState map;
    private readonly OverlandMovementState? overland;

    public ExplorationGbvmMapWindow(
        ExplorationMapState map,
        OverlandMovementState? overland = null)
    {
        this.map = map ?? throw new ArgumentNullException(nameof(map));
        this.overland = overland;
    }

    public int X
    {
        get => overland?.X ?? map.X;
        set
        {
            if (overland is not null)
            {
                overland.AssignPosition(x: value);
            }
            else
            {
                map.AssignPosition(x: value);
            }
        }
    }

    public int Y
    {
        get => overland?.Y ?? map.Y;
        set
        {
            if (overland is not null)
            {
                overland.AssignPosition(y: value);
            }
            else
            {
                map.AssignPosition(y: value);
            }
        }
    }

    public byte Facing
    {
        get => (byte)(overland?.Facing ?? (OverlandFacing)map.Facing);
        set
        {
            if (overland is not null)
            {
                overland.AssignFacing((OverlandFacing)value);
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
