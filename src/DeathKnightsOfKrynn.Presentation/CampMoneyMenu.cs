using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// viewchar.pas:TradeTreasureMenu (907-992) and DropMoneyMenu (994-1080) on the character sheet, with money.pas:InputNumberMax (134-181),
/// TradeMoney (183-) and ParseMoneyType (337-357). The coin list is the vertical menu in the box beside the stats; the amount is typed on
/// the bottom line.
/// </summary>
// Unimplemented: DropMoneyMenu's lower-window form (onSheet = False) and the vault's wording (giving instead of dropping); the camp
// uses only the sheet's.
public sealed partial class CampMenu
{
    public const string SelectCoinQuery = "select type of coin ";
    public const string TradeToQuery = "trade to?";
    public const string HowMuch = "How much ";
    public const string TradeAmountText = "will you trade? ";
    public const string DropAmountText = "will you drop? ";
    public const string DepositAmountText = "will you deposit? ";
    private const int MessageRow = 24;

    private BoundedNumberInput? amountInput;
    private string amountQuery = "";
    private ushort amountResult;
    private int coinResult;
    private int tradeIndex;

    // Rows of the coins the current character holds, steel first (the source builds the list from jewelry back, each new row ahead).
    private (List<VerticalMenuRow> Rows, List<int> Types) CoinRows(bool trade)
    {
        var rows = new List<VerticalMenuRow>();
        var types = new List<int>();
        var money = state.Current!.Money;
        foreach (var (type, amount) in new[] { (0, money.Steel), (1, money.Gems), (2, money.Jewelry) })
        {
            if (amount == 0)
            {
                continue;
            }
            var name = MoneyNames[4 + type];
            var number = amount.ToString();
            var gap = trade ? 14 - name.Length : 18 - name.Length - number.Length;
            rows.Add(new VerticalMenuRow(name + new string(' ', Math.Max(gap, 0)) + number, false));
            types.Add(type);
        }
        return (rows, types);
    }

    private static bool HasCoins(DeathKnightsCharacter character) =>
        character.Money.Steel > 0 || character.Money.Gems > 0 || character.Money.Jewelry > 0;

