using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>money.pas:AppraiseMenu (438-): the gems and jewelry of the current character are valued, then sold or kept as items.</summary>
public sealed partial class CampMenu
{
    public const string AppraiseQuery = "Appraise : ";
    public const string AppraiseWords = "Gems Jewelry Exit";
    public const string SellKeepWords = "Sell Keep";
    public const string NoGemsMessage = "no gems or jewelry";
    public const string CollectionMessage = "You have a fine collection of:";
    public const string GemsCountLabel = "gems : ";
    public const string JewelryCountLabel = "jewelry : ";
    public const string GemValuePrefix = "The gem is valued at ";
    public const string JewelValuePrefix = "The jewel is valued at ";
    public const string GoldValueSuffix = " steel.";

    private byte choiceAnswer;
    private bool choiceExtended;
    private bool appraiseOk;

    /// <summary>The dice of the appraisals (money.pas:RollDice and Random).</summary>
    public IRandom Random { get; set; } = new SystemRandom();

    private IEnumerable<bool> AppraiseFlow(IndexedCanvas canvas)
    {
        appraiseOk = true;
        if (!MoneyRules.CanAppraise(state.Current!))
        {
            BeginBottomLine(canvas, NoGemsMessage);
            appraiseOk = false;
            yield return true;
            yield break;
        }
        while (MoneyRules.CanAppraise(state.Current!))
        {
            var character = state.Current!;
            CanvasText.ClearRect(canvas, 1, 1, 38, 22);
            panel.DisplayCreatureName(canvas, character, 1, 1, false, state.Interface);
            text.DisplayString(canvas, 1, 7, White, 0, CollectionMessage);
            text.DisplayString(canvas, 1, 9, White, 0, GemsCountLabel + character.Money.Gems);
            text.DisplayString(canvas, 1, 10, White, 0, JewelryCountLabel + character.Money.Jewelry);
            Array.Fill(menu.Menu.Ordinals, (byte)255);
            byte count = 0;
            if (character.Money.Gems != 0)
            {
                menu.Menu.AppendChoice(0, ref count);
            }
            if (character.Money.Jewelry != 0)
            {
                menu.Menu.AppendChoice(1, ref count);
            }
            menu.Menu.AppendChoice(2, ref count);
            menu.Menu.SelectedChoice = 1;
            mode = Mode.Choice;
            menu.Open(canvas, AppraiseQuery, AppraiseWords);
            yield return true;
            var key = choiceExtended && choiceAnswer == Escape ? (byte)2 : choiceExtended ? byte.MaxValue : choiceAnswer;
            if (key == 2)
            {
                yield break;
            }
            if (key is 0 or 1)
            {
                var gem = key == 0;
                foreach (var step in AppraiseOne(canvas, gem))
                {
                    yield return step;
                }
            }
            RecalcCurrent();
        }
    }

    private IEnumerable<bool> AppraiseOne(IndexedCanvas canvas, bool gem)
    {
        var character = state.Current!;
        if ((gem ? character.Money.Gems : character.Money.Jewelry) == 0)
        {
            yield break;
        }
        MoneyRules.TakeAppraisedCoin(character, gem);
        var roll = Random.Next(1, 100);
        var value = gem ? AppraisalValues.Gem(roll) : AppraisalValues.Jewel(roll, Random);
        text.DisplayString(canvas, 1, 12, White, 0, (gem ? GemValuePrefix : JewelValuePrefix) + value + GoldValueSuffix);
        // The stone may be kept only while the character can carry it and has fewer than sixteen items.
        var mustSell = !MoneyRules.MayKeepAppraised(character);
        Array.Fill(menu.Menu.Ordinals, (byte)255);
        menu.Menu.Ordinals[0] = 0;
        if (!mustSell)
        {
            menu.Menu.Ordinals[1] = 1;
        }
        menu.Menu.SelectedChoice = 1;
        mode = Mode.Choice;
        menu.Open(canvas, "", SellKeepWords);
        yield return true;
        var keep = !choiceExtended && choiceAnswer == 1 && !mustSell;
        var pool = Pool();
        var overflowed = MoneyRules.ResolveAppraised(character, pool, gem, value, keep);
        state.Current = character;
        StorePool(pool);
        if (overflowed)
        {
            BeginBottomLine(canvas, ItemsScreen.OverloadPoolText);
            yield return true;
        }
    }
}
