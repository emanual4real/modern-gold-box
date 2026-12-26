using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Combat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// Draws and drives the screens after a battle (postcbt.pas:PostCombat):
/// the NPCs' share notices, the summary, and the loot menu over the
/// treasure picture.
/// </summary>
public sealed class MonoGamePostCombat : IDisposable
{
    // charhlp.pas:DisplayNoncombatInterface, line 1556: the loot screen
    // shows PIC 60.
    private const byte LootPictureId = 60;
    private const byte QueryColor = 13;
    private const byte MenuColor = 10;
    private const byte MessageColor = 10;

    private readonly MonoGameFrameRenderer frameRenderer;
    private readonly Func<byte, DaxPicture>? pictureLoader;
    private readonly InputEdgeTracker<Keys> input = new();
    private bool textInputChangedMode;
    private readonly TextRevealState characterViewConfirmation =
        new(60);
    private readonly MonoGameStatusToast viewToast = new();
    private PostCombatScreenSession? session;
    private BaseItemCatalog? baseItems;
    private (int First, int Second, int Third) topJunctions;
    private DaxPicture? pictureSource;
    private Texture2D? pictureTexture;
    private long pictureStartedAt;

    private readonly IndexedCanvas canvas;
    private readonly PostCombatCanvasMenus? menus;
    private readonly CharacterViewCanvas? viewCanvas;
    private readonly CanvasPointer pointer = new();
    // True while the character view's own menu is up on the canvas, which then takes the letter keys.
    private bool viewMenuUp;

    /// <param name="menuCanvas">The canvas the shared menus draw into.</param>
    /// <param name="menuText">Its font; without one the menus stay on the text grid and take no mouse.</param>
    public MonoGamePostCombat(
        DaxPicture? borderSymbols = null,
        Func<byte, DaxPicture>? pictureLoader = null,
        IndexedCanvas? menuCanvas = null,
        CanvasText? menuText = null)
    {
        frameRenderer = new(borderSymbols);
        this.pictureLoader = pictureLoader;
        canvas = menuCanvas ?? new IndexedCanvas(MonoGameTextScreen.Width, MonoGameTextScreen.Height);
        if (menuText is null)
        {
            return;
        }
        menus = new PostCombatCanvasMenus(menuText);
        viewCanvas = new CharacterViewCanvas(
            canvas,
            menuText,
            InterfaceState.Loot,
            () => session?.CharacterView,
            () => session?.Mode == PostCombatScreenMode.View,
            () => characterViewConfirmation.Complete,
            () => session?.Activate(),
            () => session?.Cancel());
    }

    /// <summary>The parts of the canvas (pixels) to show over the text grid.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> SharedMenuRegions
    {
        get
        {
            var cell = CanvasText.CellSize;
            if (session is null || menus is null)
            {
                return [];
            }
            if (session.Mode == PostCombatScreenMode.View)
            {
                return viewCanvas!.Regions(viewToast.IsShowing);
            }
            List<(int X, int Y, int Width, int Height, bool Transparent)> regions = [];
            if (menus.ListWindow is { } window)
            {
                regions.Add((window.Left * cell, window.Top * cell, (window.Right - window.Left + 1) * cell,
                    (window.Bottom - window.Top + 1) * cell, false));
            }
            if (menus.Active)
            {
                regions.Add((0, 24 * cell, canvas.Width, cell, false));
            }
            return regions;
        }
    }

    public bool Started => session is not null;

    public bool ReturnRequested =>
        session?.ReturnRequested == true;

    public CombatOutcome Outcome =>
        session?.Resolution.Outcome ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public ushort SourceCombatResult =>
        session?.SourceCombatResult ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public ushort MonstersDefeated =>
        session?.MonstersDefeated ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public bool BankFlagRaised =>
        session?.BankFlagRaised ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public void Start(
        Party party,
        CombatEncounterResult combat,
        IReadOnlyList<CombatantState> combatants,
        KeyboardState keyboard,
        bool reviveZone,
        bool duel,
        bool suppressLootItems = false,
        BaseItemCatalog? itemCatalog = null,
        bool withholdExperience = false,
        PostCombatLoot? pendingTreasure = null,
        (int First, int Second, int Third) topJunctions = default,
        byte gameDelay = 0,
        Krynn.Core.Moons.IRobeMoonSource? moon = null)
    {
        baseItems = itemCatalog;
        this.topJunctions = topJunctions;
        session = new(
            party,
            combat,
            combatants,
            duel: duel,
            reviveZone: reviveZone,
            suppressLootItems: suppressLootItems,
            itemCatalog: itemCatalog,
            withholdExperience: withholdExperience,
            pendingTreasure: pendingTreasure,
            gameDelay: gameDelay,
            moon: moon);
        LoadPicture();
        viewToast.Reset();
        menus?.Reset();
        viewMenuUp = false;
        input.Reset(keyboard.GetPressedKeys());
    }

