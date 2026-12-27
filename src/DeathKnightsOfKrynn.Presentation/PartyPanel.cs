using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The party list and the status line of the exploration screens (charhlp.pas, DKK): DisplayParty, DisplayRoster, PrintHitPoints,
/// PrintArmorClass, DisplayCreatureName, PrintMiscInfo, PrintBottomLine and ClearMessageWindow.
/// </summary>
// Unimplemented: PrintCreatureMessage and CombatPrintCreatureInfo, which belong to the message and combat screens.
public sealed class PartyPanel(CanvasText text) : PartyRosterPanel(text)
{
    private readonly CanvasText text = text;

    /// <summary>gdconsts.pas:directionNames (1370), by facing 0..7.</summary>
    private static readonly string[] DirectionNames = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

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

}
