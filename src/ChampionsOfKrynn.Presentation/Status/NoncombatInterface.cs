namespace ChampionsOfKrynn.Presentation.Status;

/// <summary>
/// GDVars.interfaceState, with the values of includes/c_ifc.pas (lines
/// 8-19).
/// </summary>
public enum InterfaceState : byte
{
    MainMenu = 0,
    ShopTemple = 1,
    Camping = 2,
    Overland = 3,
    View3D = 4,
    InCombat = 5,
    Loot = 6,
}

/// <summary>The frame DisplayNoncombatInterface draws.</summary>
public enum NoncombatFrame
{
    /// <summary>No frame is drawn.</summary>
    None,

    /// <summary>border.pas:DrawWindowFrame(True).</summary>
    Window,

    /// <summary>
    /// border.pas:DrawViewFrame (lines 127-145): the window frame, the
    /// row-16 divider, the column-16 divider and the 2..14 inset.
    /// </summary>
    View,
}

/// <summary>What DisplayNoncombatInterface shows in the inset (or, for
/// the overland, the whole map area).</summary>
public enum NoncombatBackdrop
{
    /// <summary>Nothing is drawn there.</summary>
    None,

    /// <summary>mapview.pas:DisplayMapView: the 3D view or automap in the
    /// inset, or the overland map.</summary>
    MapView,

    /// <summary>
    /// Portrait.DisplayImageBuf(3, 3, True, bigAnim.frames[1].image): the
    /// first frame of the loaded picture at 3,3.
    /// </summary>
    Picture,

    /// <summary>
    /// Portrait.LoadPortraitBufs(portraitHeadId, portraitBodyId) and
    /// DisplayPortraitBufs(3, 3, True): the staged head and body.
    /// </summary>
    Portrait,

    /// <summary>Portrait.LoadAnimation('PIC', 59, ...): the camp
    /// picture.</summary>
    CampPicture,

    /// <summary>Portrait.LoadAnimation('PIC', 60, ...): the loot
    /// picture.</summary>
    LootPicture,
}

/// <summary>
/// What one charhlp.pas:DisplayNoncombatInterface call draws.
/// </summary>
/// <param name="Frame">The frame.</param>
/// <param name="Backdrop">The inset (or overland map) contents.</param>
/// <param name="Party">Whether DisplayParty(curChar) is called; it may
/// still draw nothing (<see cref="NoncombatInterface.PartyPanelColumn"/>).
/// </param>
/// <param name="PositionAndTime">Whether PrintPositionAndTime is
/// called.</param>
/// <param name="ClearsEnteringLoop">Whether GDVars.enteringLoop is set to
/// 0.</param>
public sealed record NoncombatInterfaceLayout(
    NoncombatFrame Frame,
    NoncombatBackdrop Backdrop,
    bool Party,
    bool PositionAndTime,
    bool ClearsEnteringLoop)
{
    public const byte CampPictureId = 59;
    public const byte LootPictureId = 60;

    public static NoncombatInterfaceLayout Nothing { get; } =
        new(NoncombatFrame.None, NoncombatBackdrop.None, false, false, false);
}

/// <summary>
/// charhlp.pas:DisplayNoncombatInterface (lines 1521-1560) and the
/// placement rules of charhlp.pas:DisplayParty (lines 529-535), as data
/// the screen hosts draw from.
/// </summary>
public static class NoncombatInterface
{
    /// <summary>
    /// The column of DisplayParty's panel, or null when DisplayParty
    /// draws nothing.
    /// </summary>
    /// <param name="state">GDVars.interfaceState.</param>
    /// <param name="areaView">zone0^.areaView ($270) is nonzero.</param>
    /// <param name="specialView">GDVars.specialView is nonzero (a big
    /// picture other than the overland map is up, eclvm.pas:358).</param>
    public static int? PartyPanelColumn(
        InterfaceState state,
        bool areaView,
        bool specialView)
    {
        // Line 530: nothing on the overland map without an area view,
        // nor over a big picture.
        if ((state == InterfaceState.Overland && !areaView) ||
            specialView)
        {
            return null;
        }
        // Lines 532-535.
        return state == InterfaceState.MainMenu ? 1 : 17;
    }

    /// <summary>
    /// The calls DisplayNoncombatInterface makes for an interface state.
    /// Line 1523 always sets pictureRedrawRequested, which only
    /// mapview.pas:DisplayMapView reads.
    /// </summary>
    /// <param name="state">GDVars.interfaceState.</param>
    /// <param name="drawFlag">GDVars.drawFlag is nonzero (SHOP_TEMPLE
    /// only, line 1527).</param>
    /// <param name="view3dFlag">zone0^.view3dFlag ($1CC) is nonzero
    /// (SHOP_TEMPLE only, line 1529).</param>
    /// <param name="areaView">zone0^.areaView ($270) is nonzero
    /// (VIEW_3D and OVERLAND, lines 1546 and 1552).</param>
    /// <param name="pictureNineLoaded">GDVars.picArcId, the loaded
    /// animation picture (portrait.pas:127), is 9 (OVERLAND only, line
    /// 1552).</param>
    public static NoncombatInterfaceLayout Describe(
        InterfaceState state,
        bool drawFlag = false,
        bool view3dFlag = false,
        bool areaView = false,
        bool pictureNineLoaded = false) =>
        state switch
        {
            // Line 1525.
            InterfaceState.MainMenu => new(
                NoncombatFrame.Window,
                NoncombatBackdrop.None,
                Party: false,
                PositionAndTime: false,
                ClearsEnteringLoop: false),
            // Lines 1526-1537.
            InterfaceState.ShopTemple => new(
                drawFlag ? NoncombatFrame.View : NoncombatFrame.None,
                view3dFlag
                    ? NoncombatBackdrop.Portrait
                    : NoncombatBackdrop.Picture,
                Party: true,
                PositionAndTime: true,
                ClearsEnteringLoop: false),
            // Lines 1538-1543.
            InterfaceState.Camping => new(
                NoncombatFrame.View,
                NoncombatBackdrop.CampPicture,
                Party: true,
                PositionAndTime: true,
                ClearsEnteringLoop: false),
            // Lines 1544-1551.
            InterfaceState.View3D => new(
                NoncombatFrame.View,
                areaView
                    ? NoncombatBackdrop.None
                    : NoncombatBackdrop.MapView,
                Party: true,
                PositionAndTime: true,
                ClearsEnteringLoop: true),
            // Lines 1552-1553.
            InterfaceState.Overland => new(
                NoncombatFrame.None,
                !pictureNineLoaded && !areaView
                    ? NoncombatBackdrop.MapView
                    : NoncombatBackdrop.None,
                Party: false,
                PositionAndTime: false,
                ClearsEnteringLoop: false),
            // Lines 1554-1558.
            InterfaceState.Loot => new(
                NoncombatFrame.View,
                NoncombatBackdrop.LootPicture,
                Party: true,
                PositionAndTime: false,
                ClearsEnteringLoop: false),
            // IN_COMBAT has no case (line 1524): nothing is drawn.
            _ => NoncombatInterfaceLayout.Nothing,
        };
}
