using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Core.Audio;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Exploration;

public sealed class ExplorationEclEventHandler : IEclEventHandler
{
    private readonly TextWindowPager messages =
        new(38, 6);
    /// <summary>The first PICTURE id shown as a big picture (eclvm.pas:EclPicture, line 354).</summary>
    public const byte BigPictureFirstId = 112;

    /// <summary>The overland map's big picture (eclvm.pas:EclPicture, line 357; EclCombat, line 987).</summary>
    public const byte OverlandMapPictureId = 121;

    private readonly Func<byte, GeoMap>? mapLoader;
    private readonly Func<byte, DaxPicture>? pictureLoader;
    private readonly Func<byte, EclScript>? scriptLoader;
    private readonly Func<byte, WallSetDefinition>? wallSetLoader;
    private readonly Dictionary<int, WallSetDefinition?> wallSetChanges = [];
    private readonly bool pauseOnDelay;
    // GDVars.eclGraphics (eclvm.pas:351, cleared at 371, 1585 and 1735): a
    // PICTURE is on screen, so the next map refresh redraws the view.
    private bool eclGraphics;
    private readonly Action<ushort>? soundCommand;

    public ExplorationEclEventHandler(
        Func<byte, GeoMap>? mapLoader = null,
        Func<byte, DaxPicture>? pictureLoader = null,
        Func<byte, EclScript>? scriptLoader = null,
        Func<byte, WallSetDefinition>? wallSetLoader = null,
        bool pauseOnDelay = false,
        Action<ushort>? soundCommand = null)
    {
        this.mapLoader = mapLoader;
        this.pictureLoader = pictureLoader;
        this.scriptLoader = scriptLoader;
        this.wallSetLoader = wallSetLoader;
        this.pauseOnDelay = pauseOnDelay;
        this.soundCommand = soundCommand;
    }

    public IReadOnlyList<string> Messages =>
        string.IsNullOrEmpty(messages.CurrentPage)
            ? []
            : [messages.CurrentPage];

    public string? UnsupportedEvent { get; private set; }

    /// <summary>
    /// True while this run has typed text the player has had no chance to
    /// dismiss.
    /// </summary>
    public bool HasUnreadText { get; private set; }

    // The PRINTCLEAR waiting for a key before it replaces unread text.
    private string? heldPrint;

    public void AcknowledgeText() => HasUnreadText = false;

    /// <summary>
    /// GDVars.bottomClear: false once PRINT, VERTICAL MENU or ENCOUNTER
    /// has written the message window (eclvm.pas, lines 415, 616 and
    /// 1256), until the main menu clears it (explore.pas:MapMainMenu,
    /// lines 464-467). <see cref="Reset"/> leaves it, as the source keeps
    /// it from step to step. Starts false, as the source's zeroed global.
    /// </summary>
    public bool BottomClear { get; set; }

    /// <summary>
    /// True once PRINTCLEAR or VERTICAL MENU has cleared the message window
    /// since <see cref="Reset"/> (eclvm.pas, lines 424 and 630).
    /// </summary>
    public bool WindowCleared { get; private set; }

    public GeoMap? PendingMap { get; private set; }

    public DaxPicture? PendingPicture { get; private set; }

    /// <summary>
    /// The portrait PICTURE asked for, as HEAD and BODY ids, or null
    /// (eclvm.pas:EclPicture, lines 363-364).
    /// </summary>
    public (byte Head, byte Body)? PendingPortrait { get; private set; }

    /// <summary>The PICTURE id that loaded <see cref="PendingPicture"/>.</summary>
    public byte? PendingPictureId { get; private set; }
    public int PendingPictureFrameAdvances { get; private set; }

    public EclScript? PendingScript { get; private set; }

    public IReadOnlyDictionary<int, WallSetDefinition?> WallSetChanges =>
        wallSetChanges;

