using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// charhlp.pas:DisplayNoncombatInterface (1511-1545, DKK), VIEW_3D branch: the view frame, the 3D view, the party panel and the position
/// line, drawn in that order.
/// </summary>
// Unimplemented: the other interface states of DisplayNoncombatInterface (main menu, vault, shop and temple, camping, overland, loot),
// which need the portrait pictures (Portrait.DisplayImageBuf, LoadAnimation) and the overland map view.
public sealed class NoncombatInterface(DkkViewRenderer renderer, PartyPanel panel)
{
    public void DrawView3D(
        IndexedCanvas canvas,
        DkkGraphics graphics,
        DkkViewScene scene,
        IReadOnlyList<DeathKnightsCharacter> party,
        int currentCharacter,
        bool traceActive)
    {
        renderer.Draw(canvas, graphics, scene);
        panel.DisplayParty(canvas, party, currentCharacter, InterfaceState.View3D, false);
        panel.PrintMiscInfo(canvas, scene, InterfaceState.View3D, traceActive);
    }

    /// <summary>MapView.DisplayMapView, then the party list and the position line: what the source draws after a step or a picture.</summary>
    public void RedrawView(
        IndexedCanvas canvas,
        DkkGraphics graphics,
        DkkViewScene scene,
        IReadOnlyList<DeathKnightsCharacter> party,
        int currentCharacter,
        bool traceActive)
    {
        renderer.DrawMapView(canvas, graphics, scene);
        panel.DisplayParty(canvas, party, currentCharacter, InterfaceState.View3D, false);
        panel.PrintMiscInfo(canvas, scene, InterfaceState.View3D, traceActive);
    }
}
