using ModernGoldBox.Core.Items;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The Items menu's town choices: viewchar.pas:SellItem (832-867) and IdentifyItem (869-905) in the shop and the temple, and Deposit
/// (viewchar.pas:480-505) in the vault.
/// </summary>
public sealed partial class CampMenu
{
    public const string SellOfferPrefix = "I'll give you ";
    public const string SteelPiecesFor = " steel pieces for your ";
    public const string DealQuery = "is it a deal? ";
    public const string SoldText = "sold!";
    public const string OverloadPoolText = "overloaded. money will be put in pool.";
    public const string IdentifyOfferText = "for 100 steel pieces i'll identify your ";
    public const string IdentifyNoNewsText = "i cannot tell anything new about your ";
    public const string IdentifyKindText = "it looks like some sort of ";
    public const string NotEnoughMoneyText = "not enough money.";

    // TextRend.DisplayMessageWindow(1, 21, 38, 22, Yellow, Black, True, text), with the pause that PauseOnly follows it by when asked.
    private bool ShowYellow(IndexedCanvas canvas, string message, bool wait)
    {
        new MessageWindow(text).Print(canvas, 1, 21, 38, 22, Yellow, 0, true, message);
        if (!wait)
        {
            return false;
        }
        pause.TextDelay = state.TextDelay;
        pause.PauseOnly();
        mode = Mode.Pause;
        return true;
    }

    private string NameOf(Item item) => ItemNames.Build(item, false, DetectMagic());

    // viewchar.pas:832-867: half the item's value (times the quantity), for a yes to "is it a deal?".
    private IEnumerable<bool> SellFlow(IndexedCanvas canvas, Item item)
    {
        var price = ItemServiceRules.SalePrice(item.Value, item.Quantity);
        ShowYellow(canvas, SellOfferPrefix + price + SteelPiecesFor + NameOf(item), false);
        menu.OpenYesNo(canvas, DealQuery, 0);
        mode = Mode.Question;
        yield return true;
        if (questionYes)
        {
            BeginBottomLine(canvas, SoldText);
            yield return true;
            var character = state.Current!;
            character.Items = [.. character.Items.Where(other => !ReferenceEquals(other, item))];
            var pool = new MoneyPool();
            (pool.Coins[0], pool.Coins[1], pool.Coins[2]) = state.PooledMoney;
            var overflowed = MoneyRules.GiveSteel(character, pool, price);
            state.PooledMoney = ((int)pool.Coins[0], (int)pool.Coins[1], (int)pool.Coins[2]);
            if (overflowed)
            {
                BeginBottomLine(canvas, OverloadPoolText);
                yield return true;
            }
            state.Current = character;
        }
        DkkFrames.ClearBox(canvas, 1, 21, 38, 22);
    }

    // viewchar.pas:869-905: 100 steel from the character, or from the character and the pool, to learn what the item is.
    private IEnumerable<bool> IdentifyFlow(IndexedCanvas canvas, Item item)
    {
        var paid = false;
        ShowYellow(canvas, IdentifyOfferText + NameOf(item), false);
        menu.OpenYesNo(canvas, DealQuery, 0);
        mode = Mode.Question;
        yield return true;
        if (questionYes)
        {
            var character = state.Current!;
            var held = (int)character.Money.Steel;
            if (ShopPaymentRules.TryPay(ItemServiceRules.IdentificationFee, held, state.PooledMoney.Steel, out var left, out var pooled))
            {
                paid = true;
                MoneyRules.SetCoins(character, MoneyRules.Steel, (ushort)left);
                state.PooledMoney = ((int)pooled, state.PooledMoney.Gems, state.PooledMoney.Jewelry);
            }
            else
            {
                BeginBottomLine(canvas, NotEnoughMoneyText);
                yield return true;
            }
        }
        if (paid)
        {
            if (!ItemServiceRules.HasHiddenName(item.UnidentifiedMask))
            {
                ShowYellow(canvas, IdentifyNoNewsText + NameOf(item), false);
            }
            else
            {
                var character = state.Current!;
                var known = item.With(_w => { _w.UnidentifiedMask = ItemServiceRules.Identified(item.UnidentifiedMask); });
                character.Items = [.. character.Items.Select(other => ReferenceEquals(other, item) ? known : other)];
                ShowYellow(canvas, IdentifyKindText + NameOf(known), true);
                yield return true;
                itemsRedraw = true;
            }
            pause.TextDelay = state.TextDelay;
            pause.PauseOnly();
            mode = Mode.Pause;
            yield return true;
        }
        DkkFrames.ClearBox(canvas, 1, 21, 38, 22);
    }

    // viewchar.pas:480-505: in the vault the item is left there and taken off the character.
    private IEnumerable<bool> DepositFlow(IndexedCanvas canvas, Item item)
    {
        if (state.Interface != InterfaceState.InVault)
        {
            yield break;
        }
        ShowYellow(canvas, "Your " + NameOf(item) + "will be left in the vault", true);
        yield return true;
        state.TreasureItems.Add(item.With(_w => { _w.Equipped = item.Equipped; }));
        var character = state.Current!;
        character.Items = [.. character.Items.Where(other => !ReferenceEquals(other, item))];
    }
}
