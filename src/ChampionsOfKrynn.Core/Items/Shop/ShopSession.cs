using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items.Shop;

public sealed class ShopSession
{
    private readonly ItemIdentificationService identification;
    private readonly PartyMoneyService money = new();
    private readonly ShopPurchaseService purchase;
    private readonly ItemSaleService sale;

    public ShopSession(
        Party party,
        BaseItemCatalog catalog,
        Money? pool = null)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        ArgumentNullException.ThrowIfNull(catalog);
        Pool = pool ?? Money.Empty;
        var calculator =
            new CharacterInventoryCalculator(catalog);
        var inventory = new ItemInventoryService(calculator);
        purchase = new(
            inventory,
            new EquipmentRecalculationService(catalog));
        sale = new(inventory, money);
        identification = new(calculator);
    }

    public Party Party { get; }

    public Money Pool { get; private set; }

    public ShopPurchaseResult Buy(
        Character buyer,
        Item stockItem,
        byte priceLevel)
    {
        var result = purchase.Buy(
            buyer,
            stockItem,
            Pool,
            priceLevel);
        Pool = result.Pool;
        return result;
    }

    public MoneyTransferResult Sell(
        Character seller,
        Item item)
    {
        var result = sale.Sell(seller, item, Pool);
        Pool = result.Pool;
        return result;
    }

    public ItemIdentificationResult Identify(
        Character owner,
        Item item)
    {
        var result = identification.Identify(
            owner,
            item,
            Pool);
        Pool = result.Pool;
        return result;
    }

    public ushort Appraise(Item item) => sale.Quote(item);

    public void PoolMoney()
    {
        Pool = money.Pool(Party, Pool);
    }

    public void ShareMoney()
    {
        Pool = money.Share(Party, Pool);
    }

    public MoneyTransferResult Take(
        Character character,
        CoinType type,
        long requested)
    {
        var result = money.Take(
            character,
            type,
            requested,
            Pool);
        Pool = result.Pool;
        return result;
    }
}
