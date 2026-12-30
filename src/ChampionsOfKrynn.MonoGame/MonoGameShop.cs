using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Shop;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;
using ModernGoldBox.MonoGame;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// Draws and drives a shop (shop.pas:ShopMainMenu) or a temple
/// (temple.pas:TempleMainMenu): the frames, the scene and the party on the
/// text grid, and the session's text on the canvas over them.
/// </summary>
public sealed class MonoGameShop : IDisposable
{
    private readonly MonoGameFrameRenderer frameRenderer;
    private readonly InputEdgeTracker<Keys> input = new(MenuKeys.Repeats);
    private ShopScreenSession? session;
    private BaseItemCatalog? baseItems;
    private (int First, int Second, int Third) topJunctions;
    private readonly IndexedCanvas canvas;
    private readonly CanvasText text;
    private readonly CharacterViewCanvas viewCanvas;
    private readonly CanvasPointer pointer = new();

    /// <param name="menuCanvas">The canvas the shared menus draw into.</param>
    /// <param name="menuText">Its font.</param>
    public MonoGameShop(DaxPicture? borderSymbols = null, IndexedCanvas? menuCanvas = null, CanvasText? menuText = null)
    {
        frameRenderer = new(borderSymbols);
        canvas = menuCanvas ?? new IndexedCanvas(MonoGameTextScreen.Width, MonoGameTextScreen.Height);
        // A game started without its font draws blank glyphs.
        text = menuText ?? new CanvasText(new byte[CanvasText.GlyphCount * CanvasText.CellSize]);
        viewCanvas = new CharacterViewCanvas(
            canvas,
            text,
            () => session?.CharacterView,
            () => session?.CharacterView is not null,
            () => session?.ViewAnswered());
    }

    /// <summary>The parts of the canvas (pixels) to show over the text grid.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> SharedMenuRegions =>
        session is null ? []
        : session.Layer == ShopLayer.View ? viewCanvas.Regions()
        : [(0, 0, canvas.Width, canvas.Height, true)];

    public bool Started => session is not null;

    public bool ExitRequested => session?.ExitRequested == true;

    public bool IsTemple => session?.IsTemple == true;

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
        Begin(new(party, stock, priceLevel, catalog, new SystemRandom(), gameDelay), catalog, keyboard, topJunctions);
    }

    /// <summary>Starts a temple (temple.pas:TempleMainMenu).</summary>
    public void StartTemple(
        Party party,
        BaseItemCatalog catalog,
        KeyboardState keyboard,
        (int First, int Second, int Third) topJunctions = default,
        byte gameDelay = 0)
    {
        Begin(ShopScreenSession.ForTemple(party, catalog, new SystemRandom(), gameDelay), catalog, keyboard, topJunctions);
    }

    public void Reset()
    {
        session = null;
        input.Reset([]);
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard,
        MouseState mouse = default,
        (int X, int Y, int Width, int Height) frame = default)
    {
        var click = pointer.Click(mouse, frame);
        viewCanvas.TrackPointer(mouse);
        input.Update(keyboard.GetPressedKeys());
        if (session is null)
        {
            return;
        }

        var elapsedSeconds = gameTime.ElapsedGameTime.TotalSeconds;
        if (session.CharacterView is not null)
        {
            viewCanvas.Update(input.IsPressed, mouse, frame, elapsedSeconds);
            return;
        }
        if (click is { } cell)
        {
            session.PressClick(cell.Column, cell.Row);
        }
        else if (input.IsPressed(Keys.Back))
        {
            session.PressKey('\b');
        }
        else if (MenuKeys.Of(input.IsPressed) is { } key)
        {
            session.PressKey(key.Character, key.Extended);
        }
        session.Advance(elapsedSeconds * 1000);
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
        switch (session.Layer)
        {
            case ShopLayer.View when session.CharacterView is { } view:
                if (viewCanvas.Sync())
                {
                    MonoGameMainMenu.DrawCharacterView(spriteBatch, screen, view, frameRenderer, topJunctions);
                }
                break;
            case ShopLayer.Window:
                frameRenderer.DrawWindowFrame(
                    spriteBatch,
                    screen,
                    junction0: topJunctions.First,
                    junction1: topJunctions.Second,
                    junction2: topJunctions.Third);
                break;
            case ShopLayer.ServiceList:
                // temple.pas:HealMenu, line 381 (border.pas:DrawRowDivider).
                frameRenderer.DrawRowDivider(
                    spriteBatch,
                    screen,
                    topJunctions.First,
                    topJunctions.Second,
                    topJunctions.Third);
                break;
            default:
                drawSceneBackdrop(spriteBatch);
                MonoGamePresentationHelpers.DrawPartyRoster(
                    screen,
                    session.Party,
                    session.CurrentCharacter,
                    baseItems,
                    panelColumn: ShopScreenSession.PanelLeft);
                break;
        }
    }

    public void Dispose() => frameRenderer.Dispose();

    private void Begin(
        ShopScreenSession started,
        BaseItemCatalog catalog,
        KeyboardState keyboard,
        (int First, int Second, int Third) junctions)
    {
        baseItems = catalog;
        topJunctions = junctions;
        session = started;
        session.Open(text, canvas);
        input.Reset(keyboard.GetPressedKeys());
    }
}