    private void CoinPicked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        coinResult = result.Key == 0 && result.Row is { } row ? row : -1;
        mode = Mode.Camp;
        Resume(canvas);
    }

    // money.pas:134-181 InputNumberMax: a digit adds (a number above the maximum becomes the maximum), backspace takes one off, Enter or
    // Escape ends.
    // PORT DEFECT: money.pas:134-181 backspace blanks the column after the last digit, so the digit taken off stays on screen; the screen
    // redraws the text (the intent), as the player has no use for the stale digit.
    private void AmountKey(IndexedCanvas canvas, char key)
    {
        var input = amountInput!;
        if (key == '\b')
        {
            input.Backspace();
        }
        else
        {
            input.Type(key);
        }
        CanvasText.ClearRect(canvas, amountQuery.Length, MessageRow, 39, MessageRow);
        text.DisplayString(canvas, amountQuery.Length, MessageRow, White, 0, input.Text);
        if (key is '\r' or '\n' or '\u001b')
        {
            amountResult = input.Confirm(canceled: key == '\u001b');
            CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
            mode = Mode.Camp;
            Resume(canvas);
        }
    }

    // money.pas:134-181 InputNumberMax: the question on the bottom line, digits in white; Escape gives 0.
    private IEnumerable<bool> AmountFlow(IndexedCanvas canvas, ushort maximum, string query)
    {
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        text.DisplayString(canvas, 0, MessageRow, LightGreen, 0, query);
        amountQuery = query;
        amountInput = new BoundedNumberInput(maximum);
        mode = Mode.Amount;
        yield return true;
    }

    private IEnumerable<bool> CoinMenuFlow(IndexedCanvas canvas, bool trade)
    {
        PrintMoney(canvas);
        var (rows, types) = CoinRows(trade);
        coinTypes = types;
        coinResult = -1;
        if (rows.Count == 0)
        {
            yield break;
        }
        menu.Menu.EnableChoices(trade ? (byte)0 : (byte)1);
        menu.Menu.SelectedChoice = 1;
        mode = Mode.Coin;
        if (vertical.Open(canvas, SelectCoinQuery, "Select", rows, 20, 9, 38, 15, true, trade ? 0 : 1, 0, 0, true) is null)
        {
            yield return true;
        }
    }

    private List<int> coinTypes = [];

    // viewchar.pas:994-1080 on the sheet: choose a coin, say how much, drop it; again while coins are left.
    private IEnumerable<bool> DropMoneyFlow(IndexedCanvas canvas)
    {
        while (true)
        {
            foreach (var step in CoinMenuFlow(canvas, false))
            {
                yield return step;
            }
            if (coinResult < 0 || coinResult >= coinTypes.Count)
            {
                yield break;
            }
            var type = coinTypes[coinResult];
            var character = state.Current!;
            var vault = state.Interface == InterfaceState.InVault;
            foreach (var step in AmountFlow(canvas, MoneyRules.CoinsOf(character, type), HowMuch + MoneyNames[4 + type] + " " + (vault ? DepositAmountText : DropAmountText)))
            {
                yield return step;
            }
            // money.pas:DropMoney: in the vault the coins go into the pool; elsewhere they are lost.
            var pooled = state.PooledMoney;
            var pool = new MoneyPool();
            pool.Coins[MoneyRules.Steel] = pooled.Steel;
            pool.Coins[MoneyRules.Gems] = pooled.Gems;
            pool.Coins[MoneyRules.Jewelry] = pooled.Jewelry;
            MoneyRules.DropMoney(character, pool, amountResult, type, vault);
            state.Current = character;
            if (vault)
            {
                state.PooledMoney = ((int)pool.Coins[MoneyRules.Steel], (int)pool.Coins[MoneyRules.Gems], (int)pool.Coins[MoneyRules.Jewelry]);
            }
            if (!HasCoins(character))
            {
                yield break;
            }
        }
    }

    // viewchar.pas:907-992: choose who to trade to, then the coins to give them; Escape on the member ends it.
    private IEnumerable<bool> TradeMoneyFlow(IndexedCanvas canvas)
    {
        while (true)
        {
            RedrawRequested = true;
            afterRedraw = c => Resume(c);
            mode = Mode.Pause;
            yield return true;
            targetQuery = TradeToQuery;
            foreach (var step in ChooseMemberFlow(canvas, tradeIndex))
            {
                yield return step;
            }
            if (chosenMember < 0)
            {
                yield break;
            }
            tradeIndex = chosenMember;
            DisplayChar(canvas);
            var leave = false;
            while (!leave)
            {
                foreach (var step in CoinMenuFlow(canvas, true))
                {
                    yield return step;
                }
                if (coinResult < 0 || coinResult >= coinTypes.Count)
                {
                    // previous = nil: the inner loop ends and the member is asked for again.
                    break;
                }
                var type = coinTypes[coinResult];
                var giver = state.Current!;
                foreach (var step in AmountFlow(canvas, MoneyRules.CoinsOf(giver, type), HowMuch + MoneyNames[4 + type] + " " + TradeAmountText))
                {
                    yield return step;
                }
                if (tradeIndex != state.CurrentIndex)
                {
                    var receiver = state.Party[tradeIndex];
                    if (MoneyRules.TradeMoney(giver, receiver, amountResult, type))
                    {
                        state.Current = giver;
                        state.ReplaceMember(tradeIndex, receiver);
                    }
                    else
                    {
                        BeginBottomLine(canvas, ItemsScreen.Overloaded);
                        yield return true;
                    }
                }
                // viewchar.pas:975-986: the trade ends the whole menu when no coins are left.
                if (!HasCoins(state.Current!))
                {
                    yield break;
                }
            }
        }
    }
}
