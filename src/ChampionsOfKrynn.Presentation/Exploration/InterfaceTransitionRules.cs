using ChampionsOfKrynn.Presentation.Status;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The conditions in which eclvm.pas reads GDVars.previousLocationType
/// against GDVars.interfaceState.
/// </summary>
public static class InterfaceTransitionRules
{
    /// <summary>
    /// eclvm.pas:EclPicture, line 367: picture 255 may redraw the view
    /// unless the interface before the last switch was VIEW_3D and the
    /// current one is not.
    /// </summary>
    public static bool PictureMayRedrawView(
        InterfaceState previous,
        InterfaceState current) =>
        previous != InterfaceState.View3D ||
        current == InterfaceState.View3D;

    /// <summary>
    /// eclvm.pas:NewEclDone, lines 2034-2036: after the block's initial
    /// entry the view is drawn again when the view's files are loaded and
    /// the party has not just left the 3D view, or when it stays in the
    /// 3D view.
    /// </summary>
    public static bool NewEclDoneRedrawsView(
        InterfaceState previous,
        InterfaceState current,
        bool filesLoaded) =>
        (PictureMayRedrawView(previous, current) && filesLoaded) ||
        (previous == InterfaceState.View3D &&
         current == InterfaceState.View3D);

    /// <summary>
    /// eclvm.pas:EclLoadFiles, lines 536-544: once the map and the wall
    /// sets have both been loaded since GameLoop began, and the interface
    /// before the last switch was the overland, enteringLoop is cleared
    /// (<see cref="LoadFilesOutcome.ClearsEnteringLoop"/>); in another
    /// interface, with enteringLoop still set, the view frame, the roster
    /// and the position line are drawn first
    /// (<see cref="LoadFilesOutcome.DrawsInterface"/>).
    /// </summary>
    public static LoadFilesOutcome AfterLoadFiles(
        bool piecesLoaded,
        bool mapLoaded,
        InterfaceState previous,
        InterfaceState current,
        bool enteringLoop)
    {
        if (!piecesLoaded ||
            !mapLoaded ||
            previous != InterfaceState.Overland)
        {
            return LoadFilesOutcome.None;
        }
        return current != InterfaceState.Overland && enteringLoop
            ? LoadFilesOutcome.DrawsInterface
            : LoadFilesOutcome.ClearsEnteringLoop;
    }
}

/// <summary>What eclvm.pas:EclLoadFiles, lines 536-544, does.</summary>
public enum LoadFilesOutcome
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>enteringLoop is cleared.</summary>
    ClearsEnteringLoop,

    /// <summary>
    /// The view frame, roster and position line are drawn, then
    /// enteringLoop is cleared.
    /// </summary>
    DrawsInterface,
}
