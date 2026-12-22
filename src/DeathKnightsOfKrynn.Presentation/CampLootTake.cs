using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>postcbt.pas:LootTakeMenu (359-398), LootTakeItemMenu (321-357) and LootTakeItemSelection (294-319): taking money and items from the treasure.</summary>
public sealed partial class CampMenu
{
    public const string TakeQuery = "take: ";
    public const string TakeWord = "Take";
    public const string MoneyItemsWords = "Money Items Exit";

    private int lootChoice = 1;
    private int lootIndex;
    private int lootTop;

    // CharHlp.DisplayNoncombatInterface in the middle of a flow: the host draws it, and the flow goes on after.
    private void RequestRedrawInFlow()
    {
        RedrawRequested = true;
        afterRedraw = Resume;
        mode = Mode.Pause;
    }

    private IEnumerable<bool> LootTakeFlow(IndexedCanvas canvas)
    {
        var (coins, items) = Treasure();
        if (!coins)
        {
            foreach (var step in LootTakeItemFlow(canvas))
            {
                yield return step;
            }
            yield break;
        }
        if (!items)
        {
            foreach (var step in TakeMoneyFlow(canvas))
            {
                yield return step;
            }
            yield break;
        }
        lootChoice = 1;
        var done = false;
        while (!done)
        {
            menu.Menu.EnableChoices(2);
            menu.Menu.SelectedChoice = lootChoice;
            mode = Mode.Choice;
            menu.Open(canvas, TakeQuery, MoneyItemsWords);
            yield return true;
            lootChoice = menu.Menu.SelectedChoice;
            if (choiceExtended)
            {
                if (choiceAnswer == Escape)
                {
                    done = true;
                }
                else if (choiceAnswer is Up or Down)
                {
                    SelectAdjacent(canvas, choiceAnswer);
                }
            }
            else if (choiceAnswer == 0)
            {
                foreach (var step in TakeMoneyFlow(canvas))
                {
                    yield return step;
                }
                RequestRedrawInFlow();
                yield return true;
            }
            else if (choiceAnswer == 1)
            {
                foreach (var step in LootTakeItemFlow(canvas))
                {
                    yield return step;
                }
            }
            else if (choiceAnswer == 2)
            {
                done = true;
            }
            RedisplayParty(canvas);
            (coins, items) = Treasure();
            if (!coins || !items)
            {
                done = true;
            }
        }
    }

    // postcbt.pas:321-357: the picked item is copied to the current character and leaves the treasure; Overloaded keeps it there.
    private IEnumerable<bool> LootTakeItemFlow(IndexedCanvas canvas)
    {
        lootIndex = 0;
        lootTop = 0;
        while (state.TreasureItems.Count > 0)
        {
            frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
            var rows = state.TreasureItems.Select(item => new VerticalMenuRow(NameOf(item), false)).ToList();
            coinResult = -1;
            menu.Menu.EnableChoices(0);
            menu.Menu.SelectedChoice = 1;
            mode = Mode.Coin;
            if (vertical.Open(canvas, ItemsQuery, TakeWord, rows, 1, 1, 38, 22, true, 0, lootTop, lootIndex, true) is null)
            {
                yield return true;
            }
            if (coinResult < 0 || coinResult >= rows.Count)
            {
                yield break;
            }
            lootIndex = vertical.Index;
            lootTop = vertical.Top;
            var item = state.TreasureItems[coinResult];
            var (given, failed) = ShopRules.GiveItemCopy(state.Current!, item, state.BaseItems!, state.PartyMoveModifier);
            if (failed)
            {
                BeginBottomLine(canvas, Overloaded);
                yield return true;
                continue;
            }
            state.Current = given;
            state.TreasureItems.RemoveAt(coinResult);
        }
    }
}
