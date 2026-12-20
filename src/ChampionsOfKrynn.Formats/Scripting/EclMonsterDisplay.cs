namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// eclmenu.pas:DisplayMonster (lines 379-424) and the flags it shares with
/// PICTURE, SPRITE OFF, EXIT, NEW ECL and COMBAT: GDVars.monFlags,
/// spriteShown, eclGraphics and pictureIdShown. It decides what is drawn;
/// the presentation loads and draws it.
/// </summary>
public sealed class EclMonsterDisplay
{
    /// <summary>monFlags[0]: the sprite animation is loaded.</summary>
    public bool SpriteLoaded { get; private set; }

    /// <summary>monFlags[1]: the close-up (or an ECL picture) is shown.</summary>
    public bool CloseUpShown { get; private set; }

    /// <summary>GDVars.spriteShown.</summary>
    public bool SpriteShown { get; private set; }

    /// <summary>GDVars.eclGraphics, as DisplayMonster and PICTURE set it.</summary>
    public bool EclGraphics { get; private set; }

    /// <summary>
    /// GDVars.pictureIdShown: the picture-loading word of the last
    /// close-up, a Byte that starts at zero.
    /// </summary>
    public byte PictureIdShown { get; private set; }

    /// <summary>The SPRIT animation loaded (bigAnim), or null.</summary>
    public byte? SpriteId { get; private set; }

    /// <summary>
    /// The sprite frame drawn in the view (1-3, the distance plus one), or
    /// null when none is drawn or the view was redrawn over it.
    /// </summary>
    public int? SpriteFrame { get; private set; }

    /// <summary>
    /// A view redraw since the last <see cref="ConsumeRequests"/>
    /// (pictureRedrawRequested and MapView.DisplayMapView), which also
    /// covers a picture in the view.
    /// </summary>
    public bool ViewRedrawPending { get; private set; }

    /// <summary>The automap was turned off (lines 390-394).</summary>
    public bool AutomapOffPending { get; private set; }

    /// <summary>A PIC close-up to show at 3,3, or null (lines 415-418).</summary>
    public byte? CloseUpPicturePending { get; private set; }

    /// <summary>
    /// A portrait to show at 3,3 instead (lines 419-423): the HEAD id is
    /// the picture-loading word's byte and the BODY id the picture's;
    /// null when none is waiting.
    /// </summary>
    public (byte Head, byte Body)? PortraitPending { get; private set; }

    /// <summary>
    /// eclmenu.pas:DisplayMonster.
    /// </summary>
    /// <param name="spriteId">approachA, the SPRIT animation.</param>
    /// <param name="pictureId">approachB, the close-up picture or body.</param>
    /// <param name="distance">The monster distance.</param>
    /// <param name="view3d">
    /// Both the zone-0 VIEW_3D word (line 395) and the 3D interface state
    /// (lines 404 and 411).
    /// </param>
    /// <param name="inEncounterMenu">GDVars.inEncounterMenu (line 412).</param>
    /// <param name="pictureLoading">
    /// The zone-1 picture-loading word ($7EE1): 255 for a picture, else the
    /// portrait head.
    /// </param>
    // PORT DEFECT: the source tests the zone-0 VIEW_3D word and the
    // interface state separately (eclmenu.pas, lines 395, 404 and 411);
    // the port has one 3D flag for the exploration session.
    public void Display(
        byte spriteId,
        byte pictureId,
        byte distance,
        bool view3d,
        bool inEncounterMenu,
        ushort pictureLoading)
    {
        // Line 387: a Byte sum.
        var distancePlusOne = unchecked((byte)(distance + 1));
        if (!CloseUpShown)
        {
            if (!SpriteLoaded)
            {
                // Lines 390-394: the automap gives way to the view.
                AutomapOffPending = true;
                if (view3d)
                {
                    // Line 396: portrait.pas:LoadAnimation('SPRIT', ...).
                    // PORT DEFECT: LoadAnimation skips a reload of the
                    // same archive and id (portrait.pas, line 120); the
                    // port's presentation caches by id instead.
                    SpriteId = spriteId;
                    SpriteLoaded = true;
                    SpriteShown = true;
                }
            }
            else
            {
                // Lines 401-402.
                RedrawView();
            }

            if (view3d)
            {
                // portrait.pas:Show3DSprite, lines 231-235: a distance
                // outside 1-3 exits to DOS. The distance is at most 2
                // (eclmenu.pas:MaxMonsterDist), so it cannot happen; the
                // port refuses it rather than exit.
                if (distancePlusOne is < 1 or > 3)
                {
                    throw new InvalidOperationException(
                        "Illegal range in Show3DSprite.");
                }
                SpriteFrame = distancePlusOne;
            }
        }

        // Lines 407-409: a Byte against the zone word.
        if (CloseUpShown && PictureIdShown == pictureLoading)
        {
            return;
        }
        if (distance != 0 || !view3d)
        {
            return;
        }
        // SOURCE DEFECT: line 412 tests GDVars.monsterPictureCount, which
        // nothing in the source assigns (gdvars.pas, line 218), so Turbo
        // Pascal's zero fill makes the encounter menu never show the
        // close-up; it comes only from SETUP MONSTER and APPROACH. Fixed
        // on the user's instruction: pictures always display, so the
        // encounter menu always shows the close-up. The Pool of Radiance
        // routine this one follows tests its pictures option here
        // (poolrad-decomp, ovl07.c, lines 306-308: SkipCloseUpIfNoPics and
        // ShowMonsterPics), but the port does not implement the DOS-era
        // Pics option (camp.pas, lines 941-957), so the test always passes
        // and inEncounterMenu no longer changes the result.

        PictureIdShown = unchecked((byte)pictureLoading);
        EclGraphics = true;
        CloseUpShown = true;
        if (pictureLoading == 255)
        {
            // Lines 416-418: the first frame of PIC pictureId in the view.
            CloseUpPicturePending = pictureId;
            PortraitPending = null;
        }
        else
        {
            // Lines 419-423: eclmenu.pas:DisplayPortrait with the staged
            // head and this picture as the body.
            PortraitPending = (unchecked((byte)pictureLoading), pictureId);
            CloseUpPicturePending = null;
        }
    }

