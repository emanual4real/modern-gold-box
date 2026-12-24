using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>The party panel's place on the screen, which the click rules read (GDVars.partyPanelLeft, Top, Right, Bottom).</summary>
public readonly record struct PartyPanelBounds(int Left, int Right, int Top, int Bottom);

/// <summary>
/// The party list and the status line of the exploration screens (charhlp.pas, DKK): DisplayParty, DisplayRoster, PrintHitPoints,
/// PrintArmorClass, DisplayCreatureName, PrintMiscInfo, PrintBottomLine and ClearMessageWindow.
/// </summary>
// Unimplemented: PrintCreatureMessage and CombatPrintCreatureInfo, which belong to the message and combat screens.
public sealed class PartyPanel(CanvasText text)
{
    // The colors of the original's palette (C_Color): black, light green, light cyan, light red, light magenta, yellow, white.
    private const byte Black = 0;
    private const byte LightGreen = 10;
    private const byte LightCyan = 11;
    private const byte LightRed = 12;
    private const byte LightMagenta = 13;
    private const byte Yellow = 14;
    private const byte White = 15;

    /// <summary>gdconsts.pas:nameHeader and statsHeader (1035-1037).</summary>
    public const string NameHeader = "Name";

    public const string StatsHeader = "AC  HP";

    /// <summary>gdconsts.pas:directionNames (1370), by facing 0..7.</summary>
    private static readonly string[] DirectionNames = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

    /// <summary>The panel as the last DisplayParty or DisplayRoster put it.</summary>
    public PartyPanelBounds Bounds { get; private set; }

    /// <summary>GDVars.bigPictureShown: a big picture (not the overland map) covers the screen, and DisplayParty and DisplayRoster draw nothing (charhlp.pas:521-523, 572-574).</summary>
    public bool BigPictureShown { get; set; }

