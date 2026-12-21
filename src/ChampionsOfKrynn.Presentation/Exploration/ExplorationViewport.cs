namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// One view3d.pas:DrawWallSlice call: the slice form (0-9) of a wall type,
/// with its upper left cell in the 11x11 view (it may lie outside it).
/// </summary>
public sealed record ExplorationWallSlice(
    byte WallType,
    int Form,
    int Column,
    int Row);

/// <summary>
/// The walls of the 3D view. <see cref="Slices"/> is in drawing order, far
/// to near. The other members describe the walls nearest the party, for
/// the text fallback of maps without wall sets.
/// </summary>
public sealed record ExplorationViewport(
    byte FrontWall,
    int FrontDistance,
    byte LeftWall,
    byte RightWall,
    IReadOnlyList<ExplorationWallSlice> Slices);