    /// <summary>
    /// Runs the post-combat treasure and summary for a COMBAT with no
    /// monsters, as eclvm.pas:EclCombat does at lines 954-966: no fight is
    /// shown and the party alone is settled.
    /// </summary>
    public void StartWithoutFight(
        Party party,
        KeyboardState keyboard,
        bool reviveZone,
        bool suppressLootItems = false,
        BaseItemCatalog? itemCatalog = null,
        bool withholdExperience = false,
        PostCombatLoot? pendingTreasure = null,
        (int First, int Second, int Third) topJunctions = default,
        byte gameDelay = 0,
        Krynn.Core.Moons.IRobeMoonSource? moon = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        var combatants = party.Members
            .Select((member, index) => new CombatantState(
                member,
                CombatSide.Player,
                new(1, 1 + index),
                isPartyMember: true))
            .ToArray();
        var result = new CombatEncounterResult(
            new CombatEndResult(
                CombatOutcome.PlayerVictory,
                0,
                combatants.Length,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()));
        Start(
            party,
            result,
            combatants,
            keyboard,
            reviveZone,
            duel: false,
            suppressLootItems,
            itemCatalog,
            withholdExperience,
            pendingTreasure,
            topJunctions,
            gameDelay,
            moon);
    }

    public void Reset()
    {
        session = null;
        pictureSource = null;
        pictureTexture?.Dispose();
        pictureTexture = null;
        input.Reset([]);
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        if (session?.Mode == PostCombatScreenMode.TakeAmount ||
            (session?.Mode == PostCombatScreenMode.View &&
             (!viewMenuUp || session.CharacterView?.AcceptsTextInput == true)))
        {
            var before = session.Mode;
            session.Type(args.Character);
            if (session.Mode != before)
            {
                textInputChangedMode = true;
            }
        }
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard,
        MouseState mouse = default,
        (int X, int Y, int Width, int Height) frame = default)
    {
        var click = pointer.Click(mouse, frame);
        viewCanvas?.TrackPointer(mouse);
        if (textInputChangedMode)
        {
            // A typed hotkey (e.g. View's E for Exit) already ran and
            // changed the menu; its key must not also run the new
            // menu's hotkey on this frame.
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

        viewToast.Update(
            session.CharacterView?.Status ?? string.Empty,
            gameTime.ElapsedGameTime.TotalSeconds);

        // charhlp.pas:PrintBottomLine: no input until the message's
        // game-speed pause ends.
        if (session.ShowingMessage)
        {
            session.AdvanceMessage(
                gameTime.ElapsedGameTime.TotalSeconds);
            return;
        }

        if (session.CharacterView is { } characterView &&
            characterView.Mode == CharacterViewMode.Confirmation &&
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

        // textrend.pas:DisplayAndPause (line 471): any key ends the
        // destroyed-party message.
        if (session.Mode == PostCombatScreenMode.PartyDestroyed)
        {
            if (input.AnyPressed || click is not null)
            {
                session.PressAnyKey();
            }
            return;
        }

        if (UpdateSharedMenus(session, mouse, frame, click))
        {
            return;
        }

        if (session.Mode is not
            (PostCombatScreenMode.View or PostCombatScreenMode.TakeAmount))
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
        }
        if (input.IsPressed(Keys.Left))
        {
            session.MoveSelection(-1);
        }
        if (input.IsPressed(Keys.Right))
        {
            session.MoveSelection(1);
        }
        if (input.IsPressed(Keys.Up))
        {
            session.MoveVertical(-1);
        }
        if (input.IsPressed(Keys.Down))
        {
            session.MoveVertical(1);
        }
        if (input.IsPressed(Keys.PageDown))
        {
            session.TurnItemPage(down: true);
        }
        if (input.IsPressed(Keys.PageUp))
        {
            session.TurnItemPage(down: false);
        }
        if (input.IsPressed(Keys.Back))
        {
            session.Backspace();
        }
        if (input.IsPressed(Keys.Enter) ||
            (session.Mode == PostCombatScreenMode.View &&
             input.IsPressed(Keys.Space)))
        {
            session.Activate();
        }
        else if (input.IsPressed(Keys.Escape))
        {
            session.Cancel();
        }
    }

    // One frame of input for the shared menu that is up; false when the mode has none.
    private bool UpdateSharedMenus(
        PostCombatScreenSession post, MouseState mouse, (int X, int Y, int Width, int Height) frame, (int Column, int Row)? click)
    {
        viewMenuUp = false;
        if (menus is null)
        {
            return false;
        }
        if (post.Mode == PostCombatScreenMode.View)
        {
            menus.Reset();
            viewMenuUp = viewCanvas!.Sync();
            if (viewMenuUp)
            {
                viewCanvas.Update(input.IsPressed, mouse, frame.X, frame.Y, frame.Width, frame.Height);
            }
            return viewMenuUp;
        }
        viewCanvas!.Forget();
        if (!menus.Sync(post, canvas))
        {
            return false;
        }
        if (click is { } cell)
        {
            menus.PressClick(post, canvas, cell.Column, cell.Row);
        }
        else if (SharedMenuKeys.Of(input.IsPressed) is { } key)
        {
            menus.PressKey(post, canvas, key.Character, key.Extended);
        }
        return true;
    }

    public void Draw(SpriteBatch spriteBatch, MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
        menus?.Sync(session, canvas);
        switch (session.Mode)
        {
            case PostCombatScreenMode.View when
                session.CharacterView is { } view:
                if (viewCanvas is not null)
                {
                    viewCanvas.Sync();
                    MonoGameMainMenu.DrawCharacterView(
                        spriteBatch,
                        screen,
                        view,
                        viewCanvas,
                        frameRenderer,
                        session.Party,
                        characterViewConfirmation,
                        baseItems,
                        topJunctions);
                }
                else
                {
                    MonoGameMainMenu.DrawCharacterView(
                        spriteBatch,
                        screen,
                        view,
                        frameRenderer,
                        session.Party,
                        characterViewConfirmation,
                        baseItems,
                        topJunctions);
                }
                viewToast.Draw(screen, MenuColor);
                return;
            case PostCombatScreenMode.NpcShare:
                DrawNpcShare(spriteBatch, screen, session);
                break;
            case PostCombatScreenMode.Summary:
                DrawSummary(spriteBatch, screen, session);
                break;
            case PostCombatScreenMode.PartyDestroyed:
                DrawPartyDestroyed(spriteBatch, screen, session);
                return;
            case PostCombatScreenMode.TakeCoin:
            case PostCombatScreenMode.TakeAmount:
                DrawTakeMoney(spriteBatch, screen, session);
                break;
            case PostCombatScreenMode.TakeItem:
                DrawItemList(spriteBatch, screen, session);
                break;
            default:
                DrawLootInterface(spriteBatch, screen, session);
                if (session.Mode == PostCombatScreenMode.ConfirmLeave)
                {
                    DrawLeaveConfirmation(screen, session);
                }
                DrawCastMessage(screen, session);
                break;
        }

        DrawBottomLine(screen, session);
    }

    public void Dispose()
    {
        pictureTexture?.Dispose();
        pictureTexture = null;
        frameRenderer.Dispose();
    }

    /// <summary>postcbt.pas:NpcTreasureShare, lines 597-612.</summary>
    private void DrawNpcShare(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        DrawWindowFrame(spriteBatch, screen);
        // Lines 599-609: each notice clears the window from its own row,
        // 5 + 2 per notice, and is printed there by DisplayMessageWindow.
        var row = 0;
        var cursor = new TextWindowCursor();
        foreach (var notice in post.NpcShareMessages)
        {
            WriteRuns(
                screen,
                TextWindowFlow.Flow(
                    notice, 5, row + 5, 34, 22, clearFirst: true, cursor),
                MessageColor);
            row += 2;
        }
    }

    /// <summary>postcbt.pas:PostCombat, lines 686-691.</summary>
    private void DrawPartyDestroyed(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        DrawWindowFrame(spriteBatch, screen);
        // Lines 687-690 set the cursor to 2,6, which the clearing
        // DisplayMessageWindow moves back to the window's top left.
        var cursor = new TextWindowCursor { Column = 2, Row = 6 };
        WriteRuns(
            screen,
            TextWindowFlow.Flow(
                PostCombatScreenSession.PartyDestroyedMessage,
                2, 5, 37, 22, clearFirst: true, cursor),
            MessageColor);
        if (post.Message is { } message)
        {
            screen.Write(0, 24, MessageColor, 0, Truncate(message, 40));
            return;
        }
        // textrend.pas:DisplayAndPause, lines 469-470: light magenta at
        // column 0 of the prompt row.
        screen.Write(0, 24, QueryColor, 0, PostCombatScreenSession.AnyKeyPrompt);
    }

    private static void WriteRuns(
        MonoGameTextScreen screen,
        IEnumerable<TextWindowRun> runs,
        byte color)
    {
        foreach (var run in runs)
        {
            if (run.Row > 24)
            {
                continue;
            }
            screen.Write(run.Column, run.Row, color, 0, run.Text);
        }
    }

    /// <summary>postcbt.pas:PostCombatSummary, lines 288-326.</summary>
    private void DrawSummary(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        DrawWindowFrame(spriteBatch, screen);
        foreach (var (row, text) in post.SummaryLines)
        {
            screen.Write(1, row, MessageColor, 0, Truncate(text, 38));
        }
    }

    /// <summary>
    /// charhlp.pas:DisplayNoncombatInterface, lines 1554-1558: the view
    /// frame, PIC 60 and the party.
    /// </summary>
    private void DrawLootInterface(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        frameRenderer.DrawViewFrame(
            spriteBatch,
            screen,
            topJunctions.First,
            topJunctions.Second,
            topJunctions.Third);
        DrawLootPicture(spriteBatch);
        MonoGamePresentationHelpers.DrawPartyRoster(
            screen,
            post.Party,
            post.CurrentCharacter,
            baseItems,
            panelColumn: 17);
    }

    /// <summary>
    /// magic.pas:PrintCastSpellMsg, lines 2611-2618, outside combat: the
    /// message window (1,18)-(38,22) is cleared, the caster's name goes at
    /// (1,19) with "casts" or "miscasts" after it in light green, and the
    /// spell's name at (1,20). A spell's creature message puts its text at
    /// (1,20). The same layout as the camp's cast messages.
    /// </summary>
    private static void DrawCastMessage(
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        if (post.CastMessage is not { } message)
        {
            return;
        }
        screen.ClearArea(1, 18, 38, 5);
        screen.Write(
            1,
            19,
            CreatureNameColor.ForName(post.Party.Members, message.Character),
            0,
            message.Character);
        if (message.Cast)
        {
            screen.Write(
                message.Character.Length + 2,
                19,
                MessageColor,
                0,
                message.Detail);
            screen.Write(1, 20, MessageColor, 0, message.Spell);
        }
        else
        {
            screen.Write(
                1,
                20,
                MessageColor,
                0,
                Truncate(message.Detail, 38));
        }
    }

    /// <summary>money.pas:TakeMoneyMenu, lines 475-497.</summary>
    private void DrawTakeMoney(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        DrawWindowFrame(spriteBatch, screen);
        var rows = post.CoinRows;
        for (var index = 0; menus?.ListShown != true && index < rows.Count; index++)
        {
            var active = post.Mode == PostCombatScreenMode.TakeCoin &&
                index == post.CoinSelection;
            screen.Write(
                2,
                2 + index,
                active ? (byte)0 : MenuColor,
                active ? (byte)15 : (byte)0,
                Truncate(rows[index], 14));
        }
    }

    /// <summary>
    /// postcbt.pas:LootTakeItemSelection, lines 347-356: MenuVertical's
    /// page (menucore.pas:DrawPage, lines 485-512) in the window 1,1 to
    /// 38,22, with the highlighted item trimmed of spaces and inverse
    /// (HighlightLine, lines 537-546).
    /// </summary>
    private void DrawItemList(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        DrawWindowFrame(spriteBatch, screen);
        var rows = post.ItemRows;
        const int left = 1;
        const int firstRow = 1;
        const int width = 38;
        var top = post.ItemFirstVisible;
        for (var index = top;
             menus?.ListShown != true && index < rows.Count &&
             index - top < PostCombatScreenSession.ItemWindowRows;
             index++)
        {
            var text = Truncate(rows[index], width);
            var row = firstRow + index - top;
            if (index != post.ItemSelection)
            {
                screen.Write(left, row, MenuColor, 0, text);
                continue;
            }
            var start = text.Length - text.TrimStart().Length;
            if (start > 0)
            {
                screen.Write(left, row, MenuColor, 0, text[..start]);
            }
            screen.Write(left + start, row, 0, 15, text.Trim());
        }
    }

    /// <summary>postcbt.pas:LootMenu, lines 499-502.</summary>
    private static void DrawLeaveConfirmation(
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        // The question is printed without clearing, so it goes on from
        // where the notice's text cursor stopped.
        var cursor = new TextWindowCursor();
        WriteRuns(
            screen,
            TextWindowFlow.Flow(
                post.LeaveNotice, 1, 17, 38, 22, clearFirst: true, cursor),
            MessageColor);
        WriteRuns(
            screen,
            TextWindowFlow.Flow(
                post.LeaveQuestion, 1, 17, 38, 22, clearFirst: false, cursor),
            15);
    }

    private void DrawBottomLine(
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        if (post.Message is { } message)
        {
            // charhlp.pas:PrintBottomLine: light green on row 24.
            screen.Write(0, 24, MessageColor, 0, Truncate(message, 40));
            return;
        }
        if (post.Mode == PostCombatScreenMode.TakeAmount)
        {
            // money.pas:InputNumberMax: the query, then the digits typed
            // so far in white, with no cursor.
            var prompt = Truncate(post.AmountPrompt, 34);
            screen.Write(0, 24, MessageColor, 0, prompt);
            screen.Write(
                prompt.Length,
                24,
                15,
                0,
                Truncate(post.AmountText, 40 - prompt.Length));
            return;
        }
        if (menus is not null)
        {
            // The shared menus draw their own bottom line.
            return;
        }
        var query = post.CurrentQuery;
        if (query.Length > 0)
        {
            screen.Write(0, 24, QueryColor, 0, query);
        }
        MonoGamePresentationHelpers.DrawHorizontalOptions(
            screen,
            post.CurrentOptions,
            post.CurrentOptionSelection,
            query.Length);
    }

    private void DrawWindowFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen) =>
        frameRenderer.DrawWindowFrame(
            spriteBatch,
            screen,
            junction0: topJunctions.First,
            junction1: topJunctions.Second,
            junction2: topJunctions.Third);