    /// <summary>
    /// charhlp.pas:DisplayParty (517-563): the headers and a line for each member; <paramref name="highlight"/> (an index, or -1) is shown
    /// in white. Does nothing on the live overland map.
    /// </summary>
    public void DisplayParty(IndexedCanvas canvas, IReadOnlyList<DeathKnightsCharacter> party, int highlight, InterfaceState state, bool wildernessOn)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(party);
        if (BigPictureShown || state == InterfaceState.Overland && wildernessOn)
        {
            return;
        }
        var column = state == InterfaceState.MainMenu ? 1 : 17;
        var row = 2;
        text.DisplayString(canvas, column, row, White, Black, NameHeader);
        text.DisplayString(canvas, 33, row, White, Black, StatsHeader);
        row += 2;
        var bottom = 3;
        for (var index = 0; index < party.Count; index++)
        {
            bottom++;
            CanvasText.ClearRect(canvas, column, row, 38, row);
            if (index == highlight)
            {
                text.DisplayString(canvas, column, row, White, Black, party[index].Identity.Name);
            }
            else
            {
                DisplayCreatureName(canvas, party[index], column, row, false, state);
            }
            PrintMemberFigures(canvas, party[index], row);
            row++;
        }
        CanvasText.ClearRect(canvas, column, row, 38, row);
        Bounds = new PartyPanelBounds(column, 38, 4, bottom);
    }

    /// <summary>
    /// charhlp.pas:DisplayRoster (565-614): draws again only the member that is highlighted, in white when <paramref name="clearHighlight"/>
    /// is set, else in the name color.
    /// </summary>
    public void DisplayRoster(IndexedCanvas canvas, IReadOnlyList<DeathKnightsCharacter> party, int highlight, bool clearHighlight, InterfaceState state, bool wildernessOn)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(party);
        if (BigPictureShown || state == InterfaceState.Overland && wildernessOn)
        {
            return;
        }
        var column = state == InterfaceState.MainMenu ? 1 : 17;
        var row = 4;
        var bottom = 3;
        for (var index = 0; index < party.Count; index++)
        {
            bottom++;
            if (index == highlight)
            {
                if (clearHighlight)
                {
                    text.DisplayString(canvas, column, row, White, Black, party[index].Identity.Name);
                }
                else
                {
                    DisplayCreatureName(canvas, party[index], column, row, false, state);
                }
                PrintMemberFigures(canvas, party[index], row);
            }
            row++;
        }
        CanvasText.ClearRect(canvas, column, row, 38, row);
        Bounds = new PartyPanelBounds(column, 38, 4, bottom);
    }

    // The armor class and hit points of a line, each shifted so the numbers end in the same columns (charhlp.pas:538-554).
    private void PrintMemberFigures(IndexedCanvas canvas, DeathKnightsCharacter member, int row)
    {
        var stored = 60 - member.Combat.FrontArmorClass;
        var shift = stored switch
        {
            >= 0 and <= 50 => 1,
            >= 51 and <= 60 => 2,
            >= 61 and <= 69 => 1,
            _ => 0,
        };
        PrintArmorClass(canvas, member, shift + 32, row);
        shift = member.HitPoints.Current switch
        {
            <= 9 => 2,
            <= 99 => 1,
            _ => 0,
        };
        PrintHitPoints(canvas, member, shift + 36, row, false, false);
    }

    /// <summary>charhlp.pas:PrintArmorClass (616-625): the armor class, with a minus sign below 0, in light green.</summary>
    public void PrintArmorClass(IndexedCanvas canvas, DeathKnightsCharacter member, int column, int row)
    {
        var armorClass = member.Combat.FrontArmorClass;
        text.DisplayString(canvas, column, row, LightGreen, Black, armorClass < 0 ? $"-{-armorClass}" : armorClass.ToString());
    }

    /// <summary>
    /// charhlp.pas:PrintHitPoints (627-644): yellow when hurt, else light green; light magenta when <paramref name="hotPink"/>; with
    /// <paramref name="showMax"/> the maximum follows after a slash.
    /// </summary>
    public void PrintHitPoints(IndexedCanvas canvas, DeathKnightsCharacter member, int column, int row, bool hotPink, bool showMax)
    {
        var color = member.HitPoints.Current < member.HitPoints.Maximum ? Yellow : LightGreen;
        if (hotPink)
        {
            color = LightMagenta;
        }
        var value = member.HitPoints.Current.ToString();
        text.DisplayString(canvas, column, row, color, Black, value);
        if (showMax)
        {
            text.DisplayString(canvas, column + value.Length, row, LightGreen, Black, $"/{member.HitPoints.Maximum}");
        }
    }

    /// <summary>
    /// charhlp.pas:DisplayCreatureName (1040-1053): light red when not enabled, yellow for an enemy in combat, light magenta when a level
    /// is ready, else light cyan; <paramref name="tail"/> adds 's.
    /// </summary>
    public void DisplayCreatureName(IndexedCanvas canvas, DeathKnightsCharacter member, int column, int row, bool tail, InterfaceState state)
    {
        var color = !member.Enabled ? LightRed
            : member.Combat.Side == 1 && state == InterfaceState.InCombat ? Yellow
            : member.Progression.LevelUpReady != 0 ? LightMagenta
            : LightCyan;
        text.DisplayString(canvas, column, row, color, Black, member.Identity.Name);
        if (tail)
        {
            text.DisplayString(canvas, column + member.Identity.Name.Length, row, color, Black, "'s");
        }
    }

    /// <summary>
    /// charhlp.pas:PrintMiscInfo (1547-1570): the position, the facing, the time and the search or camp note on row 15. Does nothing on the
    /// overland map.
    /// </summary>
    public void PrintMiscInfo(IndexedCanvas canvas, DkkViewScene scene, InterfaceState state, bool traceActive)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(scene);
        if (state == InterfaceState.Overland)
        {
            return;
        }
        var info = scene.AutomapLocked ? "" : $"{scene.X},{scene.Y} ";
        info += DirectionNames[(int)scene.Facing & 7] + " ";
        info += $"{scene.Hour:00}:{scene.MinuteTens * 10 + scene.Minute:00}";
        if (traceActive)
        {
            info += "*";
        }
        if (state == InterfaceState.Camping)
        {
            info += " camping";
        }
        else if (scene.Searching)
        {
            info += " search";
        }
        CanvasText.ClearRect(canvas, 17, 15, 38, 15);
        text.DisplayString(canvas, 17, 15, LightGreen, Black, info);
    }

    /// <summary>charhlp.pas:DisplayNoncombatInterface (1511-1545), IN_VAULT: the bank's name at (1, 15) in light green.</summary>
    public void PrintVaultMessage(IndexedCanvas canvas) => text.DisplayString(canvas, 1, 15, LightGreen, Black, "bank of gargath");

    /// <summary>charhlp.pas:ClearMessageWindow (1031-1037): the message window of the screen.</summary>
    public static void ClearMessageWindow(IndexedCanvas canvas, InterfaceState state)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (state == InterfaceState.InCombat)
        {
            CanvasText.ClearRect(canvas, 23, 10, 38, 21);
        }
        else
        {
            CanvasText.ClearRect(canvas, 1, 18, 38, 22);
        }
    }

    /// <summary>charhlp.pas:PrintBottomLine (1001-1007): a message on the bottom line in light green for the text delay, then cleared.</summary>
    public static void PrintBottomLine(IndexedCanvas canvas, MessagePause pause, string message)
    {
        ArgumentNullException.ThrowIfNull(pause);
        pause.PrintAndPause(canvas, message, LightGreen, Black);
    }
}
