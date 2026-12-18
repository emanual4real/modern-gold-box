namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The party map position behind the GBVM pseudo-registers $C04B..$C04F,
/// zone-0 word $4BEA and register $033D (GDVars.mapState, types.pas:599-605;
/// eclmenu.pas:ReadGbvm, lines 741-742 and 754-778, and WriteGbvm,
/// lines 684-712).
/// </summary>
public interface IGbvmMapWindow
{
    /// <summary>
    /// mapState.x. A script write stores it without refreshing the cell's
    /// event or wall (eclmenu.pas:687-690).
    /// </summary>
    int X { get; set; }

    /// <summary>
    /// mapState.y, written like <see cref="X"/> (eclmenu.pas:692-695).
    /// </summary>
    int Y { get; set; }

    /// <summary>
    /// mapState.facing as a C_Dir value (c_dir.pas:8-15). A script write
    /// stores it without refreshing the wall ahead (eclmenu.pas:697-712).
    /// </summary>
    byte Facing { get; set; }

    /// <summary>mapState.wallAhead.</summary>
    byte WallAhead { get; }

    /// <summary>mapState.event.</summary>
    byte Event { get; }
}

/// <summary>
/// Map registers held by the GBVM itself, for a script run with no map
/// attached.
/// </summary>
public sealed class GbvmMapRegisters : IGbvmMapWindow
{
    public int X { get; set; }

    public int Y { get; set; }

    public byte Facing { get; set; }

    public byte WallAhead { get; set; }

    public byte Event { get; set; }
}
