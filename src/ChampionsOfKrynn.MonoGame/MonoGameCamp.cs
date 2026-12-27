using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Graphics;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameCamp
{
    private readonly MonoGameFrameRenderer frameRenderer;
    private readonly Func<byte, DaxPicture>? pictureLoader;
    private readonly BaseItemCatalog? baseItems;
    private readonly MonoGameCombatSpriteResources? spriteResources;
    private readonly TextRevealState characterViewConfirmation =
        new(60);
    private Action<ushort>? soundCommand;
    private bool earlierPictureWasPic;
    private readonly PresentationPause castMessagePause = new();
    private DaxPicture? pictureSource;
    private Texture2D? pictureTexture;
    private CampScreenSession? session;
    private readonly bool skipSaveRuleBookCheck;
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly MonoGameStatusToast viewToast = new();
    private CampScreenMode? lastUpdateMode;
    private bool textInputChangedMode;
    private readonly MonoGameCampMenus alter;
    private readonly CharacterViewCanvas viewCanvas;
    private MouseState mouseState;
    // The left button went down this frame.
    private bool clicked;
    private (int Column, int Row)? clickedCell;
    private readonly IconEditorScreen? iconEditor;
    private (int X, int Y, int Width, int Height) viewport;

    public bool Started => session is not null;

    public void SetSoundCommand(Action<ushort>? command) =>
        soundCommand = command;

    /// <summary>
    /// Sends the sound commands of the picture load on leaving camp
    /// (camp.pas:1191-1192). Call once, before <see cref="Reset"/>.
    /// </summary>
    public void Leave() =>
        SendSoundCommands(
            CampPictureLoadSounds.Exit(earlierPictureWasPic));

    private void SendSoundCommands(IReadOnlyList<ushort> commands)
    {
        foreach (var command in commands)
        {
            soundCommand?.Invoke(command);
        }
    }

    public bool ExitRequested =>
        session?.ExitRequested == true;

    public bool RestInterrupted =>
        session?.RestInterrupted == true;

    public bool QuitRequested =>
        session?.QuitRequested == true;

    /// <summary>
    /// The camp menu's highlight (camp.pas:CampMainMenu's MenuHorizontal),
    /// or null when the camp did not end on that menu.
    /// </summary>
    public int? CommandHighlight =>
        session is { Mode: CampScreenMode.Commands, MapCommand: null }
            ? session.Selection
            : null;

    /// <summary>
    /// Running a map menu command over the map
    /// (<see cref="StartMapCommand"/>), not the camp.
    /// </summary>
    public bool MapCommandActive => session?.MapCommand is not null;

    /// <summary>
    /// The map's command has returned and its last messages have shown.
    /// </summary>
    public bool MapCommandFinished =>
        session is { MapCommand: not null, MapCommandEnded: true } &&
        session.CastMessages.Count == 0;

    public bool MapCommandRedraw =>
        session?.MapCommandRedraw == true;

    // The map under the map's command, and its position line.
    private Action<SpriteBatch, MonoGameTextScreen>? mapBackdrop;
    private Func<string?>? mapPositionAndTime;

    /// <summary>
    /// explore.pas:MapMainMenu 'C' and 'V' (lines 346-353): the noncombat
    /// cast flow or the character view over the map, without entering
    /// camp. The spell list, target picker, character sheet and spell
    /// messages are camp's; the backdrop and position line are the map's
    /// (charhlp.pas:DisplayNoncombatInterface, VIEW_3D, 1529-1536).
    /// </summary>
    public void StartMapCommand(
        CampMapCommand command,
        CampSession camp,
        Action<SpriteBatch, MonoGameTextScreen> backdrop,
        Func<string?> positionAndTime)
    {
        ArgumentNullException.ThrowIfNull(backdrop);
        ArgumentNullException.ThrowIfNull(positionAndTime);
        session = new(
            camp,
            new SystemRandom(),
            baseItems: baseItems,
            mapCommand: command);
        session.RestSound = sound => soundCommand?.Invoke(sound);
        mapBackdrop = backdrop;
        mapPositionAndTime = positionAndTime;
        pictureSource = null;
        pictureTexture?.Dispose();
        pictureTexture = null;
        input.Reset([]);
        lastUpdateMode = null;
        textInputChangedMode = false;
        viewToast.Reset();
        castMessagePause.Cancel();
        alter.Reset();
    }

    private readonly IndexedCanvas canvas;
    private readonly PartyRosterPanel? rosterPanel;
    private readonly CanvasPointer pointer = new();
    // True when the last frame drew the roster on the canvas.
    private bool rosterOnCanvas;

    public MonoGameCamp(
        DaxPicture? borderSymbols = null,
        Func<byte, DaxPicture>? pictureLoader = null,
        BaseItemCatalog? baseItems = null,
        MonoGameCombatSpriteResources? spriteResources = null,
        bool skipSaveRuleBookCheck = false,
        IndexedCanvas? menuCanvas = null,
        CanvasText? menuText = null)
    {
        canvas = menuCanvas ?? new IndexedCanvas(MonoGameTextScreen.Width, MonoGameTextScreen.Height);
        rosterPanel = menuText is null ? null : new PartyRosterPanel(menuText);
        iconEditor = menuText is null
            ? null
            : new IconEditorScreen(menuText, new ChampionsIconArt(spriteResources?.HeadLoader, spriteResources?.BodyLoader, spriteResources?.GenericLoader));
        alter = new(canvas, menuText);
        viewCanvas = new CharacterViewCanvas(
            canvas,
            menuText,
            ModernGoldBox.Presentation.Menus.InterfaceState.Camping,
            () => session?.CharacterView,
            () => session is { Mode: CampScreenMode.View },
            () => characterViewConfirmation.Complete,
            () => session!.Activate(),
            () => session!.Cancel());
        this.skipSaveRuleBookCheck = skipSaveRuleBookCheck;
        frameRenderer = new(borderSymbols);
        this.pictureLoader = pictureLoader;
        this.baseItems = baseItems;
        this.spriteResources = spriteResources;
    }

    public void Start(
        CampSession camp,
        string? saveDirectory = null,
        bool earlierPictureWasPic = false)
    {
        this.earlierPictureWasPic = earlierPictureWasPic;
        var directory =
            MonoGamePresentationHelpers.ResolveSaveDirectory(
                saveDirectory);
        var saves = new PartySaveService(directory);
        session = new(
            camp,
            new SystemRandom(),
            services: new(saves.Save),
            baseItems: baseItems,
            skipSaveRuleBookCheck: skipSaveRuleBookCheck);
        session.RestSound = command => soundCommand?.Invoke(command);
        try
        {
            pictureSource = pictureLoader?.Invoke(59);
        }
        catch (Exception exception) when (
            exception is IOException or InvalidDataException or
                FormatException or KeyNotFoundException or
                OverflowException or ArgumentException)
        {
            pictureSource = null;
            Console.Error.WriteLine(
                $"Could not load Camp picture 59: " +
                $"{exception.Message}");
        }
        pictureTexture?.Dispose();
        pictureTexture = null;
        if (pictureSource is not null)
        {
            session.SetPicture(
                pictureSource.FrameDurations ??
                    Enumerable.Repeat(0L, pictureSource.Frames.Count)
                        .ToArray());
        }
        SendSoundCommands(CampPictureLoadSounds.Entry);
        mapBackdrop = null;
        mapPositionAndTime = null;
        input.Reset([]);
        lastUpdateMode = null;
        textInputChangedMode = false;
        viewToast.Reset();
        castMessagePause.Cancel();
        alter.Reset();
    }

    public void Reset()
    {
        session = null;
        rosterOnCanvas = false;
        alter.Reset();
        mapBackdrop = null;
        mapPositionAndTime = null;
        pictureSource = null;
        pictureTexture?.Dispose();
        pictureTexture = null;
        iconEditor?.Sync(canvas, null);
        input.Reset([]);
    }

    public void SuppressHeldInput(KeyboardState keyboard)
    {
        input.Reset(keyboard.GetPressedKeys());
    }

    /// <summary>The parts of the frame (pixels) that shared menus draw in the canvas, over the text grid.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> SharedMenuRegions =>
        [
            .. rosterOnCanvas
                ? new[]
                {
                    (17 * CanvasText.CellSize, 2 * CanvasText.CellSize, 22 * CanvasText.CellSize,
                        (session!.Session.Party.Members.Count + 3) * CanvasText.CellSize, false),
                }
                : [],
            .. alter.Regions,
            .. alter.RuleBookRegions,
            .. IconEditorTarget is not null
                ? new[]
                {
                    (CanvasText.CellSize, CanvasText.CellSize, 38 * CanvasText.CellSize, 22 * CanvasText.CellSize, false),
                    (0, 24 * CanvasText.CellSize, canvas.Width, CanvasText.CellSize, false),
                }
                : [],
            .. viewCanvas.Regions(viewToast.IsShowing)];

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard,
        MouseState mouse = default,
        int viewportX = 0,
        int viewportY = 0,
        int viewportWidth = 0,
        int viewportHeight = 0)
    {
        mouseState = mouse;
        viewCanvas.TrackPointer(mouse);
        viewport = (viewportX, viewportY, viewportWidth, viewportHeight);
        clickedCell = pointer.Click(mouse, viewport);
        clicked = clickedCell is not null;
        if (textInputChangedMode)
        {
            // A typed hotkey (e.g. View's E for Exit) already ran and
            // changed the menu; its key must not also run the new
            // menu's hotkey (camp's E for Exit) on this frame.
            textInputChangedMode = false;
            input.Reset(keyboard.GetPressedKeys());
        }
        else
        {
            input.Update(keyboard.GetPressedKeys());
        }
        if (session is null)
        {
            return;
        }
        if (session.RunPendingWork())
        {
            // saveload.pas:791-792: the Saving notice has been drawn for
            // a frame; the write ran now, with no key read on this frame.
            return;
        }
        UpdateMode(gameTime, keyboard, lastUpdateMode);
        lastUpdateMode = session?.Mode;
        // MenuHorizontal's wait loop times the picture with GetTicks, in
        // hundredths of a second (menucore.pas:229-237,
        // textrend.pas:475-484).
        session?.AdvancePicture(Environment.TickCount64 / 10);
        // The character view's messages (e.g. from Items) show as a
        // bottom-line toast, as on the main menu's View.
        viewToast.Update(
            session?.Mode == CampScreenMode.View
                ? session.CharacterView?.Status ?? string.Empty
                : string.Empty,
            gameTime.ElapsedGameTime.TotalSeconds);
    }

    private void UpdateMode(
        GameTime gameTime,
        KeyboardState keyboard,
        CampScreenMode? previousMode)
    {
        if (session is null)
        {
            return;
        }
        // A view left by a typed hotkey never answered its menu, which would stay "open" with its pixels gone once the camp menu draws
        // over the bottom line; forget it every frame so the next View draws its menu again.
        viewCanvas.Forget();
        // textrend.pas:DisplayAndPause (465-473): any key, and so a click, clears the message.
        if (clicked && session.SaveMessage is not null)
        {
            session.Activate();
            return;
        }
        // Before the menus: when the question ends it clears its reply line, which the camp menu then draws over.
        alter.SyncRuleBook(session);
        var menuUp = alter.Sync(session);
        if (menuUp)
        {
            // The Alter menu is the shared one, in the canvas (SharedMenuRegions).
            alter.Update(session, input.IsPressed, mouseState, viewport.X, viewport.Y, viewport.Width, viewport.Height,
                gameTime.ElapsedGameTime.TotalSeconds, input.AnyPressed);
            return;
        }
        if (IconEditorTarget is { } edited)
        {
            UpdateIconEditor(edited);
            return;
        }
        iconEditor?.Sync(canvas, null);
        if (session.CastMessages.Count > 0)
        {
            if (!castMessagePause.IsWaiting)
            {
                castMessagePause.Start(
                    session.MessagePauseSeconds);
            }
            if (castMessagePause.Advance(
                    gameTime.ElapsedGameTime.TotalSeconds))
            {
                castMessagePause.Cancel();
                session.AdvanceCastMessage();
            }
            return;
        }
        if (session.MapCommandEnded)
        {
            // The host returns to the map menu.
            return;
        }
        if (session.CharacterView is { } characterView &&
            characterView.Mode ==
                CharacterViewMode.Confirmation &&
            characterView.SelectedItem is not null)
        {
            characterViewConfirmation.SetText(
                characterView.ConfirmationMessage);
            characterViewConfirmation.Advance(
                gameTime.ElapsedGameTime.TotalSeconds);
            if (!characterViewConfirmation.Complete)
            {
                return;
            }
        }
        else
        {
            characterViewConfirmation.SetText(string.Empty);
        }

        if (session.Mode == CampScreenMode.View && viewCanvas.Sync())
        {
            // View Character's sheet and menus are the shared ones, in the canvas (SharedMenuRegions).
            viewCanvas.Update(input.IsPressed, mouseState, viewport.X, viewport.Y, viewport.Width, viewport.Height);
            return;
        }
        viewCanvas.Forget();
        if (session.Mode == CampScreenMode.View)
        {
            if (Pressed(keyboard, Keys.Left))
            {
                session.MoveViewActionSelection(-1);
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.MoveViewActionSelection(1);
            }
            if (Pressed(keyboard, Keys.Up))
            {
                session.MoveSelection(-1);
            }
            if (Pressed(keyboard, Keys.Down))
            {
                session.MoveSelection(1);
            }
            if (Pressed(keyboard, Keys.Back))
            {
                session.Backspace();
            }
            if (Pressed(keyboard, Keys.Enter) ||
                Pressed(keyboard, Keys.Space))
            {
                session.Activate();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }
        else if (session.Mode ==
            CampScreenMode.CopyProtection)
        {
            if (Pressed(keyboard, Keys.Back))
            {
                session.Backspace();
            }
            if (Pressed(keyboard, Keys.Enter))
            {
                session.Activate();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }
        else
        {
            for (var key = Keys.A; key <= Keys.Z; key++)
            {
                if (input.IsPressed(key) &&
                    session.ActivateHotkey(
                        (char)('A' + (int)key - (int)Keys.A)))
                {
                    return;
                }
            }
            if (Pressed(keyboard, Keys.Left))
            {
                session.MoveSelection(-1);
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.MoveSelection(1);
            }
            if (Pressed(keyboard, Keys.Up))
            {
                if (session.SupportsExtendedPartyNavigation)
                {
                    session.SelectPrevious();
                }
                else
                {
                    session.MoveSelection(-1);
                }
            }
            if (Pressed(keyboard, Keys.Down))
            {
                if (session.SupportsExtendedPartyNavigation)
                {
                    session.SelectNext();
                }
                else
                {
                    session.MoveSelection(1);
                }
            }
            if (Pressed(keyboard, Keys.Enter) ||
                Pressed(keyboard, Keys.Space))
            {
                session.Activate();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }

    }

    /// <summary>The character the shared icon editor is showing, or null.</summary>
    private Character? IconEditorTarget =>
        session is { Mode: CampScreenMode.Icon } ? session.IconTarget : null;

    private void UpdateIconEditor(Character character)
    {
        if (iconEditor is null)
        {
            // Without the game's font there is no editor to draw: the icon stays as it is.
            var current = character.Appearance;
            session!.CompleteIcon(new IconLook(current.IconHead, current.IconBody, current.IconSize, [.. current.IconColors]));
            return;
        }
        iconEditor.Sync(canvas, character);
        IconLook? look = null;
        if (clickedCell is { } cell)
        {
            look = iconEditor.PressClick(canvas, cell.Column, cell.Row);
        }
        else if (SharedMenuKeys.Of(input.IsPressed) is { } key)
        {
            look = iconEditor.PressKey(canvas, key.Character, key.Extended);
        }
        if (look is not null)
        {
            session!.CompleteIcon(look);
        }
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        if (session is null)
        {
            return;
        }
        if (alter.IsShown || viewCanvas.TakesKeys || IconEditorTarget is not null)
        {
            // The shared menus take their keys themselves.
            return;
        }
        var before = session.Mode;
        session.Type(args.Character);
        if (session.Mode != before)
        {
            textInputChangedMode = true;
        }
    }

    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
        rosterOnCanvas = false;
        // An effect item's prompts and messages stay over the item sheet until a target is picked.
        var itemUseSheet = alter.CastInterfaceShown ? null : session.ItemUseSheet;
        var spellMenu = alter.CastListShown;
        var displayMenu =
            session.Mode == CampScreenMode.Display;
        var iconMenu =
            session.Mode == CampScreenMode.Icon;
        // camp.pas:141 RuleBookCheck starts with
        // Border.DrawWindowFrame(True), clearing the camp picture and the
        // party roster.
        var ruleBook =
            session.Mode == CampScreenMode.CopyProtection;
        var listFrame = session.ListFrame;
        if (session.Mode != CampScreenMode.View &&
            itemUseSheet is null &&
            !spellMenu &&
            listFrame == SpellListFrame.None &&
            !displayMenu &&
            !iconMenu &&
            !ruleBook)
        {
            if (mapBackdrop is not null)
            {
                mapBackdrop(spriteBatch, screen);
            }
            else
            {
                frameRenderer.DrawViewFrame(
                    spriteBatch,
                    screen,
                    session.TopJunctions.First,
                    session.TopJunctions.Second,
                    session.TopJunctions.Third);
                DrawCampPicture(spriteBatch);
            }
            DrawParty(screen);
        }
        else if (listFrame == SpellListFrame.Memorize)
        {
            frameRenderer.DrawMemorizeFrame(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
        }
        else if (spellMenu || listFrame == SpellListFrame.TitleInset)
        {
            frameRenderer.DrawTitleInset(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
        }
        else if (displayMenu || iconMenu || ruleBook)
        {
            frameRenderer.DrawWindowFrame(
                spriteBatch,
                screen,
                plainMiddle: true,
                junction0: session.TopJunctions.First,
                junction1: session.TopJunctions.Second,
                junction2: session.TopJunctions.Third);
        }

        if (session.Mode == CampScreenMode.Icon)
        {
            // The editor inside the frame is the shared one, in the canvas (SharedMenuRegions).
            iconEditor?.Sync(canvas, IconEditorTarget);
        }
        else if (session.Mode == CampScreenMode.View && session.CharacterView is { } canvasView &&
                 (viewCanvas.ItemsOn || viewCanvas.SheetOn || viewCanvas.SpellsOn))
        {
            // The sheet and the item list are the shared ones, in the canvas; the frame is the text grid's.
            if (viewCanvas.SpellsOn)
            {
                frameRenderer.DrawTitleInset(
                    spriteBatch,
                    screen,
                    session.TopJunctions.First,
                    session.TopJunctions.Second,
                    session.TopJunctions.Third);
            }
            else if (viewCanvas.ItemsOn)
            {
                frameRenderer.DrawTitleInset(
                    spriteBatch,
                    screen,
                    session.TopJunctions.First,
                    session.TopJunctions.Second,
                    session.TopJunctions.Third);
                MonoGameMainMenu.DrawItemMenu(screen, canvasView, drawActions: false, drawRows: false);
            }
            else
            {
                frameRenderer.DrawCharacterSheetFrame(
                    spriteBatch,
                    screen,
                    session.TopJunctions.First,
                    session.TopJunctions.Second,
                    session.TopJunctions.Third);
                viewCanvas.DrawSheet();
                if (canvasView.Mode == CharacterViewMode.Sheet && !viewCanvas.ViewMenuShown)
                {
                    MonoGameMainMenu.DrawHorizontalOptions(screen, canvasView.Options, canvasView.Selection);
                }
            }
            viewToast.Draw(screen, 10);
        }
        else if ((session.Mode == CampScreenMode.View
                     ? session.CharacterView
                     : itemUseSheet) is { } characterView)
        {
            MonoGameMainMenu.DrawCharacterView(
                spriteBatch,
                screen,
                characterView,
                frameRenderer,
                session.Session.Party,
                characterViewConfirmation,
                baseItems,
                session.TopJunctions);
            viewToast.Draw(screen, 10);
        }

        else if (session.Mode == CampScreenMode.Resting)
        {
            // The shared rest screen draws it in the canvas.
        }
        else
        {
            DrawOptions(screen);
        }

        if (session.Mode == CampScreenMode.Speed)
        {
            screen.Write(
                1,
                18,
                10,
                0,
                Truncate(session.Status, 38));
        }
        else if (session.Mode != CampScreenMode.Commands &&
                 session.Mode is not CampScreenMode.SaveSlot and not
                     CampScreenMode.ConfirmQuitAfterSave and not
                     CampScreenMode.View and not
                     CampScreenMode.Icon and not
                     CampScreenMode.Memorize and not
                     CampScreenMode.Display and not
                     CampScreenMode.Cast and not
                     CampScreenMode.Scribe and not
                     CampScreenMode.CopyProtection)
        {
            screen.Write(
                1,
                20,
                10,
                0,
                Truncate(session.Status, 38));
        }
        if (session.CastMessages.Count > 0)
        {
            var message =
                session.CastMessages[session.CastMessageIndex];
            if (session.Mode == CampScreenMode.View)
            {
                // charhlp.pas:PrintCreatureMessage clears the message
                // window (1,18)-(38,22) over the item sheet first.
                screen.ClearArea(1, 18, 38, 5);
            }
            screen.Write(
                1,
                19,
                CreatureNameColor.ForName(
                    session.Session.Party.Members,
                    message.Character),
                0,
                message.Character);
            screen.Write(
                1,
                20,
                10,
                0,
                message.Detail);
            if (message.Item is { } itemLine)
            {
                // viewchar.pas:790: PrintItemString(..., 1, 22, ...).
                screen.Write(
                    1,
                    22,
                    10,
                    0,
                    Truncate(itemLine, 38));
            }
        }
        if (session.Mode != CampScreenMode.View)
        {
            DrawBottomLine(screen);
        }
        MonoGamePresentationHelpers.DrawPleaseWait(
            screen,
            session.PleaseWait);
    }

    /// <summary>
    /// camp.pas:146-162: the RuleBookCheck question, in LightGreen.
    /// </summary>
    public void Dispose()
    {
        pictureTexture?.Dispose();
        pictureTexture = null;
        frameRenderer.Dispose();
    }

    private void DrawOptions(MonoGameTextScreen screen)
    {
        var horizontal = session!.Mode is
            CampScreenMode.Commands or
            CampScreenMode.Magic or
            CampScreenMode.Alter or
            CampScreenMode.PartyOrder or
            CampScreenMode.Difficulty or
            CampScreenMode.Speed or
            CampScreenMode.DropConfirm or
            CampScreenMode.QuitConfirm or
            CampScreenMode.ConfirmQuitAfterSave or
            CampScreenMode.SaveSlot;
        if (horizontal)
        {
            return;
        }

        for (var index = 0; index < session.Options.Count; index++)
        {
            var active = index == session.Selection;
            screen.Write(
                3,
                5 + index,
                active ? (byte)0 : (byte)10,
                active ? (byte)15 : (byte)0,
                $"{index + 1,2} {session.Options[index]}");
        }
    }

    private void DrawParty(
        MonoGameTextScreen screen)
    {
        // charhlp.pas:SelectChar line 1700 redraws the roster with
        // the target cursor highlighted, not the caster.
        var highlighted = session!.CastTargetHighlight ?? session.Session.Party.Current;
        if (rosterPanel is null)
        {
            MonoGamePresentationHelpers.DrawPartyRoster(screen, session.Session.Party, highlighted, baseItems, panelColumn: 17);
        }
        else
        {
            DrawRosterOnCanvas(highlighted);
        }
        screen.Write(
            17,
            15,
            10,
            0,
            mapPositionAndTime is null
                ? session.PositionAndTime
                : mapPositionAndTime() ?? string.Empty);

        if (session.Mode == CampScreenMode.Commands &&
            session.CampEntryMessageVisible)
        {
            screen.Write(
                1,
                18,
                10,
                0,
                "The party makes camp...");
        }
    }

    private void DrawRosterOnCanvas(Character? highlighted)
    {
        var party = session!.Session.Party;
        MonoGamePresentationHelpers.RecalculatePartyEquipment(party, baseItems);
        CanvasText.ClearRect(canvas, 17, 2, 38, 14);
        var highlight = -1;
        for (var index = 0; index < party.Members.Count; index++)
        {
            if (ReferenceEquals(party.Members[index], highlighted))
            {
                highlight = index;
            }
        }
        rosterPanel!.DisplayParty(
            canvas,
            party.Members.Select(member => (IPartyMember)new PartyMemberView(member)).ToArray(),
            highlight,
            ModernGoldBox.Presentation.Menus.InterfaceState.Camping,
            false);
        rosterOnCanvas = true;
    }

    private void DrawCampPicture(SpriteBatch spriteBatch)
    {
        if (pictureSource is null)
        {
            return;
        }
        pictureTexture ??=
            MonoGamePresentationHelpers.RenderPicture(
                spriteBatch.GraphicsDevice,
                pictureSource);
        var frameIndex = CurrentPictureFrame();
        spriteBatch.Draw(
            pictureTexture,
            new Rectangle(
                3 * MonoGameTextScreen.CharacterWidth,
                3 * MonoGameTextScreen.CharacterHeight,
                pictureSource.PixelWidth,
                pictureSource.Height),
            new Rectangle(
                frameIndex * pictureSource.PixelWidth,
                0,
                pictureSource.PixelWidth,
                pictureSource.Height),
            Color.White);
    }

    private int CurrentPictureFrame() =>
        pictureSource is null || pictureSource.Frames.Count < 2
            ? 0
            : Math.Min(
                session!.PictureFrame,
                pictureSource.Frames.Count - 1);

    private void DrawBottomLine(MonoGameTextScreen screen)
    {
        if (alter.IsShown)
        {
            // The Alter menu is the shared one, in the canvas (SharedMenuRegions).
            return;
        }
        if (session!.Mode == CampScreenMode.Icon)
        {
            return;
        }
        if (session!.Mode is CampScreenMode.Resting or CampScreenMode.Cast)
        {
            return;
        }
        if (session!.Mode == CampScreenMode.SaveSlot && !alter.IsShown)
        {
            const string query = "Save Which Game: ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        if (session.SaveMessage is { } saveMessage)
        {
            // textrend.pas:465-473 DisplayAndPause(Yellow, Black, msg):
            // row 24 blanked, then the message, until a key.
            screen.Write(0, 24, 14, 0, Truncate(saveMessage, 40));
            return;
        }
        if (session.Mode == CampScreenMode.ConfirmQuitAfterSave)
        {
            const string query = "Quit TO DOS ";
            screen.Write(0, 24, 14, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.Speed)
        {
            const string query = "Game Speed: ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        var horizontal = session!.Mode is
            CampScreenMode.Commands or
            CampScreenMode.Magic or
            CampScreenMode.Alter or
            CampScreenMode.PartyOrder or
            CampScreenMode.Difficulty or
            CampScreenMode.Speed or
            CampScreenMode.DropConfirm or
            CampScreenMode.QuitConfirm or
            CampScreenMode.ConfirmQuitAfterSave or
            CampScreenMode.SaveSlot;
        if (horizontal)
        {
            var column = 0;
            for (var index = 0; index < session.Options.Count; index++)
            {
                var option = session.Options[index];
                if (column + option.Length > 39)
                {
                    break;
                }

                if (index == session.Selection)
                {
                    screen.Write(
                        column,
                        24,
                        0,
                        15,
                        option);
                }
                else
                {
                    screen.Write(
                        column,
                        24,
                        15,
                        0,
                        option[..1]);
                    if (option.Length > 1)
                    {
                        screen.Write(
                            column + 1,
                            24,
                            10,
                            0,
                            option[1..]);
                    }
                }
                column += option.Length + 1;
            }
            return;
        }

        screen.Write(
            2,
            24,
            10,
            0,
            Truncate(session.Mode == CampScreenMode.View
                ? "Select  Exit"
                : session.Mode switch
                {
                    CampScreenMode.SaveSlot =>
                        "Save in slot A-J  Esc Cancel",
                    _ => "Select  Enter  Esc Exit",
                },
                38));
    }

    private bool Pressed(
        KeyboardState _,
        Keys key) =>
        input.IsPressed(key);

    private static string Truncate(
        string value,
        int length) =>
        value.Length <= length
            ? value
            : value[..length];
}