    /// <summary>
    /// PICTURE (eclvm.pas:EclPicture, lines 347-377). Any picture other
    /// than 255 marks the close-up shown and replaces a close-up still
    /// waiting to be drawn; 255 redraws the view when ECL graphics or a
    /// sprite are up, then clears the monster flags.
    /// </summary>
    /// <param name="pictureId">The picture; 255 for none.</param>
    /// <param name="viewRedrawAllowed">
    /// Line 367: previousLocationType is not VIEW_3D or interfaceState is
    /// VIEW_3D. Otherwise picture 255 leaves the view, eclGraphics and the
    /// sprite as they are and only clears the monster flags.
    /// </param>
    public void Picture(byte pictureId, bool viewRedrawAllowed = true)
    {
        CloseUpPicturePending = null;
        PortraitPending = null;
        if (pictureId != 255)
        {
            CloseUpShown = true;
            EclGraphics = true;
            return;
        }
        if (viewRedrawAllowed && (EclGraphics || SpriteShown))
        {
            RedrawView();
            EclGraphics = false;
            SpriteShown = false;
        }
        ClearFlags();
    }

    /// <summary>
    /// SPRITE OFF (eclvm.pas:EclSpriteOff, lines 1578-1587): with a sprite
    /// shown, the view is redrawn over it.
    /// </summary>
    public void SpriteOff()
    {
        if (!SpriteShown)
        {
            return;
        }
        RedrawView();
        SpriteShown = false;
        EclGraphics = false;
    }

    /// <summary>
    /// The end of a script (EXIT, eclvm.pas, lines 63-64; NEW ECL,
    /// line 487): the monster flags and eclGraphics are cleared. The
    /// sprite stays drawn until the view is redrawn.
    /// </summary>
    public void ScriptStopped()
    {
        ClearFlags();
        EclGraphics = false;
    }

    /// <summary>
    /// The end of COMBAT (eclvm.pas:EclCombat, line 999), after which the
    /// view is drawn again (lines 1000-1005).
    /// </summary>
    public void CombatCompleted()
    {
        ClearFlags();
        EclGraphics = false;
        RedrawView();
    }

    /// <summary>
    /// CALL $AE11 redrew the map view because a picture or sprite was up or
    /// the party moved (eclvm.pas:1726-1738): the monster flags are
    /// cleared with eclGraphics and spriteShown, so the next DisplayMonster
    /// draws the sprite again instead of treating a close-up as shown.
    /// </summary>
    public void MapRedrawn()
    {
        ClearFlags();
        SpriteShown = false;
        EclGraphics = false;
        RedrawView();
    }

    /// <summary>
    /// The party moved or turned, so the view was drawn again over the
    /// sprite; the flags stay.
    /// </summary>
    public void ViewRedrawn() => SpriteFrame = null;

    /// <summary>Takes the redraw, automap, close-up and portrait requests.</summary>
    public (
        bool ViewRedraw,
        bool AutomapOff,
        byte? CloseUpPicture,
        (byte Head, byte Body)? Portrait) ConsumeRequests()
    {
        var requests = (
            ViewRedrawPending,
            AutomapOffPending,
            CloseUpPicturePending,
            PortraitPending);
        ViewRedrawPending = false;
        AutomapOffPending = false;
        CloseUpPicturePending = null;
        PortraitPending = null;
        return requests;
    }

    private void RedrawView()
    {
        SpriteFrame = null;
        ViewRedrawPending = true;
        CloseUpPicturePending = null;
        PortraitPending = null;
    }

    private void ClearFlags()
    {
        SpriteLoaded = false;
        CloseUpShown = false;
    }
}
