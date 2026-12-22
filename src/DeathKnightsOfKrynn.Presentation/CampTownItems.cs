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
    private const int IdentifyPrice = 100;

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
        var price = item.Value > 0 ? (ushort)(item.Value / 2) : (ushort)0;
        if (item.Quantity > 0)
        {
            price = unchecked((ushort)(price * item.Quantity));
        }
        ShowYellow(canvas, SellOfferPrefix + price + SteelPiecesFor + NameOf(item), false);
        menu.OpenYesNo(canvas, DealQuery, 0);
        mode = Mode.Question;
        yield return true;
        if (questionYes)
        {
            BeginBottomLine(canvas, SoldText);
            yield return true;
            var character = state.Current!;
            character = character with { Items = [.. character.Items.Where(other => !ReferenceEquals(other, item))] };
            if (MoneyRules.CheckOverload(character, price, out var takable))
            {
                BeginBottomLine(canvas, OverloadPoolText);
                yield return true;
                if (takable > price)
                {
                    character = MoneyRules.WithCoins(character, MoneyRules.Steel, unchecked((ushort)(character.Money.Steel + price)));
                }
                else
                {
                    character = MoneyRules.WithCoins(character, MoneyRules.Steel, unchecked((ushort)(character.Money.Steel + takable)));
                    state.PooledMoney = (state.PooledMoney.Steel + price - takable, state.PooledMoney.Gems, state.PooledMoney.Jewelry);
                }
            }
            else
            {
                character = MoneyRules.WithCoins(character, MoneyRules.Steel, unchecked((ushort)(character.Money.Steel + price)));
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
            if (held >= IdentifyPrice)
            {
                paid = true;
                state.Current = MoneyRules.WithCoins(character, MoneyRules.Steel, (ushort)(held - IdentifyPrice));
            }
            else if (state.PooledMoney.Steel + held >= IdentifyPrice)
            {
                paid = true;
                state.PooledMoney = (state.PooledMoney.Steel - (IdentifyPrice - held), state.PooledMoney.Gems, state.PooledMoney.Jewelry);
                state.Current = MoneyRules.WithCoins(character, MoneyRules.Steel, 0);
            }
            else
            {
                BeginBottomLine(canvas, NotEnoughMoneyText);
                yield return true;
            }
        }
        if (paid)
        {
            if ((item.UnidentifiedMask & 0x07) == 0)
            {
                ShowYellow(canvas, IdentifyNoNewsText + NameOf(item), false);
            }
            else
            {
                var character = state.Current!;
                var known = item with { UnidentifiedMask = (byte)(item.UnidentifiedMask & 0xF8) };
                state.Current = character with { Items = [.. character.Items.Select(other => ReferenceEquals(other, item) ? known : other)] };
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
        state.TreasureItems.Add(item with { Equipped = item.Equipped });
        var character = state.Current!;
        state.Current = character with { Items = [.. character.Items.Where(other => !ReferenceEquals(other, item))] };
    }
}
