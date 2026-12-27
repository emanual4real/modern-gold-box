using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Items;

namespace ChampionsOfKrynn.Core.Items;

public sealed class ItemIdentificationService
{
    public const long FeeInSteel = ItemServiceRules.IdentificationFee;

    private readonly CharacterInventoryCalculator calculator;

    public ItemIdentificationService(
        CharacterInventoryCalculator calculator)
    {
        this.calculator = calculator ??
            throw new ArgumentNullException(nameof(calculator));
    }

    public ItemIdentificationResult Identify(
        Character owner,
        Item item,
        Money pool)
    {
        ArgumentNullException.ThrowIfNull(item);
        var paid = Pay(owner, pool, out var left);
        return new(paid, paid && item.ClearIdentification(), left);
    }

    /// <summary>The fee alone: viewchar.pas:IdentifyItem's payment (881-899), before the name is revealed.</summary>
    public bool Pay(Character owner, Money pool, out Money left)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(pool);
        left = pool;

        var ownerValue = MoneyRules.CoinValueInSteel(owner.Money);
        var poolValue = ownerValue >= FeeInSteel ? 0 : MoneyRules.CoinValueInSteel(pool);
        // DECIDED (user, 2026-12-26): a character who is short pays all they have and the pool pays the rest, as in DKK
        // (viewchar.pas:869-904 there). CoK's source takes the whole fee from the pool (viewchar.pas:881-899).
        if (!ShopPaymentRules.TryPay(ItemServiceRules.IdentificationFee, ownerValue, poolValue, out var ownerLeft, out var poolLeft))
        {
            return false;
        }

        if (ownerValue < FeeInSteel)
        {
            left = MoneyRules.CoinsInSteel(pool, unchecked((ushort)poolLeft));
        }

        // A character with less than a steel piece keeps their small coins.
        if (ownerLeft != ownerValue)
        {
            owner.Money = MoneyRules.CoinsInSteel(owner.Money, unchecked((ushort)ownerLeft));
            calculator.Recalculate(owner);
        }

        return true;
    }
}
