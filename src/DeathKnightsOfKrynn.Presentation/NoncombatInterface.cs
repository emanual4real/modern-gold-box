using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// charhlp.pas:DisplayNoncombatInterface (1511-1545, DKK), VIEW_3D branch: the view frame, the 3D view, the party panel and the position
/// line, drawn in that order.
/// </summary>
// Unimplemented: the other interface states of DisplayNoncombatInterface (main menu, overland) and the overland map view.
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

    /// <summary>
    /// charhlp.pas:DisplayNoncombatInterface (1511-1545), IN_VAULT, SHOP_TEMPLE, CAMPING and LOOT: the view frame, the picture (the one the script's
    /// PICTURE command last loaded; PIC 59 for the camp, PIC 60 for the loot), the party and, for a shop, temple or vault, the position line.
    /// </summary>
    // PORT DEFECT: the source draws the frame only when noncombatPrepared is set (charhlp.pas:1511-1545); the port always draws it, because
    // it redraws the whole screen.
    // The picture is drawn at its first frame, as the source draws it here; the menus that animate it are the host's (PictureAnimation).
    public void DrawTown(
        IndexedCanvas canvas,
        DkkGraphics graphics,
        DkkViewScene scene,
        IReadOnlyList<DeathKnightsCharacter> party,
        int currentCharacter,
        InterfaceState state,
        DaxPicture? picture,
        bool traceActive)
    {
        new DkkFrames(graphics).DrawViewFrame(canvas, scene.MoonPhases);
        if (picture is not null)
        {
            // Portrait.DisplayImageBuf(3, 3, True, ...): cell (3, 3) is pixel (24, 24), inside the frame.
            canvas.Draw(picture.Frames[0], picture.PixelWidth, picture.Height, 24, 24);
        }
        if (state == InterfaceState.InVault)
        {
            panel.PrintVaultMessage(canvas);
        }
        panel.DisplayParty(canvas, party, currentCharacter, state, false);
        if (state != InterfaceState.Loot)
        {
            panel.PrintMiscInfo(canvas, scene, state, traceActive);
        }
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
