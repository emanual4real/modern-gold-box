using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Shop;

/// <summary>
/// The menus of a <see cref="ShopScreenSession"/> on the shared widgets: the command rows (shop.pas:228, temple.pas:436, money.pas:804
/// and 829), the goods, coin and service lists (shop.pas:90, money.pas:498, temple.pas:386) and the Yes/No questions. The session keeps
/// the rules; View Character inside a shop is the shared character view's.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8), with DKK's party click and, in the
// shop's main menu, DKK's extended keys: only Up and Down change the character (viewchar.pas:1086-1108 sends others to the first member).
public sealed class ShopCanvasMenus(CanvasText text)
{
    /// <summary>The roster's columns and first row on the shop's main screen (charhlp.pas:DisplayParty).</summary>
    public const int PanelLeft = 17;

    public const int PanelRight = 38;
    public const int PanelTop = 4;

    private readonly ScreenMenus menus = new(text, InterfaceState.ShopTemple);

    public bool ListShown => menus.ListShown;

    public (int Left, int Top, int Right, int Bottom)? ListWindow => menus.ListWindow;

    public bool Active => menus.Active;

    public void Reset() => menus.Reset();

    /// <summary>Opens or redraws the menu of the session's mode; true when one of these menus takes the input.</summary>
    public bool Sync(ShopScreenSession shop, IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(shop);
        if (shop.ShowingMessage)
        {
            menus.Wait();
            return false;
        }
        if (Describe(shop) is not { } menu)
        {
            menus.Reset();
            return false;
        }
        menus.Sync(canvas, menu, shop.Party.Members.Count, CurrentIndex(shop));
        return true;
    }

    public void PressKey(ShopScreenSession shop, IndexedCanvas canvas, char key, bool extended)
    {
        if (menus.PressKey(canvas, key, extended) is { } answer)
        {
            Apply(shop, answer);
        }
    }

    public void PressClick(ShopScreenSession shop, IndexedCanvas canvas, int column, int row)
    {
        if (menus.PressClick(canvas, column, row) is { } answer)
        {
            Apply(shop, answer);
        }
    }

    private static void Apply(ShopScreenSession shop, ScreenMenuAnswer answer)
    {
        if (answer.Highlight >= 0 && shop.Mode is not (ShopScreenMode.Heal or ShopScreenMode.ConfirmLeave))
        {
            // The command row keeps its highlight when it is drawn again.
            shop.MoveSelection(answer.Highlight - shop.CurrentOptionSelection);
        }
        if (answer.PartyIndex >= 0)
        {
            shop.Party.TrySelectIndex(answer.PartyIndex);
        }
        else if (answer.ExtendedKey is 72 or 80)
        {
            shop.MoveVertical(answer.ExtendedKey == 72 ? -1 : 1);
        }
        else if (answer.ExtendedKey == ScreenMenuAnswer.Escape)
        {
            shop.Cancel();
        }
        else if (answer.Word >= 0 && answer.Word < shop.CurrentOptions.Count)
        {
            if (answer.Row >= 0 && answer.Row != ListIndex(shop))
            {
                shop.MoveVertical(answer.Row - ListIndex(shop));
            }
            shop.ActivateHotkey(shop.CurrentOptions[answer.Word][0]);
        }
    }

    private static int ListIndex(ShopScreenSession shop) => shop.Mode switch
    {
        ShopScreenMode.Buy => shop.BuySelection,
        ShopScreenMode.TakeCoin => shop.CoinSelection,
        ShopScreenMode.Heal => shop.Heal!.ListSelection,
        _ => 0,
    };

    private static int CurrentIndex(ShopScreenSession shop)
    {
        for (var index = 0; index < shop.Party.Members.Count; index++)
        {
            if (ReferenceEquals(shop.Party.Members[index], shop.CurrentCharacter))
            {
                return index;
            }
        }
        return -1;
    }

    private static ScreenMenu? Describe(ShopScreenSession shop)
    {
        var words = string.Join(' ', shop.CurrentOptions);
        ScreenMenu Row(string query) => new(ScreenMenuKind.Row, shop.Mode, query, words, shop.CurrentOptionSelection);
        return shop.Mode switch
        {
            ShopScreenMode.Menu => Row("") with
            {
                PartyPanel = (PanelLeft, PanelRight, PanelTop, PanelTop + shop.Party.Members.Count - 1),
            },
            ShopScreenMode.Appraise => Row("Appraise : "),
            ShopScreenMode.AppraiseAction => Row("You can : "),
            ShopScreenMode.ConfirmLeave => new(ScreenMenuKind.YesNo, shop.Mode, "", words, shop.LeaveSelection),
            // shop.pas:90-91.
            ShopScreenMode.Buy => new(ScreenMenuKind.List, shop.Mode, "Items: ", "Buy", shop.BuySelection)
            {
                Rows = shop.BuyRows,
                Window = (1, 1, 38, 22),
                WithExit = true,
            },
            // money.pas:498-499.
            ShopScreenMode.TakeCoin => new(ScreenMenuKind.List, shop.Mode, "Select type of coin ", "Select", shop.CoinSelection)
            {
                Rows = shop.CoinRows,
                Window = (2, 2, 15, 8),
                WithExit = true,
            },
            ShopScreenMode.Heal when shop.Heal is { } heal => heal.Mode switch
            {
                // temple.pas:386-387: "Heal Exit" are the caller's own words.
                Temple.TempleHealMode.List => new(ScreenMenuKind.List, heal.Mode, "", "Heal Exit", heal.ListSelection)
                {
                    Rows = heal.Rows,
                    Window = (2, 4, 38, 15),
                },
                Temple.TempleHealMode.ConfirmAnyway or Temple.TempleHealMode.ConfirmCost =>
                    new(ScreenMenuKind.YesNo, heal.Mode, heal.Query, "Yes No", heal.CurrentOptionSelection),
                _ => null,
            },
            _ => null,
        };
    }
}