    /// <summary>
    /// The GDVars.wallSlots entries (by slot) this run changed: the block
    /// and first slot that a load of a save repeats, or -1 for none
    /// (view3d.pas:LoadWallSet, lines 532-533 and 545-546).
    /// </summary>
    public IReadOnlyDictionary<int, (short Id, short Slot)> WallSlotRecords =>
        wallSlotRecords;

    private readonly Dictionary<int, (short Id, short Slot)> wallSlotRecords = [];

    public bool ClearPicture { get; private set; }

    /// <summary>
    /// The last frame layout this run drew, or null when it drew none:
    /// true for the view frame of CLEAR BOX (eclvm.pas:EclClearBox,
    /// lines 1617-1630), false for the row divider of a big picture or the
    /// overland map redraw (portrait.pas:DisplayBigPic, lines 255-261).
    /// </summary>
    public bool? PendingViewFrame { get; private set; }

    /// <summary>
    /// eclvm.pas:EclLoadFiles (lines 499-545) has run: true for the map
    /// ($21, which sets mapLoaded), false for the wall sets ($37,
    /// piecesLoaded). Both set filesLoaded. The session runs lines 536-544
    /// from it, at the point in the script where the source does.
    /// </summary>
    public Action<bool>? FilesLoaded { get; set; }

    /// <summary>
    /// border.pas:DrawViewFrame from outside a CLEAR BOX
    /// (eclvm.pas:EclLoadFiles, line 539): the view frame is the last
    /// frame layout drawn.
    /// </summary>
    public void DrawViewFrame() => PendingViewFrame = true;

    /// <summary>The state of the last CLEAR BOX this run, if any.</summary>
    public EclClearBoxState? PendingClearBox { get; private set; }
    public bool CampProgramRequested { get; private set; }
    public bool MainMenuProgramRequested { get; private set; }

    /// <summary>
    /// Whether the monster display (a close-up or a sprite) has something
    /// the next map redraw covers: eclGraphics or spriteShown.
    /// </summary>
    public Func<bool>? MonsterViewDirty { get; set; }

    /// <summary>
    /// Called when RefreshMap redraws the view (eclvm.pas:1728 clears the
    /// monster flags).
    /// </summary>
    public Action? MapRedrawn { get; set; }

    /// <summary>GDVars.curEclId: the running area script.</summary>
    public byte CurrentEclId { get; set; }

    public void Reset()
    {
        messages.Clear();
        WindowCleared = false;
        UnsupportedEvent = null;
        PendingMap = null;
        PendingPicture = null;
        PendingPictureId = null;
        PendingPortrait = null;
        HasUnreadText = false;
        PendingPictureFrameAdvances = 0;
        PendingScript = null;
        wallSetChanges.Clear();
        wallSlotRecords.Clear();
        ClearPicture = false;
        PendingViewFrame = null;
        PendingClearBox = null;
        CampProgramRequested = false;
        MainMenuProgramRequested = false;
        if (heldPrint is { } held)
        {
            heldPrint = null;
            messages.Write(held, clearFirst: true);
            WindowCleared = true;
            HasUnreadText = true;
        }
    }

