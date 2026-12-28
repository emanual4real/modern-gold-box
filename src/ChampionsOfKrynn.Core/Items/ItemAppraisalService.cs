using ModernGoldBox.Core.Items;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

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
            ? AppraisalValues.Gem(Roll(1, 100))
            : AppraisalValues.Jewel(Roll(1, 100), random);
        var capacity = MoneyRules.CarryingCapacity(character);
        var mustSell = !AppraisalValues.MayKeep(
            character.Runtime.Encumbrance, capacity, character.Inventory.Count);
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
                    new StandardItemData(0, 0, 0),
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

    private int Roll(
        int minimumInclusive,
        int maximumInclusive) =>
        random.Next(
            minimumInclusive,
            maximumInclusive);
}
