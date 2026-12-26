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
    private readonly MonoGameCharacterAppearanceRenderer appearanceRenderer;
    private readonly TextRevealState characterViewConfirmation =
        new(60);
    private readonly PresentationPause restMessagePause = new();
    private Action<ushort>? soundCommand;
    private bool earlierPictureWasPic;
    private static readonly TextWindowLayout restMessageLayout = new();
    private readonly PresentationPause castMessagePause = new();
    private DaxPicture? pictureSource;
    private Texture2D? pictureTexture;
    private CampScreenSession? session;
    private readonly bool skipSaveRuleBookCheck;
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly MonoGameStatusToast viewToast = new();
    private readonly MonoGameStatusToast spellToast = new();
    private CampScreenMode? lastUpdateMode;
    private bool textInputChangedMode;
    private readonly MonoGameCampMenus alter;
    private readonly CharacterViewCanvas viewCanvas;
    private MouseState mouseState;
    // The left button went down this frame.
    private bool clicked;
    private (int Column, int Row)? clickedCell;
    private readonly AppearanceCanvasMenu? appearanceMenu;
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

    public string? MapCommandEndMessage =>
        session?.MapCommandEndMessage;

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
        mapBackdrop = backdrop;
        mapPositionAndTime = positionAndTime;
        pictureSource = null;
        pictureTexture?.Dispose();
        pictureTexture = null;
        input.Reset([]);
        lastUpdateMode = null;
        textInputChangedMode = false;
        viewToast.Reset();
        spellToast.Reset();
        restMessagePause.Cancel();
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
        appearanceMenu = menuText is null ? null : new AppearanceCanvasMenu(menuText);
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
        appearanceRenderer = new(spriteResources);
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
        spellToast.Reset();
        restMessagePause.Cancel();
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
        appearanceRenderer.Clear();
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
            .. spellToast.IsShowing
                ? alter.Regions.Where(r => r.Y != 24 * CanvasText.CellSize)
                : alter.Regions,
            .. alter.RuleBookRegions,
            .. AppearanceOnCanvas is not null
                ? new[] { (0, 24 * CanvasText.CellSize, canvas.Width, CanvasText.CellSize, false) }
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
        // A spell outcome (Scribe's refusals) is a bottom-line message on
        // row 24, as PrintBottomLine does (camp.pas:557-583), not on the
        // frame's edge.
        spellToast.Update(
            session?.Mode is CampScreenMode.CastSpell or CampScreenMode.Scribe
                ? session.Status
                : string.Empty,
            gameTime.ElapsedGameTime.TotalSeconds,
            // PrintBottomLine pauses GameDelay * 100 ms (charhlp.pas:965-971,
            // textrend.pas:514-517). DECIDED (user, 2026-12-24, CA-16): never under 2 s, so the
            // message can be read at fast game speeds.
            Math.Max(2.0, (session?.Session.Options.GameDelay ?? 0) * 0.1),
            session?.SpellMessageCount ?? 0);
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
        alter.SyncMessage(session);
        if (menuUp)
        {
            // The Alter menu is the shared one, in the canvas (SharedMenuRegions).
            alter.Update(session, input.IsPressed, mouseState, viewport.X, viewport.Y, viewport.Width, viewport.Height);
            return;
        }
        if (AppearanceOnCanvas is { } appearance)
        {
            UpdateAppearance(appearance);
            return;
        }
        appearanceMenu?.Reset();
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
        if (session.Mode == CampScreenMode.Resting)
        {
            // The source flushes pending keys when a menu returns, so
            // the key that started or resumed the rest is ignored.
            if (previousMode == CampScreenMode.Resting)
            {
                if (Pressed(keyboard, Keys.Left))
                {
                    session.MoveSelection(-1);
                }
                else if (Pressed(keyboard, Keys.Right))
                {
                    session.MoveSelection(1);
                }
                else if (Pressed(keyboard, Keys.Enter))
                {
                    session.Activate();
                }
                else if (input.AnyPressed || clicked)
                {
                    session.InterruptRest();
                }
            }

            if (session.RestMessage is { } pendingMessage)
            {
                if (!restMessagePause.IsWaiting)
                {
                    // cbtmap.pas:530-531: CreatureDowned plays its sound,
                    // then pauses.
                    if (pendingMessage.Sound is { } sound)
                    {
                        soundCommand?.Invoke(sound);
                    }
                    restMessagePause.Start(
                        session.MessagePauseSeconds);
                }
                if (restMessagePause.Advance(
                        gameTime.ElapsedGameTime.TotalSeconds))
                {
                    restMessagePause.Cancel();
                    session.AdvanceRestMessage();
                }
                return;
            }

            // The source loop runs unthrottled; one step per frame
            // keeps its periodic rest-time redraw visible.
            session.TickRest();
            return;
        }
        if (session.Mode == CampScreenMode.RestStopConfirm)
        {
            if (Pressed(keyboard, Keys.Left))
            {
                session.MoveSelection(-1);
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.MoveSelection(1);
            }
            if (Pressed(keyboard, Keys.Enter))
            {
                session.Activate();
            }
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
        else if (session.Mode == CampScreenMode.RestMenu)
        {
            if (Pressed(keyboard, Keys.Left))
            {
                session.MoveRestAction(-1);
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.MoveRestAction(1);
            }
            if (Pressed(keyboard, Keys.Up))
            {
                session.AddRestTime();
            }
            if (Pressed(keyboard, Keys.Down))
            {
                session.SubtractRestTime();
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
                if (session.Mode == CampScreenMode.Display)
                {
                    session.MoveDisplayAction(-1);
                }
                else if (session.Mode == CampScreenMode.Memorize)
                {
                    session.MoveMemorizeAction(-1);
                }
                else if (session.Mode == CampScreenMode.Scribe)
                {
                    session.MoveScribeAction(-1);
                }
                else if (session.Mode is CampScreenMode.CastSpell or
                         CampScreenMode.CastTarget)
                {
                    session.MoveCastAction(-1);
                }
                else
                {
                    session.MoveSelection(-1);
                }
            }
            if (Pressed(keyboard, Keys.Right))
            {
                if (session.Mode == CampScreenMode.Display)
                {
                    session.MoveDisplayAction(1);
                }
                else if (session.Mode == CampScreenMode.Memorize)
                {
                    session.MoveMemorizeAction(1);
                }
                else if (session.Mode == CampScreenMode.Scribe)
                {
                    session.MoveScribeAction(1);
                }
                else if (session.Mode is CampScreenMode.CastSpell or
                         CampScreenMode.CastTarget)
                {
                    session.MoveCastAction(1);
                }
                else
                {
                    session.MoveSelection(1);
                }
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
            if (Pressed(keyboard, Keys.PageUp))
            {
                session.MoveDisplayPage(-1);
            }
            if (Pressed(keyboard, Keys.PageDown))
            {
                session.MoveDisplayPage(1);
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

    /// <summary>The icon editor whose menu is the shared one, or null.</summary>
    private CharacterAppearanceSession? AppearanceOnCanvas =>
        appearanceMenu is not null && session is { Mode: CampScreenMode.Icon } ? session.Appearance : null;

    private void UpdateAppearance(CharacterAppearanceSession appearance)
    {
        appearanceMenu!.Sync(appearance, canvas);
        int? answer = null;
        if (clickedCell is { } cell)
        {
            answer = appearanceMenu.PressClick(canvas, cell.Column, cell.Row);
        }
        else if (SharedMenuKeys.Of(input.IsPressed) is { } key)
        {
            answer = appearanceMenu.PressKey(canvas, key.Character, key.Extended);
        }
        if (answer == AppearanceCanvasMenu.Cancel)
        {
            session!.Cancel();
        }
        else if (answer is { } chosen)
        {
            session!.MoveSelection(chosen - appearance.Selection);
            session.Activate();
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
        if (alter.IsShown || viewCanvas.TakesKeys || AppearanceOnCanvas is not null)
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
        // An effect item's combat-only prompt stays over the item sheet.
        var itemUseSheet = session.ItemUseSheet;
        var spellMenu = itemUseSheet is null && session.Mode is
            CampScreenMode.Memorize or
            CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm or
            CampScreenMode.ScribePendingConfirm or
            CampScreenMode.ScribeConfirm or
            CampScreenMode.Scribe or
            CampScreenMode.CastSpell or
            CampScreenMode.CastCombatOnly or
            CampScreenMode.CastFireShield;
        var displayMenu =
            session.Mode == CampScreenMode.Display;
        var iconMenu =
            session.Mode == CampScreenMode.Icon;
        // camp.pas:141 RuleBookCheck starts with
        // Border.DrawWindowFrame(True), clearing the camp picture and the
        // party roster.
        var ruleBook =
            session.Mode == CampScreenMode.CopyProtection;
        if (session.Mode != CampScreenMode.View &&
            itemUseSheet is null &&
            !spellMenu &&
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
        else if (spellMenu && session.SpellMenuUsesTitleInset)
        {
            frameRenderer.DrawTitleInset(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
            DrawSpellMenuTitle(screen);
        }
        else if (spellMenu)
        {
            frameRenderer.DrawMemorizeFrame(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
            DrawSpellMenuTitle(screen);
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

        if (session.Mode == CampScreenMode.Icon &&
            session.Appearance is { } appearance)
        {
            appearanceRenderer.Draw(spriteBatch, screen, appearance);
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

        else if (session.Mode is
                 CampScreenMode.RestMenu or
                 CampScreenMode.Resting or
                 CampScreenMode.RestStopConfirm)
        {
            DrawRestTime(screen);
        }
        else if (session.Mode == CampScreenMode.Display && !alter.IsShown)
        {
            for (var index = 0;
                 index < session.DisplayPageLines.Count;
                 index++)
            {
                var selected =
                    index == session.DisplaySelectionRow;
                screen.Write(
                    1,
                    4 + index,
                    selected
                        ? (byte)0
                        : session.IsDisplayHeading(index)
                            ? (byte)11
                            : (byte)10,
                    selected ? (byte)15 : (byte)0,
                    session.DisplayPageLines[index]);
            }
        }
        else if (session.Mode is
                 CampScreenMode.CastSpell or
                 CampScreenMode.CastCombatOnly)
        {
            // SpellMenu's list stays up under the combat-only prompt.
            if (session.CastMenu is { } castMenu && !alter.SpellListShown)
            {
                MonoGameMainMenu.DrawSpellList(screen, castMenu);
            }
        }
        else if (session.SpellMenu is { } spellList)
        {
            // SpellMenu(1, 2) and SpellMenu(3, 3): MenuVertical's window,
            // 11 rows for Memorize (magic.pas:496-500), 18 for Scribe.
            if (!alter.SpellListShown)
            {
                MonoGameMainMenu.DrawSpellList(screen, spellList);
            }
            if (session.Mode == CampScreenMode.Memorize)
            {
                var slotRow = 18;
                foreach (var line in session.MemorizeSlotLines)
                {
                    screen.Write(1, slotRow++, 10, 0, Truncate(line, 38));
                }
            }
        }
        else if (session.Mode is
                 CampScreenMode.MemorizePendingConfirm or
                 CampScreenMode.MemorizeConfirm or
                 CampScreenMode.ScribePendingConfirm or
                 CampScreenMode.ScribeConfirm)
        {
            // SpellMenu(5, 0) and SpellMenu(6, 0) (camp.pas:468, 505,
            // 536, 594): MenuVertical's window of 18 rows with paging,
            // which stays up under the Yes/No prompt.
            if (!alter.SpellListShown && session.PendingListWindow is { } pendingList)
            {
                MonoGameMainMenu.DrawSpellList(screen, pendingList);
            }
        }
        else if (!(session.Mode == CampScreenMode.CastFireShield && alter.IsShown))
        {
            // The shared flame menu on row 24 is the whole prompt; Hot and Cold are not listed as well.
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
                     CampScreenMode.CastSpell and not
                     CampScreenMode.CastCombatOnly and not
                     CampScreenMode.Scribe and not
                     // The Yes/No prompt is on row 24; the list fills
                     // rows 5-22.
                     CampScreenMode.MemorizePendingConfirm and not
                     CampScreenMode.MemorizeConfirm and not
                     CampScreenMode.ScribePendingConfirm and not
                     CampScreenMode.ScribeConfirm and not
                     CampScreenMode.CopyProtection)
        {
            screen.Write(
                1,
                20,
                10,
                0,
                Truncate(session.Status, 38));
        }
        else if (session.Mode is CampScreenMode.CastSpell or CampScreenMode.Scribe)
        {
            // PORT DEFECT: a cast's or scribe's outcome is a bottom-line
            // toast here, where the source prints creature messages and
            // bottom lines (camp.pas:304, 553-583, magic.pas).
            spellToast.Draw(screen, 10);
        }
        if (session.RestMessage is { } restMessage)
        {
            DrawRestMessage(screen, restMessage);
        }
        if (session.CombatOnlyPrompt is { } prompt)
        {
            if (itemUseSheet is not null)
            {
                // viewchar.pas:791 cleared the message window after
                // "uses an item"; magic.pas:925-926 / 929-930 print here.
                screen.ClearArea(1, 18, 38, 5);
            }
            else
            {
                // CoK camp.pas:298 and DKK 288: Border.ClearBox(1, 17, 38, 22) runs before CastSpell, so the two lines sit in a blank
                // window and do not blend into the spell list behind them.
                screen.ClearArea(1, 17, 38, 6);
            }
            screen.Write(1, 19, 10, 0, Truncate(prompt.First, 38));
            screen.Write(1, 20, 10, 0, prompt.Second);
        }
        if (session.CastMessages.Count > 0 && !alter.MessageShown)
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
            if (message.Cast)
            {
                screen.Write(
                    message.Character.Length + 2,
                    19,
                    10,
                    0,
                    message.Detail);
                screen.Write(
                    1,
                    20,
                    10,
                    0,
                    message.Spell);
            }
            else
            {
                screen.Write(
                    1,
                    20,
                    10,
                    0,
                    message.Detail);
            }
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
    private void DrawRestTime(MonoGameTextScreen screen)
    {
        if (session!.RestTimeDisplay is not { } display)
        {
            return;
        }
        screen.Write(1, 17, 10, 0, "Rest Time:");
        screen.Write(
            12,
            17,
            RestTimeColor(display, RestTimeField.Days),
            0,
            display.Days);
        screen.Write(14, 17, 10, 0, ":");
        screen.Write(
            15,
            17,
            RestTimeColor(display, RestTimeField.Hours),
            0,
            display.Hours);
        screen.Write(17, 17, 10, 0, ":");
        screen.Write(
            18,
            17,
            RestTimeColor(display, RestTimeField.Minutes),
            0,
            display.Minutes);
    }

    private static byte RestTimeColor(
        RestTimeDisplay display,
        RestTimeField field) =>
        display.Highlight == field
            ? (byte)15
            : (byte)10;

    private static void DrawRestMessage(
        MonoGameTextScreen screen,
        CampRestMessage message)
    {
        if (message.Kind is CampRestMessageKind.CreatureMessage or
            CampRestMessageKind.Sound)
        {
            DrawRestCreatureMessage(screen, message);
            return;
        }
        if (message.Kind == CampRestMessageKind.BottomLine)
        {
            // charhlp.pas:965-971 PrintBottomLine: row 24 cleared, the text
            // in light green from column 0.
            screen.Write(0, 24, 0, 0, new string(' ', 40));
            screen.Write(0, 24, 10, 0, Truncate(message.Text, 40));
            return;
        }
        if (message.Kind != CampRestMessageKind.SpellCompleted)
        {
            screen.Write(
                1,
                19,
                message.Kind == CampRestMessageKind.Interrupted
                    ? (byte)15
                    : (byte)10,
                0,
                message.Text);
            return;
        }

        var name = message.Character ?? string.Empty;
        screen.Write(
            1,
            19,
            CreatureNameColor.For(
                !message.CharacterOutOfPlay,
                false,
                message.CharacterReadyToTrain),
            0,
            name);
        screen.Write(name.Length + 2, 19, 10, 0, message.Text);
        screen.Write(
            1,
            20,
            10,
            0,
            message.Spell ?? string.Empty);
    }

    /// <summary>
    /// charhlp.pas:973-994 PrintCreatureMessage while resting: CampRest sets
    /// noBorder (gametime.pas:514), so the window top is row 18
    /// (charhlp.pas:982-985). Rows 18-22 are cleared, the name goes on row 19
    /// and the light-green text wraps from row 20.
    /// </summary>
    private static void DrawRestCreatureMessage(
        MonoGameTextScreen screen,
        CampRestMessage message)
    {
        const int width = 38;
        for (var row = 18; row <= 22; row++)
        {
            screen.Write(1, row, 0, 0, new string(' ', width));
        }
        screen.Write(
            1,
            19,
            CreatureNameColor.For(
                !message.CharacterOutOfPlay,
                false,
                message.CharacterReadyToTrain),
            0,
            Truncate(message.Character ?? string.Empty, width));
        var textRow = 20;
        foreach (var line in restMessageLayout.Wrap(message.Text, width))
        {
            if (textRow > 22)
            {
                break;
            }
            screen.Write(1, textRow++, 10, 0, line);
        }
    }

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
            CampScreenMode.SaveSlot or
            CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm or
            // SelectChar's choice is the roster plus a bottom-line menu.
            CampScreenMode.CastTarget;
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

    /// <summary>
    /// viewchar.pas:SpellMenu lines 1145-1146: the possessive name
    /// (charhlp.pas:DisplayCreatureName, lines 1004-1018; see
    /// CreatureNameColor) at (1,1), then the menu
    /// title in light green at column Length(name) + 4.
    /// </summary>
    private void DrawSpellMenuTitle(MonoGameTextScreen screen)
    {
        if (session!.SpellMenuTitle is not { } title ||
            session.Session.Party.Current is not { } character)
        {
            return;
        }
        var name = character.Identity.Name;
        var nameColor = CreatureNameColor.For(character);
        screen.Write(1, 1, nameColor, 0, Truncate(name, 34));
        screen.Write(1 + name.Length, 1, nameColor, 0, "'s");
        if (name.Length + 4 < 40)
        {
            screen.Write(
                name.Length + 4,
                1,
                10,
                0,
                Truncate(title, 40 - name.Length - 4));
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
        if (AppearanceOnCanvas is { } edited)
        {
            // The menu is the shared one, in the canvas (SharedMenuRegions).
            appearanceMenu!.Sync(edited, canvas);
            return;
        }
        if (session!.Mode == CampScreenMode.Display)
        {
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.DisplayActions,
                session.DisplayActionSelection);
            return;
        }
        if (session!.Mode is CampScreenMode.RestMenu or
            CampScreenMode.Resting)
        {
            if (session.RestMenuVisible)
            {
                MonoGamePresentationHelpers.DrawHorizontalOptions(
                    screen,
                    session.Options,
                    session.RestActionSelection);
            }
            else
            {
                // gametime.pas:526: No to 'Stop Resting?' runs
                // ClearBottomLine and the rest goes on with row 24 blank;
                // a Fix's non-interactive rest never shows the menu.
                BottomLine.Clear(screen);
            }
            return;
        }
        if (session.Mode == CampScreenMode.RestStopConfirm)
        {
            const string query = "Stop Resting? ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        if (session!.Mode == CampScreenMode.Memorize &&
            session.SpellCommands is { } memorizeCommands)
        {
            screen.Write(
                0,
                24,
                13,
                0,
                "Choose Spell: ");
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                memorizeCommands.Options.Select(option => option.Text)
                    .ToArray(),
                memorizeCommands.Selection,
                "Choose Spell: ".Length);
            return;
        }
        if (session.CombatOnlyPrompt is { } combatOnly)
        {
            // magic.pas:927/931 YesNoMenu(query, LightMagenta, ...).
            screen.ClearArea(0, 24, 40, 1);
            screen.Write(0, 24, 13, 0, combatOnly.Query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                combatOnly.Query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.CastTarget)
        {
            // charhlp.pas:SelectChar line 1704: MenuHorizontal(query +
            // ' ', 'Select Exit', LightMagenta, LightGreen, White, ...).
            const string query = CampScreenSession.CastTargetQuery;
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                CampScreenSession.CastTargetActions,
                session.CastTargetActionSelection,
                query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.CastSpell &&
            session.CastCommands is { } castCommands)
        {
            // magic.pas:SpellSelection prompt and the command row:
            // Cast, then Next and Prev as the page allows, then Exit.
            const string query = "Choose Spell: ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                castCommands.Options.Select(option => option.Text)
                    .ToArray(),
                castCommands.Selection,
                query.Length);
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
        if (session.PendingCommands is { } pendingCommands)
        {
            // MenuVertical with no query (magic.pas:SpellSelection,
            // selection type 0): only Next, Prev and Exit.
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                pendingCommands.Options.Select(option => option.Text)
                    .ToArray(),
                pendingCommands.Selection,
                0);
            return;
        }
        if (session.Mode is CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm or
            CampScreenMode.ScribePendingConfirm or
            CampScreenMode.ScribeConfirm)
        {
            var query = session.Mode is
                    CampScreenMode.ScribePendingConfirm or
                    CampScreenMode.ScribeConfirm
                ? "Scribe these spells? "
                : "Memorize these spells? ";
            screen.Write(0, 24, 14, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.Icon &&
            session.Appearance is { } appearance)
        {
            if (appearance.Mode == CharacterAppearanceMode.Confirmation)
            {
                // chargen.pas:1486-1488: ClearBottomLine, then YesNoMenu.
                BottomLine.Clear(screen);
                const string query = "Is this icon ok? ";
                screen.Write(0, 24, 13, 0, query);
                MonoGamePresentationHelpers.DrawHorizontalOptions(
                    screen,
                    appearance.Options,
                    appearance.Selection,
                    query.Length);
            }
            else
            {
                MonoGamePresentationHelpers.DrawHorizontalOptions(
                    screen,
                    appearance.Options,
                    appearance.Selection);
            }
            return;
        }
        if (session.Mode == CampScreenMode.Scribe &&
            session.SpellCommands is { } scribeCommands)
        {
            const string query = "Choose Spell: ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                scribeCommands.Options.Select(option => option.Text)
                    .ToArray(),
                scribeCommands.Selection,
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