    public EclEventResponse? Handle(
        EclEvent eclEvent,
        EclSession session)
    {
        ArgumentNullException.ThrowIfNull(eclEvent);
        switch (eclEvent.Kind)
        {
            case EclEventKind.Print:
                // eclvm.pas:EclPrint, line 415.
                BottomClear = false;
                // DECIDED: user override. eclvm.pas:EclPrint, lines
                // 417-426, clears the window for PRINTCLEAR at once; the
                // port first waits for a key when this run's text has not
                // been dismissed. The next run types the held message.
                if (eclEvent.Clear && HasUnreadText)
                {
                    heldPrint = eclEvent.Text ?? string.Empty;
                    throw new EclInteractionRequiredException(
                        eclEvent,
                        session);
                }
                HasUnreadText |=
                    !string.IsNullOrWhiteSpace(eclEvent.Text);
                WindowCleared |= eclEvent.Clear;
                if (messages.Write(
                        eclEvent.Text ?? string.Empty,
                        eclEvent.Clear))
                {
                    throw new EclInteractionRequiredException(
                        eclEvent,
                        session);
                }
                return null;
            case EclEventKind.PrintReturn:
                messages.NewLine();
                return null;
            case EclEventKind.Delay:
                if (pauseOnDelay)
                {
                    throw new EclInteractionRequiredException(
                        eclEvent,
                        session);
                }
                return null;
            case EclEventKind.SoundEffect:
                soundCommand?.Invoke(
                    eclEvent.Value == 10
                        ? KrynnSoundCommands.AlternateStep
                        : KrynnSoundCommands.Step);
                return null;
            case EclEventKind.AdvancePictureFrame:
                PendingPictureFrameAdvances++;
                if (pauseOnDelay)
                {
                    throw new EclInteractionRequiredException(
                        eclEvent,
                        session);
                }
                return null;
            case EclEventKind.ClearBox:
                eclGraphics = false;
                ClearPicture = true;
                PendingViewFrame = true;
                PendingClearBox = new(
                    session.Memory.ReadWord(KrynnZone0Registers.View3D) != 0,
                    unchecked((byte)session.Memory.ReadWord(
                        KrynnZone0Registers.FacingOffset)),
                    session.Memory.ReadWord(KrynnZone0Registers.AreaLock) != 0,
                    (session.Memory.ReadWord(
                        KrynnZone1Registers.SearchFlags) & 1) != 0);
                return null;
            case EclEventKind.RefreshMap:
                // eclvm.pas:EclCall $AE11, lines 1726-1738: when a picture
                // was shown (eclGraphics) or the party moved, the map view
                // is drawn again, over the picture. Sky, view-colour and
                // sprite redraw requests are not tracked.
                if (eclGraphics ||
                    session.Memory.PartyMoved ||
                    (MonsterViewDirty?.Invoke() ?? false))
                {
                    MapRedrawn?.Invoke();
                    eclGraphics = false;
                    session.Memory.PartyMoved = false;
                    ClearPicture = true;
                    PendingPicture = null;
                    PendingPictureId = null;
                    PendingPortrait = null;
                }
                return null;
            case EclEventKind.MoveForward:
                // eclmenu.pas:EclMoveForward, line 1031: a following CALL $AE11 redraws the view over a picture.
                session.Memory.PartyMoved = true;
                return null;
            case EclEventKind.RefreshWall:
                return null;
            case EclEventKind.Picture:
                if (eclEvent.Value is not { } pictureId ||
                    pictureId > byte.MaxValue)
                {
                    break;
                }
                // eclvm.pas:EclPicture: 255 redraws the area and clears
                // the ECL picture/monster graphics; it is not a DAX ID.
                // EclEncounterEventHandler withholds it when line 367's
                // interface condition fails.
                // PORT DEFECT: eclvm.pas:367-368 redraws only when
                // eclGraphics or spriteShown is set; the port clears the
                // picture here whenever the event arrives.
                if (pictureId == 255)
                {
                    eclGraphics = false;
                    // eclvm.pas:EclPicture, lines 366-374, and
                    // mapview.pas:DisplayMapView, lines 93-95: on the
                    // overland the redraw is the big picture, which
                    // replaces the view frame with the row divider. In the
                    // 3D view only the inset is drawn again (lines 75-92),
                    // so the frame and position line stay.
                    PendingPicture = null;
                    PendingPictureId = null;
                    PendingPortrait = null;
                    ClearPicture = true;
                    if (session.Memory.ReadWord(
                            KrynnZone0Registers.View3D) == 0 &&
                        session.Memory.ReadWord(
                            KrynnZone0Registers.AreaView) == 0)
                    {
                        PendingViewFrame = false;
                    }
                    return null;
                }
                // eclvm.pas:EclPicture, lines 350-351 and 363-364: with a
                // head staged in the picture-loading word, the picture is
                // the body of a portrait (eclmenu.pas:DisplayPortrait),
                // not a PIC or BIGPIC.
                var loading = session.Memory.ReadWord(
                    KrynnZone1Registers.PictureLoading);
                if (loading != 255)
                {
                    eclGraphics = true;
                    PendingPortrait = (
                        unchecked((byte)loading),
                        (byte)pictureId);
                    PendingPicture = null;
                    PendingPictureId = null;
                    ClearPicture = false;
                    return null;
                }
                PendingPortrait = null;
                // eclvm.pas:EclPicture, lines 354-356: a big picture
                // draws the row divider (portrait.pas:DisplayBigPic).
                if (pictureId >= BigPictureFirstId)
                {
                    PendingViewFrame = false;
                }
                if (pictureLoader is null)
                {
                    break;
                }
                try
                {
                    PendingPicture = pictureLoader((byte)pictureId);
                    PendingPictureId = (byte)pictureId;
                    ClearPicture = false;
                    eclGraphics = true;
                }
                catch (KeyNotFoundException)
                {
                    PendingPicture = null;
                    PendingPictureId = null;
                    ClearPicture = true;
                }
                return null;
            case EclEventKind.LoadFiles:
                if (eclEvent.Values is not { Count: >= 1 } values ||
                    values[0] > byte.MaxValue)
                {
                    break;
                }
                if (values[0] is 127 or 255)
                {
                    FilesLoaded?.Invoke(true);
                    return null;
                }
                if (mapLoader is null)
                {
                    break;
                }
                PendingMap = mapLoader((byte)values[0]);
                // eclvm.pas:EclLoadFiles, line 507: a save reloads this map.
                session.Memory.WriteWord(
                    KrynnZone0Registers.MapId,
                    values[0]);
                FilesLoaded?.Invoke(true);
                return null;
            case EclEventKind.LoadPieces:
                var piecesResponse = LoadPieces(eclEvent, session);
                FilesLoaded?.Invoke(false);
                return piecesResponse;
            case EclEventKind.NewScript:
                if (eclEvent.Value is not { } scriptId ||
                    scriptId > byte.MaxValue ||
                    scriptLoader is null)
                {
                    break;
                }
                // Unimplemented: eclmenu.pas:LoadEclScript, lines 320-321
                // and 327: ClearBottomLine and 'Loading...Please Wait' on
                // row 24 while the ECL entry is read, and ClearBottomLine
                // once it is. The port reads it within one frame, so no
                // frame shows the message.
                PendingScript = scriptLoader((byte)scriptId);
                // eclvm.pas:EclNewEcl, lines 480-482.
                session.Memory.WriteWord(
                    KrynnZone0Registers.PreviousEcl,
                    CurrentEclId);
                CurrentEclId = (byte)scriptId;
                return null;
            case EclEventKind.ProgramMenu:
                var program =
                    eclEvent.Values is { Count: > 0 }
                        ? eclEvent.Values[0]
                        : eclEvent.Value;
                if (program == 0)
                {
                    MainMenuProgramRequested = true;
                    return null;
                }
                if (program == 9)
                {
                    CampProgramRequested = true;
                    // eclvm.pas:1817-1821: after camp the script ends, unless the area map is up.
                    if (session.Memory.ReadWord(KrynnZone0Registers.AreaView) == 0)
                    {
                        session.State.Stop();
                    }
                    return null;
                }
                return null;
            case EclEventKind.VerticalMenu:
            case EclEventKind.EncounterMenu:
                // eclvm.pas:EclVMenu, line 616; EclEncounter, line 1256.
                BottomClear = false;
                WindowCleared |= eclEvent.Kind == EclEventKind.VerticalMenu;
                throw new EclInteractionRequiredException(
                    eclEvent,
                    session);
            case EclEventKind.InputNumber:
            case EclEventKind.InputString:
            case EclEventKind.HorizontalMenu:
            case EclEventKind.Parlay:
            case EclEventKind.SelectCharacter:
            case EclEventKind.Combat:
                throw new EclInteractionRequiredException(
                    eclEvent,
                    session);
            default:
                break;
        }

        UnsupportedEvent = eclEvent.Kind.ToString();
        throw new NotSupportedException(
            $"ECL event {eclEvent.Kind} is not yet supported by MonoGame exploration.");
    }

