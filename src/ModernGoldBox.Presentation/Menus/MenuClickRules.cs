namespace ModernGoldBox.Presentation.Menus;

/// <summary>GDVars.interfaceState (includes/c_ifc.pas): which screen the game is on.</summary>
public enum InterfaceState
{
    MainMenu = 0,
    ShopTemple = 1,
    Camping = 2,
    Overland = 3,
    View3D = 4,
    InCombat = 5,
    Loot = 6,
    InVault = 7,
}

/// <summary>What the click rules of MenuHorizontal read of the game (the GDVars of menucore.pas:134-370).</summary>
public sealed class MenuClickContext
{
    public bool MouseMode { get; set; } = true;

    public InterfaceState Interface { get; set; }

    public bool WildernessOn { get; set; }

    public bool InDungeon { get; set; }

    /// <summary>GDVars.extendedMode: the arrow keys' menu is up.</summary>
    public bool ExtendedMode { get; set; }

    public bool SelectionMode { get; set; }

    public (int Left, int Right, int Top, int Bottom) PartyPanel { get; set; }

    public bool InMoveMenu { get; set; }

    public bool CursorActive { get; set; }

    public bool ModifyActive { get; set; }

    /// <summary>The party's size and which member is current and which is selected (-1 for none), for the party panel's clicks.</summary>
    public int PartyCount { get; set; }

    public int CurrentIndex { get; set; } = -1;

    public int SelectionIndex { get; set; } = -1;

    /// <summary>The arena cell the aim cursor or the current combatant is on (originX, originY of HandleArenaClick).</summary>
    public (int X, int Y) ArenaOrigin { get; set; }

    /// <summary>zone0^.wildX and wildY: the party's cell on the overland map.</summary>
    public (int X, int Y) Wild { get; set; }

    /// <summary>The vertical menu's columns; 127 and -128 when none is up.</summary>
    public int VerticalMenuLeft { get; set; } = 127;

    public int VerticalMenuRight { get; set; } = -128;

    /// <summary>GDVars.menuHotRows: the screen row of each list line, 255 after the last.</summary>
    public byte[] HotRows { get; } = Enumerable.Repeat((byte)255, 25).ToArray();
}

/// <summary>
/// The mouse click rules of menucore.pas:MenuHorizontal (DKK, 223-370): a click arrives as Enter with GDVars.mouseClick set and the
/// pointer cell in mouseRawX and mouseRawY divided by 8; the first rule that matches turns it into a key or a choice. Each rule is a pair:
/// the test, then what it does. The keys come back with the extended flag as MenuHorizontal sets it.
/// </summary>
public static class MenuClickRules
{
    /// <summary>gdconsts.pas:directionKeys (1611-1622), rows 3..13 by columns 3..13: the arrow a click on the 3D view means.</summary>
    private static readonly byte[][] DirectionKeys =
    [
        [72, 72, 72, 72, 72, 72, 72, 72, 72, 72, 72],
        [75, 72, 72, 72, 72, 72, 72, 72, 72, 72, 77],
        [75, 75, 72, 72, 72, 72, 72, 72, 72, 77, 77],
        [75, 75, 75, 72, 72, 72, 72, 72, 77, 77, 77],
        [75, 75, 75, 75, 72, 72, 72, 77, 77, 77, 77],
        [75, 75, 75, 75, 75, 72, 77, 77, 77, 77, 77],
        [75, 75, 75, 75, 80, 80, 80, 77, 77, 77, 77],
        [75, 75, 75, 80, 80, 80, 80, 80, 77, 77, 77],
        [75, 75, 80, 80, 80, 80, 80, 80, 80, 77, 77],
        [75, 80, 80, 80, 80, 80, 80, 80, 80, 80, 77],
        [80, 80, 80, 80, 80, 80, 80, 80, 80, 80, 80],
    ];

    /// <summary>PartyClick (223-230): a click in the party panel, where party clicks are allowed.</summary>
    public static bool PartyClick(MenuClickContext c, int col, int row) =>
        c.MouseMode
        && !(c.Interface == InterfaceState.Overland && c.WildernessOn)
        && !(c.ExtendedMode && c.Interface == InterfaceState.View3D)
        && c.Interface != InterfaceState.InCombat
        && c.PartyPanel.Left <= col && c.PartyPanel.Right >= col
        && c.PartyPanel.Top <= row && c.PartyPanel.Bottom >= row;

    /// <summary>ArenaClick (270-275): in combat, inside the arena while moving or aiming.</summary>
    public static bool ArenaClick(MenuClickContext c, int col, int row) =>
        (c.InMoveMenu || c.CursorActive) && c.Interface == InterfaceState.InCombat
        && col is >= 1 and <= 21 && row is >= 1 and <= 21;

    /// <summary>HandleArenaClick (277-291): the arrow toward the clicked arena cell (three screen cells to an arena cell) from the origin.</summary>
    public static byte ArenaKey(int originX, int originY, int col, int row) =>
        PointerRules.MouseDirection(originX, originY, col / 3 + 1, row / 3 + 1);

    /// <summary>ViewAreaClick (293-297): on the 3D view's cells 3..13 while the arrow keys' menu is up.</summary>
    public static bool ViewAreaClick(MenuClickContext c, int col, int row) =>
        c.ExtendedMode && col is >= 3 and <= 13 && row is >= 3 and <= 13 && c.Interface == InterfaceState.View3D;

    /// <summary>HandleAreaMapClick (299-303): the arrow of the click's cell.</summary>
    public static byte ViewAreaKey(int col, int row) => DirectionKeys[row - 3][col - 3];

    /// <summary>WildernessClick (305-310): on the overland map's cells while the arrow keys' menu is up.</summary>
    public static bool WildernessClick(MenuClickContext c, int col, int row) =>
        c.ExtendedMode && !c.InDungeon && c.Interface == InterfaceState.Overland
        && col is >= 1 and <= 38 && row is >= 1 and <= 15;

    /// <summary>HandleWildernessClick (312-317): the arrow from the party's cell (one in from the map's corner) toward the click.</summary>
    public static byte WildernessKey(int wildX, int wildY, int col, int row) =>
        PointerRules.MouseDirection(wildX + 1, wildY + 1, col, row);

    /// <summary>ModifyScreenClicked and HandleModifyClick (351-374): the field of the modify screen clicked, or null for none.</summary>
    public static (bool Handled, int? ModifyRow) ModifyClick(int col, int row)
    {
        switch (row)
        {
            case 1:
                return (true, col is >= 1 and <= 16 ? 6 : null);
            case 3:
                return (true, col is >= 31 and <= 33 ? 7 : null);
            case >= 9 and <= 14:
                return (true, col is >= 5 and <= 9 ? row - 9 : null);
            default:
                return (false, null);
        }
    }

    /// <summary>VerticalMenuClicked (376-380): the click is within a vertical menu's columns.</summary>
    public static bool VerticalMenuClicked(MenuClickContext c, int col) =>
        c.VerticalMenuLeft <= col && c.VerticalMenuRight >= col;

    /// <summary>HandleHotspotClick (382-395): true when a list line starts at or above the click's row (the click accepts the current line).</summary>
    public static bool HotspotClick(MenuClickContext c, int row)
    {
        for (var line = 0; line < 25 && c.HotRows[line] != 255; line++)
        {
            if (c.HotRows[line] <= row)
            {
                return true;
            }
        }
        return false;
    }
}
