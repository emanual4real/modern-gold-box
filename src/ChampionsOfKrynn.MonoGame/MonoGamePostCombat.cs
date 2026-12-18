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

    public MonoGamePostCombat(
        DaxPicture? borderSymbols = null,
        Func<byte, DaxPicture>? pictureLoader = null)
    {
        frameRenderer = new(borderSymbols);
        this.pictureLoader = pictureLoader;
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
        byte gameDelay = 0)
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
            gameDelay: gameDelay);
        LoadPicture();
        viewToast.Reset();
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
        byte gameDelay = 0)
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
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()),
            [],
            []);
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
            gameDelay);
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
        if (session?.Mode is
            PostCombatScreenMode.TakeAmount or
            PostCombatScreenMode.View)
        {
            var before = session.Mode;
            session.Type(args.Character);
            if (session.Mode != before)
            {
                textInputChangedMode = true;
            }
        }
    }

    public void Update(GameTime gameTime, KeyboardState keyboard)
    {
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

    public void Draw(SpriteBatch spriteBatch, MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
        switch (session.Mode)
        {
            case PostCombatScreenMode.View when
                session.CharacterView is { } view:
                MonoGameMainMenu.DrawCharacterView(
                    spriteBatch,
                    screen,
                    view,
                    frameRenderer,
                    session.Party,
                    characterViewConfirmation,
                    baseItems,
                    topJunctions);
                viewToast.Draw(screen, MenuColor);
                return;
            case PostCombatScreenMode.NpcShare:
                DrawNpcShare(spriteBatch, screen, session);
                break;
            case PostCombatScreenMode.Summary:
                DrawSummary(spriteBatch, screen, session);
                break;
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
        var row = 5;
        foreach (var notice in post.NpcShareMessages)
        {
            var lineRow = row;
            foreach (var line in Wrap(notice, 30))
            {
                if (lineRow > 22)
                {
                    break;
                }
                screen.Write(5, lineRow++, MessageColor, 0, line);
            }
            row += 2;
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

    /// <summary>money.pas:TakeMoneyMenu, lines 475-497.</summary>
    private void DrawTakeMoney(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        PostCombatScreenSession post)
    {
        DrawWindowFrame(spriteBatch, screen);
        var rows = post.CoinRows;
        for (var index = 0; index < rows.Count; index++)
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
             index < rows.Count &&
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
        var row = 17;
        foreach (var line in Wrap(post.LeaveNotice, 38).Take(3))
        {
            screen.Write(1, row++, MessageColor, 0, line);
        }
        foreach (var line in Wrap(post.LeaveQuestion, 38).Take(2))
        {
            screen.Write(1, row++, 15, 0, line);
        }
    }

    private static void DrawBottomLine(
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

    private static IEnumerable<string> Wrap(string text, int width)
    {
        var line = string.Empty;
        foreach (var word in text.Split(
                     ' ',
                     StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > width)
            {
                yield return line;
                line = string.Empty;
            }
            line = line.Length == 0 ? word : line + " " + word;
        }
        if (line.Length > 0)
        {
            yield return line;
        }
    }

    private static string Truncate(string value, int maximum) =>
        value.Length <= maximum ? value : value[..maximum];
}