    /// <summary>Text the engine itself writes into the script's text window, cleared first.</summary>
    public void ShowText(string text)
    {
        BottomClear = false;
        messages.Write(text, clearFirst: true);
        WindowCleared = true;
        HasUnreadText = true;
    }

    public bool AdvanceMessagePage() =>
        messages.Advance();

    private EclEventResponse? LoadPieces(
        EclEvent eclEvent,
        EclSession session)
    {
        if (eclEvent.Values is not { Count: 3 } values ||
            wallSetLoader is null ||
            values.Any(value => value > byte.MaxValue))
        {
            return Unsupported(eclEvent);
        }

        if (values[0] == 127)
        {
            LoadWallSet(0, 1);
            return null;
        }

        // eclvm.pas:EclLoadFiles: when both area-graphics words are set,
        // arguments 1 and 3 alone load slots 1 and 3.
        if (session.Memory.ReadWord(KrynnZone0Registers.Gfx1) != 0 &&
            session.Memory.ReadWord(KrynnZone0Registers.Gfx2) != 0)
        {
            LoadWallSlot((byte)values[0], 1);
            if (values[2] is not 127)
            {
                LoadWallSlot((byte)values[2], 3);
            }
            else
            {
                ClearWallSlot(3);
            }
            return null;
        }

        LoadWallSlot((byte)values[0], 1);
        LoadWallSlot((byte)values[1], 2);
        LoadWallSlot((byte)values[2], 3);
        return null;
    }