    private void LoadPicture()
    {
        pictureTexture?.Dispose();
        pictureTexture = null;
        pictureStartedAt = Environment.TickCount64;
        try
        {
            pictureSource = pictureLoader?.Invoke(LootPictureId);
        }
        catch (Exception exception) when (
            exception is IOException or InvalidDataException or
                FormatException or KeyNotFoundException or
                OverflowException or ArgumentException)
        {
            pictureSource = null;
            Console.Error.WriteLine(
                $"Could not load loot picture {LootPictureId}: " +
                exception.Message);
        }
    }

    private void DrawLootPicture(SpriteBatch spriteBatch)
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

    // As MonoGameCamp: each frame shows for its duration in 10 ms units.
    private int CurrentPictureFrame()
    {
        if (pictureSource is null ||
            pictureSource.Frames.Count < 2)
        {
            return 0;
        }

        var durations = pictureSource.FrameDurations;
        var count = pictureSource.Frames.Count;
        long Duration(int index) =>
            (durations is not null
                ? Math.Max(1, durations[index])
                : 10) * 10;
        long cycle = 0;
        for (var index = 0; index < count; index++)
        {
            cycle += Duration(index);
        }
        var elapsed =
            (Environment.TickCount64 - pictureStartedAt) % cycle;
        for (var index = 0; index < count; index++)
        {
            elapsed -= Duration(index);
            if (elapsed < 0)
            {
                return index;
            }
        }
        return 0;
    }

    private static string Truncate(string value, int maximum) =>
        value.Length <= maximum ? value : value[..maximum];
}
