using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Items.Shop;

public sealed class ShopSession : TreasureMoneySession
{
    private readonly ItemAppraisalService appraisal;
    private readonly ItemIdentificationService identification;
    private readonly ShopPurchaseService purchase;
    private readonly ItemSaleService sale;

    public ShopSession(
        Party party,
        BaseItemCatalog catalog,
        Money? pool = null,
        IRandom? random = null)
        : base(party, pool)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var calculator =
            new CharacterInventoryCalculator(catalog);
        var inventory = new ItemInventoryService(calculator);
        purchase = new(
            inventory,
            new EquipmentRecalculationService(catalog));
        sale = new(inventory, MoneyService);
        identification = new(calculator);
        appraisal = new(random ?? new SystemRandom(), MoneyService);
    }

    /// <summary>
    /// money.pas:387-393 DropMoney in the SHOP_TEMPLE interface state: a
    /// character's dropped coins are added to treasureMoney, the pool.
    /// </summary>
    public void AddDroppedMoney(CoinType type, long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        Pool = Pool.With(type, checked(Pool[type] + amount));
    }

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

    /// <summary>The identification fee, from the character and then the pool; false when there is not enough.</summary>
    public bool PayIdentification(Character owner)
    {
        var paid = identification.Pay(owner, Pool, out var left);
        Pool = left;
        return paid;
    }

    /// <summary>Reveals the item's hidden name, once the fee is paid.</summary>
    public void Reveal(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        item.ClearIdentification();
    }

    public ushort Appraise(Item item) => sale.Quote(item);

    /// <summary>
    /// Takes one gem or jewel from the character and values it
    /// (money.pas:AppraiseMenu).
    /// </summary>
    public AppraisalOffer BeginAppraisal(
        Character owner,
        AppraisalKind kind) =>
        appraisal.BeginAppraisal(owner, kind);

    /// <summary>
    /// Sells or keeps a valued gem or jewel; steel the character cannot
    /// carry goes to the pool (money.pas:GiveSteel).
    /// </summary>
    public AppraisalResult CompleteAppraisal(
        Character owner,
        AppraisalOffer offer,
        AppraisalAction action)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var nextId = owner.Inventory.Count == 0
            ? 0
            : checked(owner.Inventory.Max(item => item.Id.Value) + 1);
        var result = appraisal.CompleteAppraisal(
            owner,
            offer,
            action,
            new(nextId),
            Pool);
        Pool = result.Pool;
        return result;
    }
}
