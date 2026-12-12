using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Items;

public sealed class ItemAppraisalService
{
    private readonly IRandom random;
    private readonly PartyMoneyService money;

    public ItemAppraisalService(
        IRandom random,
        PartyMoneyService? money = null)
    {
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
        this.money = money ?? new();
    }

    public AppraisalResult Appraise(
        Character character,
        AppraisalKind kind,
        AppraisalAction action,
        ItemId newItemId,
        Money pool) =>
        CompleteAppraisal(
            character,
            BeginAppraisal(character, kind),
            action,
            newItemId,
            pool);

    /// <summary>
    /// Removes one gem or jewel from the character and values it, as the
    /// first half of a money.pas:AppraiseMenu choice (lines 798-812 and
    /// 855-866). The player then sees the value and picks an action.
    /// </summary>
    public AppraisalOffer BeginAppraisal(
        Character character,
        AppraisalKind kind)
    {
        ArgumentNullException.ThrowIfNull(character);
        var coinType = kind switch
        {
            AppraisalKind.Gem => CoinType.Gems,
            AppraisalKind.Jewelry => CoinType.Jewelry,
            _ => throw new ArgumentOutOfRangeException(
                nameof(kind)),
        };
        if (character.Money[coinType] == 0)
        {
            throw new InvalidOperationException(
                $"The character has no {kind} to appraise.");
        }

        character.Money = character.Money.With(
            coinType,
            character.Money[coinType] - 1);
        character.Runtime.Encumbrance =
            character.Runtime.Encumbrance == 0
                ? (ushort)0
                : checked((ushort)(
                    character.Runtime.Encumbrance - 1));
        var value = kind == AppraisalKind.Gem
            ? GemValue(Roll(1, 100))
            : JewelryValue();
        var capacity = MoneyRules.CarryingCapacity(character);
        var mustSell =
            character.Runtime.Encumbrance + 1 > capacity ||
            character.Inventory.Count >= 16;
        return new(kind, value, mustSell);
    }

    /// <summary>
    /// Applies the player's Sell or Keep choice to a valued gem or jewel
    /// (money.pas:AppraiseMenu, lines 813-829 and 867-883).
    /// </summary>
    public AppraisalResult CompleteAppraisal(
        Character character,
        AppraisalOffer offer,
        AppraisalAction action,
        ItemId newItemId,
        Money pool)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(pool);
        var kind = offer.Kind;
        var value = offer.Value;
        var keep = action == AppraisalAction.Keep &&
            !offer.MustSell;
        var lost = false;
        if (keep)
        {
            // SOURCE DEFECT: a kept gem/jewel is lost when the
            // original item-list head is nil.
            if (character.Inventory.Count == 0)
            {
                lost = true;
            }
            else
            {
                character.AddItem(new(
                    newItemId,
                    kind == AppraisalKind.Gem
                        ? "Gem"
                        : "Jewelry",
                    new(47),
                    new StandardItemData(0, new(0), 0),
                    thirdNameId:
                        kind == AppraisalKind.Gem
                            ? (byte)122
                            : (byte)123)
                {
                    Weight = 1,
                    Value = value,
                });
                character.Runtime.Encumbrance =
                    checked((ushort)(
                        character.Runtime.Encumbrance + 1));
            }
        }
        else
        {
            var transfer = money.GiveSteel(
                character,
                value,
                pool);
            pool = transfer.Pool;
        }

        return new(
            value,
            keep && !lost,
            lost,
            pool);
    }

    private ushort GemValue(int roll) =>
        roll switch
        {
            <= 25 => 5,
            <= 50 => 25,
            <= 70 => 50,
            <= 90 => 250,
            <= 99 => 500,
            _ => 2500,
        };

    private ushort JewelryValue()
    {
        var roll = Roll(1, 100);
        return checked((ushort)(
            roll switch
            {
                <= 10 => Roll(0, 449) + 50,
                <= 20 => Roll(0, 499) + 100,
                <= 40 => Roll(0, 749) + 150,
                <= 50 => Roll(0, 1249) + 250,
                <= 70 => Roll(0, 2499) + 500,
                <= 90 => Roll(0, 2999) + 1000,
                _ => Roll(0, 4999) + 1000,
            }));
    }

    private int Roll(
        int minimumInclusive,
        int maximumInclusive) =>
        random.Next(
            minimumInclusive,
            maximumInclusive);
}
