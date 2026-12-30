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
using ModernGoldBox.MonoGame;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameCamp
{
    private readonly MonoGameFrameRenderer frameRenderer;
    private readonly Func<byte, DaxPicture>? pictureLoader;
    private readonly BaseItemCatalog? baseItems;
    private readonly MonoGameCombatSpriteResources? spriteResources;
    private Action<ushort>? soundCommand;
    private bool earlierPictureWasPic;
    private readonly PresentationPause castMessagePause = new();
    private DaxPicture? pictureSource;
    private Texture2D? pictureTexture;
    private CampScreenSession? session;
    private readonly bool skipSaveRuleBookCheck;
    private readonly InputEdgeTracker<Keys> input = new(MenuKeys.Repeats);
    private CampScreenMode? lastUpdateMode;
    private bool textInputChangedMode;
    private readonly MonoGameCampMenus menus;
    private readonly CanvasText? menuText;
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
    public int? CommandHighlight => session?.CommandHighlight;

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
        castMessagePause.Cancel();
        menus.Reset();
    }

    // viewchar.pas and charhlp.pas clear rows 18-22 of the message window for a creature message.
    private const int MessageTop = 18;
    private const int MessageRows = 5;

    private readonly IndexedCanvas canvas;
    private readonly List<(int X, int Y, int Width, int Height, bool Transparent)> textRegions = [];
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
            : new IconEditorScreen(menuText, ChampionsIconArt.Create(spriteResources?.HeadLoader, spriteResources?.BodyLoader, spriteResources?.GenericLoader));
        menus = new(canvas, menuText);
        this.menuText = menuText;
        viewCanvas = new CharacterViewCanvas(
            canvas,
            menuText,
            () => session?.Mode == CampScreenMode.View ? session.CharacterView : session?.ItemUseSheet,
            () => session is { Mode: CampScreenMode.View } || session?.ItemUseSheet is not null,
            () => session!.ViewAnswered());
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
        var text = menuText ?? throw new InvalidOperationException("Camp requires the game's font.");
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
        castMessagePause.Cancel();
        menus.Reset();
        session.AttachScreens(text, canvas);
    }

    public void Reset()
    {
        session = null;
        rosterOnCanvas = false;
        textRegions.Clear();
        menus.Reset();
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
            .. menus.Regions,
            .. menus.RuleBookRegions,
            .. IconEditorTarget is not null
                ? new[]
                {
                    (CanvasText.CellSize, CanvasText.CellSize, 38 * CanvasText.CellSize, 22 * CanvasText.CellSize, false),
                    (0, 24 * CanvasText.CellSize, canvas.Width, CanvasText.CellSize, false),
                }
                : [],
            .. viewCanvas.Regions(),
            // Last, so a message stays over the item sheet.
            .. textRegions];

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
        // textrend.pas:DisplayAndPause (465-473): any key, and so a click, clears the message.
        if (clicked && session.SaveMessage is not null)
        {
            session.Activate();
            return;
        }
        // Before the menus: when the question ends it clears its reply line, which the camp menu then draws over.
        menus.SyncRuleBook(session);
        var menuUp = menus.Sync(session);
        if (menuUp)
        {
            // The camp's screens are the shared ones, in the canvas (SharedMenuRegions).
            menus.Update(session, input.IsPressed, mouseState, viewport.X, viewport.Y, viewport.Width, viewport.Height,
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
                // The message goes before what follows it is drawn.
                CanvasText.ClearRect(canvas, 1, MessageTop, 38, MessageTop + MessageRows - 1);
                session.AdvanceCastMessage();
            }
            return;
        }
        if (session.MapCommandEnded)
        {
            // The host returns to the map menu.
            return;
        }
        if (session.Mode == CampScreenMode.View)
        {
            // View Character is the shared screens', on the canvas (SharedMenuRegions).
            viewCanvas.Update(
                input.IsPressed, mouseState, (viewport.X, viewport.Y, viewport.Width, viewport.Height),
                gameTime.ElapsedGameTime.TotalSeconds);
            return;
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
        else if (input.AnyPressed)
        {
            // textrend.pas:465-473: any key clears the save's message.
            session.DismissSaveMessage();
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
        else if (MenuKeys.Of(input.IsPressed) is { } key)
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
        if (menus.IsShown || IconEditorTarget is not null)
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
        textRegions.Clear();
        // An effect item's prompts and messages stay over the item sheet until a target is picked.
        var itemUseSheet = menus.CastInterfaceShown ? null : session.ItemUseSheet;
        var spellMenu = menus.CastListShown;
        var displayMenu =
            session.MenuShown == CampShown.Display;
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
        else if ((session.Mode == CampScreenMode.View ? session.CharacterView : itemUseSheet) is { } characterView &&
                 viewCanvas.Sync())
        {
            MonoGameMainMenu.DrawCharacterView(spriteBatch, screen, characterView, frameRenderer, session.TopJunctions);
        }

        if (session.CastMessages.Count > 0)
        {
            var message =
                session.CastMessages[session.CastMessageIndex];
            // charhlp.pas:PrintCreatureMessage clears the message window first, also over the item sheet.
            ClearText(screen, 1, MessageTop, 38, MessageRows);
            WriteText(
                screen,
                1,
                19,
                CreatureNameColor.ForName(
                    session.Session.Party.Members,
                    message.Character),
                message.Character);
            WriteText(screen, 1, 20, 10, message.Detail);
            if (message.Item is { } itemLine)
            {
                // viewchar.pas:790: PrintItemString(..., 1, 22, ...).
                WriteText(screen, 1, 22, 10, itemLine);
            }
        }
        if (session.Mode != CampScreenMode.View)
        {
            DrawBottomLine(screen);
        }
        if (session.PleaseWait.Text is { } notice)
        {
            // saveload.pas:791-792: ClearBottomLine, then the notice on row 24.
            ClearText(screen, 0, BottomLine.Row, BottomLine.Width, 1);
            WriteText(screen, 0, BottomLine.Row, PleaseWaitStep.TextColor, notice);
        }
    }

    // A blank box for text of the camp's own, on the canvas and shown over the text grid (SharedMenuRegions). A camp with no font has
    // no canvas text and writes on the grid.
    private void ClearText(MonoGameTextScreen screen, int column, int row, int width, int height)
    {
        if (menuText is null)
        {
            screen.ClearArea(column, row, width, height);
            return;
        }
        CanvasText.ClearRect(canvas, column, row, column + width - 1, row + height - 1);
        textRegions.Add((column * CanvasText.CellSize, row * CanvasText.CellSize, width * CanvasText.CellSize,
            height * CanvasText.CellSize, false));
    }

    // Text in a box ClearText has blanked, cut off at the frame's edge.
    private void WriteText(MonoGameTextScreen screen, int column, int row, byte color, string value)
    {
        var shown = Truncate(value, (column == 0 ? BottomLine.Width : BottomLine.Width - 1) - column);
        if (menuText is null)
        {
            screen.Write(column, row, color, 0, shown);
            return;
        }
        menuText.DisplayString(canvas, column, row, color, 0, shown);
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
        ClearText(screen, 17, 15, 22, 1);
        WriteText(
            screen,
            17,
            15,
            10,
            mapPositionAndTime is null
                ? session.PositionAndTime
                : mapPositionAndTime() ?? string.Empty);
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

    // The menus on row 24 are the shared ones; the save's message is written over them.
    private void DrawBottomLine(MonoGameTextScreen screen)
    {
        if (session!.SaveMessage is { } saveMessage)
        {
            // textrend.pas:465-473 DisplayAndPause(Yellow, Black, msg):
            // row 24 blanked, then the message, until a key.
            ClearText(screen, 0, BottomLine.Row, BottomLine.Width, 1);
            WriteText(screen, 0, BottomLine.Row, 14, saveMessage);
        }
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
