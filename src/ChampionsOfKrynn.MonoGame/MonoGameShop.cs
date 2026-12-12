using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Shop;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Engine;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// Draws and drives a shop (shop.pas:ShopMainMenu) over the scripted
/// scene's view frame.
/// </summary>
public sealed class MonoGameShop : IDisposable
{
    private const byte QueryColor = 13;
    private const byte MenuColor = 10;
    private const byte HighlightColor = 15;
    private const byte MessageColor = 10;

    private readonly MonoGameFrameRenderer frameRenderer;
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly TextRevealState characterViewConfirmation =
        new(60);
    private readonly MonoGameStatusToast viewToast = new();
    private ShopScreenSession? session;
    private BaseItemCatalog? baseItems;
    private (int First, int Second, int Third) topJunctions;

    public MonoGameShop(DaxPicture? borderSymbols = null)
    {
        frameRenderer = new(borderSymbols);
    }

    public bool Started => session is not null;

    public bool ExitRequested => session?.ExitRequested == true;

    public Money Pool => session?.Pool ?? Money.Empty;

    public void Start(
        Party party,
        IReadOnlyList<Item> stock,
        ushort priceLevel,
        BaseItemCatalog catalog,
        KeyboardState keyboard,
        (int First, int Second, int Third) topJunctions = default,
        byte gameDelay = 0)
    {
        baseItems = catalog;
        this.topJunctions = topJunctions;
        session = new(
            party,
            stock,
            priceLevel,
            catalog,
            new SystemRandom(),
            gameDelay);
        viewToast.Reset();
        input.Reset(keyboard.GetPressedKeys());
    }

