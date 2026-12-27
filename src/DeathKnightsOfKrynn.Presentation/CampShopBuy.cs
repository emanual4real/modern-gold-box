using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>shop.pas:ShopBuyMenu (108-161), ShopBuyItemSelection (42-83) and DisplayShopMoney (24-33): the list of what the shop sells, bought until Escape.</summary>
public sealed partial class CampMenu
{
    public const string ItemsQuery = "items : ";
    public const string BuyWord = "Buy";
    private const int ListWidth = 30;

    private int buyIndex;
    private int buyTop;

    // shop.pas:24-33: the character's steel and the pool's, right-aligned in ten columns, on rows 20 and 21.
    private void DisplayShopMoney(IndexedCanvas canvas)
    {
        text.DisplayString(canvas, 1, 20, White, 0, ShopRules.GoldLabel + state.Current!.Money.Steel.ToString().PadLeft(10));
        text.DisplayString(canvas, 1, 21, White, 0, ShopRules.PoolLabel + state.PooledMoney.Steel.ToString().PadLeft(10));
    }

    // shop.pas:48-83: each row is the item's name with its price right-aligned in 30 columns.
    private List<VerticalMenuRow> ShopRows()
    {
        var level = state.PriceLevel;
        return state.TreasureItems.Select(item =>
        {
            var price = ShopRules.Price(item.Value, item.Quantity, level).ToString();
            var name = NameOf(item);
            name = name.Length + price.Length > ListWidth ? name[..(ListWidth - price.Length)] : name;
            return new VerticalMenuRow(name + new string(' ', ListWidth - name.Length - price.Length) + price, false);
        }).ToList();
    }

    private IEnumerable<bool> BuyFlow(IndexedCanvas canvas)
    {
        buyIndex = 0;
        buyTop = 0;
        while (true)
        {
            frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
            DisplayShopMoney(canvas);
            var rows = ShopRows();
            coinResult = -1;
            if (rows.Count == 0)
            {
                yield break;
            }
            menu.Menu.EnableChoices(0);
            menu.Menu.SelectedChoice = 1;
            mode = Mode.Coin;
            if (vertical.Open(canvas, ItemsQuery, BuyWord, rows, 1, 1, 38, 18, true, 0, buyTop, buyIndex, true) is null)
            {
                yield return true;
            }
            if (coinResult < 0 || coinResult >= rows.Count)
            {
                yield break;
            }
            buyIndex = vertical.Index;
            buyTop = vertical.Top;
            var item = state.TreasureItems[coinResult];
            var character = state.Current!;
            var pool = Pool();
            var result = ShopRules.Buy(character, pool, item, state.PriceLevel, state.BaseItems!, state.PartyMoveModifier);
            switch (result)
            {
                case BuyResult.Overloaded:
                    BeginBottomLine(canvas, ItemsScreen.Overloaded);
                    break;
                case BuyResult.NotEnoughMoney:
                    BeginBottomLine(canvas, ShopRules.NotEnoughMoneyText);
                    break;
                default:
                    state.Current = character;
                    StorePool(pool);
                    BeginBottomLine(canvas, character.Identity.Name + (item.Quantity > 0 ? ShopRules.BuysText : ShopRules.BuysAText) + NameOf(item));
                    break;
            }
            yield return true;
        }
    }
}
