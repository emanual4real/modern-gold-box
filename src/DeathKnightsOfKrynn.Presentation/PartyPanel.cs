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
        LocationLine.Draw(canvas, text, LocationLine.Format(
            scene.X, scene.Y, (int)scene.Facing & 7, scene.Hour, scene.MinuteTens * 10 + scene.Minute, scene.AutomapLocked,
            traceActive ? "*" : "", state == InterfaceState.Camping, scene.Searching));
    }

    /// <summary>charhlp.pas:DisplayNoncombatInterface (1511-1545), IN_VAULT: the bank's name at (1, 15) in light green.</summary>
    public void PrintVaultMessage(IndexedCanvas canvas) => text.DisplayString(canvas, 1, 15, LightGreen, Black, "bank of gargath");

}