    private void LoadWallSlot(byte id, int slot)
    {
        if (id == 255)
        {
            ClearWallSlot(slot);
            return;
        }
        LoadWallSet(id, slot);
    }

    private void ClearWallSlot(int slot)
    {
        wallSetChanges[slot] = null;
        wallSlotRecords[slot] = (-1, -1);
    }

    private void LoadWallSet(byte id, int startSlot)
    {
        var sets = 0;
        foreach (var (slot, definition) in ExpandWallSet(
                     wallSetLoader!(id),
                     startSlot))
        {
            wallSetChanges[slot] = definition;
            sets++;
        }
        foreach (var (slot, block, first) in WallSetRules.SlotRecords(startSlot, sets, id))
        {
            wallSlotRecords[slot] = (block, first);
        }
    }

    /// <summary>
    /// view3d.pas:LoadWallSet: a block's entries fill consecutive slots
    /// from <paramref name="startSlot"/>.
    /// </summary>
    internal static IEnumerable<(int Slot, WallSetDefinition Definition)>
        ExpandWallSet(WallSetDefinition definition, int startSlot)
    {
        var symbolShift = WallSetRules.SymbolShift(startSlot);
        for (var index = 0;
             index < definition.Blocks.Count &&
             startSlot + index <= 3;
             index++)
        {
            yield return (startSlot + index, new(
                definition.SourceId,
                checked((ushort)WallSetRules.SymbolBlock(
                    definition.SourceId, index, definition.Blocks.Count)),
                [definition.Blocks[index]],
                symbolShift));
        }
    }

    private EclEventResponse? Unsupported(EclEvent eclEvent)
    {
        UnsupportedEvent = eclEvent.Kind.ToString();
        throw new NotSupportedException(
            $"ECL event {eclEvent.Kind} is not yet supported by MonoGame exploration.");
    }
}
