using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class ItemIdentificationService
{
    public const long FeeInSteel = 100;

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
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(pool);

        var ownerValue = MoneyRules.CoinValueInSteel(owner.Money);
        if (ownerValue >= FeeInSteel)
        {
            owner.Money = MoneyRules.CoinsInSteel(
                owner.Money,
                unchecked((ushort)(ownerValue - FeeInSteel)));
            calculator.Recalculate(owner);
            return new(
                true,
                item.ClearIdentification(),
                pool);
        }

        var poolValue = MoneyRules.CoinValueInSteel(pool);
        if (poolValue < FeeInSteel)
        {
            return new(false, false, pool);
        }

        return new(
            true,
            item.ClearIdentification(),
            MoneyRules.CoinsInSteel(
                pool,
                unchecked((ushort)(poolValue - FeeInSteel))));
    }
}