    public void Reset()
    {
        session = null;
        input.Reset([]);
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        if (session?.Mode is
            ShopScreenMode.TakeAmount or
            ShopScreenMode.View)
        {
            session.Type(args.Character);
        }
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard)
    {
        input.Update(keyboard.GetPressedKeys());
        if (session is null)
        {
            return;
        }

        // The character view's messages (e.g. from Items) show as a
        // bottom-line toast, as on the main menu's View.
        viewToast.Update(
            session.CharacterView?.Status ?? string.Empty,
            gameTime.ElapsedGameTime.TotalSeconds);

        // charhlp.pas:PrintBottomLine: no input until the message's
        // game-speed pause ends and the bottom line clears.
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
            (ShopScreenMode.View or ShopScreenMode.TakeAmount))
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
        if (input.IsPressed(Keys.Back))
        {
            session.Backspace();
        }
        if (input.IsPressed(Keys.Enter) ||
            (session.Mode == ShopScreenMode.View &&
             input.IsPressed(Keys.Space)))
        {
            session.Activate();
        }
        if (input.IsPressed(Keys.Escape))
        {
            session.Cancel();
        }
    }

    /// <param name="drawSceneBackdrop">
    /// Draws the view frame and the scene picture, as
    /// charhlp.pas:DisplayNoncombatInterface does for SHOP_TEMPLE.
    /// </param>
    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        Action<SpriteBatch> drawSceneBackdrop)
    {
        ArgumentNullException.ThrowIfNull(drawSceneBackdrop);
        if (session is null)
        {
            return;
        }

        screen.Clear();
        switch (session.Mode)
        {
            case ShopScreenMode.View when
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
            case ShopScreenMode.Buy:
                DrawBuyList(spriteBatch, screen, session);
                break;
            case ShopScreenMode.TakeCoin:
            case ShopScreenMode.TakeAmount:
                DrawTakeMoney(spriteBatch, screen, session);
                break;
            case ShopScreenMode.Appraise:
            case ShopScreenMode.AppraiseAction:
                DrawAppraisal(spriteBatch, screen, session);
                break;
            default:
                drawSceneBackdrop(spriteBatch);
                MonoGamePresentationHelpers.DrawPartyRoster(
                    screen,
                    session.Party,
                    session.CurrentCharacter,
                    baseItems,
                    panelColumn: 17);
                if (session.Mode == ShopScreenMode.ConfirmLeave)
                {
                    DrawLeaveConfirmation(screen, session);
                }
                break;
        }

        DrawBottomLine(screen, session);
    }

    public void Dispose() => frameRenderer.Dispose();

    /// <summary>shop.pas:ShopBuyItemSelection, lines 89-91.</summary>
    private void DrawBuyList(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ShopScreenSession shop)
    {
        DrawWindowFrame(spriteBatch, screen);
        var rows = shop.BuyRows;
        const int firstRow = 1;
        const int visibleRows = 22;
        var top = Math.Max(
            0,
            Math.Min(
                shop.BuySelection - visibleRows + 1,
                rows.Count - visibleRows));
        for (var index = top;
             index < rows.Count && index - top < visibleRows;
             index++)
        {
            var active = index == shop.BuySelection;
            screen.Write(
                1,
                firstRow + index - top,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                rows[index]);
        }
    }

    /// <summary>money.pas:TakeMoneyMenu, lines 497-512.</summary>
    private void DrawTakeMoney(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ShopScreenSession shop)
    {
        DrawWindowFrame(spriteBatch, screen);
        var rows = shop.CoinRows;
        for (var index = 0; index < rows.Count; index++)
        {
            var active = shop.Mode == ShopScreenMode.TakeCoin &&
                index == shop.CoinSelection;
            screen.Write(
                2,
                2 + index,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                Truncate(rows[index], 14));
        }
    }

    /// <summary>money.pas:AppraiseMenu, lines 777-797.</summary>
    private void DrawAppraisal(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ShopScreenSession shop)
    {
        DrawWindowFrame(spriteBatch, screen);
        if (shop.CurrentCharacter is { } current)
        {
            screen.Write(
                1,
                1,
                11,
                0,
                Truncate(current.Identity.Name, 38));
        }
        screen.Write(
            1,
            7,
            15,
            0,
            "You have a fine collection of:");
        var lines = shop.CollectionLines;
        for (var index = 0; index < lines.Count; index++)
        {
            screen.Write(1, 9 + index, 15, 0, lines[index]);
        }
        if (shop.Mode == ShopScreenMode.AppraiseAction)
        {
            screen.Write(1, 12, 15, 0, Truncate(shop.OfferText, 38));
        }
    }

    /// <summary>shop.pas:ShopMainMenu, lines 245-249.</summary>
    private static void DrawLeaveConfirmation(
        MonoGameTextScreen screen,
        ShopScreenSession shop)
    {
        var row = 17;
        foreach (var line in Wrap(shop.LeaveNotice, 38).Take(3))
        {
            screen.Write(1, row++, MessageColor, 0, line);
        }
        foreach (var line in Wrap(shop.LeaveQuestion, 38).Take(2))
        {
            screen.Write(1, row++, 15, 0, line);
        }
    }

    private static void DrawBottomLine(
        MonoGameTextScreen screen,
        ShopScreenSession shop)
    {
        if (shop.Message is { } message)
        {
            // charhlp.pas:PrintBottomLine: light green on row 24.
            screen.Write(0, 24, MessageColor, 0, Truncate(message, 40));
            return;
        }
        if (shop.Mode == ShopScreenMode.TakeAmount)
        {
            // money.pas:InputNumberMax, lines 229-257: the query in the
            // prompt color, then the digits typed so far in white, with no
            // cursor.
            var prompt = Truncate(shop.AmountPrompt, 34);
            screen.Write(0, 24, MessageColor, 0, prompt);
            screen.Write(
                prompt.Length,
                24,
                15,
                0,
                Truncate(shop.AmountText, 40 - prompt.Length));
            return;
        }
        var query = shop.Mode switch
        {
            ShopScreenMode.Buy => "Items: ",
            ShopScreenMode.TakeCoin => "Select type of coin ",
            ShopScreenMode.Appraise => "Appraise : ",
            ShopScreenMode.AppraiseAction => "You can : ",
            _ => string.Empty,
        };
        if (query.Length > 0)
        {
            screen.Write(0, 24, QueryColor, 0, query);
        }
        MonoGamePresentationHelpers.DrawHorizontalOptions(
            screen,
            shop.CurrentOptions,
            shop.CurrentOptionSelection,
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
